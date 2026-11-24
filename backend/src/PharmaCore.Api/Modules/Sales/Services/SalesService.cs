using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.DTOs;
using PharmaCore.Api.Modules.CashFinancial.Interfaces;
using PharmaCore.Api.Modules.Customers.Entities;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Inventory.DTOs;
using PharmaCore.Api.Modules.Inventory.Interfaces;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Interfaces;
using PharmaCore.Api.Modules.Sales.DTOs;
using PharmaCore.Api.Modules.Sales.Entities;
using PharmaCore.Api.Modules.Sales.Interfaces;
using PharmaCore.Api.Modules.SystemSettings.Interfaces;

namespace PharmaCore.Api.Modules.Sales.Services;

public sealed class SalesService(
    PharmaCoreDbContext db,
    IProductsCatalogReader products,
    IInventoryReadService inventoryRead,
    IInventoryCoreService inventory,
    ICashFinancialService cash,
    IReceiptTemplateReader receiptTemplate,
    ICurrentUserContext user,
    IAuditService audit,
    IClock clock) : ISalesService
{
    public async Task<ProductSaleResolutionResponse> ResolveIdentifierAsync(string value, string? kind, CancellationToken cancellationToken = default)
    {
        Require("sales.pos.access"); var result = await products.ResolveIdentifierAsync(value, kind, cancellationToken); return new ProductSaleResolutionResponse(result.Outcome, result.NormalizedValue, result.Matches);
    }

    public async Task<PagedResult<SaleSummaryResponse>> QueryAsync(QuerySalesRequest request, CancellationToken cancellationToken = default)
    {
        Require("sales.receipt.reprint"); var p = request.ToPageRequest(); var query = db.SaleDocuments.AsNoTracking(); if (request.StoreLocationId.HasValue) query = query.Where(x => x.StoreLocationId == request.StoreLocationId.Value); if (!string.IsNullOrWhiteSpace(request.Search) && long.TryParse(request.Search.Trim(), out var number)) query = query.Where(x => x.DocumentNumber == number); var total = await query.CountAsync(cancellationToken); var items = await query.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id).Skip(p.Skip).Take(p.PageSize).Select(x => new SaleSummaryResponse(x.Id, x.DocumentNumber, x.StoreLocationId, x.CustomerId, x.Status, x.TotalText, x.CreatedAtUtc, x.Lines.Count)).ToListAsync(cancellationToken); return new PagedResult<SaleSummaryResponse>(items, p.Page, p.PageSize, total);
    }

    public async Task<SaleDetailResponse> GetAsync(Guid saleId, CancellationToken cancellationToken = default)
    {
        Require("sales.receipt.reprint"); var sale = await db.SaleDocuments.AsNoTracking().Include(x => x.Lines).Include(x => x.Payments).SingleOrDefaultAsync(x => x.Id == saleId, cancellationToken) ?? throw new ApplicationNotFoundException("فاتورة البيع غير موجودة."); return new SaleDetailResponse(await MapSaleAsync(sale, cancellationToken), sale.ReceiptSnapshotJson);
    }

    public async Task<SaleCheckoutResponse> CheckoutAsync(CheckoutRequest request, CancellationToken cancellationToken = default)
    {
        Require("sales.create"); Require("sales.confirm"); if (string.IsNullOrWhiteSpace(request.IdempotencyKey)) throw Validation("idempotencyKey", "مفتاح إعادة المحاولة مطلوب."); if (request.Lines.Count is < 1 or > 100) throw Validation("lines", "الفاتورة تحتاج من سطر إلى 100 سطر.");
        var fingerprint = Fingerprint(request); await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken); await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({request.IdempotencyKey.Trim()}, 0))", cancellationToken);
        var existing = await db.SaleDocuments.Include(x => x.Lines).Include(x => x.Payments).SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey.Trim(), cancellationToken); if (existing is not null) { if (!string.Equals(existing.RequestFingerprint, fingerprint, StringComparison.Ordinal)) throw new ApplicationConflictException("مفتاح checkout مستخدم بطلب مختلف."); await tx.CommitAsync(cancellationToken); return await MapSaleAsync(existing, cancellationToken); }
        var store = await db.StoreLocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.StoreLocationId, cancellationToken) ?? throw new ApplicationNotFoundException("المخزن غير موجود."); if (store.Lifecycle != StoreLocationLifecycle.Active) throw new ApplicationBlockedException("المخزن غير نشط للبيع.", ["STORE-INACTIVE"]); if (request.CustomerId.HasValue && !await db.Customers.AsNoTracking().AnyAsync(x => x.Id == request.CustomerId.Value && x.IsActive, cancellationToken)) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["customerId"] = ["العميل غير موجود أو غير نشط."] });
        var documentNumber = await db.Database.SqlQueryRaw<long>("SELECT nextval('sales_document_number_seq') AS \"Value\"").SingleAsync(cancellationToken); var sale = new SaleDocument { Id = Guid.NewGuid(), DocumentNumber = documentNumber, StoreLocationId = request.StoreLocationId, CustomerId = request.CustomerId, Currency = "EGP", IdempotencyKey = request.IdempotencyKey.Trim(), RequestFingerprint = fingerprint, ActorUserId = user.UserId, CreatedAtUtc = clock.UtcNow, Notes = Clean(request.Notes), Status = SaleDocumentStatus.Failed, ReceiptSnapshotJson = "{}" };
        var lineDrafts = new List<(CheckoutLineRequest Request, SaleLine Line, ExactRational Quantity)>(); decimal total = 0m; var lineNumber = 1;
        foreach (var lineRequest in request.Lines)
        {
            if (!ExactRational.TryParseDecimal(lineRequest.QuantityText, out var quantity) || quantity.IsZero || quantity.IsNegative) throw Validation("quantityText", "كمية البيع يجب أن تكون موجبة ودقيقة.");
            var price = await products.GetApprovedPriceAsync(lineRequest.ProductId, lineRequest.UnitDefinitionId, lineRequest.PriceId, cancellationToken); if (!decimal.TryParse(price.PriceText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var unitPrice)) throw new ApplicationDataIntegrityException("سعر الصنف المعتمد غير صالح."); var lineTotalExact = quantity.Multiply(ExactRational.FromDecimal(unitPrice)); if (!lineTotalExact.TryToPostgresDecimal(out var lineTotal) || decimal.GetBits(lineTotal)[3] >> 16 > 4) throw new ApplicationBlockedException("الكمية تنتج مبلغًا لا يمكن تمثيله بدقة مالية معتمدة؛ لم يتم التقريب.", ["MONEY-SCALE-UNSUPPORTED"]);
            Guid stockId; if (lineRequest.StockIdentityId.HasValue) stockId = lineRequest.StockIdentityId.Value; else stockId = (await inventoryRead.ResolveSaleStockIdentityAsync(lineRequest.ProductId, request.StoreLocationId, lineRequest.UnitDefinitionId, cancellationToken)).Id;
            var product = await products.GetAsync(lineRequest.ProductId, cancellationToken); var line = new SaleLine { Id = Guid.NewGuid(), SaleDocumentId = sale.Id, LineNumber = lineNumber++, CatalogProductId = lineRequest.ProductId, UnitDefinitionId = lineRequest.UnitDefinitionId, StockIdentityId = stockId, PriceId = price.PriceId, ProductNameArSnapshot = product.NameAr, UnitNameArSnapshot = price.UnitNameAr, QuantityText = lineRequest.QuantityText.Trim(), ExactQuantityNumerator = quantity.Numerator.ToString(CultureInfo.InvariantCulture), ExactQuantityDenominator = quantity.Denominator.ToString(CultureInfo.InvariantCulture), UnitPrice = unitPrice, UnitPriceText = price.PriceText, LineTotal = lineTotal, LineTotalText = lineTotal.ToString("0.####", CultureInfo.InvariantCulture), PackagingDefinitionId = price.PackagingDefinitionId, PackagingVersionNumber = price.PackagingVersionNumber, SaleDocument = sale }; sale.Lines.Add(line); lineDrafts.Add((lineRequest, line, quantity)); total += lineTotal;
        }
        if (total <= 0m || decimal.GetBits(total)[3] >> 16 > 4) throw Validation("total", "إجمالي الفاتورة غير صالح."); sale.Total = total; sale.TotalText = total.ToString("0.####", CultureInfo.InvariantCulture); var settlementAllocations = request.Allocations.Count == 0 ? new List<SaleSettlementAllocation> { new(SaleTenderMethod.CashDrawer, sale.TotalText) } : request.Allocations; foreach (var allocation in settlementAllocations) sale.Payments.Add(new SalePaymentAllocation { Id = Guid.NewGuid(), SaleDocumentId = sale.Id, Method = allocation.Method.ToString(), Amount = ParseMoney(allocation.AmountText, "amountText"), AmountText = allocation.AmountText.Trim(), AccountId = allocation.AccountId, OperatorReference = Clean(allocation.OperatorReference), SaleDocument = sale }); db.SaleDocuments.Add(sale); await db.SaveChangesAsync(cancellationToken);
        var movements = new List<Guid>(); foreach (var draft in lineDrafts) { var movement = await inventory.PostSaleAsync(new InventorySalePostingRequest(draft.Line.StockIdentityId, draft.Line.UnitDefinitionId, draft.Line.QuantityText, sale.Id, draft.Line.Id, 1, $"sale:{sale.Id:N}:line:{draft.Line.Id:N}", $"ترحيل بيع فاتورة {sale.DocumentNumber}"), cancellationToken); draft.Line.InventoryMovementId = movement.Id; movements.Add(movement.Id); }
        var settlement = await cash.PostSaleSettlementAsync(new SaleSettlementRequest(sale.Id, sale.StoreLocationId, sale.CustomerId, sale.TotalText, settlementAllocations, request.IdempotencyKey), cancellationToken); var template = await receiptTemplate.ReadAsync(cancellationToken); sale.ReceiptSnapshotJson = template is null ? JsonSerializer.Serialize(new { available = false }, new JsonSerializerOptions(JsonSerializerDefaults.Web)) : JsonSerializer.Serialize(template, new JsonSerializerOptions(JsonSerializerDefaults.Web)); sale.Status = SaleDocumentStatus.Posted; sale.PostedAtUtc = clock.UtcNow; audit.Record(new AuditEventData("SALE_CHECKOUT_POSTED", "sales", "checkout", "SUCCESS", ResourceType: "sale_document", ResourceId: sale.Id.ToString(), SourceReference: $"sales:{sale.DocumentNumber}", After: AuditEvidence.Fields(("documentNumber", sale.DocumentNumber), ("totalText", sale.TotalText), ("lineCount", sale.Lines.Count), ("inventoryMovementCount", movements.Count), ("financialMovementCount", settlement.MovementIds.Count)))); await db.SaveChangesAsync(cancellationToken); await tx.CommitAsync(cancellationToken); return await MapSaleAsync(sale, cancellationToken);
    }

    public async Task<SalesReturnResponse> CreateReturnAsync(CreateSalesReturnRequest request, CancellationToken cancellationToken = default)
    {
        Require("sales.return"); if (string.IsNullOrWhiteSpace(request.Reason)) throw Validation("reason", "سبب المرتجع مطلوب."); var fingerprint = Fingerprint(request); await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken); await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({request.IdempotencyKey.Trim()}, 0))", cancellationToken); var old = await db.SaleReturns.Include(x => x.Lines).SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey.Trim(), cancellationToken); if (old is not null) { if (!string.Equals(old.RequestFingerprint, fingerprint, StringComparison.Ordinal)) throw new ApplicationConflictException("مفتاح المرتجع مستخدم بطلب مختلف."); await tx.CommitAsync(cancellationToken); return new SalesReturnResponse(old.Id, old.DocumentNumber, old.OriginalSaleId, old.Status, old.Lines.Where(x => x.InventoryMovementId.HasValue).Select(x => x.InventoryMovementId!.Value).ToList(), old.Lines.Where(x => x.FinancialMovementId.HasValue).Select(x => x.FinancialMovementId!.Value).ToList(), old.CreatedAtUtc); }
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM sale_documents WHERE id = {request.OriginalSaleId} FOR UPDATE", cancellationToken); var sale = await db.SaleDocuments.Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == request.OriginalSaleId, cancellationToken) ?? throw new ApplicationNotFoundException("فاتورة البيع الأصلية غير موجودة."); if (sale.Status != SaleDocumentStatus.Posted) throw new ApplicationConflictException("لا يمكن إنشاء مرتجع لفاتورة غير مرحلة."); if (request.Lines.Count is < 1 or > 100) throw Validation("lines", "المرتجع يحتاج من سطر إلى 100 سطر."); var number = await db.Database.SqlQueryRaw<long>("SELECT nextval('sales_return_document_number_seq') AS \"Value\"").SingleAsync(cancellationToken); var result = new SaleReturn { Id = Guid.NewGuid(), DocumentNumber = number, OriginalSaleId = sale.Id, IdempotencyKey = request.IdempotencyKey.Trim(), RequestFingerprint = fingerprint, Reason = request.Reason.Trim(), ActorUserId = user.UserId, CreatedAtUtc = clock.UtcNow, Status = SaleReturnStatus.Posted }; db.SaleReturns.Add(result); await db.SaveChangesAsync(cancellationToken); var returnLines = new List<SaleReturnLine>(); var movementIds = new List<Guid>(); foreach (var requested in request.Lines) { if (!ExactRational.TryParseDecimal(requested.QuantityText, out var quantity) || quantity.IsZero || quantity.IsNegative) throw Validation("quantityText", "كمية المرتجع يجب أن تكون موجبة ودقيقة."); var original = sale.Lines.SingleOrDefault(x => x.Id == requested.OriginalSaleLineId) ?? throw new ApplicationNotFoundException("سطر البيع الأصلي غير موجود."); var returnLine = new SaleReturnLine { Id = Guid.NewGuid(), SaleReturnId = result.Id, OriginalSaleLineId = original.Id, QuantityText = requested.QuantityText.Trim(), ExactQuantityNumerator = quantity.Numerator.ToString(CultureInfo.InvariantCulture), ExactQuantityDenominator = quantity.Denominator.ToString(CultureInfo.InvariantCulture), Disposition = requested.Disposition, RefundAmountText = Clean(requested.RefundAmountText), SaleReturn = result }; result.Lines.Add(returnLine); returnLines.Add(returnLine); db.SaleReturnLines.Add(returnLine); if (!original.InventoryMovementId.HasValue) throw new ApplicationDataIntegrityException("سطر البيع لا يملك حركة مخزون مرتبطة."); var movement = await inventory.PostSalesReturnAsync(new InventorySalesReturnPostingRequest(original.StockIdentityId, original.UnitDefinitionId, requested.QuantityText, result.Id, returnLine.Id, original.InventoryMovementId.Value, original.Id, requested.Disposition == ReturnDisposition.Available ? ReturnStockDisposition.Available : requested.Disposition == ReturnDisposition.Quarantine ? ReturnStockDisposition.Quarantine : ReturnStockDisposition.Rejected, 1, $"sales-return:{result.Id:N}:line:{returnLine.Id:N}", request.Reason.Trim()), cancellationToken); returnLine.InventoryMovementId = movement.Id; movementIds.Add(movement.Id); }
        var financialMovementIds = new List<Guid>(); var refundAmount = request.Lines.Where(x => !string.IsNullOrWhiteSpace(x.RefundAmountText)).Select(x => ParseMoney(x.RefundAmountText!, "refundAmountText")).Sum(); if (refundAmount > 0m) { var refund = await cash.PostSaleRefundAsync(new SaleRefundRequest(result.Id, sale.Id, sale.StoreLocationId, sale.CustomerId, request.RefundMethod, refundAmount.ToString("0.####", CultureInfo.InvariantCulture), request.RefundAccountId, $"sales-refund:{result.Id:N}"), cancellationToken); financialMovementIds.AddRange(refund.MovementIds); if (financialMovementIds.Count > 0 && result.Lines.FirstOrDefault() is { } first) first.FinancialMovementId = financialMovementIds[0]; }
        audit.Record(new AuditEventData("SALE_RETURN_POSTED", "sales", "return_post", "SUCCESS", ResourceType: "sale_return", ResourceId: result.Id.ToString(), SourceReference: $"sales:{sale.DocumentNumber}", Reason: result.Reason, After: AuditEvidence.Fields(("originalSaleId", sale.Id), ("lineCount", result.Lines.Count), ("inventoryMovementCount", movementIds.Count), ("financialMovementCount", financialMovementIds.Count)))); await db.SaveChangesAsync(cancellationToken); await tx.CommitAsync(cancellationToken); return new SalesReturnResponse(result.Id, result.DocumentNumber, result.OriginalSaleId, result.Status, movementIds, financialMovementIds, result.CreatedAtUtc);
    }

    public async Task<PrintAttemptRequest> RecordPrintAttemptAsync(Guid saleId, PrintAttemptRequest request, CancellationToken cancellationToken = default)
    {
        Require("sales.receipt.reprint"); if (!await db.SaleDocuments.AsNoTracking().AnyAsync(x => x.Id == saleId && x.Status == SaleDocumentStatus.Posted, cancellationToken)) throw new ApplicationNotFoundException("فاتورة البيع غير موجودة أو غير مرحلة."); var attempt = new SalePrintAttempt { Id = Guid.NewGuid(), SaleDocumentId = saleId, Outcome = request.Outcome.Trim(), ClientReference = Clean(request.ClientReference), CreatedAtUtc = clock.UtcNow }; db.SalePrintAttempts.Add(attempt); audit.Record(new AuditEventData("SALE_PRINT_ATTEMPT_RECORDED", "sales", "receipt_print_attempt", "SUCCESS", ResourceType: "sale_document", ResourceId: saleId.ToString(), After: AuditEvidence.Fields(("outcome", attempt.Outcome), ("clientReference", attempt.ClientReference)))); await db.SaveChangesAsync(cancellationToken); return request;
    }

    private async Task<SaleCheckoutResponse> MapSaleAsync(SaleDocument sale, CancellationToken cancellationToken)
    {
        var financial = await cash.GetSaleSettlementAsync(sale.Id, cancellationToken); var allocations = sale.Payments.Select(x => new SaleSettlementAllocation(Enum.TryParse<SaleTenderMethod>(x.Method, out var method) ? method : throw new ApplicationDataIntegrityException("طريقة دفع محفوظة غير معروفة."), x.AmountText, x.AccountId, x.OperatorReference)).ToList(); var lines = sale.Lines.OrderBy(x => x.LineNumber).Select(x => new SaleLineResponse(x.Id, x.LineNumber, x.CatalogProductId, x.ProductNameArSnapshot, x.UnitDefinitionId, x.UnitNameArSnapshot, x.StockIdentityId, x.QuantityText, x.ExactQuantityNumerator, x.ExactQuantityDenominator, x.UnitPriceText, x.LineTotalText, x.PackagingDefinitionId, x.PackagingVersionNumber, x.InventoryMovementId)).ToList(); return new SaleCheckoutResponse(sale.Id, sale.DocumentNumber, sale.StoreLocationId, sale.CustomerId, sale.Status, sale.TotalText, sale.Currency, lines, allocations, financial.MovementIds, financial.ReceivableId, sale.Status == SaleDocumentStatus.Posted ? "POSTED" : "FAILED", financial.MovementIds.Count == 0 ? "PENDING" : "POSTED", sale.ReceiptSnapshotJson != "{}", sale.IdempotencyKey, sale.PostedAtUtc ?? sale.CreatedAtUtc);
    }

    private void Require(string permission) { if (!user.HasPermission(permission)) throw new ApplicationForbiddenException(); }
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static decimal ParseMoney(string? value, string field) { if (!decimal.TryParse(value?.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) || amount <= 0m || decimal.GetBits(amount)[3] >> 16 > 4) throw Validation(field, "المبلغ غير صالح أو يحتوي دقة غير مدعومة."); return amount; }
    private static ApplicationValidationException Validation(string field, string message) => new(new Dictionary<string, string[]> { [field] = [message] });
    private static string Fingerprint(CreateSalesReturnRequest request) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(request, new JsonSerializerOptions(JsonSerializerDefaults.Web)))));
    private static string Fingerprint(CheckoutRequest request) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(request, new JsonSerializerOptions(JsonSerializerDefaults.Web)))));
}
