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
using PharmaCore.Api.Modules.ProductsCatalog.Services;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.Sales.DTOs;
using PharmaCore.Api.Modules.Sales.Entities;
using PharmaCore.Api.Modules.Sales.Interfaces;
using PharmaCore.Api.Modules.SystemSettings.Interfaces;

namespace PharmaCore.Api.Modules.Sales.Services;

public sealed partial class SalesService(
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
        var sale = await db.SaleDocuments.AsNoTracking().Include(x => x.Lines).ThenInclude(x => x.StockAllocations).Include(x => x.Payments)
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
        var sale = await db.SaleDocuments.AsNoTracking().Include(x => x.Lines).ThenInclude(x => x.StockAllocations).Include(x => x.Payments).SingleOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);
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


    public async Task<PosAlternativesResponse> GetPosAlternativesAsync(Guid productId, Guid storeLocationId, CancellationToken cancellationToken = default)
    {
        Require("sales.pos.access");
        var store = await db.StoreLocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == storeLocationId, cancellationToken)
            ?? throw new ApplicationNotFoundException("المخزن غير موجود.");
        if (store.Lifecycle != StoreLocationLifecycle.Active || !store.IsPrimary)
            throw new ApplicationBlockedException("شاشة البيع تعمل على المخزن الأساسي للصيدلية فقط.", ["PRIMARY-STORE-REQUIRED"]);

        var source = await db.CatalogProducts.AsNoTracking().Include(x => x.ActiveIngredients)
            .SingleOrDefaultAsync(x => x.Id == productId, cancellationToken)
            ?? throw new ApplicationNotFoundException("الصنف غير موجود.");
        var sourceKeys = source.ActiveIngredients.Select(x => x.MatchKey).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var documented = source.AlternativeDataStatus == AlternativeDataStatus.Documented
            && !string.IsNullOrWhiteSpace(source.DosageFormCode)
            && AlternativeMatching.DosageForms.ContainsKey(source.DosageFormCode)
            && sourceKeys.Length > 0
            && sourceKeys.All(key => !key.EndsWith("|unknown-strength", StringComparison.Ordinal));
        if (!documented)
        {
            return new PosAlternativesResponse(source.Id, source.NameAr, "NOT_DOCUMENTED",
                "بيانات المادة والتركيز والشكل للصنف ده مش موثقة، فمش هنقترح بديل بالتخمين. وثّقها من بيانات الصنف الأول.",
                null, []);
        }

        var formName = AlternativeMatching.DosageForms[source.DosageFormCode!];
        var documentedMatch = string.Join(" + ", source.ActiveIngredients.OrderBy(x => x.IngredientName)
            .Select(x => $"{x.IngredientName} {x.StrengthText}".Trim())) + $" — {formName}";
        var candidateIngredientRows = await db.ProductActiveIngredients.AsNoTracking()
            .Where(x => sourceKeys.Contains(x.MatchKey) && x.CatalogProductId != source.Id)
            .Select(x => new { x.CatalogProductId, x.MatchKey })
            .ToListAsync(cancellationToken);
        var candidateIds = candidateIngredientRows.GroupBy(x => x.CatalogProductId)
            .Where(group => group.Select(x => x.MatchKey).Distinct(StringComparer.Ordinal).Count() == sourceKeys.Length)
            .Select(group => group.Key).ToArray();
        if (candidateIds.Length == 0)
            return new PosAlternativesResponse(source.Id, source.NameAr, "NO_MATCH",
                "مفيش صنف موثق بنفس المادة والتركيز والشكل حسب البيانات المسجلة.", documentedMatch, []);

        var candidates = await db.CatalogProducts.AsNoTracking().Include(x => x.ActiveIngredients)
            .Where(x => candidateIds.Contains(x.Id)
                && x.Lifecycle == ProductLifecycle.Active
                && x.AlternativeDataStatus == AlternativeDataStatus.Documented
                && x.DosageFormCode == source.DosageFormCode)
            .OrderBy(x => x.NameAr).ThenBy(x => x.Id).Take(100).ToListAsync(cancellationToken);
        candidates = candidates.Where(x =>
        {
            var keys = x.ActiveIngredients.Select(i => i.MatchKey).Distinct(StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal).ToArray();
            return keys.SequenceEqual(sourceKeys, StringComparer.Ordinal);
        }).ToList();
        if (candidates.Count == 0)
            return new PosAlternativesResponse(source.Id, source.NameAr, "NO_MATCH",
                "مفيش صنف موثق بنفس المادة والتركيز والشكل حسب البيانات المسجلة.", documentedMatch, []);

        var items = new List<PosAlternativeItemResponse>();
        foreach (var candidate in candidates)
        {
            var pos = (await SearchPosProductsAsync(new QueryPosProductsRequest
            {
                ProductId = candidate.Id,
                StoreLocationId = storeLocationId,
                Page = 1,
                PageSize = 1
            }, cancellationToken)).Items.SingleOrDefault();
            if (pos?.ApprovedPackaging is null || pos.Prices.Count == 0) continue;

            var nearestExpiry = pos.Stock.Positions?
                .Where(x => x.ExpiryDate.HasValue && x.StockStatus == InventoryStockStatus.Available)
                .Select(x => x.ExpiryDate!.Value).OrderBy(x => x).Cast<DateOnly?>().FirstOrDefault();
            var sellableUnits = new List<PosAlternativeUnitResponse>();
            foreach (var level in pos.ApprovedPackaging.Levels.Where(x => x.Sellable).OrderBy(x => x.LevelOrder))
            {
                var price = pos.Prices.FirstOrDefault(x => x.UnitDefinitionId == level.Unit.Id);
                if (price is null) continue;
                var sellable = await inventoryRead.GetSellableQuantityAsync(candidate.Id, storeLocationId, level.Unit.Id, cancellationToken);
                if (!sellable.IsKnown || string.IsNullOrWhiteSpace(sellable.QuantityText)) continue;
                var quantityText = sellable.QuantityText.Trim();
                var positive = quantityText.Contains('/')
                    ? quantityText.Split('/').Length == 2
                        && BigInteger.TryParse(quantityText.Split('/')[0], out var numerator) && numerator > 0
                    : ExactRational.TryParseDecimal(quantityText, out var parsed) && !parsed.IsZero && !parsed.IsNegative;
                if (!positive) continue;
                sellableUnits.Add(new PosAlternativeUnitResponse(level.Unit.Id, level.Unit.NameAr, price.Id,
                    price.PriceText, quantityText, nearestExpiry));
            }
            if (sellableUnits.Count == 0) continue;

            var differences = new List<string>();
            if (!string.Equals(source.NameAr, candidate.NameAr, StringComparison.OrdinalIgnoreCase))
                differences.Add("الاسم التجاري مختلف.");
            if (source.IsExpiryTracked != candidate.IsExpiryTracked)
                differences.Add(candidate.IsExpiryTracked ? "البديل بيتعامل بتاريخ صلاحية." : "البديل مش متسجل له تعامل بتاريخ صلاحية.");
            if (nearestExpiry is null && candidate.IsExpiryTracked)
                differences.Add("أقرب صلاحية مش ظاهرة في بيانات المخزون الحالية.");
            differences.Add("المطابقة على المادة والتركيز والشكل الموثقين فقط، ومش إثبات تكافؤ علاجي.");
            items.Add(new PosAlternativeItemResponse(pos,
                $"نفس المادة والتركيز والشكل حسب البيانات الموثقة: {documentedMatch}",
                differences, sellableUnits, nearestExpiry));
            if (items.Count >= 20) break;
        }

        items = items.OrderBy(x => x.NearestExpiryDate ?? DateOnly.MaxValue)
            .ThenBy(x => x.Product.Product.NameAr).ToList();
        return new PosAlternativesResponse(source.Id, source.NameAr,
            items.Count == 0 ? "NO_SELLABLE_MATCH" : "FOUND",
            items.Count == 0
                ? "في أصناف بنفس البيانات الموثقة، لكن مفيش منها رصيد قابل للبيع وسعر فعال دلوقتي."
                : "دي أصناف متاحة فعليًا وبنفس المادة والتركيز والشكل حسب البيانات الموثقة؛ راجع العميل قبل الاستبدال.",
            documentedMatch, items);
    }

    public async Task<PagedResult<SaleSummaryResponse>> QueryAsync(QuerySalesRequest request, CancellationToken cancellationToken = default)
    {
        Require("sales.receipt.reprint"); var p = request.ToPageRequest(); var query = db.SaleDocuments.AsNoTracking(); if (request.StoreLocationId.HasValue) query = query.Where(x => x.StoreLocationId == request.StoreLocationId.Value); if (!string.IsNullOrWhiteSpace(request.Search) && long.TryParse(request.Search.Trim(), out var number)) query = query.Where(x => x.DocumentNumber == number); var total = await query.CountAsync(cancellationToken); var items = await query.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id).Skip(p.Skip).Take(p.PageSize).Select(x => new SaleSummaryResponse(x.Id, x.DocumentNumber, x.StoreLocationId, x.CustomerId, x.Status, x.TotalText, x.CreatedAtUtc, x.Lines.Count)).ToListAsync(cancellationToken); return new PagedResult<SaleSummaryResponse>(items, p.Page, p.PageSize, total);
    }

    public async Task<SaleDetailResponse> GetAsync(Guid saleId, CancellationToken cancellationToken = default)
    {
        Require("sales.receipt.reprint"); var sale = await db.SaleDocuments.AsNoTracking().Include(x => x.Lines).ThenInclude(x => x.StockAllocations).Include(x => x.Payments).SingleOrDefaultAsync(x => x.Id == saleId, cancellationToken) ?? throw new ApplicationNotFoundException("فاتورة البيع غير موجودة."); return new SaleDetailResponse(await MapSaleAsync(sale, cancellationToken), sale.ReceiptSnapshotJson);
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
        var existing = await db.SaleDocuments.Include(x => x.Lines).ThenInclude(x => x.StockAllocations).Include(x => x.Payments).SingleOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken); if (existing is not null) { if (!string.Equals(existing.RequestFingerprint, fingerprint, StringComparison.Ordinal)) throw new ApplicationConflictException("مفتاح checkout مستخدم بطلب مختلف."); await MarkAttemptPostedAsync(key, existing.Id, cancellationToken); await tx.CommitAsync(cancellationToken); return await MapSaleAsync(existing, cancellationToken); }
        HeldSale? heldToComplete = null;
        if (request.HeldSaleId.HasValue)
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM held_sales WHERE id = {request.HeldSaleId.Value} FOR UPDATE", cancellationToken);
            heldToComplete = await db.HeldSales.SingleOrDefaultAsync(x => x.Id == request.HeldSaleId.Value, cancellationToken) ?? throw new ApplicationNotFoundException("الفاتورة المعلّقة غير موجودة.");
            if (heldToComplete.Status == HeldSaleStatus.Completed) throw new ApplicationConflictException("الفاتورة المعلّقة اكتملت بالفعل بفاتورة بيع أخرى.");
            if (heldToComplete.Status == HeldSaleStatus.Cancelled) throw new ApplicationConflictException("الفاتورة المعلّقة ملغاة ولا يمكن إكمالها.");
            if (heldToComplete.StoreLocationId != request.StoreLocationId) throw Validation("heldSaleId", "الفاتورة المعلّقة تخص مخزنًا مختلفًا.");
        }
        var store = await db.StoreLocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.StoreLocationId, cancellationToken) ?? throw new ApplicationNotFoundException("المخزن غير موجود."); if (store.Lifecycle != StoreLocationLifecycle.Active || !store.IsPrimary) throw new ApplicationBlockedException("شاشة البيع تعمل على المخزن الأساسي للصيدلية فقط.", ["PRIMARY-STORE-REQUIRED"]); if (request.CustomerId.HasValue && !await db.Customers.AsNoTracking().AnyAsync(x => x.Id == request.CustomerId.Value && x.IsActive, cancellationToken)) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["customerId"] = ["العميل غير موجود أو غير نشط."] });
        var documentNumber = await db.Database.SqlQueryRaw<long>("SELECT nextval('sales_document_number_seq') AS \"Value\"").SingleAsync(cancellationToken); var sale = new SaleDocument { Id = Guid.NewGuid(), DocumentNumber = documentNumber, StoreLocationId = request.StoreLocationId, CustomerId = request.CustomerId, Currency = "EGP", IdempotencyKey = key, RequestFingerprint = fingerprint, ActorUserId = user.UserId, CreatedAtUtc = clock.UtcNow, Notes = Clean(request.Notes), CashReceivedText = Clean(request.CashReceivedText), Status = SaleDocumentStatus.Failed, ReceiptSnapshotJson = "{}" };
        var productNames = await products.GetProductNamesAsync(request.Lines.Select(line => line.ProductId).Distinct().ToArray(), cancellationToken);
        var lineDrafts = new List<(CheckoutLineRequest Request, SaleLine Line, ExactRational Quantity)>(); decimal subtotal = 0m; var lineNumber = 1;
        foreach (var lineRequest in request.Lines)
        {
            if (!ExactRational.TryParseDecimal(lineRequest.QuantityText, out var quantity) || quantity.IsZero || quantity.IsNegative) throw Validation("quantityText", "كمية البيع يجب أن تكون موجبة ودقيقة.");
            var price = await ResolveLinePriceAsync(lineRequest.ProductId, lineRequest.UnitDefinitionId, lineRequest.PriceId, cancellationToken);
            var originalUnitPrice = price.DisplayUnitPrice;
            var unitPrice = originalUnitPrice;
            var overrideReason = Clean(lineRequest.PriceOverrideReason);
            if (lineRequest.PriceOverrideText is not null)
            {
                Require("sales.price.override");
                if (overrideReason is null) throw Validation("priceOverrideReason", "سبب تغيير سعر البيع مطلوب.");
                unitPrice = ParseMoney(lineRequest.PriceOverrideText, "priceOverrideText");
            }
            else if (overrideReason is not null) throw Validation("priceOverrideText", "قيمة سعر البيع مطلوبة مع سبب التغيير.");
            // Owner rounding rule: exact internally, payable line total to the nearest piaster.
            var exactUnitPrice = lineRequest.PriceOverrideText is not null ? ExactRational.FromDecimal(unitPrice) : price.ExactUnitPrice;
            var lineTotal = SalesMoneyMath.RoundToPiaster(quantity.Multiply(exactUnitPrice));
            Guid stockId; if (lineRequest.StockIdentityId.HasValue) stockId = lineRequest.StockIdentityId.Value; else stockId = await PlaceholderStockIdentityAsync(lineRequest.ProductId, request.StoreLocationId, lineRequest.UnitDefinitionId, cancellationToken);
            if (!productNames.TryGetValue(lineRequest.ProductId, out var productName)) throw new ApplicationNotFoundException("الصنف غير موجود.");
            var line = new SaleLine { Id = Guid.NewGuid(), SaleDocumentId = sale.Id, LineNumber = lineNumber++, CatalogProductId = lineRequest.ProductId, UnitDefinitionId = lineRequest.UnitDefinitionId, StockIdentityId = stockId, PriceId = price.PriceId, ProductNameArSnapshot = productName, UnitNameArSnapshot = price.UnitNameAr, QuantityText = lineRequest.QuantityText.Trim(), ExactQuantityNumerator = quantity.Numerator.ToString(CultureInfo.InvariantCulture), ExactQuantityDenominator = quantity.Denominator.ToString(CultureInfo.InvariantCulture), UnitPrice = unitPrice, UnitPriceText = FormatMoney(unitPrice), OriginalUnitPrice = originalUnitPrice, OriginalUnitPriceText = FormatMoney(originalUnitPrice), GrossAmount = lineTotal, GrossAmountText = FormatMoney(lineTotal), LineDiscountAmount = 0m, LineDiscountAmountText = "0", AllocatedInvoiceDiscountAmount = 0m, AllocatedInvoiceDiscountAmountText = "0", LineTotal = lineTotal, LineTotalText = FormatMoney(lineTotal), DiscountReason = Clean(lineRequest.DiscountReason), PriceOverrideReason = overrideReason, IsPriceOverride = lineRequest.PriceOverrideText is not null, PackagingDefinitionId = price.PackagingDefinitionId, PackagingVersionNumber = price.PackagingVersionNumber, SaleDocument = sale };
            sale.Lines.Add(line); lineDrafts.Add((lineRequest, line, quantity)); subtotal += lineTotal;
        }
        var (maxDiscountPercent, maxDiscountAmount) = await DiscountLimitsAsync(cancellationToken);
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
            var reason = Clean(draft.Request.DiscountReason);
            var discount = CalculateDiscount(draft.Line.GrossAmount, kind.Value, draft.Request.DiscountValueText, "discountValueText");
            if (SalesMoneyMath.SingleDiscountLimitViolation(kind.Value, ParseMoney(draft.Request.DiscountValueText, "discountValueText"), discount, draft.Line.GrossAmount, maxDiscountPercent, maxDiscountAmount) is { } lineViolation) throw Validation("discountValueText", lineViolation);
            draft.Line.LineDiscountAmount = discount; draft.Line.LineDiscountAmountText = FormatMoney(discount); draft.Line.DiscountReason = reason;
            draft.Line.LineTotal = draft.Line.GrossAmount - discount; draft.Line.LineTotalText = FormatMoney(draft.Line.LineTotal); lineDiscounts += discount;
        }
        var invoiceDiscount = 0m;
        if (request.InvoiceDiscountKind.HasValue)
        {
            Require("sales.discount.standard");
            sale.InvoiceDiscountReason = Clean(request.InvoiceDiscountReason);
            invoiceDiscount = CalculateDiscount(subtotal - lineDiscounts, request.InvoiceDiscountKind.Value, request.InvoiceDiscountValueText, "invoiceDiscountValueText");
            if (SalesMoneyMath.SingleDiscountLimitViolation(request.InvoiceDiscountKind.Value, ParseMoney(request.InvoiceDiscountValueText, "invoiceDiscountValueText"), invoiceDiscount, subtotal - lineDiscounts, maxDiscountPercent, maxDiscountAmount) is { } invoiceViolation) throw Validation("invoiceDiscountValueText", invoiceViolation);
            AllocateInvoiceDiscount(sale.Lines.OrderBy(x => x.LineNumber).ToList(), invoiceDiscount, subtotal - lineDiscounts);
        }
        else if (request.InvoiceDiscountValueText is not null || request.InvoiceDiscountReason is not null) throw Validation("invoiceDiscountKind", "حدد نوع خصم الفاتورة قبل إدخال قيمته.");
        if (SalesMoneyMath.DiscountLimitViolation(subtotal, lineDiscounts + invoiceDiscount, maxDiscountPercent, maxDiscountAmount) is { } combinedViolation) throw Validation("discount", combinedViolation);
        var charges = ParseAdditionalCharges(request.AdditionalCharges);
        var chargeTotal = charges.Sum(x => x.Amount);
        var total = subtotal - lineDiscounts - invoiceDiscount + chargeTotal;
        if (total <= 0m) throw Validation("total", "إجمالي الفاتورة بعد الخصم والخدمات الإضافية غير صالح.");
        sale.Subtotal = subtotal; sale.SubtotalText = FormatMoney(subtotal); sale.LineDiscountTotal = lineDiscounts; sale.LineDiscountTotalText = FormatMoney(lineDiscounts); sale.InvoiceDiscountAmount = invoiceDiscount; sale.InvoiceDiscountAmountText = FormatMoney(invoiceDiscount); sale.AdditionalChargeTotal = chargeTotal; sale.AdditionalChargeTotalText = FormatMoney(chargeTotal); sale.AdditionalChargesJson = JsonSerializer.Serialize(charges.Select(x => new { description = x.Description, amountText = FormatMoney(x.Amount) }), new JsonSerializerOptions(JsonSerializerDefaults.Web)); sale.Total = total; sale.TotalText = FormatMoney(total);
        // One allocation with an empty amount means "the whole server-calculated
        // total" (held-sale completion and credit-default POS flows).
        var settlementAllocations = request.Allocations.Count == 0
            ? new List<SaleSettlementAllocation> { new(SaleTenderMethod.CashDrawer, sale.TotalText) }
            : request.Allocations.Select(a => string.IsNullOrWhiteSpace(a.AmountText) ? a with { AmountText = sale.TotalText } : a).ToList(); for (var paymentIndex = 0; paymentIndex < settlementAllocations.Count; paymentIndex++) { var allocation = settlementAllocations[paymentIndex]; sale.Payments.Add(new SalePaymentAllocation { Id = Guid.NewGuid(), SaleDocumentId = sale.Id, AllocationIndex = paymentIndex, Method = allocation.Method.ToString(), Amount = ParseMoney(allocation.AmountText, "amountText"), AmountText = allocation.AmountText.Trim(), AccountId = allocation.AccountId, OperatorReference = Clean(allocation.OperatorReference), SaleDocument = sale }); }
        // Sale lines reference stock identities. Lock those rows before inserting
        // the FK references so concurrent checkouts do not first hold KEY SHARE
        // locks and then deadlock while upgrading them to FOR UPDATE.
        await inventory.LockSaleStockIdentitiesAsync(lineDrafts.Select(draft => draft.Line.StockIdentityId).ToArray(), cancellationToken);
        db.SaleDocuments.Add(sale); await db.SaveChangesAsync(cancellationToken);
        var fefoRequests = lineDrafts.Select(draft => new InventoryFefoSalePostingRequest(draft.Line.CatalogProductId, sale.StoreLocationId, draft.Line.UnitDefinitionId, draft.Line.QuantityText, draft.Line.PackagingDefinitionId, draft.Line.PackagingVersionNumber, sale.Id, draft.Line.Id, 1, $"sale:{sale.Id:N}:line:{draft.Line.Id:N}", $"ترحيل بيع فاتورة {sale.DocumentNumber}", draft.Request.StockIdentityId)).ToList();
        var fefoResults = await inventory.PostFefoSalesAsync(fefoRequests, cancellationToken);
        var movements = new List<Guid>();
        for (var index = 0; index < fefoResults.Count; index++)
        {
            var draftLine = lineDrafts[index].Line;
            var allocations = fefoResults[index].Allocations;
            if (allocations.Count == 0) throw new ApplicationDataIntegrityException("ترحيل المخزون لم يرجع أي توزيع لتشغيلة البيع.");
            draftLine.StockIdentityId = allocations[0].StockIdentityId;
            draftLine.InventoryMovementId = allocations[0].MovementId;
            var allocationCosts = allocations.Select(a => a.CostAmountText is null ? (decimal?)null : ParseCostAmount(a.CostAmountText, "costAmountText")).ToList();
            draftLine.CostAmount = allocationCosts.All(x => x.HasValue) ? allocationCosts.Sum(x => x!.Value) : null;
            draftLine.CostStatus = allocations.All(a => a.CostStatus is InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero)
                ? (allocations.All(a => a.CostStatus == InventoryCostStatus.VerifiedZero) ? InventoryCostStatus.VerifiedZero : InventoryCostStatus.Verified)
                : allocations.Any(a => a.CostStatus == InventoryCostStatus.Partial) ? InventoryCostStatus.Partial
                : allocations.Any(a => a.CostStatus == InventoryCostStatus.Unavailable) ? InventoryCostStatus.Unavailable : InventoryCostStatus.Unknown;
            foreach (var slice in allocations)
            {
                var allocation = new SaleLineStockAllocation { Id = Guid.NewGuid(), SaleLineId = draftLine.Id, StockIdentityId = slice.StockIdentityId, InventoryMovementId = slice.MovementId, QuantityText = slice.QuantityText, ExactQuantityNumerator = slice.ExactQuantityNumerator, ExactQuantityDenominator = slice.ExactQuantityDenominator, ExpiryDateText = slice.ExpiryDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), BatchReference = slice.BatchReference, CostAmount = slice.CostAmountText is null ? null : ParseCostAmount(slice.CostAmountText, "costAmountText"), CreatedAtUtc = clock.UtcNow, SaleLine = draftLine };
                draftLine.StockAllocations.Add(allocation);
                db.SaleLineStockAllocations.Add(allocation);
                movements.Add(slice.MovementId);
            }
        }
        var settlement = await cash.PostSaleSettlementAsync(new SaleSettlementRequest(sale.Id, sale.StoreLocationId, sale.CustomerId, sale.TotalText, settlementAllocations, key, request.CashReceivedText), cancellationToken); sale.CashChangeText = settlement.ChangeText;
        if (settlement.FeeAllocations is { } feeAllocations)
        {
            foreach (var (payment, index) in sale.Payments.OrderBy(x => x.AllocationIndex).Select((payment, index) => (payment, index)))
            {
                if (index >= feeAllocations.Count) break;
                var snapshot = feeAllocations[index]; payment.FeeAmountText = snapshot.FeeAmountText; payment.FeeAmount = ParseNonNegativeMoney(snapshot.FeeAmountText, "feeAmountText"); payment.CustomerFeeAmountText = snapshot.CustomerFeeAmountText; payment.CustomerFeeAmount = ParseNonNegativeMoney(snapshot.CustomerFeeAmountText, "customerFeeAmountText"); payment.PharmacyFeeAmountText = snapshot.PharmacyFeeAmountText; payment.PharmacyFeeAmount = ParseNonNegativeMoney(snapshot.PharmacyFeeAmountText, "pharmacyFeeAmountText"); payment.FeePolicySnapshot = snapshot.FeePolicySnapshot; payment.FeeOverrideReason = Clean(snapshot.FeeOverrideReason);
            }
        }
        var template = await receiptTemplate.ReadAsync(cancellationToken); sale.ReceiptSnapshotJson = BuildReceiptSnapshotJson(sale, template, charges); sale.Status = SaleDocumentStatus.Posted; sale.PostedAtUtc = clock.UtcNow;
        if (heldToComplete is not null)
        {
            heldToComplete.Status = HeldSaleStatus.Completed; heldToComplete.CompletedSaleDocumentId = sale.Id; heldToComplete.CompletedAtUtc = clock.UtcNow; heldToComplete.UpdatedAtUtc = clock.UtcNow; heldToComplete.UpdatedByUserId = user.UserId!.Value;
            audit.Record(new AuditEventData("SALE_HELD_COMPLETED", "sales", "held_complete", "SUCCESS", ResourceType: "held_sale", ResourceId: heldToComplete.Id.ToString(), SourceReference: $"sales:{sale.DocumentNumber}", After: AuditEvidence.Fields(("saleDocumentId", sale.Id), ("documentNumber", sale.DocumentNumber), ("totalText", sale.TotalText))));
        } audit.Record(new AuditEventData("SALE_CHECKOUT_POSTED", "sales", "checkout", "SUCCESS", ResourceType: "sale_document", ResourceId: sale.Id.ToString(), SourceReference: $"sales:{sale.DocumentNumber}", After: AuditEvidence.Fields(("documentNumber", sale.DocumentNumber), ("totalText", sale.TotalText), ("lineCount", sale.Lines.Count), ("discountTotalText", FormatMoney(sale.LineDiscountTotal + sale.InvoiceDiscountAmount)), ("additionalChargeTotalText", sale.AdditionalChargeTotalText), ("heldSaleId", request.HeldSaleId), ("priceOverrideCount", sale.Lines.Count(x => x.IsPriceOverride)), ("inventoryMovementCount", movements.Count), ("financialMovementCount", settlement.MovementIds.Count)))); await db.SaveChangesAsync(cancellationToken); await MarkAttemptPostedAsync(key, sale.Id, cancellationToken); await tx.CommitAsync(cancellationToken); return await MapSaleAsync(sale, cancellationToken);
    }


    /// <summary>
    /// Temporary FK target for the sale line before FEFO posting chooses the
    /// real earliest-expiry slices; the line is updated to the first FEFO
    /// slice in the same transaction and never commits with the placeholder
    /// when allocation succeeds. Unlike the old single-identity resolver this
    /// does not block multi-batch products.
    /// </summary>
    private async Task<Guid> PlaceholderStockIdentityAsync(Guid productId, Guid storeLocationId, Guid unitDefinitionId, CancellationToken cancellationToken)
    {
        var id = await db.StockIdentities.AsNoTracking()
            .Where(x => x.CatalogProductId == productId && x.StoreLocationId == storeLocationId)
            .OrderByDescending(x => x.UnitDefinitionId == unitDefinitionId)
            .ThenBy(x => x.ExpiryDate)
            .Select(x => (Guid?)x.Id).FirstOrDefaultAsync(cancellationToken);
        return id ?? throw new ApplicationConflictException("لا يوجد مخزون مسجل لهذا الصنف في المخزن الأساسي للصيدلية.");
    }

    private sealed record ResolvedLinePrice(Guid PriceId, string UnitNameAr, decimal DisplayUnitPrice, ExactRational ExactUnitPrice, Guid PackagingDefinitionId, int PackagingVersionNumber);

    /// <summary>
    /// Approved price for the requested unit; when a smaller unit has no manual
    /// fixed price, derive it exactly from the full/reference unit price and the
    /// packaging composition (box 100 / 3 strips). A manual smaller-unit price
    /// in ProductsCatalog always wins because it is returned first.
    /// </summary>
    private async Task<ResolvedLinePrice> ResolveLinePriceAsync(Guid productId, Guid unitDefinitionId, Guid? priceId, CancellationToken cancellationToken)
    {
        try
        {
            var price = await products.GetApprovedPriceAsync(productId, unitDefinitionId, priceId, cancellationToken);
            if (!decimal.TryParse(price.PriceText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var unitPrice)) throw new ApplicationDataIntegrityException("سعر الصنف المعتمد غير صالح.");
            return new ResolvedLinePrice(price.PriceId, price.UnitNameAr, unitPrice, ExactRational.FromDecimal(unitPrice), price.PackagingDefinitionId, price.PackagingVersionNumber);
        }
        catch (ApplicationBlockedException ex) when (!priceId.HasValue && ex.DecisionCodes.Contains("PRODUCT-PRICE-MISSING"))
        {
            var snapshot = await packagingReader.GetApprovedSnapshotAsync(productId, cancellationToken)
                ?? throw new ApplicationBlockedException("لا يوجد تعريف عبوة معتمد لهذا الصنف.", ["PRODUCT-PACKAGING-APPROVAL"]);
            var level = snapshot.Levels.SingleOrDefault(x => x.Unit.Id == unitDefinitionId && x.Sellable)
                ?? throw Validation("unitDefinitionId", "الوحدة ليست وحدة بيع معتمدة للصنف.");
            var reference = snapshot.Levels.OrderBy(x => x.LevelOrder).First();
            if (reference.Unit.Id == unitDefinitionId) throw;
            if (!ExactRational.TryParseDecimal(level.UnitsPerReferenceUnit, out var factor) || factor.IsZero || factor.IsNegative)
                throw new ApplicationDataIntegrityException("تركيبة عبوة الصنف غير صالحة لحساب سعر الوحدة الأصغر.");
            var referencePrice = await products.GetApprovedPriceAsync(productId, reference.Unit.Id, null, cancellationToken);
            if (!decimal.TryParse(referencePrice.PriceText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var referenceAmount))
                throw new ApplicationDataIntegrityException("سعر الوحدة الكاملة المعتمد غير صالح.");
            var exact = ExactRational.FromDecimal(referenceAmount).Divide(factor);
            return new ResolvedLinePrice(referencePrice.PriceId, level.Unit.NameAr, SalesMoneyMath.DerivedUnitPriceDisplay(referenceAmount, factor), exact, snapshot.DefinitionId, snapshot.VersionNumber);
        }
    }

    private async Task<(decimal? MaxPercent, decimal? MaxAmount)> DiscountLimitsAsync(CancellationToken cancellationToken)
    {
        // «خصم استثنائي» is the explicit escape hatch; everyone else is bound by
        // the per-user limits Ahmed sets on the user profile.
        if (user.HasPermission("sales.discount.privileged") || user.UserId is null) return (null, null);
        var limits = await db.UserAccounts.AsNoTracking().Where(x => x.Id == user.UserId.Value)
            .Select(x => new { x.MaxSalesDiscountPercent, x.MaxSalesDiscountAmount }).SingleOrDefaultAsync(cancellationToken);
        return (limits?.MaxSalesDiscountPercent, limits?.MaxSalesDiscountAmount);
    }

    private sealed record ParsedCharge(string Description, decimal Amount);

    private static List<ParsedCharge> ParseAdditionalCharges(IReadOnlyList<AdditionalChargeRequest>? charges)
    {
        var result = new List<ParsedCharge>();
        foreach (var charge in charges ?? [])
        {
            var description = Clean(charge.Description) ?? throw Validation("additionalCharges.description", "وصف الخدمة الإضافية مطلوب (مثل: حقنة).");
            if (description.Length > 200) throw Validation("additionalCharges.description", "وصف الخدمة الإضافية طويل جدًا.");
            var amount = ParseMoney(charge.AmountText, "additionalCharges.amountText");
            if (decimal.GetBits(amount)[3] >> 16 > 2) throw Validation("additionalCharges.amountText", "مبلغ الخدمة الإضافية يجب أن يكون بدقة القرش (منزلتان عشريتان).");
            result.Add(new ParsedCharge(description, amount));
        }
        if (result.Count > 20) throw Validation("additionalCharges", "الخدمات الإضافية على الفاتورة بحد أقصى 20 خدمة.");
        return result;
    }

    private static List<AdditionalChargeResponse> ParseChargesJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Array) return [];
            return document.RootElement.EnumerateArray().Select(item => new AdditionalChargeResponse(
                item.TryGetProperty("description", out var d) ? d.GetString() ?? string.Empty : string.Empty,
                item.TryGetProperty("amountText", out var a) ? a.GetString() ?? "0" : "0")).ToList();
        }
        catch (JsonException) { return []; }
    }

    /// <summary>
    /// Receipt snapshot with every historical naming alias the frontend reads
    /// (pharmacyName / receiptPharmacyName / pharmacyNameAr) plus the print
    /// switch and additional charges frozen at posting time.
    /// </summary>
    private static string BuildReceiptSnapshotJson(SaleDocument sale, PharmaCore.Api.Modules.SystemSettings.DTOs.ReceiptTemplateSnapshot? template, IReadOnlyList<ParsedCharge> charges)
        => JsonSerializer.Serialize(new
        {
            available = template is not null,
            pharmacyName = template?.PharmacyName,
            receiptPharmacyName = template?.PharmacyName,
            pharmacyNameAr = template?.PharmacyName,
            pharmacyPhone = template?.PharmacyPhone,
            receiptPharmacyPhone = template?.PharmacyPhone,
            headerText = template?.HeaderText,
            footerText = template?.FooterText,
            copiesPerTransaction = template?.CopiesPerTransaction ?? 1,
            printSalesInvoices = template?.PrintSalesInvoices ?? false,
            capturedAtUtc = template?.CapturedAtUtc,
            documentNumber = sale.DocumentNumber,
            subtotalText = sale.SubtotalText,
            lineDiscountTotalText = sale.LineDiscountTotalText,
            invoiceDiscountAmountText = sale.InvoiceDiscountAmountText,
            additionalCharges = charges.Select(x => new { description = x.Description, amountText = FormatMoney(x.Amount) }),
            additionalChargeTotalText = sale.AdditionalChargeTotalText,
            totalText = sale.TotalText,
            currency = sale.Currency,
        }, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    private static bool? ReadPrintSalesInvoices(string? snapshotJson)
    {
        if (string.IsNullOrWhiteSpace(snapshotJson)) return null;
        try
        {
            using var document = JsonDocument.Parse(snapshotJson);
            return document.RootElement.TryGetProperty("printSalesInvoices", out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
                ? value.GetBoolean() : null;
        }
        catch (JsonException) { return null; }
    }

    private bool CanSeeProfit => user.HasPermission("reports.cost.view");

    private async Task<SaleCheckoutResponse> MapSaleAsync(SaleDocument sale, CancellationToken cancellationToken)
    {
        var financial = await cash.GetSaleSettlementAsync(sale.Id, cancellationToken);
        var allocations = sale.Payments.OrderBy(x => x.AllocationIndex).Select(x => new SaleSettlementAllocation(Enum.TryParse<SaleTenderMethod>(x.Method, out var method) ? method : throw new ApplicationDataIntegrityException("طريقة دفع محفوظة غير معروفة."), x.AmountText, x.AccountId, x.OperatorReference, null, x.FeeOverrideReason, false, x.FeeAmountText, x.CustomerFeeAmountText, x.PharmacyFeeAmountText, x.FeePolicySnapshot)).ToList();
        var seeProfit = CanSeeProfit;
        var lines = sale.Lines.OrderBy(x => x.LineNumber).Select(x => new SaleLineResponse(
            x.Id, x.LineNumber, x.CatalogProductId, x.ProductNameArSnapshot, x.UnitDefinitionId, x.UnitNameArSnapshot, x.StockIdentityId,
            x.QuantityText, x.ExactQuantityNumerator, x.ExactQuantityDenominator, x.UnitPriceText, x.LineTotalText,
            x.PackagingDefinitionId, x.PackagingVersionNumber, x.InventoryMovementId, x.OriginalUnitPriceText, x.GrossAmountText,
            x.LineDiscountAmountText, x.AllocatedInvoiceDiscountAmountText, x.DiscountReason, x.IsPriceOverride, x.PriceOverrideReason,
            seeProfit && x.CostAmount.HasValue ? FormatMoney(x.CostAmount.Value) : null,
            seeProfit && x.CostAmount.HasValue && x.CostStatus is InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero ? FormatMoney(x.LineTotal - x.CostAmount.Value) : null,
            x.StockAllocations.OrderBy(a => a.CreatedAtUtc).Select(a => new SaleLineStockAllocationResponse(a.Id, a.StockIdentityId, a.InventoryMovementId, a.QuantityText, a.ExpiryDateText, a.BatchReference, seeProfit && a.CostAmount.HasValue ? FormatMoney(a.CostAmount.Value) : null)).ToList())).ToList();
        var allCostsKnown = sale.Lines.Count > 0 && sale.Lines.All(x => x.CostAmount.HasValue && x.CostStatus is InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero);
        var costTotal = seeProfit && allCostsKnown ? sale.Lines.Sum(x => x.CostAmount!.Value) : (decimal?)null;
        // Invoice profit = payable total (goods net + service charges) - known line costs.
        var profitTotal = costTotal.HasValue ? sale.Total - costTotal.Value : (decimal?)null;
        var heldSaleId = await db.HeldSales.AsNoTracking().Where(x => x.CompletedSaleDocumentId == sale.Id).Select(x => (Guid?)x.Id).SingleOrDefaultAsync(cancellationToken);
        return new SaleCheckoutResponse(sale.Id, sale.DocumentNumber, sale.StoreLocationId, sale.CustomerId, sale.Status, sale.TotalText, sale.Currency, lines, allocations, financial.MovementIds, financial.ReceivableId, sale.Status == SaleDocumentStatus.Posted ? "POSTED" : "FAILED", financial.FinancialStatus, sale.CashChangeText, sale.ReceiptSnapshotJson, sale.ReceiptSnapshotJson != "{}", sale.IdempotencyKey, sale.PostedAtUtc ?? sale.CreatedAtUtc, sale.SubtotalText, sale.LineDiscountTotalText, sale.InvoiceDiscountAmountText, sale.InvoiceDiscountReason,
            ParseChargesJson(sale.AdditionalChargesJson), sale.AdditionalChargeTotalText, ReadPrintSalesInvoices(sale.ReceiptSnapshotJson),
            costTotal.HasValue ? FormatMoney(costTotal.Value) : null, profitTotal.HasValue ? FormatMoney(profitTotal.Value) : null, heldSaleId);
    }

    private static SalesReturnResponse MapReturn(SaleReturn value, IReadOnlyList<Guid>? financialMovementIds = null)
        => new(value.Id, value.DocumentNumber, value.OriginalSaleId, value.Status,
            value.Lines.Where(x => x.InventoryMovementId.HasValue).Select(x => x.InventoryMovementId!.Value).Distinct().ToList(),
            financialMovementIds ?? value.Lines.Where(x => x.FinancialMovementId.HasValue).Select(x => x.FinancialMovementId!.Value).Distinct().ToList(),
            value.CreatedAtUtc, value.CustomerId, value.StoreLocationId, value.RefundMethod, FormatMoney(value.TotalRefundAmount),
            value.Lines.Select(x => new SalesReturnLineResponse(x.Id, x.OriginalSaleLineId, x.CatalogProductId, x.UnitDefinitionId, x.StockIdentityId, x.QuantityText, x.Disposition, x.RefundAmountText, x.RefundUnitPrice.HasValue ? FormatMoney(x.RefundUnitPrice.Value) : null, x.NoRefund, x.InventoryMovementId)).ToList());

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
            if (decimal.GetBits(value)[3] >> 16 > 2) throw Validation(field, "قيمة الخصم بالجنيه يجب أن تكون بدقة القرش (منزلتان عشريتان) من غير كسور قرش.");
            if (value > baseAmount) throw new ApplicationConflictException("قيمة الخصم أكبر من قيمة البيع قبل الخصم.");
            return value;
        }
        if (value > 100m) throw Validation(field, "نسبة الخصم يجب ألا تتجاوز 100٪.");
        var amount = SalesMoneyMath.RoundToPiaster(baseAmount * value / 100m);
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
                : decimal.Floor(discount * line.LineTotal / eligibleBase * 100m) / 100m;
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
