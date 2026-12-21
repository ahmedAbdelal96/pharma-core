using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Numerics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.DTOs;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.CashFinancial.Interfaces;
using PharmaCore.Api.Modules.Customers.Entities;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Inventory.DTOs;
using PharmaCore.Api.Modules.Inventory.Interfaces;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Interfaces;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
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
    IProductPackagingReader packagingReader,
    ICurrentUserContext user,
    IAuditService audit,
    IClock clock) : ISalesService
{
    private static readonly TimeSpan RecoveryEscalationDelay = TimeSpan.FromMinutes(2);

    public async Task<ProductSaleResolutionResponse> ResolveIdentifierAsync(string value, string? kind, CancellationToken cancellationToken = default)
    {
        Require("sales.pos.access"); var result = await products.ResolveIdentifierAsync(value, kind, cancellationToken); return new ProductSaleResolutionResponse(result.Outcome, result.NormalizedValue, result.Matches);
    }

    public async Task<PosContextResponse> GetPosContextAsync(CancellationToken cancellationToken = default)
    {
        Require("sales.pos.access");
        var primaryStore = await db.StoreLocations.AsNoTracking()
            .Where(x => x.IsPrimary && x.Lifecycle == StoreLocationLifecycle.Active)
            .Select(x => new PosStoreOption(x.Id, x.Code ?? string.Empty, x.NameAr))
            .SingleOrDefaultAsync(cancellationToken);

        if (primaryStore is null)
            return new PosContextResponse(null, string.Empty, string.Empty, "BLOCKED", "مفيش مخزن أساسي متظبط للبيع. عيّن مخزن الصيدلية الأساسي من دليل المخازن.", []);

        return new PosContextResponse(primaryStore.Id, primaryStore.Code, primaryStore.NameAr, "READY", "شاشة البيع جاهزة على المخزن الأساسي للصيدلية.", [primaryStore]);
    }

    public async Task<PosRecoveryStatusResponse> PrepareRecoveryAttemptAsync(CheckoutRequest request, CancellationToken cancellationToken = default)
    {
        Require("sales.confirm");
        var key = ValidateCheckoutRequest(request);
        var fingerprint = Fingerprint(request);
        await EnsureRecoveryAttemptAsync(request, key, fingerprint, cancellationToken);
        return await GetRecoveryStatusAsync(key, request.StoreLocationId, cancellationToken);
    }

    public async Task<PosRecoveryStatusResponse> GetRecoveryStatusAsync(string idempotencyKey, Guid storeLocationId, CancellationToken cancellationToken = default)
    {
        Require("sales.confirm");
        var key = idempotencyKey?.Trim();
        if (string.IsNullOrWhiteSpace(key)) throw Validation("idempotencyKey", "مفتاح استعادة العملية مطلوب.");
        var sale = await db.SaleDocuments.AsNoTracking().Include(x => x.Lines).Include(x => x.Payments)
            .SingleOrDefaultAsync(x => x.IdempotencyKey == key && x.StoreLocationId == storeLocationId && x.ActorUserId == user.UserId, cancellationToken);
        if (sale is not null)
        {
            var response = await MapSaleAsync(sale, cancellationToken);
            return new PosRecoveryStatusResponse("POSTED", key, "تم العثور على الفاتورة الأصلية واعتمادها مرة واحدة فقط.", response);
        }

        var attempt = await db.SaleCheckoutAttempts.AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdempotencyKey == key && x.StoreLocationId == storeLocationId && x.ActorUserId == user.UserId, cancellationToken);
        if (attempt is null)
            return new PosRecoveryStatusResponse("NOT_OBSERVED", key, "لا يوجد دليل محفوظ لمحاولة البيع بهذا المفتاح. لا يمكن فك القفل أو بدء عملية جديدة من شاشة الاستعادة.", null);
        if (attempt.Status == SaleCheckoutAttemptStatus.Abandoned)
            return new PosRecoveryStatusResponse("ABANDONED", key, "تم تحرير محاولة البيع بعد مراجعة مصرح بها. ابدأ فاتورة جديدة بمفتاح جديد.", null);
        if (attempt.Status == SaleCheckoutAttemptStatus.Rejected)
            return new PosRecoveryStatusResponse("REJECTED", key, "تم رفض محاولة البيع ولم تُنشأ فاتورة. ابدأ فاتورة جديدة بمفتاح جديد.", null);
        var expired = clock.UtcNow - attempt.CreatedAtUtc >= RecoveryEscalationDelay;
        return new PosRecoveryStatusResponse(expired ? "ESCALATION_REQUIRED" : "PROCESSING", key,
            expired ? "المحاولة ما زالت بلا نتيجة مؤكدة وتحتاج مراجعة مصرح بها قبل تحرير شاشة البيع." : "المحاولة محفوظة وما زالت قيد التحقق؛ لا تبدأ عملية ثانية بنفس السلة.", null);
    }

    public async Task<PosRecoveryStatusResponse> ResolveRecoveryAsync(string idempotencyKey, Guid storeLocationId, string reason, CancellationToken cancellationToken = default)
    {
        Require("sales.recovery.resolve");
        var key = idempotencyKey?.Trim();
        if (string.IsNullOrWhiteSpace(key)) throw Validation("idempotencyKey", "مفتاح استعادة العملية مطلوب.");
        if (string.IsNullOrWhiteSpace(reason)) throw Validation("reason", "سبب تحرير محاولة البيع مطلوب.");
        // The advisory transaction lock is the serialization boundary for a
        // recovery key. ReadCommitted is intentional here: opening two
        // Serializable transactions before either one acquires the advisory
        // lock can make PostgreSQL abort the loser with 40001 instead of
        // allowing it to observe the winner's settled attempt and return the
        // expected business conflict.
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
        var attempt = await db.SaleCheckoutAttempts.SingleOrDefaultAsync(x => x.IdempotencyKey == key && x.StoreLocationId == storeLocationId, cancellationToken)
            ?? throw new ApplicationNotFoundException("محاولة البيع غير موجودة.");
        var sale = await db.SaleDocuments.AsNoTracking().Include(x => x.Lines).Include(x => x.Payments).SingleOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);
        if (sale is not null)
        {
            await tx.CommitAsync(cancellationToken);
            return new PosRecoveryStatusResponse("POSTED", key, "تم العثور على الفاتورة الأصلية؛ لم يتم تحرير العملية.", await MapSaleAsync(sale, cancellationToken));
        }
        if (attempt.Status != SaleCheckoutAttemptStatus.Pending) throw new ApplicationConflictException("محاولة البيع حُسمت بالفعل ولا يمكن تحريرها مرة أخرى.");
        if (clock.UtcNow - attempt.CreatedAtUtc < RecoveryEscalationDelay) throw new ApplicationConflictException("لا يمكن تحرير محاولة البيع قبل انتهاء مهلة المراجعة الآمنة.");
        attempt.Status = SaleCheckoutAttemptStatus.Abandoned;
        attempt.ResolvedAtUtc = clock.UtcNow;
        attempt.ResolutionReason = reason.Trim();
        audit.Record(new AuditEventData("SALE_CHECKOUT_RECOVERY_RELEASED", "sales", "checkout_recovery", "SUCCESS", ResourceType: "sale_checkout_attempt", ResourceId: attempt.Id.ToString(), Reason: attempt.ResolutionReason));
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new PosRecoveryStatusResponse("ABANDONED", key, "تم تحرير محاولة البيع بعد مراجعة مصرح بها. ابدأ فاتورة جديدة بمفتاح جديد.", null);
    }

    public async Task<PagedResult<PosProductSearchResponse>> SearchPosProductsAsync(QueryPosProductsRequest request, CancellationToken cancellationToken = default)
    {
        Require("sales.pos.access");
        var store = await db.StoreLocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.StoreLocationId, cancellationToken) ?? throw new ApplicationNotFoundException("المخزن غير موجود.");
        if (store.Lifecycle != StoreLocationLifecycle.Active || !store.IsPrimary) throw new ApplicationBlockedException("شاشة البيع تعمل على المخزن الأساسي للصيدلية فقط.", ["PRIMARY-STORE-REQUIRED"]);

        if (request.ProductId.HasValue)
        {
            var product = await products.GetAsync(request.ProductId.Value, cancellationToken);
            var prices = (await products.GetPricesAsync(product.Id, cancellationToken))
                .Where(x => x.Status == SalePriceStatus.Active && (x.EffectiveToUtc is null || x.EffectiveToUtc > clock.UtcNow))
                .ToList();
            var packaging = await packagingReader.GetApprovedSnapshotAsync(product.Id, cancellationToken);
            var stock = await inventoryRead.GetStockAsync(product.Id, request.StoreLocationId, cancellationToken);
            return new PagedResult<PosProductSearchResponse>([new PosProductSearchResponse(product, packaging, prices, stock)], 1, 1, 1);
        }

        var page = request.ToPageRequest();
        var productsPage = await products.SearchAsync(new QueryProductsRequest { Page = page.Page, PageSize = page.PageSize, Search = request.Search, Lifecycle = ProductLifecycle.Active }, cancellationToken);
        var productIds = productsPage.Items.Select(product => product.Id).ToArray();
        var pricesByProduct = await products.GetPricesAsync(productIds, cancellationToken);
        var packagingByProduct = await packagingReader.GetApprovedSnapshotsAsync(productIds, cancellationToken);
        var stocksByProduct = await inventoryRead.GetStockForProductsAsync(productsPage.Items, request.StoreLocationId, cancellationToken);
        var items = new List<PosProductSearchResponse>();
        foreach (var product in productsPage.Items)
        {
            var prices = pricesByProduct[product.Id]
                .Where(x => x.Status == SalePriceStatus.Active && (x.EffectiveToUtc is null || x.EffectiveToUtc > clock.UtcNow))
                .ToList();
            items.Add(new PosProductSearchResponse(product, packagingByProduct[product.Id], prices, stocksByProduct[product.Id]));
        }
        return new PagedResult<PosProductSearchResponse>(items, productsPage.Page, productsPage.PageSize, productsPage.TotalCount);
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
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await CheckoutCoreAsync(request, cancellationToken);
            }
            catch (PostgresException ex) when ((ex.SqlState is PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.SerializationFailure) && attempt < 3)
            {
                // PostgreSQL can abort a competing checkout while it is
                // waiting on the stock row and a related FK/index lock. The
                // durable recovery attempt is already idempotent; clear all
                // failed-transaction tracked state before replaying the full
                // checkout so the loser re-enters the authoritative stock
                // lock and returns a normal business conflict if stock is gone.
                db.ChangeTracker.Clear();
                await Task.Delay(TimeSpan.FromMilliseconds(25 * attempt), cancellationToken);
            }
            catch (Exception ex) when (ex is ApplicationBlockedException or ApplicationConflictException or ApplicationDataIntegrityException or ApplicationNotFoundException or ApplicationValidationException)
            {
                await TryMarkAttemptRejectedAsync(request, ex.Message, cancellationToken);
                throw;
            }
        }
    }

    private async Task<SaleCheckoutResponse> CheckoutCoreAsync(CheckoutRequest request, CancellationToken cancellationToken = default)
    {
        Require("sales.create"); Require("sales.confirm");
        var key = ValidateCheckoutRequest(request);
        var fingerprint = Fingerprint(request);
        // The attempt is deliberately durable before the posting transaction.
        // A browser refresh can therefore distinguish "not observed" from a
        // request that may still be completing, without ever opening a second
        // financial/stock transaction.
        await EnsureRecoveryAttemptAsync(request, key, fingerprint, cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken); await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
        var existing = await db.SaleDocuments.Include(x => x.Lines).Include(x => x.Payments).SingleOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken); if (existing is not null) { if (!string.Equals(existing.RequestFingerprint, fingerprint, StringComparison.Ordinal)) throw new ApplicationConflictException("مفتاح checkout مستخدم بطلب مختلف."); await MarkAttemptPostedAsync(key, existing.Id, cancellationToken); await tx.CommitAsync(cancellationToken); return await MapSaleAsync(existing, cancellationToken); }
        var store = await db.StoreLocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.StoreLocationId, cancellationToken) ?? throw new ApplicationNotFoundException("المخزن غير موجود."); if (store.Lifecycle != StoreLocationLifecycle.Active || !store.IsPrimary) throw new ApplicationBlockedException("شاشة البيع تعمل على المخزن الأساسي للصيدلية فقط.", ["PRIMARY-STORE-REQUIRED"]); if (request.CustomerId.HasValue && !await db.Customers.AsNoTracking().AnyAsync(x => x.Id == request.CustomerId.Value && x.IsActive, cancellationToken)) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["customerId"] = ["العميل غير موجود أو غير نشط."] });
        var documentNumber = await db.Database.SqlQueryRaw<long>("SELECT nextval('sales_document_number_seq') AS \"Value\"").SingleAsync(cancellationToken); var sale = new SaleDocument { Id = Guid.NewGuid(), DocumentNumber = documentNumber, StoreLocationId = request.StoreLocationId, CustomerId = request.CustomerId, Currency = "EGP", IdempotencyKey = key, RequestFingerprint = fingerprint, ActorUserId = user.UserId, CreatedAtUtc = clock.UtcNow, Notes = Clean(request.Notes), CashReceivedText = Clean(request.CashReceivedText), Status = SaleDocumentStatus.Failed, ReceiptSnapshotJson = "{}" };
        var approvedPrices = await products.GetApprovedPricesAsync(request.Lines.Select(line => new ProductSalePriceLookup(line.ProductId, line.UnitDefinitionId, line.PriceId)).ToArray(), cancellationToken);
        var productNames = await products.GetProductNamesAsync(request.Lines.Select(line => line.ProductId).Distinct().ToArray(), cancellationToken);
        var lineDrafts = new List<(CheckoutLineRequest Request, SaleLine Line, ExactRational Quantity)>(); decimal subtotal = 0m; var lineNumber = 1; var priceIndex = 0;
        foreach (var lineRequest in request.Lines)
        {
            if (!ExactRational.TryParseDecimal(lineRequest.QuantityText, out var quantity) || quantity.IsZero || quantity.IsNegative) throw Validation("quantityText", "كمية البيع يجب أن تكون موجبة ودقيقة.");
            var price = approvedPrices[priceIndex++]; if (!decimal.TryParse(price.PriceText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var originalUnitPrice)) throw new ApplicationDataIntegrityException("سعر الصنف المعتمد غير صالح.");
            var unitPrice = originalUnitPrice;
            var overrideReason = Clean(lineRequest.PriceOverrideReason);
            if (lineRequest.PriceOverrideText is not null)
            {
                Require("sales.price.override");
                if (overrideReason is null) throw Validation("priceOverrideReason", "سبب تغيير سعر البيع مطلوب.");
                unitPrice = ParseMoney(lineRequest.PriceOverrideText, "priceOverrideText");
            }
            else if (overrideReason is not null) throw Validation("priceOverrideText", "قيمة سعر البيع مطلوبة مع سبب التغيير.");
            var lineTotalExact = quantity.Multiply(ExactRational.FromDecimal(unitPrice)); if (!lineTotalExact.TryToPostgresDecimal(out var lineTotal) || decimal.GetBits(lineTotal)[3] >> 16 > 4) throw new ApplicationBlockedException("الكمية تنتج مبلغًا لا يمكن تمثيلها بدقة مالية معتمدة؛ لم يتم التقريب.", ["MONEY-SCALE-UNSUPPORTED"]);
            Guid stockId; if (lineRequest.StockIdentityId.HasValue) stockId = lineRequest.StockIdentityId.Value; else stockId = (await inventoryRead.ResolveSaleStockIdentityAsync(lineRequest.ProductId, request.StoreLocationId, lineRequest.UnitDefinitionId, cancellationToken)).Id;
            if (!productNames.TryGetValue(lineRequest.ProductId, out var productName)) throw new ApplicationNotFoundException("الصنف غير موجود.");
            var line = new SaleLine { Id = Guid.NewGuid(), SaleDocumentId = sale.Id, LineNumber = lineNumber++, CatalogProductId = lineRequest.ProductId, UnitDefinitionId = lineRequest.UnitDefinitionId, StockIdentityId = stockId, PriceId = price.PriceId, ProductNameArSnapshot = productName, UnitNameArSnapshot = price.UnitNameAr, QuantityText = lineRequest.QuantityText.Trim(), ExactQuantityNumerator = quantity.Numerator.ToString(CultureInfo.InvariantCulture), ExactQuantityDenominator = quantity.Denominator.ToString(CultureInfo.InvariantCulture), UnitPrice = unitPrice, UnitPriceText = FormatMoney(unitPrice), OriginalUnitPrice = originalUnitPrice, OriginalUnitPriceText = price.PriceText, GrossAmount = lineTotal, GrossAmountText = FormatMoney(lineTotal), LineDiscountAmount = 0m, LineDiscountAmountText = "0", AllocatedInvoiceDiscountAmount = 0m, AllocatedInvoiceDiscountAmountText = "0", LineTotal = lineTotal, LineTotalText = FormatMoney(lineTotal), DiscountReason = Clean(lineRequest.DiscountReason), PriceOverrideReason = overrideReason, IsPriceOverride = lineRequest.PriceOverrideText is not null, PackagingDefinitionId = price.PackagingDefinitionId, PackagingVersionNumber = price.PackagingVersionNumber, SaleDocument = sale };
            sale.Lines.Add(line); lineDrafts.Add((lineRequest, line, quantity)); subtotal += lineTotal;
        }
        decimal lineDiscounts = 0m;
        foreach (var draft in lineDrafts)
        {
            var kind = draft.Request.DiscountKind;
            if (!kind.HasValue)
            {
                if (draft.Request.DiscountValueText is not null || draft.Request.DiscountReason is not null) throw Validation("discountKind", "حدد نوع خصم السطر قبل إدخال قيمته.");
                continue;
            }
            Require("sales.discount.standard");
            var reason = Clean(draft.Request.DiscountReason) ?? throw Validation("discountReason", "سبب خصم السطر مطلوب.");
            var discount = CalculateDiscount(draft.Line.GrossAmount, kind.Value, draft.Request.DiscountValueText, "discountValueText");
            draft.Line.LineDiscountAmount = discount; draft.Line.LineDiscountAmountText = FormatMoney(discount); draft.Line.DiscountReason = reason;
            draft.Line.LineTotal = draft.Line.GrossAmount - discount; draft.Line.LineTotalText = FormatMoney(draft.Line.LineTotal); lineDiscounts += discount;
        }
        var invoiceDiscount = 0m;
        if (request.InvoiceDiscountKind.HasValue)
        {
            Require("sales.discount.standard");
            sale.InvoiceDiscountReason = Clean(request.InvoiceDiscountReason) ?? throw Validation("invoiceDiscountReason", "سبب خصم الفاتورة مطلوب.");
            invoiceDiscount = CalculateDiscount(subtotal - lineDiscounts, request.InvoiceDiscountKind.Value, request.InvoiceDiscountValueText, "invoiceDiscountValueText");
            AllocateInvoiceDiscount(sale.Lines.OrderBy(x => x.LineNumber).ToList(), invoiceDiscount, subtotal - lineDiscounts);
        }
        else if (request.InvoiceDiscountValueText is not null || request.InvoiceDiscountReason is not null) throw Validation("invoiceDiscountKind", "حدد نوع خصم الفاتورة قبل إدخال قيمته.");
        var total = subtotal - lineDiscounts - invoiceDiscount;
        if (total <= 0m || decimal.GetBits(total)[3] >> 16 > 4) throw Validation("total", "إجمالي الفاتورة بعد الخصم غير صالح.");
        sale.Subtotal = subtotal; sale.SubtotalText = FormatMoney(subtotal); sale.LineDiscountTotal = lineDiscounts; sale.LineDiscountTotalText = FormatMoney(lineDiscounts); sale.InvoiceDiscountAmount = invoiceDiscount; sale.InvoiceDiscountAmountText = FormatMoney(invoiceDiscount); sale.Total = total; sale.TotalText = FormatMoney(total);
        var settlementAllocations = request.Allocations.Count == 0 ? new List<SaleSettlementAllocation> { new(SaleTenderMethod.CashDrawer, sale.TotalText) } : request.Allocations; for (var paymentIndex = 0; paymentIndex < settlementAllocations.Count; paymentIndex++) { var allocation = settlementAllocations[paymentIndex]; sale.Payments.Add(new SalePaymentAllocation { Id = Guid.NewGuid(), SaleDocumentId = sale.Id, AllocationIndex = paymentIndex, Method = allocation.Method.ToString(), Amount = ParseMoney(allocation.AmountText, "amountText"), AmountText = allocation.AmountText.Trim(), AccountId = allocation.AccountId, OperatorReference = Clean(allocation.OperatorReference), SaleDocument = sale }); }
        // Sale lines reference stock identities. Lock those rows before inserting
        // the FK references so concurrent checkouts do not first hold KEY SHARE
        // locks and then deadlock while upgrading them to FOR UPDATE.
        await inventory.LockSaleStockIdentitiesAsync(lineDrafts.Select(draft => draft.Line.StockIdentityId).ToArray(), cancellationToken);
        db.SaleDocuments.Add(sale); await db.SaveChangesAsync(cancellationToken);
        var inventoryRequests = lineDrafts.Select(draft => new InventorySalePostingRequest(draft.Line.StockIdentityId, draft.Line.CatalogProductId, sale.StoreLocationId, draft.Line.UnitDefinitionId, draft.Line.QuantityText, draft.Line.PackagingDefinitionId, draft.Line.PackagingVersionNumber, sale.Id, draft.Line.Id, 1, $"sale:{sale.Id:N}:line:{draft.Line.Id:N}", $"ترحيل بيع فاتورة {sale.DocumentNumber}")).ToList(); var inventoryResults = await inventory.PostSalesAsync(inventoryRequests, cancellationToken); var movements = new List<Guid>(inventoryResults.Count); for (var index = 0; index < inventoryResults.Count; index++) { lineDrafts[index].Line.InventoryMovementId = inventoryResults[index].Id; lineDrafts[index].Line.CostStatus = inventoryResults[index].CostStatus; lineDrafts[index].Line.CostAmount = inventoryResults[index].CostAmountText is null ? null : ParseCostAmount(inventoryResults[index].CostAmountText, "costAmountText"); movements.Add(inventoryResults[index].Id); }
        var settlement = await cash.PostSaleSettlementAsync(new SaleSettlementRequest(sale.Id, sale.StoreLocationId, sale.CustomerId, sale.TotalText, settlementAllocations, key, request.CashReceivedText), cancellationToken); sale.CashChangeText = settlement.ChangeText;
        if (settlement.FeeAllocations is { } feeAllocations)
        {
            foreach (var (payment, index) in sale.Payments.OrderBy(x => x.AllocationIndex).Select((payment, index) => (payment, index)))
            {
                if (index >= feeAllocations.Count) break;
                var snapshot = feeAllocations[index]; payment.FeeAmountText = snapshot.FeeAmountText; payment.FeeAmount = ParseNonNegativeMoney(snapshot.FeeAmountText, "feeAmountText"); payment.CustomerFeeAmountText = snapshot.CustomerFeeAmountText; payment.CustomerFeeAmount = ParseNonNegativeMoney(snapshot.CustomerFeeAmountText, "customerFeeAmountText"); payment.PharmacyFeeAmountText = snapshot.PharmacyFeeAmountText; payment.PharmacyFeeAmount = ParseNonNegativeMoney(snapshot.PharmacyFeeAmountText, "pharmacyFeeAmountText"); payment.FeePolicySnapshot = snapshot.FeePolicySnapshot; payment.FeeOverrideReason = Clean(snapshot.FeeOverrideReason);
            }
        }
        var template = await receiptTemplate.ReadAsync(cancellationToken); sale.ReceiptSnapshotJson = template is null ? JsonSerializer.Serialize(new { available = false }, new JsonSerializerOptions(JsonSerializerDefaults.Web)) : JsonSerializer.Serialize(template, new JsonSerializerOptions(JsonSerializerDefaults.Web)); sale.Status = SaleDocumentStatus.Posted; sale.PostedAtUtc = clock.UtcNow; audit.Record(new AuditEventData("SALE_CHECKOUT_POSTED", "sales", "checkout", "SUCCESS", ResourceType: "sale_document", ResourceId: sale.Id.ToString(), SourceReference: $"sales:{sale.DocumentNumber}", After: AuditEvidence.Fields(("documentNumber", sale.DocumentNumber), ("totalText", sale.TotalText), ("lineCount", sale.Lines.Count), ("discountTotalText", FormatMoney(sale.LineDiscountTotal + sale.InvoiceDiscountAmount)), ("priceOverrideCount", sale.Lines.Count(x => x.IsPriceOverride)), ("inventoryMovementCount", movements.Count), ("financialMovementCount", settlement.MovementIds.Count)))); await db.SaveChangesAsync(cancellationToken); await MarkAttemptPostedAsync(key, sale.Id, cancellationToken); await tx.CommitAsync(cancellationToken); return await MapSaleAsync(sale, cancellationToken);
    }

    public async Task<SalesReturnResponse> CreateReturnAsync(CreateSalesReturnRequest request, CancellationToken cancellationToken = default)
    {
        Require("sales.return");
        if (string.IsNullOrWhiteSpace(request.IdempotencyKey)) throw Validation("idempotencyKey", "مفتاح المرتجع مطلوب.");
        if (string.IsNullOrWhiteSpace(request.Reason)) throw Validation("reason", "سبب المرتجع مطلوب.");
        if (request.Lines.Count is < 1 or > 100) throw Validation("lines", "المرتجع يحتاج من سطر إلى 100 سطر.");

        var key = request.IdempotencyKey.Trim();
        var fingerprint = Fingerprint(request);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
        var old = await db.SaleReturns.Include(x => x.Lines).SingleOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);
        if (old is not null)
        {
            if (!string.Equals(old.RequestFingerprint, fingerprint, StringComparison.Ordinal)) throw new ApplicationConflictException("مفتاح المرتجع مستخدم بطلب مختلف.");
            await tx.CommitAsync(cancellationToken);
            return MapReturn(old);
        }

        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM sale_documents WHERE id = {request.OriginalSaleId} FOR UPDATE", cancellationToken);
        var sale = await db.SaleDocuments.Include(x => x.Lines).Include(x => x.Payments).SingleOrDefaultAsync(x => x.Id == request.OriginalSaleId, cancellationToken) ?? throw new ApplicationNotFoundException("فاتورة البيع الأصلية غير موجودة.");
        if (sale.Status != SaleDocumentStatus.Posted) throw new ApplicationConflictException("لا يمكن إنشاء مرتجع لفاتورة غير مرحلة.");

        var previousRefunds = await db.AccountMovements.AsNoTracking().Where(x => x.SourceModule == "Sales" && x.SourceDocumentId == sale.Id.ToString() && x.MovementType == FinancialMovementType.SaleRefund).SumAsync(x => (decimal?)Math.Abs(x.Amount), cancellationToken) ?? 0m;
        var previousCreditRefunds = await db.CustomerReceivableAdjustments.AsNoTracking().Where(x => x.SourceModule == "Sales").Join(db.SaleReturns.AsNoTracking().Where(x => x.OriginalSaleId == sale.Id), adjustment => adjustment.SourceDocumentId, oldReturn => oldReturn.Id.ToString(), (adjustment, oldReturn) => adjustment.Amount).SumAsync(x => (decimal?)x, cancellationToken) ?? 0m;
        var previousLines = await db.SaleReturnLines.AsNoTracking().Where(x => x.SaleReturn.OriginalSaleId == sale.Id && x.SaleReturn.Status == SaleReturnStatus.Posted).Select(x => new { x.OriginalSaleLineId, x.ExactQuantityNumerator, x.ExactQuantityDenominator, x.QuantityText, x.RefundAmountText, x.NoRefund }).ToListAsync(cancellationToken);
        var requestedByLine = new Dictionary<Guid, ExactRational>();
        var refundByLine = new Dictionary<Guid, ExactRational>();
        var returnLineDrafts = new List<(ReturnLineRequest Request, SaleLine Original, ExactRational Quantity)>();
        foreach (var requested in request.Lines)
        {
            if (!ExactRational.TryParseDecimal(requested.QuantityText, out var quantity) || quantity.IsZero || quantity.IsNegative) throw Validation("quantityText", "كمية المرتجع يجب أن تكون موجبة ودقيقة.");
            var original = sale.Lines.SingleOrDefault(x => x.Id == requested.OriginalSaleLineId) ?? throw new ApplicationNotFoundException("سطر البيع الأصلي غير موجود.");
            var sold = ReadExact(original.ExactQuantityNumerator, original.ExactQuantityDenominator, original.QuantityText);
            var previous = previousLines.Where(x => x.OriginalSaleLineId == original.Id).ToList();
            var returned = previous.Aggregate(ExactRational.Zero, (sum, line) => sum.Add(ReadExact(line.ExactQuantityNumerator, line.ExactQuantityDenominator, line.QuantityText)));
            var inRequest = requestedByLine.GetValueOrDefault(original.Id, ExactRational.Zero);
            var remaining = sold.Subtract(returned).Subtract(inRequest).Subtract(quantity);
            if (remaining.IsNegative) throw new ApplicationConflictException("كمية المرتجع تتجاوز الكمية المباعة بعد احتساب المرتجعات السابقة.");
            requestedByLine[original.Id] = inRequest.Add(quantity);
            var previousLineRefund = previous.Where(x => !x.NoRefund && x.RefundAmountText is not null).Sum(x => ParseMoney(x.RefundAmountText, "refundAmountText"));
            var remainingLineRefund = Math.Max(0m, original.LineTotal - previousLineRefund);
            var quantityBasedCap = quantity.Divide(sold).Multiply(ExactRational.FromDecimal(original.LineTotal));
            var capDifference = quantityBasedCap.Subtract(ExactRational.FromDecimal(remainingLineRefund));
            var maxForLine = capDifference.IsNegative || capDifference.IsZero ? quantityBasedCap : ExactRational.FromDecimal(remainingLineRefund);
            var refundText = Clean(requested.RefundAmountText);
            if (requested.NoRefund)
            {
                if (refundText is not null) throw Validation("refundAmountText", "سطر بدون رد مالي لا يقبل قيمة رد.");
            }
            else
            {
                if (refundText is null || !ExactRational.TryParseDecimal(refundText, out var refund) || refund.IsZero || refund.IsNegative) throw Validation("refundAmountText", "حدد قيمة الرد صراحة أو فعّل قرار بدون رد مالي.");
                if (refund.Subtract(maxForLine).IsNegative is false && !refund.Subtract(maxForLine).IsZero) throw new ApplicationConflictException("قيمة الرد أكبر من الحد المسموح لهذا السطر حسب سعر البيع المثبت.");
                refundByLine[original.Id] = refundByLine.GetValueOrDefault(original.Id, ExactRational.Zero).Add(refund);
            }
            returnLineDrafts.Add((requested, original, quantity));
        }

        foreach (var original in sale.Lines.Where(x => refundByLine.ContainsKey(x.Id)))
        {
            var previousLineRefund = previousLines.Where(x => x.OriginalSaleLineId == original.Id && !x.NoRefund && x.RefundAmountText is not null).Sum(x => ParseMoney(x.RefundAmountText, "refundAmountText"));
            var totalLineRefund = refundByLine[original.Id].Add(ExactRational.FromDecimal(previousLineRefund));
            var lineCap = ExactRational.FromDecimal(original.LineTotal);
            if (totalLineRefund.Subtract(lineCap).IsNegative is false && !totalLineRefund.Subtract(lineCap).IsZero) throw new ApplicationConflictException("مجموع مبالغ رد السطر أكبر من صافي قيمة السطر بعد الخصم.");
        }
        var refundExact = refundByLine.Values.Aggregate(ExactRational.Zero, (sum, value) => sum.Add(value));
        var refundAmount = ToMoney(refundExact, "قيمة الرد لا يمكن تمثيلها بدقة مالية معتمدة؛ لم يتم التقريب.");
        var saleRefundCap = sale.Total - previousRefunds - previousCreditRefunds;
        if (refundAmount > saleRefundCap) throw new ApplicationConflictException("إجمالي الردود السابقة يستهلك قيمة الفاتورة؛ لا يمكن رد مبلغ زائد.");
        var refundMethod = request.RefundMethod;
        if (refundAmount == 0m && (refundMethod.HasValue || request.RefundAccountId.HasValue)) throw new ApplicationConflictException("المرتجع بدون رد مالي لا يحتاج طريقة رد أو حساب رد.");
        if (refundAmount > 0m)
        {
            var originalMethods = sale.Payments.Select(x => x.Method).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (!refundMethod.HasValue) { if (originalMethods.Count != 1 || !Enum.TryParse<SaleTenderMethod>(originalMethods[0], true, out var onlyMethod)) throw new ApplicationBlockedException("الفاتورة فيها طرق دفع متعددة؛ حدد مسار رد معتمدًا صراحة.", ["REFUND-ROUTING-REQUIRED"]); refundMethod = onlyMethod; }
            if (!originalMethods.Contains(refundMethod.Value.ToString(), StringComparer.OrdinalIgnoreCase)) throw new ApplicationBlockedException("طريقة الرد لا تطابق طرق الدفع المثبتة في الفاتورة.", ["REFUND-ROUTING-MISMATCH"]);
            if (originalMethods.Count > 1 && refundMethod != SaleTenderMethod.Credit && !request.RefundAccountId.HasValue) throw new ApplicationBlockedException("رد الفاتورة المختلطة يحتاج حساب رد محددًا.", ["REFUND-ACCOUNT-REQUIRED"]);
        }

        var number = await db.Database.SqlQueryRaw<long>("SELECT nextval('sales_return_document_number_seq') AS \"Value\"").SingleAsync(cancellationToken);
        var result = new SaleReturn { Id = Guid.NewGuid(), DocumentNumber = number, OriginalSaleId = sale.Id, IdempotencyKey = key, RequestFingerprint = fingerprint, Reason = request.Reason.Trim(), ActorUserId = user.UserId, CreatedAtUtc = clock.UtcNow, Status = SaleReturnStatus.Posted };
        db.SaleReturns.Add(result);
        await db.SaveChangesAsync(cancellationToken);
        var movementIds = new List<Guid>();
        foreach (var draft in returnLineDrafts)
        {
            if (!draft.Original.InventoryMovementId.HasValue) throw new ApplicationDataIntegrityException("سطر البيع لا يملك حركة مخزون مرتبطة.");
            var returnLine = new SaleReturnLine { Id = Guid.NewGuid(), SaleReturnId = result.Id, OriginalSaleLineId = draft.Original.Id, QuantityText = draft.Request.QuantityText.Trim(), ExactQuantityNumerator = draft.Quantity.Numerator.ToString(CultureInfo.InvariantCulture), ExactQuantityDenominator = draft.Quantity.Denominator.ToString(CultureInfo.InvariantCulture), Disposition = draft.Request.Disposition, RefundAmountText = Clean(draft.Request.RefundAmountText), NoRefund = draft.Request.NoRefund, SaleReturn = result };
            db.SaleReturnLines.Add(returnLine);
            result.Lines.Add(returnLine);
            var movement = await inventory.PostSalesReturnAsync(new InventorySalesReturnPostingRequest(draft.Original.StockIdentityId, draft.Original.UnitDefinitionId, draft.Request.QuantityText, result.Id, returnLine.Id, draft.Original.InventoryMovementId.Value, draft.Original.Id, draft.Request.Disposition == ReturnDisposition.Available ? ReturnStockDisposition.Available : draft.Request.Disposition == ReturnDisposition.Quarantine ? ReturnStockDisposition.Quarantine : ReturnStockDisposition.Rejected, 1, $"sales-return:{result.Id:N}:line:{returnLine.Id:N}", request.Reason.Trim(), draft.Original.CatalogProductId, sale.StoreLocationId, draft.Original.PackagingDefinitionId, draft.Original.PackagingVersionNumber), cancellationToken);
            returnLine.InventoryMovementId = movement.Id;
            movementIds.Add(movement.Id);
        }

        var financialMovementIds = new List<Guid>();
        if (refundAmount > 0m)
        {
            var refund = await cash.PostSaleRefundAsync(new SaleRefundRequest(result.Id, sale.Id, sale.StoreLocationId, sale.CustomerId, refundMethod!.Value, refundAmount.ToString("0.####", CultureInfo.InvariantCulture), saleRefundCap.ToString("0.####", CultureInfo.InvariantCulture), request.RefundAccountId, $"sales-refund:{result.Id:N}"), cancellationToken);
            financialMovementIds.AddRange(refund.MovementIds);
            if (financialMovementIds.Count > 0 && result.Lines.FirstOrDefault() is { } first) first.FinancialMovementId = financialMovementIds[0];
        }
        audit.Record(new AuditEventData("SALE_RETURN_POSTED", "sales", "return_post", "SUCCESS", ResourceType: "sale_return", ResourceId: result.Id.ToString(), SourceReference: $"sales:{sale.DocumentNumber}", Reason: result.Reason, After: AuditEvidence.Fields(("originalSaleId", sale.Id), ("lineCount", result.Lines.Count), ("inventoryMovementCount", movementIds.Count), ("financialMovementCount", financialMovementIds.Count), ("refundAmountText", refundAmount.ToString("0.####", CultureInfo.InvariantCulture)))));
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new SalesReturnResponse(result.Id, result.DocumentNumber, result.OriginalSaleId, result.Status, movementIds, financialMovementIds, result.CreatedAtUtc);
    }

    public async Task<PrintAttemptRequest> RecordPrintAttemptAsync(Guid saleId, PrintAttemptRequest request, CancellationToken cancellationToken = default)
    {
        Require("sales.receipt.reprint"); if (!await db.SaleDocuments.AsNoTracking().AnyAsync(x => x.Id == saleId && x.Status == SaleDocumentStatus.Posted, cancellationToken)) throw new ApplicationNotFoundException("فاتورة البيع غير موجودة أو غير مرحلة."); var attempt = new SalePrintAttempt { Id = Guid.NewGuid(), SaleDocumentId = saleId, Outcome = request.Outcome.Trim(), ClientReference = Clean(request.ClientReference), CreatedAtUtc = clock.UtcNow }; db.SalePrintAttempts.Add(attempt); audit.Record(new AuditEventData("SALE_PRINT_ATTEMPT_RECORDED", "sales", "receipt_print_attempt", "SUCCESS", ResourceType: "sale_document", ResourceId: saleId.ToString(), After: AuditEvidence.Fields(("outcome", attempt.Outcome), ("clientReference", attempt.ClientReference)))); await db.SaveChangesAsync(cancellationToken); return request;
    }

    public async Task<ReturnEligibilityResponse> GetReturnEligibilityAsync(Guid saleId, CancellationToken cancellationToken = default)
    {
        Require("sales.return");
        var sale = await db.SaleDocuments.AsNoTracking().Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == saleId, cancellationToken) ?? throw new ApplicationNotFoundException("فاتورة البيع غير موجودة.");
        if (sale.Status != SaleDocumentStatus.Posted) throw new ApplicationConflictException("لا يمكن عرض أهلية مرتجع لفاتورة غير مرحلة.");
        var lines = new List<ReturnEligibilityLineResponse>();
        foreach (var line in sale.Lines.OrderBy(x => x.LineNumber))
        {
            var sold = ReadExact(line.ExactQuantityNumerator, line.ExactQuantityDenominator, line.QuantityText);
            var returnedRows = await db.SaleReturnLines.AsNoTracking().Where(x => x.OriginalSaleLineId == line.Id && x.SaleReturn.OriginalSaleId == saleId && x.SaleReturn.Status == SaleReturnStatus.Posted).Select(x => new { x.ExactQuantityNumerator, x.ExactQuantityDenominator, x.QuantityText, x.RefundAmountText, x.NoRefund }).ToListAsync(cancellationToken);
            var returned = returnedRows.Aggregate(ExactRational.Zero, (sum, row) => sum.Add(ReadExact(row.ExactQuantityNumerator, row.ExactQuantityDenominator, row.QuantityText)));
            var remaining = sold.Subtract(returned);
            var previousRefunded = returnedRows.Where(x => !x.NoRefund && x.RefundAmountText is not null).Sum(x => ParseMoney(x.RefundAmountText, "refundAmountText"));
            var availableLineNet = Math.Max(0m, line.LineTotal - previousRefunded);
            var remainingValue = remaining.IsNegative || remaining.IsZero ? ExactRational.Zero : remaining.Divide(sold).Multiply(ExactRational.FromDecimal(line.LineTotal));
            var remainingMoney = FloorExactMoney(remainingValue);
            var cap = Math.Min(remainingMoney, availableLineNet);
            lines.Add(new ReturnEligibilityLineResponse(line.Id, line.CatalogProductId, line.ProductNameArSnapshot, line.QuantityText, FormatExact(returned), FormatExact(remaining), line.UnitPriceText, cap.ToString("0.####", CultureInfo.InvariantCulture)));
        }
        return new ReturnEligibilityResponse(sale.Id, sale.TotalText, lines);
    }

    private async Task<SaleCheckoutResponse> MapSaleAsync(SaleDocument sale, CancellationToken cancellationToken)
    {
        var financial = await cash.GetSaleSettlementAsync(sale.Id, cancellationToken); var allocations = sale.Payments.OrderBy(x => x.AllocationIndex).Select(x => new SaleSettlementAllocation(Enum.TryParse<SaleTenderMethod>(x.Method, out var method) ? method : throw new ApplicationDataIntegrityException("طريقة دفع محفوظة غير معروفة."), x.AmountText, x.AccountId, x.OperatorReference, null, x.FeeOverrideReason, false, x.FeeAmountText, x.CustomerFeeAmountText, x.PharmacyFeeAmountText, x.FeePolicySnapshot)).ToList(); var lines = sale.Lines.OrderBy(x => x.LineNumber).Select(x => new SaleLineResponse(x.Id, x.LineNumber, x.CatalogProductId, x.ProductNameArSnapshot, x.UnitDefinitionId, x.UnitNameArSnapshot, x.StockIdentityId, x.QuantityText, x.ExactQuantityNumerator, x.ExactQuantityDenominator, x.UnitPriceText, x.LineTotalText, x.PackagingDefinitionId, x.PackagingVersionNumber, x.InventoryMovementId, x.OriginalUnitPriceText, x.GrossAmountText, x.LineDiscountAmountText, x.AllocatedInvoiceDiscountAmountText, x.DiscountReason, x.IsPriceOverride, x.PriceOverrideReason)).ToList(); return new SaleCheckoutResponse(sale.Id, sale.DocumentNumber, sale.StoreLocationId, sale.CustomerId, sale.Status, sale.TotalText, sale.Currency, lines, allocations, financial.MovementIds, financial.ReceivableId, sale.Status == SaleDocumentStatus.Posted ? "POSTED" : "FAILED", financial.FinancialStatus, sale.CashChangeText, sale.ReceiptSnapshotJson, sale.ReceiptSnapshotJson != "{}", sale.IdempotencyKey, sale.PostedAtUtc ?? sale.CreatedAtUtc, sale.SubtotalText, sale.LineDiscountTotalText, sale.InvoiceDiscountAmountText, sale.InvoiceDiscountReason);
    }

    private static SalesReturnResponse MapReturn(SaleReturn value)
        => new(value.Id, value.DocumentNumber, value.OriginalSaleId, value.Status, value.Lines.Where(x => x.InventoryMovementId.HasValue).Select(x => x.InventoryMovementId!.Value).ToList(), value.Lines.Where(x => x.FinancialMovementId.HasValue).Select(x => x.FinancialMovementId!.Value).ToList(), value.CreatedAtUtc);

    private static ExactRational ReadExact(string numerator, string denominator, string fallback)
    {
        if (BigInteger.TryParse(numerator, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) && BigInteger.TryParse(denominator, NumberStyles.None, CultureInfo.InvariantCulture, out var d) && ExactRational.TryCreate(n, d, out var exact)) return exact;
        if (ExactRational.TryParseDecimal(fallback, out var parsed)) return parsed;
        throw new ApplicationDataIntegrityException("سطر البيع لا يملك كمية دقيقة قابلة للقراءة.");
    }

    private static decimal ToMoney(ExactRational value, string message)
    {
        if (value.IsNegative || !value.TryToPostgresDecimal(out var result) || decimal.GetBits(result)[3] >> 16 > 4) throw new ApplicationBlockedException(message, ["MONEY-SCALE-UNSUPPORTED"]);
        return result;
    }

    private static string FormatExact(ExactRational value)
        => value.Denominator == BigInteger.One ? value.Numerator.ToString(CultureInfo.InvariantCulture) : value.ToString();

    private static string ValidateCheckoutRequest(CheckoutRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.IdempotencyKey)) throw Validation("idempotencyKey", "مفتاح إعادة المحاولة مطلوب.");
        if (request.Lines.Count is < 1 or > 100) throw Validation("lines", "الفاتورة تحتاج من سطر إلى 100 سطر.");
        return request.IdempotencyKey.Trim();
    }

    private async Task EnsureRecoveryAttemptAsync(CheckoutRequest request, string key, string fingerprint, CancellationToken cancellationToken)
    {
        // The advisory key is the serialization boundary for this idempotency
        // record. ReadCommitted avoids broad predicate-lock conflicts between
        // different checkout keys while the unique key remains the database
        // backstop for same-key races.
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
        var attempt = await db.SaleCheckoutAttempts.SingleOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);
        if (attempt is not null)
        {
            if (!string.Equals(attempt.RequestFingerprint, fingerprint, StringComparison.Ordinal)) throw new ApplicationConflictException("مفتاح checkout مستخدم بطلب مختلف.");
            if (attempt.StoreLocationId != request.StoreLocationId || attempt.ActorUserId != user.UserId!.Value) throw new ApplicationConflictException("مفتاح checkout مستخدم في سياق تشغيل مختلف.");
            if (attempt.Status == SaleCheckoutAttemptStatus.Abandoned) throw new ApplicationConflictException("تم تحرير مفتاح checkout السابق. ابدأ فاتورة جديدة بمفتاح جديد.");
            attempt.LastObservedAtUtc = clock.UtcNow;
        }
        else
        {
            attempt = new SaleCheckoutAttempt
            {
                Id = Guid.NewGuid(),
                IdempotencyKey = key,
                RequestFingerprint = fingerprint,
                StoreLocationId = request.StoreLocationId,
                ActorUserId = user.UserId!.Value,
                Status = SaleCheckoutAttemptStatus.Pending,
                CreatedAtUtc = clock.UtcNow,
                LastObservedAtUtc = clock.UtcNow,
            };
            db.SaleCheckoutAttempts.Add(attempt);
        }
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
    }

    private async Task MarkAttemptPostedAsync(string key, Guid saleId, CancellationToken cancellationToken)
    {
        var attempt = await db.SaleCheckoutAttempts.SingleOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);
        if (attempt is null) throw new ApplicationDataIntegrityException("محاولة checkout المحفوظة غير موجودة قبل اعتماد الفاتورة.");
        attempt.Status = SaleCheckoutAttemptStatus.Posted;
        attempt.SaleDocumentId = saleId;
        attempt.ResolvedAtUtc = clock.UtcNow;
        attempt.LastObservedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task TryMarkAttemptRejectedAsync(CheckoutRequest request, string reason, CancellationToken cancellationToken)
    {
        var key = request.IdempotencyKey?.Trim();
        if (string.IsNullOrWhiteSpace(key) || user.UserId is null) return;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
            var attempt = await db.SaleCheckoutAttempts.SingleOrDefaultAsync(x => x.IdempotencyKey == key && x.ActorUserId == user.UserId.Value, cancellationToken);
            if (attempt is not null && attempt.Status == SaleCheckoutAttemptStatus.Pending)
            {
                attempt.Status = SaleCheckoutAttemptStatus.Rejected;
                attempt.ResolvedAtUtc = clock.UtcNow;
                attempt.ResolutionReason = reason.Length > 500 ? reason[..500] : reason;
                await db.SaveChangesAsync(cancellationToken);
            }
            await tx.CommitAsync(cancellationToken);
        }
        catch
        {
            // The original business error remains authoritative. If this
            // evidence write cannot complete, recovery stays conservatively
            // locked rather than being treated as a safe rejection.
        }
    }

    private void Require(string permission) { if (!user.HasPermission(permission)) throw new ApplicationForbiddenException(); }
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static decimal ParseMoney(string? value, string field) { if (!decimal.TryParse(value?.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) || amount <= 0m || decimal.GetBits(amount)[3] >> 16 > 4) throw Validation(field, "المبلغ غير صالح أو يحتوي دقة غير مدعومة."); return amount; }
    private static decimal ParseNonNegativeMoney(string? value, string field) { if (!decimal.TryParse(value?.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) || amount < 0m || decimal.GetBits(amount)[3] >> 16 > 4) throw Validation(field, "المبلغ غير صالح أو يحتوي دقة غير مدعومة."); return amount; }
    private static decimal CalculateDiscount(decimal baseAmount, SalesDiscountKind kind, string? valueText, string field)
    {
        var value = ParseMoney(valueText, field);
        if (kind == SalesDiscountKind.Fixed)
        {
            if (value > baseAmount) throw new ApplicationConflictException("قيمة الخصم أكبر من قيمة البيع قبل الخصم.");
            return value;
        }
        if (value > 100m) throw Validation(field, "نسبة الخصم يجب ألا تتجاوز 100٪.");
        var amount = decimal.Round(baseAmount * value / 100m, 4, MidpointRounding.AwayFromZero);
        if (amount > baseAmount) throw new ApplicationConflictException("قيمة الخصم المحسوبة أكبر من قيمة البيع.");
        return amount;
    }

    private static void AllocateInvoiceDiscount(IReadOnlyList<SaleLine> lines, decimal discount, decimal eligibleBase)
    {
        if (discount == 0m) return;
        if (eligibleBase <= 0m || lines.Count == 0) throw new ApplicationConflictException("لا يمكن توزيع الخصم على فاتورة قيمتها صفر.");
        decimal allocated = 0m;
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            var share = index == lines.Count - 1
                ? discount - allocated
                : decimal.Floor(discount * line.LineTotal / eligibleBase * 10_000m) / 10_000m;
            if (share < 0m || share > line.LineTotal) throw new ApplicationDataIntegrityException("توزيع خصم الفاتورة غير متوازن.");
            line.AllocatedInvoiceDiscountAmount = share;
            line.AllocatedInvoiceDiscountAmountText = FormatMoney(share);
            line.LineTotal -= share;
            line.LineTotalText = FormatMoney(line.LineTotal);
            allocated += share;
        }
        if (allocated != discount) throw new ApplicationDataIntegrityException("خصم الفاتورة لم يتطابق مع مجموع توزيعات السطور.");
    }

    private static string FormatMoney(decimal amount) => amount.ToString("0.####", CultureInfo.InvariantCulture);
    private static decimal FloorExactMoney(ExactRational amount)
    {
        if (amount.IsNegative || amount.IsZero) return 0m;
        if (!amount.TryToDecimal(out var value)) throw new ApplicationBlockedException("قيمة الرد لا يمكن تمثيلها ضمن الدقة المالية.", ["MONEY-SCALE-UNSUPPORTED"]);
        return decimal.Floor(value * 10_000m) / 10_000m;
    }
    private static decimal ParseCostAmount(string? value, string field) { if (!decimal.TryParse(value?.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) || amount < 0m || decimal.GetBits(amount)[3] >> 16 > 4) throw Validation(field, "تكلفة الحركة غير صالحة أو تحتوي دقة غير مدعومة."); return amount; }
    private static ApplicationValidationException Validation(string field, string message) => new(new Dictionary<string, string[]> { [field] = [message] });
    private static string Fingerprint(CreateSalesReturnRequest request) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(request, new JsonSerializerOptions(JsonSerializerDefaults.Web)))));
    private static string Fingerprint(CheckoutRequest request) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(request, new JsonSerializerOptions(JsonSerializerDefaults.Web)))));
}
