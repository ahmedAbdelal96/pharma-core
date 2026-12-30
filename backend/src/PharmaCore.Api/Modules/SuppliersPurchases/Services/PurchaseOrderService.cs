using System.Data;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Inventory.Interfaces;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Interfaces;
using PharmaCore.Api.Modules.SuppliersPurchases.DTOs;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Interfaces;

namespace PharmaCore.Api.Modules.SuppliersPurchases.Services;

public sealed class PurchaseOrderService(
    PharmaCoreDbContext db,
    IInventoryShortageService shortageService,
    IProductPackagingReader packagingReader,
    IServiceScopeFactory scopeFactory,
    ICurrentUserContext currentUser,
    IAuditService audit,
    IClock clock,
    IPharmacyCalendar calendar) : IPurchaseOrderService
{
    public async Task<PurchaseOrderSuggestionsResponse> SuggestionsAsync(Guid? storeId, CancellationToken cancellationToken = default)
    {
        Require("inventory.shortage.view");
        Require("purchases.create");
        var shortages = await shortageService.QueryShortageSuggestionsAsync(storeId, cancellationToken);
        var productIds = shortages.Select(x => x.ProductId).Distinct().ToArray();
        var snapshots = await packagingReader.GetApprovedSnapshotsAsync(productIds, cancellationToken);
        var associations = productIds.Length == 0 ? [] : await db.SupplierProductAssociations.AsNoTracking()
            .Where(x => productIds.Contains(x.CatalogProductId) && x.IsActive)
            .ToListAsync(cancellationToken);
        var supplierIds = associations.Select(x => x.SupplierId).Distinct().ToArray();
        var suppliers = supplierIds.Length == 0 ? new Dictionary<Guid, Supplier>() : await db.Suppliers.AsNoTracking()
            .Where(x => supplierIds.Contains(x.Id) && x.Lifecycle == SupplierLifecycle.Active)
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        var openLines = await db.PurchaseOrderLines.AsNoTracking().Include(x => x.Allocations).Include(x => x.PurchaseOrder)
            .Where(x => productIds.Contains(x.CatalogProductId)
                && (x.PurchaseOrder.Status == PurchaseOrderStatus.Draft || x.PurchaseOrder.Status == PurchaseOrderStatus.Open
                    || x.PurchaseOrder.Status == PurchaseOrderStatus.PartiallyReceived))
            .ToListAsync(cancellationToken);

        var items = new List<PurchaseOrderSuggestionItem>();
        foreach (var shortage in shortages)
        {
            snapshots.TryGetValue(shortage.ProductId, out var snapshot);
            var sourceLevel = snapshot?.Levels.SingleOrDefault(x => x.Unit.Id == shortage.UnitDefinitionId);
            var orderLevel = snapshot?.Levels.OrderBy(x => x.LevelOrder).FirstOrDefault(x => x.Purchasable);
            if (snapshot is null || sourceLevel is null || orderLevel is null) continue;
            var suggestedSourceText = shortage.Kind == "Automatic"
                ? shortage.SuggestedQuantityText
                : shortage.RemainingQuantityText ?? shortage.RequestedQuantityText;
            if (!TryParseQuantity(suggestedSourceText, out var suggestedSource) || suggestedSource.IsZero) continue;
            var sourceFactor = ParseFactor(sourceLevel.UnitsPerReferenceUnit);
            var orderFactor = ParseFactor(orderLevel.UnitsPerReferenceUnit);
            var suggestedOrder = PackagingQuantityConverter.Convert(suggestedSource, sourceFactor, orderFactor);

            var coverage = ExactRational.Zero;
            foreach (var line in openLines.Where(x =>
                (shortage.Kind == "Manual" && x.InventoryShortageId == shortage.Id)
                || (shortage.Kind == "Automatic" && x.ProductStoreMinimumStockId == shortage.Id)))
            {
                var remaining = Remaining(line);
                var lineLevel = snapshot.Levels.SingleOrDefault(x => x.Unit.Id == line.UnitDefinitionId);
                if (lineLevel is null || remaining.IsZero || remaining.IsNegative) continue;
                coverage = coverage.Add(PackagingQuantityConverter.Convert(remaining, ParseFactor(lineLevel.UnitsPerReferenceUnit), sourceFactor));
            }

            var candidates = associations.Where(x => x.CatalogProductId == shortage.ProductId && suppliers.ContainsKey(x.SupplierId))
                .Select(x => new
                {
                    Association = x,
                    IsPreferred = shortage.PreferredSupplierId == x.SupplierId
                })
                .OrderByDescending(x => x.IsPreferred)
                .ThenByDescending(x => x.Association.LastDiscountPercent ?? -1m)
                .ThenByDescending(x => x.Association.LastTermsAtUtc)
                .ThenBy(x => suppliers[x.Association.SupplierId].NameAr, StringComparer.Ordinal)
                .ToList();
            var suggestedSupplierId = candidates.FirstOrDefault()?.Association.SupplierId;
            items.Add(new PurchaseOrderSuggestionItem(
                shortage.Kind,
                shortage.Kind == "Manual" ? shortage.Id : null,
                shortage.Kind == "Automatic" ? shortage.Id : null,
                shortage.ProductId, shortage.ProductNameAr, shortage.StoreId, shortage.StoreNameAr,
                shortage.UnitDefinitionId, shortage.UnitNameAr, shortage.SellableQuantityText,
                Format(suggestedSource), orderLevel.Unit.Id, orderLevel.Unit.NameAr, Format(suggestedOrder),
                Format(coverage), suggestedSupplierId,
                candidates.Select(x => new PurchaseOrderSupplierCandidate(
                    x.Association.SupplierId, suppliers[x.Association.SupplierId].NameAr, x.Association.SupplierProductCode,
                    Text(x.Association.LastPublicPrice), Text(x.Association.LastDiscountPercent), Text(x.Association.LastBuyPrice),
                    x.Association.LastTermsAtUtc, x.IsPreferred, x.Association.SupplierId == suggestedSupplierId)).ToList(),
                shortage.Notes));
        }
        return new PurchaseOrderSuggestionsResponse(items, clock.UtcNow);
    }

    public async Task<IReadOnlyList<PurchaseOrderResponse>> CreateAsync(CreatePurchaseOrdersRequest request, CancellationToken cancellationToken = default)
    {
        Require("purchases.create");
        var key = Clean(request.IdempotencyKey) ?? throw Validation("idempotencyKey", "مفتاح إنشاء الطلبية مطلوب.");
        if (request.Groups.Count is < 1 or > 50) throw Validation("groups", "اعمل طلبية لمورد واحد على الأقل.");
        if (request.Groups.Any(group => group.Lines.GroupBy(line => new { line.CatalogProductId, line.UnitDefinitionId, line.ShortageId, line.MinimumStockId }).Any(x => x.Count() > 1)))
            throw Validation("lines", "نفس صنف الطلبية مكرر في نفس المورد؛ اجمع الكمية في سطر واحد.");
        if (request.Groups.GroupBy(x => new { x.SupplierId, x.StoreLocationId }).Any(x => x.Count() > 1))
            throw Validation("groups", "اجمع أصناف نفس المورد والمخزن في طلبية واحدة.");
        if (request.ForceDuplicate && string.IsNullOrWhiteSpace(request.ForceDuplicateReason))
            throw Validation("forceDuplicateReason", "اكتب سبب طلب كمية موجودة بالفعل على طلبية مفتوحة.");
        var fingerprint = Fingerprint(request);

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await AdvisoryLockAsync($"purchase-orders-create:{key}", cancellationToken);
        var derivedKeys = request.Groups.Select(group => DerivedKey(key, group)).ToArray();
        var existing = await db.PurchaseOrders.AsNoTracking().Where(x => derivedKeys.Contains(x.IdempotencyKey)).ToListAsync(cancellationToken);
        if (existing.Count > 0)
        {
            if (existing.Count != request.Groups.Count || existing.Any(x => x.RequestFingerprint != fingerprint))
                throw new ApplicationConflictException("مفتاح إنشاء الطلبية مستخدم بطلب مختلف.");
            var existingIds = existing.Select(x => x.Id).ToArray();
            await tx.CommitAsync(cancellationToken);
            return await MapOrdersAsync(existingIds, cancellationToken);
        }

        var sourceKeys = request.Groups.SelectMany(x => x.Lines)
            .SelectMany(line => new[] { line.ShortageId, line.MinimumStockId }.Where(x => x.HasValue).Select(x => x!.Value))
            .Distinct().OrderBy(x => x).ToArray();
        foreach (var sourceId in sourceKeys) await AdvisoryLockAsync($"purchase-order-source:{sourceId:N}", cancellationToken);

        var now = clock.UtcNow;
        var createdIds = new List<Guid>();
        foreach (var group in request.Groups)
        {
            var supplier = await db.Suppliers.SingleOrDefaultAsync(x => x.Id == group.SupplierId && x.Lifecycle == SupplierLifecycle.Active, cancellationToken)
                ?? throw Validation("supplierId", "اختر مورد نشط للطلبية.");
            var store = await db.StoreLocations.SingleOrDefaultAsync(x => x.Id == group.StoreLocationId && x.Lifecycle == StoreLocationLifecycle.Active, cancellationToken)
                ?? throw Validation("storeLocationId", "اختر مخزن شغال للطلبية.");
            if (group.Lines.Count is < 1 or > 500) throw Validation("lines", $"طلبية {supplier.NameAr} لازم تحتوي من صنف إلى 500 صنف.");
            var order = new PurchaseOrder
            {
                Id = Guid.NewGuid(),
                OrderNumber = $"ORD-{calendar.GetBusinessDate(now):yyyyMMdd}-{Guid.NewGuid():N}"[..21].ToUpperInvariant(),
                SupplierId = supplier.Id, StoreLocationId = store.Id, Status = PurchaseOrderStatus.Draft,
                Notes = Clean(group.Notes), IdempotencyKey = DerivedKey(key, group), RequestFingerprint = fingerprint,
                CreatedByUserId = currentUser.UserId!.Value, CreatedAtUtc = now, UpdatedAtUtc = now
            };
            db.PurchaseOrders.Add(order);
            var lineNumber = 1;
            foreach (var input in group.Lines)
            {
                var line = await BuildOrderLineAsync(order, input, supplier.Id, store.Id, lineNumber++, request, cancellationToken);
                order.Lines.Add(line);
                db.PurchaseOrderLines.Add(line);
                // Flush inside the transaction so duplicate-coverage checks for
                // later lines/groups in this same request see earlier lines.
                await db.SaveChangesAsync(cancellationToken);
            }
            audit.Record(new AuditEventData("PURCHASE_ORDER_CREATED", "purchases", "purchase_order_create", "SUCCESS",
                ActorUserId: currentUser.UserId, ResourceType: "purchase_order", ResourceId: order.Id.ToString(),
                Reason: request.ForceDuplicate ? Clean(request.ForceDuplicateReason) : null,
                After: Evidence(("supplierId", supplier.Id), ("storeLocationId", store.Id), ("lineCount", group.Lines.Count),
                    ("forceDuplicate", request.ForceDuplicate))));
            createdIds.Add(order.Id);
        }
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return await MapOrdersAsync(createdIds, cancellationToken);
    }

    public async Task<PagedResult<PurchaseOrderResponse>> QueryAsync(string? status, Guid? supplierId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        RequireAny("purchases.view", "purchases.create", "purchases.edit");
        var pageRequest = new PageRequest(page, Math.Clamp(pageSize, 1, 100));
        var query = db.PurchaseOrders.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<PurchaseOrderStatus>(status, true, out var parsed)) throw Validation("status", "حالة الطلبية غير صالحة.");
            query = query.Where(x => x.Status == parsed);
        }
        if (supplierId.HasValue) query = query.Where(x => x.SupplierId == supplierId.Value);
        var total = await query.CountAsync(cancellationToken);
        var ids = await query.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
            .Skip(pageRequest.Skip).Take(pageRequest.PageSize).Select(x => x.Id).ToListAsync(cancellationToken);
        var items = await MapOrdersAsync(ids, cancellationToken);
        return new PagedResult<PurchaseOrderResponse>(items, pageRequest.Page, pageRequest.PageSize, total);
    }

    public async Task<PurchaseOrderResponse> GetAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        RequireAny("purchases.view", "purchases.create", "purchases.edit");
        return (await MapOrdersAsync([orderId], cancellationToken)).SingleOrDefault()
            ?? throw new ApplicationNotFoundException("الطلبية غير موجودة.");
    }

    public async Task<PurchaseOrderResponse> UpdateAsync(Guid orderId, UpdatePurchaseOrderRequest request, CancellationToken cancellationToken = default)
    {
        Require("purchases.edit");
        if (request.Lines.Count is < 1 or > 500) throw Validation("lines", "الطلبية لازم تحتوي من صنف إلى 500 صنف.");
        if (request.Lines.GroupBy(line => new { line.CatalogProductId, line.UnitDefinitionId, line.ShortageId, line.MinimumStockId }).Any(x => x.Count() > 1))
            throw Validation("lines", "نفس صنف الطلبية مكرر؛ اجمع الكمية في سطر واحد.");
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        await AdvisoryLockAsync($"purchase-order:{orderId:N}", cancellationToken);
        var order = await LoadOrderAsync(orderId, cancellationToken);
        if (order.Status is not (PurchaseOrderStatus.Draft or PurchaseOrderStatus.Open or PurchaseOrderStatus.PartiallyReceived))
            throw new ApplicationConflictException("الطلبية دي مقفولة أو ملغاة ولا تقبل التعديل.");
        if (request.ConcurrencyToken.HasValue)
            db.Entry(order).Property<uint>("xmin").OriginalValue = request.ConcurrencyToken.Value;
        var allocations = order.Lines.SelectMany(x => x.Allocations).ToList();
        var supplierId = request.SupplierId ?? order.SupplierId;
        if (supplierId != order.SupplierId && allocations.Count > 0)
            throw new ApplicationConflictException("لا يمكن تغيير المورد بعد تحويل جزء من الطلبية لفاتورة شراء.");
        var supplier = await db.Suppliers.SingleOrDefaultAsync(x => x.Id == supplierId && x.Lifecycle == SupplierLifecycle.Active, cancellationToken)
            ?? throw Validation("supplierId", "اختر مورد نشط للطلبية.");

        if (allocations.Count == 0)
        {
            db.PurchaseOrderLines.RemoveRange(order.Lines);
            order.Lines = [];
            await db.SaveChangesAsync(cancellationToken);
            var lineNumber = 1;
            foreach (var input in request.Lines)
            {
                var line = await BuildOrderLineAsync(order, input, supplier.Id, order.StoreLocationId, lineNumber++, null, cancellationToken);
                order.Lines.Add(line);
                db.PurchaseOrderLines.Add(line);
            }
        }
        else
        {
            // Once receiving starts, identity of allocated lines is fixed; the
            // owner may only raise/lower ordered quantities down to what is
            // already reserved/received. New unallocated lines may be added.
            var existingByKey = order.Lines.ToDictionary(LineKey);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var nextNumber = order.Lines.Max(x => x.LineNumber) + 1;
            foreach (var input in request.Lines)
            {
                var key = LineKey(input);
                if (!seen.Add(key)) throw Validation("lines", "نفس صنف الطلبية مكرر.");
                if (!TryParseQuantity(input.QuantityText, out var quantity) || quantity.IsZero)
                    throw Validation("quantityText", "كمية الطلبية لازم تكون أكبر من صفر.");
                if (existingByKey.TryGetValue(key, out var existingLine))
                {
                    var allocated = Allocated(existingLine);
                    if (Compare(quantity, allocated) < 0)
                        throw new ApplicationConflictException("لا يمكن تقليل كمية صنف لأقل من الكمية المحجوزة أو المستلمة بالفعل.");
                    existingLine.OrderedNumerator = quantity.Numerator.ToString(CultureInfo.InvariantCulture);
                    existingLine.OrderedDenominator = quantity.Denominator.ToString(CultureInfo.InvariantCulture);
                    existingLine.Notes = Clean(input.Notes);
                }
                else
                {
                    var line = await BuildOrderLineAsync(order, input, supplier.Id, order.StoreLocationId, nextNumber++, null, cancellationToken);
                    order.Lines.Add(line);
                    db.PurchaseOrderLines.Add(line);
                }
            }
            foreach (var existingLine in order.Lines.Where(x => x.Allocations.Count > 0).ToList())
            {
                if (!seen.Contains(LineKey(existingLine)))
                    throw new ApplicationConflictException("لا يمكن حذف صنف اتحجز أو استلم منه جزء بالفعل.");
            }
            foreach (var removable in order.Lines.Where(x => x.Allocations.Count == 0 && !seen.Contains(LineKey(x))).ToList())
            {
                order.Lines.Remove(removable);
                db.PurchaseOrderLines.Remove(removable);
            }
        }
        order.SupplierId = supplier.Id;
        order.Notes = Clean(request.Notes);
        order.UpdatedByUserId = currentUser.UserId;
        order.UpdatedAtUtc = clock.UtcNow;
        RecomputeStatus(order);
        audit.Record(new AuditEventData("PURCHASE_ORDER_UPDATED", "purchases", "purchase_order_update", "SUCCESS",
            ActorUserId: currentUser.UserId, ResourceType: "purchase_order", ResourceId: order.Id.ToString(),
            After: Evidence(("supplierId", supplier.Id), ("lineCount", order.Lines.Count), ("status", order.Status.ToString()))));
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ApplicationConflictException("الطلبية اتغيرت من مستخدم آخر؛ حدّث الصفحة وراجعها."); }
        await tx.CommitAsync(cancellationToken);
        return await GetAsync(orderId, cancellationToken);
    }

    public async Task<PurchaseOrderResponse> SendAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        RequireAny("purchases.create", "purchases.edit");
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        await AdvisoryLockAsync($"purchase-order:{orderId:N}", cancellationToken);
        var order = await LoadOrderAsync(orderId, cancellationToken);
        if (order.Status == PurchaseOrderStatus.Draft)
        {
            order.Status = PurchaseOrderStatus.Open;
            order.SentAtUtc = clock.UtcNow;
            order.UpdatedByUserId = currentUser.UserId;
            order.UpdatedAtUtc = clock.UtcNow;
            audit.Record(new AuditEventData("PURCHASE_ORDER_SENT", "purchases", "purchase_order_send", "SUCCESS",
                ActorUserId: currentUser.UserId, ResourceType: "purchase_order", ResourceId: order.Id.ToString()));
            await db.SaveChangesAsync(cancellationToken);
        }
        else if (order.Status is not (PurchaseOrderStatus.Open or PurchaseOrderStatus.PartiallyReceived))
            throw new ApplicationConflictException("الطلبية دي لا يمكن إرسالها في حالتها الحالية.");
        await tx.CommitAsync(cancellationToken);
        return await GetAsync(orderId, cancellationToken);
    }

    public async Task<PurchaseOrderResponse> CancelAsync(Guid orderId, PurchaseOrderReasonRequest request, CancellationToken cancellationToken = default)
    {
        Require("purchases.cancel");
        var reason = Clean(request.Reason) ?? throw Validation("reason", "سبب إلغاء الطلبية مطلوب.");
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        await AdvisoryLockAsync($"purchase-order:{orderId:N}", cancellationToken);
        var order = await LoadOrderAsync(orderId, cancellationToken);
        if (order.Status == PurchaseOrderStatus.Cancelled) { await tx.CommitAsync(cancellationToken); return await GetAsync(orderId, cancellationToken); }
        if (order.Lines.SelectMany(x => x.Allocations).Any(x => x.Status == PurchaseOrderAllocationStatus.Posted))
            throw new ApplicationConflictException("في جزء مستلم ومرحل من الطلبية؛ لا يمكن إلغاؤها. اقفل المتبقي بدل الإلغاء.");
        if (order.Lines.SelectMany(x => x.Allocations).Any(x => x.Status == PurchaseOrderAllocationStatus.Reserved))
            throw new ApplicationConflictException("في فاتورة شراء معلقة حاجزة كمية من الطلبية؛ احذف الفاتورة المعلقة أو احفظها الأول.");
        if (order.Status is PurchaseOrderStatus.Completed or PurchaseOrderStatus.ClosedShort)
            throw new ApplicationConflictException("الطلبية مقفولة بالفعل.");
        order.Status = PurchaseOrderStatus.Cancelled;
        order.CancelReason = reason;
        order.CancelledByUserId = currentUser.UserId;
        order.ClosedAtUtc = clock.UtcNow;
        order.UpdatedByUserId = currentUser.UserId;
        order.UpdatedAtUtc = clock.UtcNow;
        audit.Record(new AuditEventData("PURCHASE_ORDER_CANCELLED", "purchases", "purchase_order_cancel", "SUCCESS",
            ActorUserId: currentUser.UserId, ResourceType: "purchase_order", ResourceId: order.Id.ToString(), Reason: reason));
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return await GetAsync(orderId, cancellationToken);
    }

    public async Task<PurchaseOrderResponse> CloseShortAsync(Guid orderId, PurchaseOrderReasonRequest request, CancellationToken cancellationToken = default)
    {
        Require("purchases.edit");
        var reason = Clean(request.Reason) ?? throw Validation("reason", "سبب إقفال المتبقي مطلوب.");
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        await AdvisoryLockAsync($"purchase-order:{orderId:N}", cancellationToken);
        var order = await LoadOrderAsync(orderId, cancellationToken);
        if (order.Status == PurchaseOrderStatus.ClosedShort) { await tx.CommitAsync(cancellationToken); return await GetAsync(orderId, cancellationToken); }
        if (order.Status is not (PurchaseOrderStatus.Open or PurchaseOrderStatus.PartiallyReceived))
            throw new ApplicationConflictException("إقفال المتبقي متاح لطلبية مفتوحة أو مستلمة جزئيًا فقط.");
        if (order.Lines.SelectMany(x => x.Allocations).Any(x => x.Status == PurchaseOrderAllocationStatus.Reserved))
            throw new ApplicationConflictException("في فاتورة شراء معلقة حاجزة كمية؛ احفظها أو احذفها قبل إقفال المتبقي.");
        if (order.Lines.All(line => Remaining(line).IsZero))
            throw new ApplicationConflictException("الطلبية مستلمة بالكامل ولا يوجد متبقي لإقفاله.");
        order.Status = PurchaseOrderStatus.ClosedShort;
        order.CloseShortReason = reason;
        order.ClosedAtUtc = clock.UtcNow;
        order.UpdatedByUserId = currentUser.UserId;
        order.UpdatedAtUtc = clock.UtcNow;
        audit.Record(new AuditEventData("PURCHASE_ORDER_CLOSED_SHORT", "purchases", "purchase_order_close_short", "SUCCESS",
            ActorUserId: currentUser.UserId, ResourceType: "purchase_order", ResourceId: order.Id.ToString(), Reason: reason));
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return await GetAsync(orderId, cancellationToken);
    }

    public async Task<ReceivePurchaseOrderResponse> ReceiveAsync(Guid orderId, ReceivePurchaseOrderRequest request, CancellationToken cancellationToken = default)
    {
        RequireAny("purchases.create", "purchases.edit");
        var mode = Clean(request.Mode)?.ToLowerInvariant();
        if (mode is not ("save" or "hold")) throw Validation("mode", "اختار حفظ الفاتورة أو تعليقها.");
        if (mode == "save")
        {
            Require("purchases.receive");
            Require("inventory.purchase.receive");
        }
        var clientKey = Clean(request.IdempotencyKey) ?? throw Validation("idempotencyKey", "مفتاح استلام الطلبية مطلوب.");
        if (request.Lines.Count is < 1 or > 500) throw Validation("lines", "اختار صنفًا واحدًا على الأقل للاستلام.");
        var documentKey = $"order-receive:{orderId:N}:{clientKey}";

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await AdvisoryLockAsync($"purchase-order:{orderId:N}", cancellationToken);
        var order = await LoadOrderAsync(orderId, cancellationToken);
        if (order.Status is PurchaseOrderStatus.Cancelled or PurchaseOrderStatus.ClosedShort or PurchaseOrderStatus.Completed)
            throw new ApplicationConflictException("الطلبية مقفولة ولا تقبل استلامًا جديدًا.");

        var requested = AggregateReceiveLines(request.Lines);
        var existingDocument = await db.PurchaseDocuments.AsNoTracking().Include(x => x.Lines)
            .SingleOrDefaultAsync(x => x.IdempotencyKey == documentKey, cancellationToken);
        if (existingDocument is not null)
        {
            var existingAllocations = await db.PurchaseOrderAllocations
                .Where(x => x.PurchaseDocumentId == existingDocument.Id).ToListAsync(cancellationToken);
            if (existingAllocations.Count > 0)
            {
                ValidateReplay(order, requested, existingAllocations, existingDocument, mode);
                await tx.CommitAsync(cancellationToken);
                return new ReceivePurchaseOrderResponse(await GetAsync(orderId, cancellationToken), existingDocument.Id,
                    existingDocument.InvoiceNumber, existingDocument.Status.ToString(), true);
            }
            // Recovery: purchase invoice committed in its own transaction but
            // allocation insert did not. Rebuild allocations from the same
            // idempotent request instead of receiving twice.
            ValidateRecoveredDocument(order, requested, existingDocument, mode);
            InsertAllocations(order, requested, existingDocument, mode);
            RecomputeStatus(order);
            order.UpdatedByUserId = currentUser.UserId;
            order.UpdatedAtUtc = clock.UtcNow;
            audit.Record(ReceiveAudit(order, existingDocument, mode, recovered: true));
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return new ReceivePurchaseOrderResponse(await GetAsync(orderId, cancellationToken), existingDocument.Id,
                existingDocument.InvoiceNumber, existingDocument.Status.ToString(), true);
        }

        foreach (var item in requested)
        {
            var line = order.Lines.SingleOrDefault(x => x.Id == item.OrderLineId)
                ?? throw Validation("lines", "في صنف استلام مش موجود في الطلبية دي.");
            var allocated = Allocated(line);
            var ordered = ReadRational(line.OrderedNumerator, line.OrderedDenominator);
            if (Compare(allocated.Add(item.Quantity), ordered) > 0)
            {
                var productName = await db.CatalogProducts.AsNoTracking().Where(x => x.Id == line.CatalogProductId)
                    .Select(x => x.NameAr).SingleOrDefaultAsync(cancellationToken) ?? "الصنف";
                throw new ApplicationConflictException(
                    $"كمية استلام «{productName}» أكبر من المتبقي في الطلبية. المتبقي {Format(ordered.Subtract(allocated))} فقط.");
            }
        }

        decimal paidAmount = 0m;
        if (!string.IsNullOrWhiteSpace(request.PaidAmountText)
            && (!decimal.TryParse(request.PaidAmountText.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out paidAmount) || paidAmount < 0))
            throw Validation("paidAmountText", "المبلغ المدفوع لازم يكون رقمًا موجبًا أو صفر.");

        var purchaseRequest = new SavePurchaseRequest
        {
            SupplierId = order.SupplierId,
            StoreLocationId = order.StoreLocationId,
            SupplierInvoiceNumber = Clean(request.SupplierInvoiceNumber),
            InvoiceDate = request.InvoiceDate,
            PaymentMode = Clean(request.PaymentMode) ?? "Credit",
            PaidAmount = paidAmount,
            CashDrawerAccountId = request.CashDrawerAccountId,
            PaymentAccountId = request.PaymentAccountId,
            IdempotencyKey = documentKey,
            Notes = Clean(request.Notes) ?? $"استلام من طلبية {order.OrderNumber}",
            Lines = requested.Select(item =>
            {
                var orderLine = order.Lines.Single(x => x.Id == item.OrderLineId);
                return new SavePurchaseLineRequest
                {
                    CatalogProductId = orderLine.CatalogProductId,
                    UnitDefinitionId = orderLine.UnitDefinitionId,
                    QuantityText = Format(item.Quantity),
                    BonusQuantityText = item.Bonus.IsZero ? null : Format(item.Bonus),
                    PublicPriceText = Clean(item.Input.PublicPriceText),
                    DiscountPercent = ParseOptionalDecimal(item.Input.DiscountPercentText, "discountPercentText"),
                    ExpiryDate = item.Input.ExpiryDate,
                    BatchReference = Clean(item.Input.BatchReference),
                    Notes = Clean(item.Input.Notes)
                };
            }).ToList()
        };

        PurchaseResponse purchase;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var purchases = scope.ServiceProvider.GetRequiredService<ISuppliersPurchasesService>();
            purchase = mode == "save"
                ? await purchases.SavePurchaseAsync(purchaseRequest, cancellationToken)
                : await purchases.HoldPurchaseAsync(purchaseRequest, cancellationToken);
        }

        var document = await db.PurchaseDocuments.AsNoTracking().Include(x => x.Lines)
            .SingleAsync(x => x.Id == purchase.Id, cancellationToken);
        InsertAllocations(order, requested, document, mode);
        if (order.Status == PurchaseOrderStatus.Draft)
        {
            order.Status = PurchaseOrderStatus.Open;
            order.SentAtUtc ??= clock.UtcNow;
        }
        RecomputeStatus(order);
        order.UpdatedByUserId = currentUser.UserId;
        order.UpdatedAtUtc = clock.UtcNow;
        audit.Record(ReceiveAudit(order, document, mode, recovered: false));
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new ReceivePurchaseOrderResponse(await GetAsync(orderId, cancellationToken), document.Id,
            document.InvoiceNumber, document.Status.ToString(), false);
    }

    private sealed record RequestedReceive(Guid OrderLineId, ExactRational Quantity, ExactRational Bonus, ReceivePurchaseOrderLineRequest Input);

    private static List<RequestedReceive> AggregateReceiveLines(IReadOnlyList<ReceivePurchaseOrderLineRequest> lines)
    {
        var result = new List<RequestedReceive>();
        foreach (var group in lines.GroupBy(x => x.OrderLineId))
        {
            var quantity = ExactRational.Zero;
            var bonus = ExactRational.Zero;
            foreach (var line in group)
            {
                if (!TryParseQuantity(line.QuantityText, out var parsed) || parsed.IsZero)
                    throw Validation("quantityText", "كمية الاستلام لازم تكون أكبر من صفر.");
                quantity = quantity.Add(parsed);
                if (!string.IsNullOrWhiteSpace(line.BonusQuantityText))
                {
                    if (!TryParseQuantity(line.BonusQuantityText, out var parsedBonus))
                        throw Validation("bonusQuantityText", "كمية البونص لازم تكون صفر أو رقم موجب.");
                    bonus = bonus.Add(parsedBonus);
                }
            }
            if (group.Count() > 1 && group.Any(x => x.ExpiryDate != group.First().ExpiryDate || Clean(x.BatchReference) != Clean(group.First().BatchReference)))
                throw Validation("lines", "نفس صنف الطلبية بتواريخ صلاحية أو تشغيلات مختلفة لازم يبقى في استلامين منفصلين.");
            result.Add(new RequestedReceive(group.Key, quantity, bonus, group.First()));
        }
        return result;
    }

    private void ValidateReplay(PurchaseOrder order, IReadOnlyList<RequestedReceive> requested,
        IReadOnlyList<PurchaseOrderAllocation> allocations, PurchaseDocument document, string mode)
    {
        var expectedStatus = mode == "save" ? PurchaseOrderAllocationStatus.Posted : PurchaseOrderAllocationStatus.Reserved;
        if (allocations.Any(x => x.Status != expectedStatus)
            || allocations.Count != requested.Count
            || requested.Any(item => !allocations.Any(allocation => allocation.PurchaseOrderLineId == item.OrderLineId
                && ReadRational(allocation.QuantityNumerator, allocation.QuantityDenominator).Equals(item.Quantity)
                && ReadRational(allocation.BonusNumerator, allocation.BonusDenominator).Equals(item.Bonus))))
            throw new ApplicationConflictException("مفتاح استلام الطلبية مستخدم بكمية أو طريقة مختلفة.");
        if (document.SupplierId != order.SupplierId || document.StoreLocationId != order.StoreLocationId)
            throw new ApplicationConflictException("فاتورة الاستلام السابقة لا تخص الطلبية دي.");
    }

    private void ValidateRecoveredDocument(PurchaseOrder order, IReadOnlyList<RequestedReceive> requested,
        PurchaseDocument document, string mode)
    {
        var expectedDocumentStatus = mode == "save" ? PurchaseDocumentStatus.Posted : PurchaseDocumentStatus.Held;
        if (document.Status != expectedDocumentStatus || document.SupplierId != order.SupplierId || document.StoreLocationId != order.StoreLocationId)
            throw new ApplicationConflictException("مفتاح الاستلام مستخدم لفاتورة مختلفة؛ راجع فواتير المشتريات قبل إعادة المحاولة.");
        foreach (var item in requested)
        {
            var orderLine = order.Lines.SingleOrDefault(x => x.Id == item.OrderLineId)
                ?? throw Validation("lines", "في صنف استلام مش موجود في الطلبية دي.");
            var allocated = Allocated(orderLine);
            var ordered = ReadRational(orderLine.OrderedNumerator, orderLine.OrderedDenominator);
            if (Compare(allocated.Add(item.Quantity), ordered) > 0)
                throw new ApplicationConflictException("كمية الاستلام السابقة أكبر من متبقي الطلبية؛ راجع الطلبية يدويًا.");
            var matches = document.Lines.Any(line => line.CatalogProductId == orderLine.CatalogProductId
                && line.UnitDefinitionId == orderLine.UnitDefinitionId
                && TryParseQuantity(line.QuantityText, out var qty) && qty.Equals(item.Quantity));
            if (!matches) throw new ApplicationConflictException("فاتورة الاستلام السابقة لا تطابق الكميات المطلوبة.");
        }
    }

    private void InsertAllocations(PurchaseOrder order, IReadOnlyList<RequestedReceive> requested, PurchaseDocument document, string mode)
    {
        var now = clock.UtcNow;
        var usedPurchaseLineIds = new HashSet<Guid>();
        foreach (var item in requested)
        {
            var orderLine = order.Lines.Single(x => x.Id == item.OrderLineId);
            var purchaseLine = document.Lines.FirstOrDefault(line => !usedPurchaseLineIds.Contains(line.Id)
                && line.CatalogProductId == orderLine.CatalogProductId && line.UnitDefinitionId == orderLine.UnitDefinitionId
                && TryParseQuantity(line.QuantityText, out var qty) && qty.Equals(item.Quantity));
            if (purchaseLine is not null) usedPurchaseLineIds.Add(purchaseLine.Id);
            var allocation = new PurchaseOrderAllocation
            {
                Id = Guid.NewGuid(), PurchaseOrderLineId = orderLine.Id, PurchaseDocumentId = document.Id,
                PurchaseLineId = purchaseLine?.Id,
                QuantityNumerator = item.Quantity.Numerator.ToString(CultureInfo.InvariantCulture),
                QuantityDenominator = item.Quantity.Denominator.ToString(CultureInfo.InvariantCulture),
                BonusNumerator = item.Bonus.Numerator.ToString(CultureInfo.InvariantCulture),
                BonusDenominator = item.Bonus.Denominator.ToString(CultureInfo.InvariantCulture),
                Status = mode == "save" ? PurchaseOrderAllocationStatus.Posted : PurchaseOrderAllocationStatus.Reserved,
                CreatedByUserId = currentUser.UserId!.Value, CreatedAtUtc = now, UpdatedAtUtc = now,
                PurchaseOrderLine = orderLine
            };
            orderLine.Allocations.Add(allocation);
            db.PurchaseOrderAllocations.Add(allocation);
        }
    }

    private AuditEventData ReceiveAudit(PurchaseOrder order, PurchaseDocument document, string mode, bool recovered) => new(
        mode == "save" ? "PURCHASE_ORDER_RECEIVED" : "PURCHASE_ORDER_RECEIVE_HELD",
        "purchases", mode == "save" ? "purchase_order_receive" : "purchase_order_receive_hold", "SUCCESS",
        ActorUserId: currentUser.UserId, ResourceType: "purchase_order", ResourceId: order.Id.ToString(),
        After: Evidence(("purchaseDocumentId", document.Id), ("invoiceNumber", document.InvoiceNumber),
            ("mode", mode), ("recoveredAllocation", recovered), ("status", order.Status.ToString())));

    private async Task<PurchaseOrderLine> BuildOrderLineAsync(
        PurchaseOrder order, CreatePurchaseOrderLineRequest input, Guid supplierId, Guid storeId, int lineNumber,
        CreatePurchaseOrdersRequest? createRequest, CancellationToken ct)
    {
        var product = await db.CatalogProducts.SingleOrDefaultAsync(x => x.Id == input.CatalogProductId, ct)
            ?? throw Validation("catalogProductId", "في صنف في الطلبية غير موجود.");
        if (product.Lifecycle != ProductLifecycle.Active)
            throw Validation("catalogProductId", $"الصنف «{product.NameAr}» غير نشط ولا يمكن طلبه.");
        var snapshot = await packagingReader.GetApprovedSnapshotAsync(product.Id, ct)
            ?? throw new ApplicationBlockedException($"الصنف «{product.NameAr}» لا يملك وحدات معتمدة للشراء.", ["PUR-D04"]);
        var level = snapshot.Levels.SingleOrDefault(x => x.Unit.Id == input.UnitDefinitionId && x.Purchasable)
            ?? throw Validation("unitDefinitionId", $"اختار وحدة شراء معتمدة للصنف «{product.NameAr}».");
        if (!TryParseQuantity(input.QuantityText, out var quantity) || quantity.IsZero)
            throw Validation("quantityText", $"كمية طلب «{product.NameAr}» لازم تكون أكبر من صفر.");

        var sourceKind = Clean(input.SourceKind) switch
        {
            null or "Added" => PurchaseOrderLineSourceKind.Added,
            "Manual" => PurchaseOrderLineSourceKind.Manual,
            "Automatic" => PurchaseOrderLineSourceKind.Automatic,
            _ => throw Validation("sourceKind", "مصدر سطر الطلبية غير صالح.")
        };
        ExactRational? sourceQuantity = null;
        Guid? sourceUnitId = input.SourceUnitDefinitionId;
        if (sourceKind == PurchaseOrderLineSourceKind.Manual)
        {
            if (!input.ShortageId.HasValue) throw Validation("shortageId", "سطر النقص اليدوي يحتاج معرّف النقص.");
            var shortage = await db.InventoryShortages.AsNoTracking().SingleOrDefaultAsync(x => x.Id == input.ShortageId.Value, ct)
                ?? throw Validation("shortageId", "سجل النقص غير موجود.");
            if (shortage.ProductId != product.Id || shortage.StoreId != storeId)
                throw Validation("shortageId", "سجل النقص لا يخص الصنف والمخزن المختارين.");
            sourceUnitId ??= shortage.UnitDefinitionId;
            sourceQuantity = TryParseQuantity(input.SourceQuantityText, out var parsed)
                ? parsed : ReadRational(shortage.RequestedNumerator, shortage.RequestedDenominator);
        }
        else if (sourceKind == PurchaseOrderLineSourceKind.Automatic)
        {
            if (!input.MinimumStockId.HasValue) throw Validation("minimumStockId", "سطر النقص التلقائي يحتاج إعداد الحد الأدنى.");
            var minimum = await db.ProductStoreMinimumStocks.AsNoTracking().SingleOrDefaultAsync(x => x.Id == input.MinimumStockId.Value, ct)
                ?? throw Validation("minimumStockId", "إعداد الحد الأدنى غير موجود.");
            if (minimum.ProductId != product.Id || minimum.StoreId != storeId)
                throw Validation("minimumStockId", "إعداد الحد الأدنى لا يخص الصنف والمخزن المختارين.");
            sourceUnitId ??= minimum.UnitDefinitionId;
            if (!TryParseQuantity(input.SourceQuantityText, out var parsed) || parsed.IsZero)
                throw Validation("sourceQuantityText", "كمية النقص التلقائي المقترحة مطلوبة لمنع الطلب المكرر.");
            sourceQuantity = parsed;
        }

        if (createRequest is not null && sourceKind != PurchaseOrderLineSourceKind.Added
            && sourceQuantity.HasValue && sourceUnitId.HasValue && !createRequest.ForceDuplicate)
        {
            var sourceLevel = snapshot.Levels.SingleOrDefault(x => x.Unit.Id == sourceUnitId.Value)
                ?? throw Validation("sourceUnitDefinitionId", "وحدة النقص ليست من وحدات الصنف المعتمدة.");
            var newInSourceUnit = PackagingQuantityConverter.Convert(quantity, ParseFactor(level.UnitsPerReferenceUnit), ParseFactor(sourceLevel.UnitsPerReferenceUnit));
            var openLines = await db.PurchaseOrderLines.AsNoTracking().Include(x => x.Allocations).Include(x => x.PurchaseOrder)
                .Where(x => x.PurchaseOrder.Status == PurchaseOrderStatus.Draft || x.PurchaseOrder.Status == PurchaseOrderStatus.Open
                    || x.PurchaseOrder.Status == PurchaseOrderStatus.PartiallyReceived)
                .Where(x => (input.ShortageId.HasValue && x.InventoryShortageId == input.ShortageId)
                    || (input.MinimumStockId.HasValue && x.ProductStoreMinimumStockId == input.MinimumStockId))
                .ToListAsync(ct);
            var coverage = ExactRational.Zero;
            foreach (var openLine in openLines)
            {
                var openLevel = snapshot.Levels.SingleOrDefault(x => x.Unit.Id == openLine.UnitDefinitionId);
                if (openLevel is null) continue;
                var remaining = Remaining(openLine);
                if (remaining.IsZero || remaining.IsNegative) continue;
                coverage = coverage.Add(PackagingQuantityConverter.Convert(remaining, ParseFactor(openLevel.UnitsPerReferenceUnit), ParseFactor(sourceLevel.UnitsPerReferenceUnit)));
            }
            if (Compare(coverage.Add(newInSourceUnit), sourceQuantity.Value) > 0)
                throw new ApplicationConflictException(
                    $"«{product.NameAr}» موجود بالفعل على طلبية مفتوحة بكمية متبقية {Format(coverage)} {sourceLevel.Unit.NameAr}، وكمية النقص {Format(sourceQuantity.Value)}. قلل الكمية أو أكد الطلب المكرر بسبب واضح.");
        }

        var association = await db.SupplierProductAssociations.AsNoTracking()
            .SingleOrDefaultAsync(x => x.SupplierId == supplierId && x.CatalogProductId == product.Id, ct);
        return new PurchaseOrderLine
        {
            Id = Guid.NewGuid(), PurchaseOrderId = order.Id, LineNumber = lineNumber,
            CatalogProductId = product.Id, UnitDefinitionId = level.Unit.Id,
            OrderedNumerator = quantity.Numerator.ToString(CultureInfo.InvariantCulture),
            OrderedDenominator = quantity.Denominator.ToString(CultureInfo.InvariantCulture),
            ExpectedPublicPrice = association?.LastPublicPrice,
            ExpectedDiscountPercent = association?.LastDiscountPercent,
            SupplierProductCode = association?.SupplierProductCode,
            SourceKind = sourceKind, InventoryShortageId = input.ShortageId,
            ProductStoreMinimumStockId = input.MinimumStockId, SourceUnitDefinitionId = sourceUnitId,
            SourceQuantityNumerator = sourceQuantity?.Numerator.ToString(CultureInfo.InvariantCulture),
            SourceQuantityDenominator = sourceQuantity?.Denominator.ToString(CultureInfo.InvariantCulture),
            Notes = Clean(input.Notes), PurchaseOrder = order
        };
    }

    private async Task<PurchaseOrder> LoadOrderAsync(Guid orderId, CancellationToken ct)
        => await db.PurchaseOrders.Include(x => x.Lines).ThenInclude(x => x.Allocations)
            .SingleOrDefaultAsync(x => x.Id == orderId, ct)
            ?? throw new ApplicationNotFoundException("الطلبية غير موجودة.");

    private async Task<IReadOnlyList<PurchaseOrderResponse>> MapOrdersAsync(IReadOnlyList<Guid> orderIds, CancellationToken ct)
    {
        if (orderIds.Count == 0) return [];
        var orders = await db.PurchaseOrders.AsNoTracking().Include(x => x.Lines).ThenInclude(x => x.Allocations)
            .Where(x => orderIds.Contains(x.Id)).ToListAsync(ct);
        var tokens = await db.PurchaseOrders.AsNoTracking().Where(x => orderIds.Contains(x.Id))
            .Select(x => new { x.Id, Token = EF.Property<uint>(x, "xmin") }).ToDictionaryAsync(x => x.Id, x => x.Token, ct);
        var supplierIds = orders.Select(x => x.SupplierId).Distinct().ToArray();
        var storeIds = orders.Select(x => x.StoreLocationId).Distinct().ToArray();
        var productIds = orders.SelectMany(x => x.Lines).Select(x => x.CatalogProductId).Distinct().ToArray();
        var unitIds = orders.SelectMany(x => x.Lines).Select(x => x.UnitDefinitionId).Distinct().ToArray();
        var documentIds = orders.SelectMany(x => x.Lines).SelectMany(x => x.Allocations).Select(x => x.PurchaseDocumentId).Distinct().ToArray();
        var suppliers = supplierIds.Length == 0 ? new Dictionary<Guid, string>() : await db.Suppliers.AsNoTracking()
            .Where(x => supplierIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
        var stores = storeIds.Length == 0 ? new Dictionary<Guid, string>() : await db.StoreLocations.AsNoTracking()
            .Where(x => storeIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
        var products = productIds.Length == 0 ? new Dictionary<Guid, string>() : await db.CatalogProducts.AsNoTracking()
            .Where(x => productIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
        var units = unitIds.Length == 0 ? new Dictionary<Guid, string>() : await db.UnitDefinitions.AsNoTracking()
            .Where(x => unitIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
        var barcodes = productIds.Length == 0 ? new Dictionary<Guid, string>() : (await db.ProductIdentifiers.AsNoTracking()
            .Where(x => productIds.Contains(x.CatalogProductId) && x.Kind == "PrintBarcode" && x.ReviewState != "REJECTED" && x.ReviewState != "COLLISION")
            .OrderBy(x => x.RawValue).ToListAsync(ct)).GroupBy(x => x.CatalogProductId).ToDictionary(x => x.Key, x => x.First().RawValue);
        var documents = documentIds.Length == 0 ? new Dictionary<Guid, PurchaseDocument>() : await db.PurchaseDocuments.AsNoTracking()
            .Where(x => documentIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);

        return orderIds.Select(id => orders.SingleOrDefault(x => x.Id == id)).Where(x => x is not null).Select(order => new PurchaseOrderResponse(
            order!.Id, order.OrderNumber, order.SupplierId, suppliers.GetValueOrDefault(order.SupplierId, "مورد غير متاح"),
            order.StoreLocationId, stores.GetValueOrDefault(order.StoreLocationId, "مخزن غير متاح"), order.Status.ToString(),
            order.Notes, order.CreatedAtUtc, order.UpdatedAtUtc, order.SentAtUtc, order.ClosedAtUtc,
            order.CancelReason, order.CloseShortReason, tokens.GetValueOrDefault(order.Id),
            order.Lines.OrderBy(x => x.LineNumber).Select(line =>
            {
                var ordered = ReadRational(line.OrderedNumerator, line.OrderedDenominator);
                var reserved = SumAllocations(line, PurchaseOrderAllocationStatus.Reserved);
                var received = SumAllocations(line, PurchaseOrderAllocationStatus.Posted);
                var remaining = ordered.Subtract(reserved).Subtract(received);
                if (remaining.IsNegative) remaining = ExactRational.Zero;
                return new PurchaseOrderLineResponse(line.Id, line.LineNumber, line.CatalogProductId,
                    products.GetValueOrDefault(line.CatalogProductId, "صنف غير متاح"), barcodes.GetValueOrDefault(line.CatalogProductId),
                    line.UnitDefinitionId, units.GetValueOrDefault(line.UnitDefinitionId, "وحدة غير متاحة"),
                    Format(ordered), Format(reserved), Format(received), Format(remaining),
                    Text(line.ExpectedPublicPrice), Text(line.ExpectedDiscountPercent), line.SupplierProductCode,
                    line.SourceKind.ToString(), line.InventoryShortageId, line.ProductStoreMinimumStockId,
                    line.Allocations.OrderBy(x => x.CreatedAtUtc).Select(allocation => new PurchaseOrderAllocationResponse(
                        allocation.Id, allocation.PurchaseDocumentId,
                        documents.GetValueOrDefault(allocation.PurchaseDocumentId)?.InvoiceNumber,
                        documents.GetValueOrDefault(allocation.PurchaseDocumentId)?.Status.ToString(),
                        allocation.PurchaseLineId,
                        Format(ReadRational(allocation.QuantityNumerator, allocation.QuantityDenominator)),
                        Format(ReadRational(allocation.BonusNumerator, allocation.BonusDenominator)),
                        allocation.Status.ToString(), allocation.CreatedAtUtc)).ToList());
            }).ToList())).ToList();
    }

    internal static void RecomputeStatus(PurchaseOrder order)
    {
        if (order.Status is PurchaseOrderStatus.Cancelled or PurchaseOrderStatus.ClosedShort) return;
        var allReceived = order.Lines.Count > 0 && order.Lines.All(line =>
            Compare(SumAllocations(line, PurchaseOrderAllocationStatus.Posted),
                ReadRational(line.OrderedNumerator, line.OrderedDenominator)) >= 0);
        if (allReceived)
        {
            order.Status = PurchaseOrderStatus.Completed;
            order.ClosedAtUtc ??= DateTimeOffset.UtcNow;
            return;
        }
        var anyPosted = order.Lines.SelectMany(x => x.Allocations).Any(x => x.Status == PurchaseOrderAllocationStatus.Posted);
        order.Status = anyPosted ? PurchaseOrderStatus.PartiallyReceived
            : order.SentAtUtc.HasValue || order.Status == PurchaseOrderStatus.Open ? PurchaseOrderStatus.Open
            : PurchaseOrderStatus.Draft;
    }

    private static ExactRational Allocated(PurchaseOrderLine line)
        => SumAllocations(line, PurchaseOrderAllocationStatus.Reserved).Add(SumAllocations(line, PurchaseOrderAllocationStatus.Posted));
    private static ExactRational Remaining(PurchaseOrderLine line)
        => ReadRational(line.OrderedNumerator, line.OrderedDenominator).Subtract(Allocated(line));
    private static ExactRational SumAllocations(PurchaseOrderLine line, PurchaseOrderAllocationStatus status)
        => line.Allocations.Where(x => x.Status == status)
            .Aggregate(ExactRational.Zero, (sum, x) => sum.Add(ReadRational(x.QuantityNumerator, x.QuantityDenominator)));
    private static string LineKey(PurchaseOrderLine line) => $"{line.CatalogProductId:N}|{line.UnitDefinitionId:N}|{line.InventoryShortageId}|{line.ProductStoreMinimumStockId}";
    private static string LineKey(CreatePurchaseOrderLineRequest line) => $"{line.CatalogProductId:N}|{line.UnitDefinitionId:N}|{line.ShortageId}|{line.MinimumStockId}";
    private static string DerivedKey(string key, CreatePurchaseOrderGroupRequest group) => $"{key}:{group.SupplierId:N}:{group.StoreLocationId:N}";

    private static string Fingerprint(CreatePurchaseOrdersRequest request)
    {
        var canonical = string.Join("\n", request.Groups.Select(group =>
            $"{group.SupplierId:N}|{group.StoreLocationId:N}|{group.Notes?.Trim()}|" + string.Join(";", group.Lines.Select(line =>
                $"{line.CatalogProductId:N}|{line.UnitDefinitionId:N}|{line.QuantityText.Trim()}|{line.SourceKind}|{line.ShortageId}|{line.MinimumStockId}|{line.SourceQuantityText}"))))
            + $"\nforce={request.ForceDuplicate}|{request.ForceDuplicateReason?.Trim()}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }

    private async Task AdvisoryLockAsync(string key, CancellationToken ct)
        => await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", ct);

    private void Require(string permission)
    {
        if (!currentUser.HasPermission(permission)) throw new ApplicationForbiddenException();
    }
    private void RequireAny(params string[] permissions)
    {
        if (!permissions.Any(permission => currentUser.HasPermission(permission))) throw new ApplicationForbiddenException();
    }
    private static decimal? ParseOptionalDecimal(string? text, string field)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (!decimal.TryParse(text.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
            throw Validation(field, "القيمة لازم تكون رقمًا عشريًا واضحًا.");
        return value;
    }
    internal static bool TryParseQuantity(string? text, out ExactRational value)
    {
        value = ExactRational.Zero;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var trimmed = text.Trim();
        if (trimmed == "0") return true;
        return PharmaCore.Api.Modules.ProductsCatalog.Services.ProductPricingCalculator.TryParseExactPrice(trimmed, out value);
    }
    internal static ExactRational ReadRational(string numerator, string denominator)
        => BigInteger.TryParse(numerator, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n)
           && BigInteger.TryParse(denominator, NumberStyles.None, CultureInfo.InvariantCulture, out var d)
           && ExactRational.TryCreate(n, d, out var value) ? value : throw new InvalidOperationException("Stored quantity is not a valid rational.");
    private static ExactRational ParseFactor(string text)
        => ExactRational.TryParseDecimal(text, out var value) && !value.IsZero && !value.IsNegative
            ? value : throw new InvalidOperationException("Packaging factor is not a valid positive decimal.");
    internal static int Compare(ExactRational left, ExactRational right)
        => (left.Numerator * right.Denominator).CompareTo(right.Numerator * left.Denominator);
    internal static string Format(ExactRational value)
        => ExactRational.FormatAuthoritative(value.Numerator.ToString(CultureInfo.InvariantCulture),
            value.Denominator.ToString(CultureInfo.InvariantCulture), null)!;
    private static string? Text(decimal? value) => value?.ToString("0.####", CultureInfo.InvariantCulture);
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static ApplicationValidationException Validation(string field, string message) => new(new Dictionary<string, string[]> { [field] = [message] });
    private static IReadOnlyDictionary<string, object?> Evidence(params (string Key, object? Value)[] pairs)
        => pairs.ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal);
}
