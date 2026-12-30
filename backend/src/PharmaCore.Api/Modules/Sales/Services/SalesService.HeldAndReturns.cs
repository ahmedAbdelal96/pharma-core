using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Modules.CashFinancial.DTOs;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.Inventory.DTOs;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Inventory.Interfaces;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;
using PharmaCore.Api.Modules.Sales.DTOs;
using PharmaCore.Api.Modules.Sales.Entities;

namespace PharmaCore.Api.Modules.Sales.Services;

/// <summary>
/// Held sales (تعليق فاتورة البيع) and sales returns. A held sale has no stock
/// or account effect until completion posts it through the normal checkout.
/// Returns default to the operator's own sales; returning another employee's
/// sale needs the explicit «sales.return.others» permission.
/// </summary>
public sealed partial class SalesService
{
    private bool CanReturnOthers => user.HasPermission("sales.return.others");

    // ---------------- Held sales ----------------

    public async Task<PagedResult<HeldSaleSummaryResponse>> QueryHeldSalesAsync(QueryHeldSalesRequest request, CancellationToken cancellationToken = default)
    {
        Require("sales.pos.access");
        var page = request.ToPageRequest();
        var query = db.HeldSales.AsNoTracking().Include(x => x.Lines).AsQueryable();
        if (request.StoreLocationId.HasValue) query = query.Where(x => x.StoreLocationId == request.StoreLocationId.Value);
        query = query.Where(x => x.Status == (request.Status ?? HeldSaleStatus.Held));
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(x => x.UpdatedAtUtc).ThenByDescending(x => x.Id)
            .Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        var customerNames = await CustomerNamesAsync(items.Where(x => x.CustomerId.HasValue).Select(x => x.CustomerId!.Value), cancellationToken);
        var creatorNames = await UserNamesAsync(items.Select(x => x.CreatedByUserId), cancellationToken);
        return new PagedResult<HeldSaleSummaryResponse>(items.Select(x => MapHeldSummary(x,
            x.CustomerId.HasValue ? customerNames.GetValueOrDefault(x.CustomerId.Value) : null,
            creatorNames.GetValueOrDefault(x.CreatedByUserId))).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<HeldSaleResponse> GetHeldSaleAsync(Guid heldSaleId, CancellationToken cancellationToken = default)
    {
        Require("sales.pos.access");
        var held = await db.HeldSales.AsNoTracking().Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == heldSaleId, cancellationToken)
            ?? throw new ApplicationNotFoundException("الفاتورة المعلّقة غير موجودة.");
        return await MapHeldWithNamesAsync(held, cancellationToken);
    }

    public async Task<HeldSaleResponse> CreateHeldSaleAsync(HeldSaleRequest request, CancellationToken cancellationToken = default)
    {
        Require("sales.create");
        var key = Clean(request.IdempotencyKey) ?? $"held:{Guid.NewGuid():N}";
        var existing = await db.HeldSales.AsNoTracking().Include(x => x.Lines).SingleOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);
        if (existing is not null)
        {
            if (existing.CreatedByUserId != user.UserId) throw new ApplicationConflictException("مفتاح تعليق الفاتورة مستخدم من مستخدم آخر.");
            return await MapHeldWithNamesAsync(existing, cancellationToken);
        }
        var held = new HeldSale { Id = Guid.NewGuid(), IdempotencyKey = key, CreatedByUserId = user.UserId!.Value, CreatedAtUtc = clock.UtcNow };
        await ApplyHeldRequestAsync(held, request, cancellationToken);
        db.HeldSales.Add(held);
        audit.Record(new AuditEventData("SALE_HELD_CREATED", "sales", "held_create", "SUCCESS", ResourceType: "held_sale", ResourceId: held.Id.ToString(),
            After: AuditEvidence.Fields(("storeLocationId", held.StoreLocationId), ("customerId", held.CustomerId), ("lineCount", held.Lines.Count), ("additionalChargeTotalText", FormatMoney(ParseChargesJson(held.AdditionalChargesJson).Sum(x => decimal.Parse(x.AmountText, CultureInfo.InvariantCulture)))))));
        await db.SaveChangesAsync(cancellationToken);
        return await MapHeldWithNamesAsync(held, cancellationToken);
    }

    public async Task<HeldSaleResponse> UpdateHeldSaleAsync(Guid heldSaleId, HeldSaleRequest request, CancellationToken cancellationToken = default)
    {
        Require("sales.create");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM held_sales WHERE id = {heldSaleId} FOR UPDATE", cancellationToken);
        var held = await db.HeldSales.Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == heldSaleId, cancellationToken)
            ?? throw new ApplicationNotFoundException("الفاتورة المعلّقة غير موجودة.");
        if (held.Status != HeldSaleStatus.Held) throw new ApplicationConflictException("لا يمكن تعديل فاتورة معلّقة اكتملت أو أُلغيت.");
        var beforeLineCount = held.Lines.Count;
        await ApplyHeldRequestAsync(held, request, cancellationToken, reuseLines: true);
        audit.Record(new AuditEventData("SALE_HELD_UPDATED", "sales", "held_update", "SUCCESS", ResourceType: "held_sale", ResourceId: held.Id.ToString(),
            Before: AuditEvidence.Fields(("lineCount", beforeLineCount)),
            After: AuditEvidence.Fields(("storeLocationId", held.StoreLocationId), ("customerId", held.CustomerId), ("lineCount", held.Lines.Count))));
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return await MapHeldWithNamesAsync(held, cancellationToken);
    }

    public async Task<HeldSaleResponse> CancelHeldSaleAsync(Guid heldSaleId, CancellationToken cancellationToken = default)
    {
        Require("sales.create");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM held_sales WHERE id = {heldSaleId} FOR UPDATE", cancellationToken);
        var held = await db.HeldSales.Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == heldSaleId, cancellationToken)
            ?? throw new ApplicationNotFoundException("الفاتورة المعلّقة غير موجودة.");
        if (held.Status == HeldSaleStatus.Completed) throw new ApplicationConflictException("الفاتورة المعلّقة اكتملت بالفعل ولا يمكن إلغاؤها.");
        if (held.Status == HeldSaleStatus.Held)
        {
            held.Status = HeldSaleStatus.Cancelled;
            held.CancelledAtUtc = clock.UtcNow;
            held.UpdatedAtUtc = clock.UtcNow;
            held.UpdatedByUserId = user.UserId!.Value;
            audit.Record(new AuditEventData("SALE_HELD_CANCELLED", "sales", "held_cancel", "SUCCESS", ResourceType: "held_sale", ResourceId: held.Id.ToString(),
                After: AuditEvidence.Fields(("lineCount", held.Lines.Count), ("createdByUserId", held.CreatedByUserId))));
            await db.SaveChangesAsync(cancellationToken);
        }
        await tx.CommitAsync(cancellationToken);
        return await MapHeldWithNamesAsync(held, cancellationToken);
    }

    public async Task<SaleCheckoutResponse> CompleteHeldSaleAsync(Guid heldSaleId, CompleteHeldSaleRequest request, CancellationToken cancellationToken = default)
    {
        Require("sales.confirm");
        var held = await db.HeldSales.AsNoTracking().Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == heldSaleId, cancellationToken)
            ?? throw new ApplicationNotFoundException("الفاتورة المعلّقة غير موجودة.");
        if (held.Status == HeldSaleStatus.Cancelled) throw new ApplicationConflictException("الفاتورة المعلّقة ملغاة ولا يمكن إكمالها.");
        if (held.Status == HeldSaleStatus.Completed && held.CompletedSaleDocumentId.HasValue)
        {
            var completed = await db.SaleDocuments.AsNoTracking().Include(x => x.Lines).ThenInclude(x => x.StockAllocations).Include(x => x.Payments)
                .SingleOrDefaultAsync(x => x.Id == held.CompletedSaleDocumentId.Value, cancellationToken)
                ?? throw new ApplicationDataIntegrityException("الفاتورة المعلّقة مكتملة لكن فاتورة البيع غير موجودة.");
            return await MapSaleAsync(completed, cancellationToken);
        }
        var checkout = new CheckoutRequest
        {
            StoreLocationId = held.StoreLocationId,
            CustomerId = request.CustomerId ?? held.CustomerId,
            IdempotencyKey = Clean(request.IdempotencyKey) ?? $"held-complete:{held.Id:N}",
            Notes = Clean(request.Notes) ?? held.Notes,
            CashReceivedText = request.CashReceivedText,
            InvoiceDiscountKind = ParseDiscountKind(held.InvoiceDiscountKind),
            InvoiceDiscountValueText = held.InvoiceDiscountValueText,
            InvoiceDiscountReason = held.InvoiceDiscountReason,
            AdditionalCharges = ParseChargesJson(held.AdditionalChargesJson).Select(x => new AdditionalChargeRequest { Description = x.Description, AmountText = x.AmountText }).ToList(),
            HeldSaleId = held.Id,
            Allocations = request.Allocations,
            Lines = held.Lines.OrderBy(x => x.LineNumber).Select(x => new CheckoutLineRequest
            {
                ProductId = x.CatalogProductId,
                UnitDefinitionId = x.UnitDefinitionId,
                QuantityText = x.QuantityText,
                StockIdentityId = x.StockIdentityId,
                PriceId = x.PriceId,
                DiscountKind = ParseDiscountKind(x.DiscountKind),
                DiscountValueText = x.DiscountValueText,
                DiscountReason = x.DiscountReason,
                PriceOverrideText = x.PriceOverrideReason is null ? null : x.UnitPriceText,
                PriceOverrideReason = x.PriceOverrideReason,
            }).ToList(),
        };
        if (checkout.Allocations.Count == 0)
        {
            // Restore the exact split/account the operator parked with; only
            // legacy held rows without persisted allocations fall back to the
            // single stored payment method.
            var persisted = ParseAllocationsJson(held.PaymentAllocationsJson);
            if (persisted.Count > 0) checkout.Allocations = persisted;
            else if (Enum.TryParse<SaleTenderMethod>(held.PaymentMethod, true, out var method) && method != SaleTenderMethod.CashDrawer)
                checkout.Allocations = [new SaleSettlementAllocation(method, string.Empty)];
        }
        return await CheckoutAsync(checkout, cancellationToken);
    }

    private async Task ApplyHeldRequestAsync(HeldSale held, HeldSaleRequest request, CancellationToken cancellationToken, bool reuseLines = false)
    {
        if (request.Lines.Count is < 1 or > 100) throw Validation("lines", "الفاتورة المعلّقة تحتاج من سطر إلى 100 سطر.");
        var store = await db.StoreLocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.StoreLocationId, cancellationToken)
            ?? throw new ApplicationNotFoundException("المخزن غير موجود.");
        if (store.Lifecycle != StoreLocationLifecycle.Active || !store.IsPrimary)
            throw new ApplicationBlockedException("شاشة البيع تعمل على المخزن الأساسي للصيدلية فقط.", ["PRIMARY-STORE-REQUIRED"]);
        if (request.CustomerId.HasValue && !await db.Customers.AsNoTracking().AnyAsync(x => x.Id == request.CustomerId.Value && x.IsActive, cancellationToken))
            throw Validation("customerId", "العميل غير موجود أو غير نشط.");
        var paymentMethod = Clean(request.PaymentMethod)
            ?? (request.Allocations.Count > 0 ? request.Allocations[0].Method.ToString() : "CashDrawer");
        if (!Enum.TryParse<SaleTenderMethod>(paymentMethod, true, out var parsedMethod))
            throw Validation("paymentMethod", "طريقة الدفع غير معروفة. المتاح: درج النقدية (CashDrawer) أو Instapay أو فودافون كاش (VodafoneCash) أو محفظة (Wallet) أو الخزنة (Safe) أو آجل على العميل (Credit) أو من رصيد العميل الدائن (CustomerCredit).");
        if (request.InvoiceDiscountKind.HasValue)
        {
            Require("sales.discount.standard");
            _ = ParseMoney(request.InvoiceDiscountValueText, "invoiceDiscountValueText");
        }
        else if (request.InvoiceDiscountValueText is not null || request.InvoiceDiscountReason is not null)
            throw Validation("invoiceDiscountKind", "حدد نوع خصم الفاتورة قبل إدخال قيمته.");
        var charges = ParseAdditionalCharges(request.AdditionalCharges);
        var productNames = await products.GetProductNamesAsync(request.Lines.Select(x => x.ProductId).Distinct().ToArray(), cancellationToken);
        var snapshots = await packagingReader.GetApprovedSnapshotsAsync(request.Lines.Select(x => x.ProductId).Distinct().ToArray(), cancellationToken);

        // Validate every line before mutating the held sale.
        foreach (var line in request.Lines)
        {
            if (!ExactRational.TryParseDecimal(line.QuantityText, out var quantity) || quantity.IsZero || quantity.IsNegative)
                throw Validation("quantityText", "كمية سطر الفاتورة المعلّقة يجب أن تكون موجبة ودقيقة.");
            if (!productNames.ContainsKey(line.ProductId))
                throw new ApplicationNotFoundException("الصنف غير موجود.");
            if (line.DiscountKind.HasValue)
            {
                Require("sales.discount.standard");
                _ = ParseMoney(line.DiscountValueText, "discountValueText");
            }
            else if (line.DiscountValueText is not null || line.DiscountReason is not null)
                throw Validation("discountKind", "حدد نوع خصم السطر قبل إدخال قيمته.");
            if (line.UnitPriceText is not null) _ = ParseMoney(line.UnitPriceText, "unitPriceText");
            if (line.PriceOverrideText is not null)
            {
                Require("sales.price.override");
                if (Clean(line.PriceOverrideReason) is null) throw Validation("priceOverrideReason", "سبب تغيير سعر البيع مطلوب.");
                _ = ParseMoney(line.PriceOverrideText, "priceOverrideText");
            }
        }

        held.StoreLocationId = request.StoreLocationId;
        held.CustomerId = request.CustomerId;
        held.PaymentMethod = parsedMethod.ToString();
        held.Notes = Clean(request.Notes);
        held.InvoiceDiscountKind = request.InvoiceDiscountKind?.ToString();
        held.InvoiceDiscountValueText = Clean(request.InvoiceDiscountValueText);
        held.InvoiceDiscountReason = Clean(request.InvoiceDiscountReason);
        held.AdditionalChargesJson = System.Text.Json.JsonSerializer.Serialize(
            charges.Select(x => new { description = x.Description, amountText = FormatMoney(x.Amount) }),
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
        held.PaymentAllocationsJson = SerializeAllocations(request.Allocations);
        held.UpdatedByUserId = user.UserId!.Value;
        held.UpdatedAtUtc = clock.UtcNow;

        // Reuse existing line rows on update so the (held_sale_id, line_number)
        // unique index never sees delete+insert of the same number in one save.
        var existingLines = reuseLines ? held.Lines.OrderBy(x => x.LineNumber).ToList() : [];
        for (var index = 0; index < request.Lines.Count; index++)
        {
            var line = request.Lines[index];
            var heldLine = index < existingLines.Count
                ? existingLines[index]
                : new HeldSaleLine { Id = Guid.NewGuid(), HeldSaleId = held.Id, HeldSale = held };
            if (index >= existingLines.Count) held.Lines.Add(heldLine);
            heldLine.LineNumber = index + 1;
            heldLine.CatalogProductId = line.ProductId;
            heldLine.UnitDefinitionId = line.UnitDefinitionId;
            heldLine.StockIdentityId = line.StockIdentityId;
            heldLine.PriceId = line.PriceId;
            heldLine.ProductNameArSnapshot = Clean(line.ProductNameAr) ?? productNames[line.ProductId];
            heldLine.UnitNameArSnapshot = Clean(line.UnitNameAr)
                ?? snapshots.GetValueOrDefault(line.ProductId)?.Levels.SingleOrDefault(x => x.Unit.Id == line.UnitDefinitionId)?.Unit.NameAr
                ?? "وحدة";
            heldLine.QuantityText = line.QuantityText.Trim();
            heldLine.UnitPriceText = Clean(line.PriceOverrideText) ?? Clean(line.UnitPriceText);
            heldLine.DiscountKind = line.DiscountKind?.ToString();
            heldLine.DiscountValueText = Clean(line.DiscountValueText);
            heldLine.DiscountReason = Clean(line.DiscountReason);
            heldLine.PriceOverrideReason = Clean(line.PriceOverrideReason);
        }
        foreach (var extra in existingLines.Skip(request.Lines.Count))
        {
            held.Lines.Remove(extra);
            db.HeldSaleLines.Remove(extra);
        }
    }

    private static SalesDiscountKind? ParseDiscountKind(string? value)
        => Enum.TryParse<SalesDiscountKind>(value, true, out var kind) ? kind : null;

    private static readonly System.Text.Json.JsonSerializerOptions HeldJsonOptions =
        new(System.Text.Json.JsonSerializerDefaults.Web);

    private static string SerializeAllocations(IReadOnlyList<SaleSettlementAllocation> allocations)
        => System.Text.Json.JsonSerializer.Serialize(allocations, HeldJsonOptions);

    private static List<SaleSettlementAllocation> ParseAllocationsJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Trim() == "[]") return [];
        try
        {
            return System.Text.Json.JsonSerializer.Deserialize<List<SaleSettlementAllocation>>(json, HeldJsonOptions) ?? [];
        }
        catch (System.Text.Json.JsonException)
        {
            // A corrupted parked split must not block reopening the invoice;
            // the operator re-chooses payment before completing.
            return [];
        }
    }

    private static IReadOnlyList<SaleSettlementAllocation> HeldAllocations(HeldSale held)
    {
        var persisted = ParseAllocationsJson(held.PaymentAllocationsJson);
        if (persisted.Count > 0) return persisted;
        return Enum.TryParse<SaleTenderMethod>(held.PaymentMethod, true, out var heldMethod)
            ? [new SaleSettlementAllocation(heldMethod, string.Empty)]
            : [];
    }

    private static string? EstimatedHeldTotal(HeldSale held)
    {
        decimal total = 0m;
        foreach (var line in held.Lines)
        {
            if (line.UnitPriceText is null
                || !decimal.TryParse(line.UnitPriceText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var price)
                || !decimal.TryParse(line.QuantityText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var quantity))
                return null;
            var gross = SalesMoneyMath.RoundToPiaster(price * quantity);
            var discount = 0m;
            if (ParseDiscountKind(line.DiscountKind) is { } kind && decimal.TryParse(line.DiscountValueText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
                discount = kind == SalesDiscountKind.Fixed ? value : SalesMoneyMath.RoundToPiaster(gross * value / 100m);
            total += gross - discount;
        }
        if (ParseDiscountKind(held.InvoiceDiscountKind) is { } invoiceKind
            && decimal.TryParse(held.InvoiceDiscountValueText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var invoiceValue))
            total -= invoiceKind == SalesDiscountKind.Fixed ? invoiceValue : SalesMoneyMath.RoundToPiaster(total * invoiceValue / 100m);
        total += ParseChargesJson(held.AdditionalChargesJson).Sum(x => decimal.Parse(x.AmountText, CultureInfo.InvariantCulture));
        return FormatMoney(total);
    }

    private static HeldSaleResponse MapHeld(HeldSale held)
    {
        var charges = ParseChargesJson(held.AdditionalChargesJson);
        return new HeldSaleResponse(held.Id, held.StoreLocationId, held.CustomerId, held.Status, held.PaymentMethod, held.Notes,
            ParseDiscountKind(held.InvoiceDiscountKind), held.InvoiceDiscountValueText, held.InvoiceDiscountReason,
            charges, FormatMoney(charges.Sum(x => decimal.Parse(x.AmountText, CultureInfo.InvariantCulture))),
            EstimatedHeldTotal(held),
            held.Lines.OrderBy(x => x.LineNumber).Select(x => new HeldSaleLineResponse(x.Id, x.LineNumber, x.CatalogProductId, x.ProductNameArSnapshot, x.UnitDefinitionId, x.UnitNameArSnapshot, x.StockIdentityId, x.PriceId, x.QuantityText, x.UnitPriceText, ParseDiscountKind(x.DiscountKind), x.DiscountValueText, x.DiscountReason, x.PriceOverrideReason)).ToList(),
            held.CreatedByUserId, held.UpdatedByUserId, held.CompletedSaleDocumentId, held.CreatedAtUtc, held.UpdatedAtUtc, held.CompletedAtUtc, held.CancelledAtUtc,
            HeldAllocations(held));
    }

    private static HeldSaleSummaryResponse MapHeldSummary(HeldSale held, string? customerNameAr = null, string? createdByNameAr = null)
    {
        var itemNames = held.Lines.OrderBy(x => x.LineNumber).Select(x => x.ProductNameArSnapshot).ToList();
        return new HeldSaleSummaryResponse(held.Id, held.StoreLocationId, held.CustomerId, held.Status, held.PaymentMethod, held.Lines.Count, EstimatedHeldTotal(held), held.CreatedByUserId, held.CreatedAtUtc, held.UpdatedAtUtc, held.CompletedSaleDocumentId,
            customerNameAr, createdByNameAr, itemNames.FirstOrDefault(), itemNames);
    }

    private async Task<Dictionary<Guid, string>> CustomerNamesAsync(IEnumerable<Guid> customerIds, CancellationToken cancellationToken)
    {
        var ids = customerIds.Distinct().ToArray();
        return ids.Length == 0 ? [] : await db.Customers.AsNoTracking().Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr, cancellationToken);
    }

    private async Task<Dictionary<Guid, string>> UserNamesAsync(IEnumerable<Guid> userIds, CancellationToken cancellationToken)
    {
        var ids = userIds.Distinct().ToArray();
        return ids.Length == 0 ? [] : await db.UserAccounts.AsNoTracking().Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.DisplayName, cancellationToken);
    }

    private async Task<HeldSaleResponse> MapHeldWithNamesAsync(HeldSale held, CancellationToken cancellationToken)
    {
        var customerNames = held.CustomerId.HasValue ? await CustomerNamesAsync([held.CustomerId.Value], cancellationToken) : [];
        var creatorNames = await UserNamesAsync([held.CreatedByUserId], cancellationToken);
        return MapHeld(held) with
        {
            CustomerNameAr = held.CustomerId.HasValue ? customerNames.GetValueOrDefault(held.CustomerId.Value) : null,
            CreatedByNameAr = creatorNames.GetValueOrDefault(held.CreatedByUserId),
        };
    }

    // ---------------- Print attempts ----------------

    private static readonly string[] AllowedPrintOutcomes = ["PRINT_REQUESTED", "PRINT_UNAVAILABLE", "PRINTED", "PRINT_FAILED", "PRINT_SKIPPED"];

    public async Task<PrintAttemptRequest> RecordPrintAttemptAsync(Guid saleId, PrintAttemptRequest request, CancellationToken cancellationToken = default)
    {
        Require("sales.receipt.reprint");
        var outcome = request.Outcome?.Trim().ToUpperInvariant();
        if (outcome is null || !AllowedPrintOutcomes.Contains(outcome))
            throw Validation("outcome", $"نتيجة محاولة الطباعة غير معروفة. المتاح: {string.Join(" أو ", AllowedPrintOutcomes)}.");
        if (!await db.SaleDocuments.AsNoTracking().AnyAsync(x => x.Id == saleId && x.Status == SaleDocumentStatus.Posted, cancellationToken))
            throw new ApplicationNotFoundException("فاتورة البيع غير موجودة أو غير مرحلة.");
        var attempt = new SalePrintAttempt { Id = Guid.NewGuid(), SaleDocumentId = saleId, Outcome = outcome, ClientReference = Clean(request.ClientReference), CreatedAtUtc = clock.UtcNow };
        db.SalePrintAttempts.Add(attempt);
        audit.Record(new AuditEventData("SALE_PRINT_ATTEMPT_RECORDED", "sales", "receipt_print_attempt", "SUCCESS", ResourceType: "sale_document", ResourceId: saleId.ToString(),
            After: AuditEvidence.Fields(("outcome", attempt.Outcome), ("clientReference", attempt.ClientReference))));
        await db.SaveChangesAsync(cancellationToken);
        return new PrintAttemptRequest { Outcome = outcome, ClientReference = attempt.ClientReference };
    }

    // ---------------- Returns: search, eligibility, list ----------------

    public async Task<PagedResult<ReturnSearchSaleResponse>> SearchReturnSalesAsync(QueryReturnSearchRequest request, CancellationToken cancellationToken = default)
    {
        Require("sales.return");
        var page = request.ToPageRequest();
        var term = Clean(request.Search);
        var productIds = new HashSet<Guid>();
        long? documentNumber = null;
        if (term is not null)
        {
            if (long.TryParse(term, out var number)) documentNumber = number;
            var resolved = await products.ResolveIdentifierAsync(term, null, cancellationToken);
            foreach (var match in resolved.Matches) productIds.Add(match.ProductId);
            var found = await products.SearchAsync(new QueryProductsRequest { Page = 1, PageSize = 50, Search = term, Lifecycle = PharmaCore.Api.Modules.ProductsCatalog.Entities.ProductLifecycle.Active }, cancellationToken);
            foreach (var product in found.Items) productIds.Add(product.Id);
        }
        var query = db.SaleDocuments.AsNoTracking().Include(x => x.Lines).ThenInclude(x => x.StockAllocations)
            .Where(x => x.Status == SaleDocumentStatus.Posted);
        if (request.StoreLocationId.HasValue) query = query.Where(x => x.StoreLocationId == request.StoreLocationId.Value);
        if (!CanReturnOthers) query = query.Where(x => x.ActorUserId == user.UserId);
        if (term is not null)
        {
            if (productIds.Count == 0 && documentNumber is null)
                return new PagedResult<ReturnSearchSaleResponse>([], page.Page, page.PageSize, 0);
            var ids = productIds.ToArray();
            query = query.Where(x => x.Lines.Any(line => ids.Contains(line.CatalogProductId)) || (documentNumber.HasValue && x.DocumentNumber == documentNumber.Value));
        }
        var total = await query.CountAsync(cancellationToken);
        var sales = await query.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
            .Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        var items = new List<ReturnSearchSaleResponse>();
        foreach (var sale in sales)
        {
            var lines = await BuildEligibilityLinesAsync(sale, cancellationToken);
            if (term is not null && productIds.Count > 0 && sale.DocumentNumber != documentNumber)
                lines = lines.Where(x => productIds.Contains(x.ProductId)).ToList();
            items.Add(new ReturnSearchSaleResponse(sale.Id, sale.DocumentNumber, sale.CreatedAtUtc, sale.CustomerId, sale.StoreLocationId, sale.TotalText, sale.ActorUserId, sale.ActorUserId == user.UserId, lines));
        }
        return new PagedResult<ReturnSearchSaleResponse>(items, page.Page, page.PageSize, total);
    }

    public async Task<PagedResult<SalesReturnSummaryResponse>> QueryReturnsAsync(QuerySalesReturnsRequest request, CancellationToken cancellationToken = default)
    {
        Require("sales.return");
        var page = request.ToPageRequest();
        var query = db.SaleReturns.AsNoTracking().AsQueryable();
        if (request.StoreLocationId.HasValue) query = query.Where(x => x.StoreLocationId == request.StoreLocationId.Value);
        if (!CanReturnOthers) query = query.Where(x => x.ActorUserId == user.UserId);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
            .Skip(page.Skip).Take(page.PageSize)
            .Select(x => new { x.Id, x.DocumentNumber, x.OriginalSaleId, x.CustomerId, x.StoreLocationId, x.Status, x.TotalRefundAmount, x.RefundMethod, x.ActorUserId, x.CreatedAtUtc, LineCount = x.Lines.Count })
            .ToListAsync(cancellationToken);
        var mapped = items.Select(x => new SalesReturnSummaryResponse(x.Id, x.DocumentNumber, x.OriginalSaleId, x.CustomerId, x.StoreLocationId, x.Status, FormatMoney(x.TotalRefundAmount), x.RefundMethod, x.ActorUserId, x.CreatedAtUtc, x.LineCount)).ToList();
        return new PagedResult<SalesReturnSummaryResponse>(mapped, page.Page, page.PageSize, total);
    }

    public async Task<ReturnEligibilityResponse> GetReturnEligibilityAsync(Guid saleId, CancellationToken cancellationToken = default)
    {
        Require("sales.return");
        var sale = await db.SaleDocuments.AsNoTracking().Include(x => x.Lines).ThenInclude(x => x.StockAllocations)
            .SingleOrDefaultAsync(x => x.Id == saleId, cancellationToken)
            ?? throw new ApplicationNotFoundException("فاتورة البيع غير موجودة.");
        if (sale.Status != SaleDocumentStatus.Posted) throw new ApplicationConflictException("لا يمكن عرض أهلية مرتجع لفاتورة غير مرحلة.");
        EnsureCanReturnSale(sale);
        var lines = await BuildEligibilityLinesAsync(sale, cancellationToken);
        return new ReturnEligibilityResponse(sale.Id, sale.TotalText, lines, sale.DocumentNumber, sale.CustomerId, sale.CreatedAtUtc, sale.ActorUserId, sale.ActorUserId == user.UserId);
    }

    private void EnsureCanReturnSale(SaleDocument sale)
    {
        if (sale.ActorUserId != user.UserId && !CanReturnOthers)
            throw new ApplicationForbiddenException("الفاتورة دي بيع موظف تاني؛ مرتجع مبيعات غيرك يحتاج صلاحية sales.return.others.");
    }

    private async Task<List<ReturnEligibilityLineResponse>> BuildEligibilityLinesAsync(SaleDocument sale, CancellationToken cancellationToken)
    {
        var snapshots = await packagingReader.GetApprovedSnapshotsAsync(sale.Lines.Select(x => x.CatalogProductId).Distinct().ToArray(), cancellationToken);
        var previousLines = await db.SaleReturnLines.AsNoTracking()
            .Where(x => x.SaleReturn.OriginalSaleId == sale.Id && x.SaleReturn.Status == SaleReturnStatus.Posted)
            .Select(x => new { x.OriginalSaleLineId, x.UnitDefinitionId, x.ExactQuantityNumerator, x.ExactQuantityDenominator, x.QuantityText, x.RefundAmountText, x.NoRefund })
            .ToListAsync(cancellationToken);
        var lines = new List<ReturnEligibilityLineResponse>();
        foreach (var line in sale.Lines.OrderBy(x => x.LineNumber))
        {
            var snapshot = snapshots.GetValueOrDefault(line.CatalogProductId);
            var sold = ReadExact(line.ExactQuantityNumerator, line.ExactQuantityDenominator, line.QuantityText);
            var previous = previousLines.Where(x => x.OriginalSaleLineId == line.Id).ToList();
            var returned = ExactRational.Zero;
            foreach (var row in previous)
            {
                var rowQuantity = ReadExact(row.ExactQuantityNumerator, row.ExactQuantityDenominator, row.QuantityText);
                returned = returned.Add(ConvertQuantity(rowQuantity, row.UnitDefinitionId ?? line.UnitDefinitionId, line.UnitDefinitionId, snapshot));
            }
            var remaining = sold.Subtract(returned);
            if (remaining.IsNegative) remaining = ExactRational.Zero;
            var previousRefunded = previous.Where(x => !x.NoRefund && x.RefundAmountText is not null).Sum(x => ParseNonNegativeMoney(x.RefundAmountText, "refundAmountText"));
            var maxRefund = SalesMoneyMath.RefundForQuantity(line.LineTotal, sold, remaining, previousRefunded, returned);
            var units = snapshot?.Levels.Where(x => x.Sellable).OrderBy(x => x.LevelOrder)
                .Select(x => new ReturnUnitOptionResponse(x.Unit.Id, x.Unit.NameAr, x.UnitsPerReferenceUnit, x.Unit.Id == line.UnitDefinitionId)).ToList()
                ?? [new ReturnUnitOptionResponse(line.UnitDefinitionId, line.UnitNameArSnapshot, "1", true)];
            lines.Add(new ReturnEligibilityLineResponse(line.Id, line.CatalogProductId, line.ProductNameArSnapshot, line.QuantityText,
                FormatExact(returned), FormatExact(remaining), line.UnitPriceText, FormatMoney(maxRefund),
                line.UnitDefinitionId, line.UnitNameArSnapshot, line.LineTotalText, units));
        }
        return lines;
    }

    private static ExactRational ConvertQuantity(ExactRational quantity, Guid fromUnitId, Guid toUnitId, ProductPackagingSnapshotResponse? snapshot)
    {
        if (fromUnitId == toUnitId) return quantity;
        if (snapshot is null)
            throw new ApplicationBlockedException("لا يوجد تعريف عبوة معتمد لتحويل وحدة المرتجع.", ["PRODUCT-PACKAGING-APPROVAL"]);
        var from = snapshot.Levels.SingleOrDefault(x => x.Unit.Id == fromUnitId)
            ?? throw Validation("unitDefinitionId", "وحدة المرتجع ليست من وحدات عبوة الصنف المعتمدة.");
        var to = snapshot.Levels.SingleOrDefault(x => x.Unit.Id == toUnitId)
            ?? throw Validation("unitDefinitionId", "وحدة البيع الأصلية ليست من وحدات عبوة الصنف المعتمدة.");
        if (!ExactRational.TryParseDecimal(from.UnitsPerReferenceUnit, out var fromFactor)
            || !ExactRational.TryParseDecimal(to.UnitsPerReferenceUnit, out var toFactor)
            || fromFactor.IsZero || toFactor.IsZero)
            throw new ApplicationDataIntegrityException("تركيبة عبوة الصنف غير صالحة لتحويل وحدة المرتجع.");
        return PackagingQuantityConverter.Convert(quantity, fromFactor, toFactor);
    }

    // ---------------- Returns: create ----------------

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
        var response = request.OriginalSaleId.HasValue
            ? await CreateInvoiceReturnAsync(request, key, fingerprint, cancellationToken)
            : await CreateNoInvoiceReturnAsync(request, key, fingerprint, cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return response;
    }

    private sealed record ReturnDraft(ReturnLineRequest Request, SaleLine Original, ExactRational QuantityInRequestedUnit, ExactRational QuantityInSoldUnit, Guid RequestedUnitId, decimal Refund, ProductPackagingSnapshotResponse? Snapshot);

    private async Task<SalesReturnResponse> CreateInvoiceReturnAsync(CreateSalesReturnRequest request, string key, string fingerprint, CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM sale_documents WHERE id = {request.OriginalSaleId!.Value} FOR UPDATE", cancellationToken);
        var sale = await db.SaleDocuments.Include(x => x.Lines).ThenInclude(x => x.StockAllocations).Include(x => x.Payments)
            .SingleOrDefaultAsync(x => x.Id == request.OriginalSaleId.Value, cancellationToken)
            ?? throw new ApplicationNotFoundException("فاتورة البيع الأصلية غير موجودة.");
        if (sale.Status != SaleDocumentStatus.Posted) throw new ApplicationConflictException("لا يمكن إنشاء مرتجع لفاتورة غير مرحلة.");
        EnsureCanReturnSale(sale);
        if (request.CustomerId.HasValue && request.CustomerId != sale.CustomerId) throw Validation("customerId", "عميل المرتجع لا يطابق عميل الفاتورة الأصلية.");
        if (request.StoreLocationId.HasValue && request.StoreLocationId != sale.StoreLocationId) throw Validation("storeLocationId", "مخزن المرتجع لا يطابق مخزن الفاتورة الأصلية.");

        var snapshots = await packagingReader.GetApprovedSnapshotsAsync(sale.Lines.Select(x => x.CatalogProductId).Distinct().ToArray(), cancellationToken);
        var previousLines = await db.SaleReturnLines.AsNoTracking()
            .Where(x => x.SaleReturn.OriginalSaleId == sale.Id && x.SaleReturn.Status == SaleReturnStatus.Posted)
            .Select(x => new { x.OriginalSaleLineId, x.UnitDefinitionId, x.ExactQuantityNumerator, x.ExactQuantityDenominator, x.QuantityText, x.RefundAmountText, x.NoRefund })
            .ToListAsync(cancellationToken);
        var drafts = new List<ReturnDraft>();
        var inRequestByLine = new Dictionary<Guid, ExactRational>();
        var refundInRequestByLine = new Dictionary<Guid, decimal>();
        foreach (var requested in request.Lines)
        {
            if (!requested.OriginalSaleLineId.HasValue) throw Validation("originalSaleLineId", "سطر المرتجع من فاتورة يحتاج سطر البيع الأصلي.");
            if (!ExactRational.TryParseDecimal(requested.QuantityText, out var quantity) || quantity.IsZero || quantity.IsNegative)
                throw Validation("quantityText", "كمية المرتجع يجب أن تكون موجبة ودقيقة.");
            var original = sale.Lines.SingleOrDefault(x => x.Id == requested.OriginalSaleLineId.Value)
                ?? throw new ApplicationNotFoundException("سطر البيع الأصلي غير موجود.");
            var snapshot = snapshots.GetValueOrDefault(original.CatalogProductId);
            var requestedUnitId = requested.UnitDefinitionId ?? original.UnitDefinitionId;
            var quantityInSoldUnit = ConvertQuantity(quantity, requestedUnitId, original.UnitDefinitionId, snapshot);
            var sold = ReadExact(original.ExactQuantityNumerator, original.ExactQuantityDenominator, original.QuantityText);
            var previous = previousLines.Where(x => x.OriginalSaleLineId == original.Id).ToList();
            var previouslyReturned = ExactRational.Zero;
            foreach (var row in previous)
                previouslyReturned = previouslyReturned.Add(ConvertQuantity(ReadExact(row.ExactQuantityNumerator, row.ExactQuantityDenominator, row.QuantityText), row.UnitDefinitionId ?? original.UnitDefinitionId, original.UnitDefinitionId, snapshot));
            var inRequest = inRequestByLine.GetValueOrDefault(original.Id, ExactRational.Zero);
            if (sold.Subtract(previouslyReturned).Subtract(inRequest).Subtract(quantityInSoldUnit).IsNegative)
                throw new ApplicationConflictException($"كمية المرتجع للصنف «{original.ProductNameArSnapshot}» تتجاوز الكمية المتبقية من البيع بعد المرتجعات السابقة.");
            var previousRefunded = previous.Where(x => !x.NoRefund && x.RefundAmountText is not null).Sum(x => ParseNonNegativeMoney(x.RefundAmountText, "refundAmountText"))
                + refundInRequestByLine.GetValueOrDefault(original.Id);
            var autoRefund = SalesMoneyMath.RefundForQuantity(original.LineTotal, sold, quantityInSoldUnit, previousRefunded, previouslyReturned.Add(inRequest));
            var refund = ResolveRefund(requested, autoRefund, original.ProductNameArSnapshot);
            inRequestByLine[original.Id] = inRequest.Add(quantityInSoldUnit);
            refundInRequestByLine[original.Id] = refundInRequestByLine.GetValueOrDefault(original.Id) + refund;
            drafts.Add(new ReturnDraft(requested, original, quantity, quantityInSoldUnit, requestedUnitId, refund, snapshot));
        }

        var refundAmount = drafts.Sum(x => x.Refund);
        var previousRefunds = await db.AccountMovements.AsNoTracking().Where(x => x.SourceModule == "Sales" && x.SourceDocumentId == sale.Id.ToString() && x.MovementType == FinancialMovementType.SaleRefund).SumAsync(x => (decimal?)Math.Abs(x.Amount), cancellationToken) ?? 0m;
        var previousCreditRefunds = await db.CustomerReceivableAdjustments.AsNoTracking().Where(x => x.SourceModule == "Sales").Join(db.SaleReturns.AsNoTracking().Where(x => x.OriginalSaleId == sale.Id), adjustment => adjustment.SourceDocumentId, oldReturn => oldReturn.Id.ToString(), (adjustment, oldReturn) => adjustment.Amount).SumAsync(x => (decimal?)x, cancellationToken) ?? 0m;
        var saleRefundCap = sale.Total - previousRefunds - previousCreditRefunds;
        if (refundAmount > saleRefundCap) throw new ApplicationConflictException($"إجمالي الرد المطلوب {FormatMoney(refundAmount)} جنيه يتجاوز المتبقي القابل للرد من الفاتورة وهو {FormatMoney(Math.Max(0m, saleRefundCap))} جنيه.");
        var refundMethod = ResolveRefundMethod(request, sale, refundAmount);

        var number = await db.Database.SqlQueryRaw<long>("SELECT nextval('sales_return_document_number_seq') AS \"Value\"").SingleAsync(cancellationToken);
        var result = new SaleReturn
        {
            Id = Guid.NewGuid(), DocumentNumber = number, OriginalSaleId = sale.Id, CustomerId = sale.CustomerId,
            StoreLocationId = sale.StoreLocationId, RefundMethod = refundAmount > 0m ? refundMethod?.ToString() : null,
            TotalRefundAmount = refundAmount, IdempotencyKey = key, RequestFingerprint = fingerprint,
            Reason = request.Reason.Trim(), ActorUserId = user.UserId, CreatedAtUtc = clock.UtcNow, Status = SaleReturnStatus.Posted,
        };
        db.SaleReturns.Add(result);
        await db.SaveChangesAsync(cancellationToken);

        var movementIds = new List<Guid>();
        foreach (var draft in drafts)
        {
            var returnLine = new SaleReturnLine
            {
                Id = Guid.NewGuid(), SaleReturnId = result.Id, OriginalSaleLineId = draft.Original.Id,
                CatalogProductId = draft.Original.CatalogProductId, UnitDefinitionId = draft.RequestedUnitId,
                StockIdentityId = draft.Original.StockAllocations.OrderBy(x => x.CreatedAtUtc).FirstOrDefault()?.StockIdentityId ?? draft.Original.StockIdentityId,
                RefundUnitPrice = draft.Refund > 0m ? RefundUnitPrice(draft.Refund, draft.QuantityInRequestedUnit) : null,
                QuantityText = draft.Request.QuantityText.Trim(),
                ExactQuantityNumerator = draft.QuantityInRequestedUnit.Numerator.ToString(CultureInfo.InvariantCulture),
                ExactQuantityDenominator = draft.QuantityInRequestedUnit.Denominator.ToString(CultureInfo.InvariantCulture),
                Disposition = draft.Request.Disposition,
                RefundAmountText = draft.Request.NoRefund ? null : FormatMoney(draft.Refund),
                NoRefund = draft.Request.NoRefund, SaleReturn = result,
            };
            db.SaleReturnLines.Add(returnLine);
            result.Lines.Add(returnLine);
            var posted = await PostReturnStockAsync(result, returnLine, draft, sale, request.Reason.Trim(), cancellationToken);
            returnLine.InventoryMovementId = posted.FirstOrDefault();
            movementIds.AddRange(posted);
        }

        var financialMovementIds = new List<Guid>();
        if (refundAmount > 0m)
        {
            var refund = await cash.PostSaleRefundAsync(new SaleRefundRequest(result.Id, sale.Id, sale.StoreLocationId, sale.CustomerId, refundMethod!.Value, FormatMoney(refundAmount), FormatMoney(Math.Max(refundAmount, saleRefundCap)), request.RefundAccountId, $"sales-refund:{result.Id:N}"), cancellationToken);
            financialMovementIds.AddRange(refund.MovementIds);
            if (financialMovementIds.Count > 0 && result.Lines.FirstOrDefault() is { } first) first.FinancialMovementId = financialMovementIds[0];
        }
        audit.Record(new AuditEventData("SALE_RETURN_POSTED", "sales", "return_post", "SUCCESS", ResourceType: "sale_return", ResourceId: result.Id.ToString(), SourceReference: $"sales:{sale.DocumentNumber}", Reason: result.Reason,
            After: AuditEvidence.Fields(("originalSaleId", sale.Id), ("lineCount", result.Lines.Count), ("inventoryMovementCount", movementIds.Count), ("financialMovementCount", financialMovementIds.Count), ("refundAmountText", FormatMoney(refundAmount)), ("refundMethod", result.RefundMethod))));
        await db.SaveChangesAsync(cancellationToken);
        return MapReturn(result, financialMovementIds);
    }

    /// <summary>
    /// Posts the stock side of one return line, splitting across the FEFO
    /// allocations the sale consumed when the returned quantity spans batches.
    /// </summary>
    private async Task<List<Guid>> PostReturnStockAsync(SaleReturn result, SaleReturnLine returnLine, ReturnDraft draft, SaleDocument sale, string reason, CancellationToken cancellationToken)
    {
        var disposition = draft.Request.Disposition == ReturnDisposition.Available ? ReturnStockDisposition.Available
            : draft.Request.Disposition == ReturnDisposition.Quarantine ? ReturnStockDisposition.Quarantine : ReturnStockDisposition.Rejected;
        var allocations = draft.Original.StockAllocations.Where(x => x.InventoryMovementId.HasValue).OrderBy(x => x.CreatedAtUtc).ToList();
        if (allocations.Count == 0)
        {
            if (!draft.Original.InventoryMovementId.HasValue) throw new ApplicationDataIntegrityException("سطر البيع لا يملك حركة مخزون مرتبطة.");
            var single = await inventory.PostSalesReturnAsync(new InventorySalesReturnPostingRequest(draft.Original.StockIdentityId, draft.RequestedUnitId, draft.Request.QuantityText, result.Id, returnLine.Id, draft.Original.InventoryMovementId.Value, draft.Original.Id, disposition, 1, $"sales-return:{result.Id:N}:line:{returnLine.Id:N}", reason, draft.Original.CatalogProductId, sale.StoreLocationId, draft.Original.PackagingDefinitionId, draft.Original.PackagingVersionNumber), cancellationToken);
            return [single.Id];
        }

        var movementIds = allocations.Select(x => x.InventoryMovementId!.Value).ToArray();
        var priorReturns = await db.StockMovements.AsNoTracking()
            .Where(x => x.ReturnOfMovementId.HasValue && movementIds.Contains(x.ReturnOfMovementId.Value) && x.State == StockMovementState.Posted)
            .Select(x => new { x.ReturnOfMovementId, x.StockIdentityId, x.ExactQuantityNumerator, x.ExactQuantityDenominator, x.Quantity })
            .ToListAsync(cancellationToken);
        var identityUnits = await db.StockIdentities.AsNoTracking()
            .Where(x => allocations.Select(a => a.StockIdentityId).Contains(x.Id))
            .Select(x => new { x.Id, x.UnitDefinitionId }).ToDictionaryAsync(x => x.Id, x => x.UnitDefinitionId, cancellationToken);

        var remainingReturn = draft.QuantityInSoldUnit;
        var posted = new List<Guid>();
        foreach (var allocation in allocations)
        {
            if (remainingReturn.IsZero) break;
            var sliceQuantity = ReadExact(allocation.ExactQuantityNumerator, allocation.ExactQuantityDenominator, allocation.QuantityText);
            var returnedAgainstSlice = ExactRational.Zero;
            foreach (var prior in priorReturns.Where(x => x.ReturnOfMovementId == allocation.InventoryMovementId))
            {
                var priorQuantity = ReadExact(prior.ExactQuantityNumerator ?? "0", prior.ExactQuantityDenominator ?? "1", prior.Quantity?.ToString(CultureInfo.InvariantCulture) ?? "0");
                if (priorQuantity.IsNegative) priorQuantity = priorQuantity.Multiply(ExactRational.FromDecimal(-1m));
                var identityUnit = identityUnits.GetValueOrDefault(prior.StockIdentityId, draft.Original.UnitDefinitionId);
                returnedAgainstSlice = returnedAgainstSlice.Add(ConvertQuantity(priorQuantity, identityUnit, draft.Original.UnitDefinitionId, draft.Snapshot));
            }
            var sliceRemaining = sliceQuantity.Subtract(returnedAgainstSlice);
            if (sliceRemaining.IsZero || sliceRemaining.IsNegative) continue;
            var portion = remainingReturn.Subtract(sliceRemaining).IsNegative ? remainingReturn : sliceRemaining;
            var (postingUnitId, postingQuantityText) = ReturnPostingQuantity(draft, portion);
            var movement = await inventory.PostSalesReturnAsync(new InventorySalesReturnPostingRequest(allocation.StockIdentityId, postingUnitId, postingQuantityText, result.Id, returnLine.Id, allocation.InventoryMovementId!.Value, draft.Original.Id, disposition, 1, $"sales-return:{result.Id:N}:line:{returnLine.Id:N}:alloc:{allocation.Id:N}", reason, draft.Original.CatalogProductId, sale.StoreLocationId, draft.Original.PackagingDefinitionId, draft.Original.PackagingVersionNumber), cancellationToken);
            posted.Add(movement.Id);
            remainingReturn = remainingReturn.Subtract(portion);
        }
        if (!remainingReturn.IsZero)
            throw new ApplicationConflictException("كمية المرتجع تتجاوز الكمية الموزعة على تشغيلات البيع الأصلية.");
        return posted;
    }

    private (Guid UnitId, string QuantityText) ReturnPostingQuantity(ReturnDraft draft, ExactRational portionInSoldUnit)
    {
        if (portionInSoldUnit.Subtract(draft.QuantityInSoldUnit).IsZero)
            return (draft.RequestedUnitId, draft.Request.QuantityText.Trim());
        if (portionInSoldUnit.TryToDecimal(out var soldUnitDecimal))
            return (draft.Original.UnitDefinitionId, soldUnitDecimal.ToString("G29", CultureInfo.InvariantCulture));
        var inRequestedUnit = ConvertQuantity(portionInSoldUnit, draft.Original.UnitDefinitionId, draft.RequestedUnitId, draft.Snapshot);
        if (inRequestedUnit.TryToDecimal(out var requestedDecimal))
            return (draft.RequestedUnitId, requestedDecimal.ToString("G29", CultureInfo.InvariantCulture));
        throw new ApplicationBlockedException("كمية المرتجع تتوزع على تشغيلات بكمية لا يمكن تمثيلها عشريًا؛ قسّم المرتجع على دفعات بوحدة البيع.", ["SALES-RETURN-ALLOCATION-QUANTITY"]);
    }

    private async Task<SalesReturnResponse> CreateNoInvoiceReturnAsync(CreateSalesReturnRequest request, string key, string fingerprint, CancellationToken cancellationToken)
    {
        var storeId = request.StoreLocationId;
        if (!storeId.HasValue)
        {
            var context = await GetPosContextAsync(cancellationToken);
            storeId = context.StoreLocationId ?? throw new ApplicationBlockedException(context.Message, ["PRIMARY-STORE-REQUIRED"]);
        }
        var store = await db.StoreLocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == storeId.Value, cancellationToken)
            ?? throw new ApplicationNotFoundException("المخزن غير موجود.");
        if (store.Lifecycle != StoreLocationLifecycle.Active || !store.IsPrimary)
            throw new ApplicationBlockedException("شاشة البيع تعمل على المخزن الأساسي للصيدلية فقط.", ["PRIMARY-STORE-REQUIRED"]);
        if (request.CustomerId.HasValue && !await db.Customers.AsNoTracking().AnyAsync(x => x.Id == request.CustomerId.Value && x.IsActive, cancellationToken))
            throw Validation("customerId", "العميل غير موجود أو غير نشط.");

        var productNames = await products.GetProductNamesAsync(request.Lines.Where(x => x.ProductId.HasValue).Select(x => x.ProductId!.Value).Distinct().ToArray(), cancellationToken);
        var drafts = new List<(ReturnLineRequest Request, Guid ProductId, Guid UnitId, ExactRational Quantity, decimal Refund)>();
        foreach (var requested in request.Lines)
        {
            if (requested.OriginalSaleLineId.HasValue) throw Validation("originalSaleLineId", "مرتجع بدون فاتورة لا يرسل سطر بيع أصلي؛ أرسل الصنف والوحدة.");
            if (!requested.ProductId.HasValue) throw Validation("productId", "مرتجع بدون فاتورة يحتاج تحديد الصنف.");
            if (!requested.UnitDefinitionId.HasValue) throw Validation("unitDefinitionId", "مرتجع بدون فاتورة يحتاج تحديد وحدة الإرجاع.");
            if (!ExactRational.TryParseDecimal(requested.QuantityText, out var quantity) || quantity.IsZero || quantity.IsNegative)
                throw Validation("quantityText", "كمية المرتجع يجب أن تكون موجبة ودقيقة.");
            var productName = productNames.GetValueOrDefault(requested.ProductId.Value, "الصنف");
            var price = await ResolveLinePriceAsync(requested.ProductId.Value, requested.UnitDefinitionId.Value, null, cancellationToken);
            var autoRefund = SalesMoneyMath.RoundToPiaster(quantity.Multiply(price.ExactUnitPrice));
            var refund = ResolveRefund(requested, autoRefund, productName);
            drafts.Add((requested, requested.ProductId.Value, requested.UnitDefinitionId.Value, quantity, refund));
        }
        var refundAmount = drafts.Sum(x => x.Refund);
        SaleTenderMethod? refundMethod = null;
        if (refundAmount > 0m)
        {
            refundMethod = request.RefundMethod ?? SaleTenderMethod.CashDrawer;
            if (refundMethod is SaleTenderMethod.Credit or SaleTenderMethod.CustomerCredit && !request.CustomerId.HasValue)
                throw new ApplicationBlockedException("رد القيمة لحساب العميل يحتاج عميلًا مختارًا في مرتجع بدون فاتورة.", ["CUSTOMER-CREDIT-REQUIRED"]);
        }
        else if (request.RefundMethod.HasValue || request.RefundAccountId.HasValue)
            throw new ApplicationConflictException("المرتجع بدون رد مالي لا يحتاج طريقة رد أو حساب رد.");

        var number = await db.Database.SqlQueryRaw<long>("SELECT nextval('sales_return_document_number_seq') AS \"Value\"").SingleAsync(cancellationToken);
        var result = new SaleReturn
        {
            Id = Guid.NewGuid(), DocumentNumber = number, OriginalSaleId = null, CustomerId = request.CustomerId,
            StoreLocationId = store.Id, RefundMethod = refundAmount > 0m ? refundMethod?.ToString() : null,
            TotalRefundAmount = refundAmount, IdempotencyKey = key, RequestFingerprint = fingerprint,
            Reason = request.Reason.Trim(), ActorUserId = user.UserId, CreatedAtUtc = clock.UtcNow, Status = SaleReturnStatus.Posted,
        };
        db.SaleReturns.Add(result);
        await db.SaveChangesAsync(cancellationToken);

        var movementIds = new List<Guid>();
        foreach (var draft in drafts)
        {
            var disposition = draft.Request.Disposition == ReturnDisposition.Available ? ReturnStockDisposition.Available
                : draft.Request.Disposition == ReturnDisposition.Quarantine ? ReturnStockDisposition.Quarantine : ReturnStockDisposition.Rejected;
            var line = new SaleReturnLine
            {
                Id = Guid.NewGuid(), SaleReturnId = result.Id, OriginalSaleLineId = null,
                CatalogProductId = draft.ProductId, UnitDefinitionId = draft.UnitId, StockIdentityId = draft.Request.StockIdentityId,
                RefundUnitPrice = draft.Refund > 0m ? RefundUnitPrice(draft.Refund, draft.Quantity) : null,
                QuantityText = draft.Request.QuantityText.Trim(),
                ExactQuantityNumerator = draft.Quantity.Numerator.ToString(CultureInfo.InvariantCulture),
                ExactQuantityDenominator = draft.Quantity.Denominator.ToString(CultureInfo.InvariantCulture),
                Disposition = draft.Request.Disposition,
                RefundAmountText = draft.Request.NoRefund ? null : FormatMoney(draft.Refund),
                NoRefund = draft.Request.NoRefund, SaleReturn = result,
            };
            db.SaleReturnLines.Add(line);
            result.Lines.Add(line);
            // A rejected item with no proven position is documented on the
            // return only; Available/Quarantine always post stock, and a
            // rejected item with expiry/batch/position posts its movement.
            var postStock = disposition != ReturnStockDisposition.Rejected
                || draft.Request.StockIdentityId.HasValue || draft.Request.ExpiryDate.HasValue
                || !string.IsNullOrWhiteSpace(draft.Request.BatchReference);
            if (postStock)
            {
                var movement = await inventory.PostSalesReturnWithoutInvoiceAsync(new InventorySalesReturnWithoutInvoicePostingRequest(
                    draft.ProductId, store.Id, draft.UnitId, draft.Request.QuantityText.Trim(), result.Id, line.Id,
                    disposition, $"sales-return-no-invoice:{result.Id:N}:line:{line.Id:N}", request.Reason.Trim(),
                    draft.Request.ExpiryDate, Clean(draft.Request.BatchReference), draft.Request.StockIdentityId), cancellationToken);
                line.StockIdentityId = movement.StockIdentityId;
                line.InventoryMovementId = movement.Id;
                movementIds.Add(movement.Id);
            }
        }

        var financialMovementIds = new List<Guid>();
        if (refundAmount > 0m)
        {
            // SaleId is the return document itself: there is no original sale
            // to attribute the refund to, and CashFinancial must not invent one.
            var refund = await cash.PostSaleRefundAsync(new SaleRefundRequest(result.Id, result.Id, store.Id, request.CustomerId, refundMethod!.Value, FormatMoney(refundAmount), FormatMoney(refundAmount), request.RefundAccountId, $"sales-refund-no-invoice:{result.Id:N}"), cancellationToken);
            financialMovementIds.AddRange(refund.MovementIds);
            if (financialMovementIds.Count > 0 && result.Lines.FirstOrDefault() is { } first) first.FinancialMovementId = financialMovementIds[0];
        }
        audit.Record(new AuditEventData("SALE_RETURN_NO_INVOICE_POSTED", "sales", "return_no_invoice_post", "SUCCESS", ResourceType: "sale_return", ResourceId: result.Id.ToString(), Reason: result.Reason,
            After: AuditEvidence.Fields(("lineCount", result.Lines.Count), ("inventoryMovementCount", movementIds.Count), ("financialMovementCount", financialMovementIds.Count), ("refundAmountText", FormatMoney(refundAmount)), ("refundMethod", result.RefundMethod), ("customerId", request.CustomerId))));
        await db.SaveChangesAsync(cancellationToken);
        return MapReturn(result, financialMovementIds);
    }

    private static decimal ResolveRefund(ReturnLineRequest requested, decimal autoRefund, string productName)
    {
        var refundText = Clean(requested.RefundAmountText);
        if (requested.NoRefund)
        {
            if (refundText is not null) throw Validation("refundAmountText", "سطر بدون رد مالي لا يقبل قيمة رد.");
            return 0m;
        }
        if (refundText is null) return autoRefund;
        var refund = ParseMoney(refundText, "refundAmountText");
        if (decimal.GetBits(refund)[3] >> 16 > 2) throw Validation("refundAmountText", "قيمة الرد يجب أن تكون بدقة القرش (منزلتان عشريتان).");
        if (refund > autoRefund)
            throw new ApplicationConflictException($"قيمة الرد المطلوبة {FormatMoney(refund)} جنيه أكبر من صافي المدفوع فعليًا عن «{productName}» وهو {FormatMoney(autoRefund)} جنيه بعد الخصم.");
        return refund;
    }

    private static decimal RefundUnitPrice(decimal refund, ExactRational quantity)
    {
        var exact = ExactRational.FromDecimal(refund).Divide(quantity);
        return exact.TryToDecimal(out var value)
            ? decimal.Round(value, 4, MidpointRounding.AwayFromZero)
            : SalesMoneyMath.RoundToPiaster(exact.Multiply(ExactRational.FromDecimal(100m))) / 100m;
    }

    private static SaleTenderMethod? ResolveRefundMethod(CreateSalesReturnRequest request, SaleDocument sale, decimal refundAmount)
    {
        var refundMethod = request.RefundMethod;
        if (refundAmount == 0m)
        {
            if (refundMethod.HasValue || request.RefundAccountId.HasValue)
                throw new ApplicationConflictException("المرتجع بدون رد مالي لا يحتاج طريقة رد أو حساب رد.");
            return null;
        }
        if (refundMethod is SaleTenderMethod.Credit or SaleTenderMethod.CustomerCredit)
        {
            // Refunding into the customer's account is always allowed when a
            // customer is registered: CashFinancial reduces what he owes first
            // and any surplus becomes له credit instead of rejecting the return.
            if (!sale.CustomerId.HasValue)
                throw new ApplicationBlockedException("رد القيمة لحساب العميل يحتاج عميلًا مسجلًا على الفاتورة.", ["CUSTOMER-CREDIT-REQUIRED"]);
            return refundMethod;
        }
        var originalMethods = sale.Payments.Select(x => x.Method).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (!refundMethod.HasValue)
        {
            if (originalMethods.Count != 1 || !Enum.TryParse<SaleTenderMethod>(originalMethods[0], true, out var onlyMethod))
                throw new ApplicationBlockedException("الفاتورة فيها طرق دفع متعددة؛ حدد مسار رد معتمدًا صراحة.", ["REFUND-ROUTING-REQUIRED"]);
            refundMethod = onlyMethod;
        }
        if (!originalMethods.Contains(refundMethod.Value.ToString(), StringComparer.OrdinalIgnoreCase))
            throw new ApplicationBlockedException("طريقة الرد لا تطابق طرق الدفع المثبتة في الفاتورة.", ["REFUND-ROUTING-MISMATCH"]);
        if (originalMethods.Count > 1 && !request.RefundAccountId.HasValue)
            throw new ApplicationBlockedException("رد الفاتورة المختلطة يحتاج حساب رد محددًا.", ["REFUND-ACCOUNT-REQUIRED"]);
        return refundMethod;
    }
}
