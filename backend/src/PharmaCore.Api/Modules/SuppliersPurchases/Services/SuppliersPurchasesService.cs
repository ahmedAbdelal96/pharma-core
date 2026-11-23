using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Inventory.DTOs;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Inventory.Interfaces;
using PharmaCore.Api.Modules.SuppliersPurchases.DTOs;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Interfaces;

namespace PharmaCore.Api.Modules.SuppliersPurchases.Services;

public sealed class SuppliersPurchasesService(
    PharmaCoreDbContext dbContext,
    IInventoryCoreService inventory,
    ICurrentUserContext currentUser,
    IAuditService auditService,
    IClock clock) : ISuppliersPurchasesService
{
    public async Task<PagedResult<SupplierResponse>> QuerySuppliersAsync(QuerySuppliersRequest request, CancellationToken cancellationToken = default)
    {
        Require("suppliers.view");
        var page = request.ToPageRequest();
        var query = dbContext.Suppliers.AsNoTracking();
        if (request.Lifecycle.HasValue) query = query.Where(x => x.Lifecycle == request.Lifecycle.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(x => x.Code.Contains(search) || x.NameAr.Contains(search) || (x.NameEn != null && x.NameEn.Contains(search)));
        }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.NameAr).ThenBy(x => x.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<SupplierResponse>(items.Select(MapSupplier).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<SupplierResponse> CreateSupplierAsync(CreateSupplierRequest request, CancellationToken cancellationToken = default)
    {
        Require("suppliers.create");
        var code = Required(request.Code, "code");
        var name = Required(request.NameAr, "nameAr");
        if (await dbContext.Suppliers.AnyAsync(x => x.Code == code, cancellationToken)) throw new ApplicationConflictException("كود المورد مستخدم بالفعل.");
        var now = clock.UtcNow;
        var supplier = new Supplier { Id = Guid.NewGuid(), Code = code, NameAr = name, NameEn = Clean(request.NameEn), Phone = Clean(request.Phone), Address = Clean(request.Address), CreatedByUserId = currentUser.UserId, UpdatedByUserId = currentUser.UserId, CreatedAtUtc = now, UpdatedAtUtc = now };
        dbContext.Suppliers.Add(supplier);
        auditService.Record(new AuditEventData("SUPPLIER_CREATED", "suppliers", "supplier_create", "SUCCESS", ResourceType: "supplier", ResourceId: supplier.Id.ToString(), After: Evidence(("code", supplier.Code), ("nameAr", supplier.NameAr))));
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapSupplier(supplier);
    }

    public async Task<SupplierResponse> UpdateSupplierAsync(Guid supplierId, UpdateSupplierRequest request, CancellationToken cancellationToken = default)
    {
        Require("suppliers.edit");
        var supplier = await dbContext.Suppliers.SingleOrDefaultAsync(x => x.Id == supplierId, cancellationToken) ?? throw new ApplicationNotFoundException("المورد غير موجود.");
        var code = Required(request.Code, "code");
        if (await dbContext.Suppliers.AnyAsync(x => x.Id != supplierId && x.Code == code, cancellationToken)) throw new ApplicationConflictException("كود المورد مستخدم بالفعل.");
        supplier.Code = code; supplier.NameAr = Required(request.NameAr, "nameAr"); supplier.NameEn = Clean(request.NameEn); supplier.Phone = Clean(request.Phone); supplier.Address = Clean(request.Address); supplier.Lifecycle = request.Lifecycle; supplier.UpdatedByUserId = currentUser.UserId; supplier.UpdatedAtUtc = clock.UtcNow;
        auditService.Record(new AuditEventData("SUPPLIER_UPDATED", "suppliers", "supplier_edit", "SUCCESS", ResourceType: "supplier", ResourceId: supplier.Id.ToString(), After: Evidence(("code", supplier.Code), ("lifecycle", supplier.Lifecycle.ToString()))));
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapSupplier(supplier);
    }

    public async Task<SupplierAssociationResponse> AddAssociationAsync(Guid supplierId, CreateSupplierAssociationRequest request, CancellationToken cancellationToken = default)
    {
        Require("suppliers.associations.edit");
        _ = await dbContext.Suppliers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == supplierId, cancellationToken) ?? throw new ApplicationNotFoundException("المورد غير موجود.");
        _ = await dbContext.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.CatalogProductId, cancellationToken) ?? throw new ApplicationNotFoundException("الصنف غير موجود.");
        if (await dbContext.SupplierProductAssociations.AnyAsync(x => x.SupplierId == supplierId && x.CatalogProductId == request.CatalogProductId, cancellationToken)) throw new ApplicationConflictException("الصنف مرتبط بالمورد بالفعل.");
        var now = clock.UtcNow;
        var item = new SupplierProductAssociation { Id = Guid.NewGuid(), SupplierId = supplierId, CatalogProductId = request.CatalogProductId, SupplierProductCode = Clean(request.SupplierProductCode), LastBuyPrice = request.LastBuyPrice, Notes = Clean(request.Notes), CreatedAtUtc = now, UpdatedAtUtc = now };
        dbContext.SupplierProductAssociations.Add(item);
        auditService.Record(new AuditEventData("SUPPLIER_PRODUCT_ASSOCIATED", "suppliers", "supplier_product_add", "SUCCESS", ResourceType: "supplier_product_association", ResourceId: item.Id.ToString(), After: Evidence(("supplierId", supplierId), ("catalogProductId", request.CatalogProductId))));
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapAssociation(item);
    }

    public async Task<PagedResult<PurchaseResponse>> QueryPurchasesAsync(QueryPurchasesRequest request, CancellationToken cancellationToken = default)
    {
        Require("purchases.view");
        var page = request.ToPageRequest();
        var query = dbContext.PurchaseDocuments.AsNoTracking().Include(x => x.Lines).AsQueryable();
        if (request.SupplierId.HasValue) query = query.Where(x => x.SupplierId == request.SupplierId.Value);
        if (!string.IsNullOrWhiteSpace(request.Status) && Enum.TryParse<PurchaseDocumentStatus>(request.Status, true, out var status)) query = query.Where(x => x.Status == status);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(x => x.UpdatedAtUtc).ThenByDescending(x => x.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<PurchaseResponse>(items.Select(MapPurchase).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<PurchaseResponse> CreatePurchaseAsync(CreatePurchaseRequest request, CancellationToken cancellationToken = default)
    {
        Require("purchases.create");
        var supplier = await dbContext.Suppliers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.SupplierId && x.Lifecycle == SupplierLifecycle.Active, cancellationToken) ?? throw new ApplicationNotFoundException("المورد غير موجود أو غير نشط.");
        var store = await dbContext.StoreLocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.StoreLocationId, cancellationToken) ?? throw new ApplicationNotFoundException("المخزن غير موجود.");
        if (store.Lifecycle != StoreLocationLifecycle.Active) throw new ApplicationBlockedException("لا يمكن إنشاء مشتريات على مخزن غير نشط.", ["INV-D09"]);
        if (request.InvoiceDate == default) throw Validation("invoiceDate", "تاريخ الفاتورة مطلوب.");
        var idempotency = Required(request.IdempotencyKey, "idempotencyKey");
        var existing = await dbContext.PurchaseDocuments.Include(x => x.Lines).SingleOrDefaultAsync(x => x.IdempotencyKey == idempotency, cancellationToken);
        if (existing is not null)
        {
            if (!MatchesPurchase(existing, request)) throw new ApplicationConflictException("مفتاح فاتورة الشراء مستخدم بطلب مختلف.");
            return MapPurchase(existing);
        }
        if (await dbContext.PurchaseDocuments.AnyAsync(x => x.SupplierId == supplier.Id && x.StoreLocationId == request.StoreLocationId && x.InvoiceNumber == request.InvoiceNumber.Trim(), cancellationToken)) throw new ApplicationConflictException("رقم الفاتورة مستخدم لهذا المورد والمخزن.");
        if (request.Lines.Count == 0) throw Validation("lines", "فاتورة الشراء تحتاج سطرًا واحدًا على الأقل.");
        var lines = new List<PurchaseLine>();
        decimal subtotal = 0;
        var lineNumber = 1;
        foreach (var input in request.Lines)
        {
            _ = await dbContext.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == input.CatalogProductId, cancellationToken) ?? throw new ApplicationNotFoundException("الصنف في سطر الشراء غير موجود.");
            _ = await dbContext.UnitDefinitions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == input.UnitDefinitionId, cancellationToken) ?? throw new ApplicationNotFoundException("وحدة سطر الشراء غير موجودة.");
            var quantity = ParsePositive(input.QuantityText, "quantityText");
            if (!quantity.TryToPostgresDecimal(out var quantityDecimal)) throw new ApplicationBlockedException("الكمية لا يمكن تمثيلها ككمية تشغيلية بدون تقريب.", ["PUR-D04"]);
            var lineTotal = quantityDecimal * input.UnitCost;
            if (lineTotal < 0) throw Validation("unitCost", "سعر الشراء لا يمكن أن يكون سالبًا.");
            subtotal += lineTotal;
            lines.Add(new PurchaseLine { Id = Guid.NewGuid(), LineNumber = lineNumber++, CatalogProductId = input.CatalogProductId, UnitDefinitionId = input.UnitDefinitionId, PackagingDefinitionId = input.PackagingDefinitionId, PackagingVersionNumber = input.PackagingVersionNumber, PackagingSnapshotJson = Clean(input.PackagingSnapshotJson), QuantityText = input.QuantityText.Trim(), BonusQuantityText = Clean(input.BonusQuantityText), UnitCost = input.UnitCost, LineTotal = lineTotal, ExpiryDate = input.ExpiryDate, BatchReference = Clean(input.BatchReference), LegacyCounterId = input.LegacyCounterId, LegacyQuantityRaw = input.QuantityText.Trim(), LegacyUnitRaw = input.UnitDefinitionId.ToString(), Notes = Clean(input.Notes) });
        }
        var now = clock.UtcNow;
        var document = new PurchaseDocument { Id = Guid.NewGuid(), SupplierId = supplier.Id, StoreLocationId = request.StoreLocationId, InvoiceNumber = request.InvoiceNumber.Trim(), InvoiceDate = request.InvoiceDate, Status = PurchaseDocumentStatus.Draft, Subtotal = subtotal, DiscountTotal = 0, ChargesTotal = 0, GrandTotal = subtotal, Notes = Clean(request.Notes), IdempotencyKey = idempotency, CreatedByUserId = currentUser.UserId, CreatedAtUtc = now, UpdatedAtUtc = now, Lines = lines };
        dbContext.PurchaseDocuments.Add(document);
        auditService.Record(new AuditEventData("PURCHASE_DRAFT_CREATED", "purchases", "purchase_create", "SUCCESS", ResourceType: "purchase_document", ResourceId: document.Id.ToString(), After: Evidence(("supplierId", document.SupplierId), ("invoiceNumber", document.InvoiceNumber), ("grandTotal", document.GrandTotal))));
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapPurchase(document);
    }

    public async Task<PurchaseResponse> SubmitPurchaseAsync(Guid purchaseId, CancellationToken cancellationToken = default)
    {
        Require("purchases.review");
        var item = await dbContext.PurchaseDocuments.Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == purchaseId, cancellationToken) ?? throw new ApplicationNotFoundException("فاتورة الشراء غير موجودة.");
        if (item.Status != PurchaseDocumentStatus.Draft) throw new ApplicationConflictException("لا يمكن إرسال فاتورة غير موجودة في المسودة للمراجعة.");
        item.Status = PurchaseDocumentStatus.Review; item.UpdatedAtUtc = clock.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapPurchase(item);
    }

    public async Task<PurchaseResponse> ApprovePurchaseAsync(Guid purchaseId, CancellationToken cancellationToken = default)
    {
        Require("purchases.approve");
        var item = await dbContext.PurchaseDocuments.Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == purchaseId, cancellationToken) ?? throw new ApplicationNotFoundException("فاتورة الشراء غير موجودة.");
        if (item.Status != PurchaseDocumentStatus.Review) throw new ApplicationConflictException("اعتماد المشتريات يبدأ بعد المراجعة.");
        item.Status = PurchaseDocumentStatus.Approved; item.ApprovedByUserId = currentUser.UserId; item.ApprovedAtUtc = clock.UtcNow; item.UpdatedAtUtc = clock.UtcNow;
        auditService.Record(new AuditEventData("PURCHASE_APPROVED", "purchases", "purchase_approve", "SUCCESS", ResourceType: "purchase_document", ResourceId: item.Id.ToString()));
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapPurchase(item);
    }

    public async Task<ReceiptResponse> ReceiveAsync(Guid purchaseId, CreateReceiptRequest request, CancellationToken cancellationToken = default)
    {
        Require("purchases.receive");
        Require("inventory.stock.adjust");
        var key = Required(request.IdempotencyKey, "idempotencyKey");
        await using var lockHandle = await AcquirePurchaseLockAsync(purchaseId, cancellationToken);
        var purchase = await dbContext.PurchaseDocuments.Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == purchaseId, cancellationToken) ?? throw new ApplicationNotFoundException("فاتورة الشراء غير موجودة.");
        if (purchase.Status == PurchaseDocumentStatus.PostingFailed) Require("purchases.recovery");
        if (purchase.Status is not (PurchaseDocumentStatus.Approved or PurchaseDocumentStatus.Receiving or PurchaseDocumentStatus.PostingFailed)) throw new ApplicationConflictException("الفاتورة ليست جاهزة للاستلام.");
        var existing = await dbContext.GoodsReceipts.Include(x => x.Lines).SingleOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);
        if (existing is not null)
        {
            if (!MatchesReceipt(existing, request)) throw new ApplicationConflictException("مفتاح محضر الاستلام مستخدم بطلب مختلف.");
            if (existing.Status != GoodsReceiptStatus.PostingFailed) return MapReceipt(existing);
        }
        if (request.Lines.Count == 0) throw Validation("lines", "محضر الاستلام يحتاج سطرًا واحدًا على الأقل.");
        var receipt = existing ?? new GoodsReceipt { Id = Guid.NewGuid(), PurchaseDocumentId = purchase.Id, IdempotencyKey = key, Status = GoodsReceiptStatus.Posting, CreatedByUserId = currentUser.UserId, CreatedAtUtc = clock.UtcNow, UpdatedAtUtc = clock.UtcNow };
        if (existing is null)
        {
            foreach (var input in request.Lines)
            {
                var line = purchase.Lines.SingleOrDefault(x => x.Id == input.PurchaseLineId) ?? throw new ApplicationNotFoundException("سطر الشراء غير موجود.");
                if (line.UnitDefinitionId != input.UnitDefinitionId) throw new ApplicationBlockedException("لا يمكن تغيير وحدة الشراء أثناء الاستلام بدون تحويل عبوة معتمد.", ["PUR-D04"]);
                var quantity = ParsePositive(input.QuantityText, "quantityText");
                var alreadyReceived = await SumReceiptQuantityAsync(line.Id, cancellationToken);
                var requestedTotal = alreadyReceived.Add(quantity);
                var ordered = ParsePositive(line.QuantityText, "quantityText");
                if (requestedTotal.Subtract(ordered).IsNegative is false && !requestedTotal.Subtract(ordered).IsZero) throw new ApplicationConflictException("كمية الاستلام تتجاوز كمية الشراء.");
                receipt.Lines.Add(new GoodsReceiptLine { Id = Guid.NewGuid(), PurchaseLineId = line.Id, StockIdentityId = input.StockIdentityId, UnitDefinitionId = input.UnitDefinitionId, QuantityText = input.QuantityText.Trim() });
            }
            dbContext.GoodsReceipts.Add(receipt);
        }
        receipt.Status = GoodsReceiptStatus.Posting; receipt.LastPostingError = null; receipt.UpdatedAtUtc = clock.UtcNow;
        purchase.Status = PurchaseDocumentStatus.Receiving; purchase.UpdatedAtUtc = clock.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        foreach (var line in receipt.Lines)
        {
            if (line.InventoryMovementId.HasValue) continue;
            try
            {
                var movement = await inventory.PostMovementAsync(new PostStockMovementRequest { StockIdentityId = line.StockIdentityId, UnitDefinitionId = line.UnitDefinitionId, MovementType = StockMovementType.Receipt, QuantityText = line.QuantityText, SourceModule = "Purchases", SourceDocumentId = purchase.Id.ToString(), SourceLineId = line.Id.ToString(), PostingVersion = 1, IdempotencyKey = $"purchase-receipt:{receipt.Id}:{line.Id}", Reason = $"استلام فاتورة {purchase.InvoiceNumber}" }, cancellationToken);
                line.InventoryMovementId = movement.Id;
            }
            catch (Exception ex)
            {
                line.PostingError = ex.Message;
                receipt.LastPostingError = ex.Message;
                receipt.Status = GoodsReceiptStatus.PostingFailed;
                purchase.Status = PurchaseDocumentStatus.PostingFailed;
                purchase.LastPostingError = ex.Message;
                receipt.UpdatedAtUtc = clock.UtcNow; purchase.UpdatedAtUtc = clock.UtcNow;
                await dbContext.SaveChangesAsync(cancellationToken);
                return MapReceipt(receipt);
            }
        }
        receipt.Status = GoodsReceiptStatus.Posted; receipt.PostedAtUtc = clock.UtcNow; receipt.UpdatedAtUtc = clock.UtcNow;
        receipt.FinancialStatus = "FinancialPostingPending";
        var allPosted = true;
        foreach (var purchaseLine in purchase.Lines)
        {
            var received = await SumReceiptQuantityAsync(purchaseLine.Id, cancellationToken);
            var ordered = ParsePositive(purchaseLine.QuantityText, "quantityText");
            if (!received.Equals(ordered)) { allPosted = false; break; }
        }
        purchase.Status = allPosted ? PurchaseDocumentStatus.Posted : PurchaseDocumentStatus.Receiving;
        purchase.UpdatedAtUtc = clock.UtcNow;
        auditService.Record(new AuditEventData("PURCHASE_RECEIPT_POSTED", "purchases", "purchase_receive", "SUCCESS", ResourceType: "goods_receipt", ResourceId: receipt.Id.ToString(), SourceReference: $"Purchases:{purchase.Id}"));
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapReceipt(receipt);
    }

    public async Task<PurchaseReturnResponse> ReturnAsync(Guid purchaseId, CreateReturnRequest request, CancellationToken cancellationToken = default)
    {
        Require("purchases.return");
        Require("inventory.stock.adjust");
        var key = Required(request.IdempotencyKey, "idempotencyKey");
        var reason = Required(request.Reason, "reason");
        await using var lockHandle = await AcquirePurchaseLockAsync(purchaseId, cancellationToken);
        var purchase = await dbContext.PurchaseDocuments.Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == purchaseId, cancellationToken) ?? throw new ApplicationNotFoundException("فاتورة الشراء غير موجودة.");
        var existing = await dbContext.PurchaseReturnDocuments.Include(x => x.Lines).SingleOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);
        if (existing is not null)
        {
            if (!MatchesReturn(existing, request, reason)) throw new ApplicationConflictException("مفتاح المرتجع مستخدم بطلب مختلف.");
            if (existing.Status != PurchaseReturnStatus.PostingFailed) return MapReturn(existing);
        }
        if (request.Lines.Count == 0) throw Validation("lines", "المرتجع يحتاج سطرًا واحدًا على الأقل.");
        var document = existing ?? new PurchaseReturnDocument { Id = Guid.NewGuid(), PurchaseDocumentId = purchase.Id, SupplierId = purchase.SupplierId, StoreLocationId = purchase.StoreLocationId, IdempotencyKey = key, Reason = reason, Status = PurchaseReturnStatus.Posting, CreatedByUserId = currentUser.UserId, CreatedAtUtc = clock.UtcNow, UpdatedAtUtc = clock.UtcNow };
        if (existing is null)
        {
            foreach (var input in request.Lines)
            {
                var line = purchase.Lines.SingleOrDefault(x => x.Id == input.OriginalPurchaseLineId) ?? throw new ApplicationNotFoundException("سطر الشراء الأصلي غير موجود.");
                var receiptLine = await dbContext.GoodsReceiptLines.Include(x => x.GoodsReceipt).SingleOrDefaultAsync(x => x.Id == input.OriginalReceiptLineId && x.PurchaseLineId == line.Id && x.GoodsReceipt.Status == GoodsReceiptStatus.Posted, cancellationToken) ?? throw new ApplicationBlockedException("المرتجع يحتاج سطر استلام أصليًا ومرحّلًا.", ["PUR-D05"]);
                if (receiptLine.InventoryMovementId is null) throw new ApplicationBlockedException("سطر الاستلام لا يملك حركة مخزون موثقة.", ["PUR-D05"]);
                if (receiptLine.StockIdentityId != input.StockIdentityId || receiptLine.UnitDefinitionId != input.UnitDefinitionId) throw new ApplicationBlockedException("المرتجع لا يطابق هوية ووحدة الاستلام الأصلية.", ["PUR-D05"]);
                var quantity = ParsePositive(input.QuantityText, "quantityText");
                var alreadyReturned = await SumReturnQuantityAsync(receiptLine.Id, cancellationToken);
                var received = ParsePositive(receiptLine.QuantityText, "quantityText");
                var next = alreadyReturned.Add(quantity);
                if (next.Subtract(received).IsNegative is false && !next.Subtract(received).IsZero) throw new ApplicationConflictException("كمية المرتجع تتجاوز كمية الاستلام الأصلي.");
                document.Lines.Add(new PurchaseReturnLine { Id = Guid.NewGuid(), OriginalPurchaseLineId = line.Id, OriginalReceiptLineId = receiptLine.Id, StockIdentityId = input.StockIdentityId, UnitDefinitionId = input.UnitDefinitionId, QuantityText = input.QuantityText.Trim(), OriginalInventoryMovementId = receiptLine.InventoryMovementId });
            }
            dbContext.PurchaseReturnDocuments.Add(document);
        }
        document.Status = PurchaseReturnStatus.Posting; document.LastPostingError = null; document.UpdatedAtUtc = clock.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        foreach (var line in document.Lines)
        {
            if (line.InventoryMovementId.HasValue) continue;
            try
            {
                var movement = await inventory.PostMovementAsync(new PostStockMovementRequest { StockIdentityId = line.StockIdentityId, UnitDefinitionId = line.UnitDefinitionId, MovementType = StockMovementType.PurchaseReturn, QuantityText = line.QuantityText, SourceModule = "Purchases", SourceDocumentId = document.Id.ToString(), SourceLineId = line.Id.ToString(), OriginalSourceLineId = line.OriginalReceiptLineId.ToString(), OriginalMovementId = line.OriginalInventoryMovementId, PostingVersion = 1, IdempotencyKey = $"purchase-return:{document.Id}:{line.Id}", Reason = reason, ReturnDisposition = ReturnStockDisposition.Available }, cancellationToken);
                line.InventoryMovementId = movement.Id;
            }
            catch (Exception ex)
            {
                line.PostingError = ex.Message; document.LastPostingError = ex.Message; document.Status = PurchaseReturnStatus.PostingFailed; document.UpdatedAtUtc = clock.UtcNow; await dbContext.SaveChangesAsync(cancellationToken); return MapReturn(document);
            }
        }
        document.Status = PurchaseReturnStatus.Posted; document.PostedAtUtc = clock.UtcNow; document.FinancialStatus = "FinancialPostingPending"; document.UpdatedAtUtc = clock.UtcNow;
        auditService.Record(new AuditEventData("PURCHASE_RETURN_POSTED", "purchases", "purchase_return", "SUCCESS", ResourceType: "purchase_return_document", ResourceId: document.Id.ToString(), Reason: reason));
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapReturn(document);
    }

    private async Task<ExactRational> SumReceiptQuantityAsync(Guid purchaseLineId, CancellationToken cancellationToken)
    {
        var values = await dbContext.GoodsReceiptLines.AsNoTracking().Where(x => x.PurchaseLineId == purchaseLineId && x.GoodsReceipt.Status == GoodsReceiptStatus.Posted).Select(x => x.QuantityText).ToListAsync(cancellationToken);
        return values.Aggregate(ExactRational.Zero, (sum, text) => sum.Add(ParsePositive(text, "quantityText")));
    }

    private async Task<ExactRational> SumReturnQuantityAsync(Guid receiptLineId, CancellationToken cancellationToken)
    {
        var values = await dbContext.PurchaseReturnLines.AsNoTracking().Where(x => x.OriginalReceiptLineId == receiptLineId && x.PurchaseReturnDocument.Status == PurchaseReturnStatus.Posted).Select(x => x.QuantityText).ToListAsync(cancellationToken);
        return values.Aggregate(ExactRational.Zero, (sum, text) => sum.Add(ParsePositive(text, "quantityText")));
    }

    private async Task<IAsyncDisposable> AcquirePurchaseLockAsync(Guid purchaseId, CancellationToken cancellationToken)
    {
        var connectionString = dbContext.Database.GetConnectionString() ?? throw new InvalidOperationException("PostgreSQL connection string is not configured.");
        var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using (var command = new NpgsqlCommand("select pg_advisory_lock(hashtextextended(@key, 0));", connection))
        {
            command.Parameters.AddWithValue("key", $"pharmacore:purchases:{purchaseId:N}");
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        return new AdvisoryLockHandle(connection, $"pharmacore:purchases:{purchaseId:N}");
    }

    private sealed class AdvisoryLockHandle(NpgsqlConnection connection, string key) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try { await using var command = new NpgsqlCommand("select pg_advisory_unlock(hashtextextended(@key, 0));", connection); command.Parameters.AddWithValue("key", key); await command.ExecuteNonQueryAsync(); }
            finally { await connection.DisposeAsync(); }
        }
    }

    private void Require(string permission) { if (!currentUser.HasPermission(permission)) throw new ApplicationForbiddenException("ليس لديك الصلاحية المطلوبة."); }
    private static string Required(string? value, string field) => Clean(value) ?? throw Validation(field, "القيمة مطلوبة.");
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static ExactRational ParsePositive(string? text, string field)
    {
        if (!ExactRational.TryParseDecimal(text, out var value) || value.IsZero || value.IsNegative) throw Validation(field, "الكمية يجب أن تكون موجبة وبصيغة عشرية دقيقة بدون تقريب.");
        return value;
    }
    private static ApplicationValidationException Validation(string field, string message) => new(new Dictionary<string, string[]> { [field] = [message] });
    private static bool MatchesPurchase(PurchaseDocument existing, CreatePurchaseRequest request)
        => existing.SupplierId == request.SupplierId && existing.StoreLocationId == request.StoreLocationId && existing.InvoiceNumber == request.InvoiceNumber.Trim() && existing.InvoiceDate == request.InvoiceDate && existing.Lines.Count == request.Lines.Count && existing.Lines.OrderBy(x => x.LineNumber).Zip(request.Lines, (stored, incoming) => stored.CatalogProductId == incoming.CatalogProductId && stored.UnitDefinitionId == incoming.UnitDefinitionId && stored.QuantityText == incoming.QuantityText.Trim() && stored.BonusQuantityText == Clean(incoming.BonusQuantityText) && stored.UnitCost == incoming.UnitCost && stored.ExpiryDate == incoming.ExpiryDate && stored.BatchReference == Clean(incoming.BatchReference)).All(x => x);
    private static bool MatchesReceipt(GoodsReceipt existing, CreateReceiptRequest request)
        => existing.Lines.Count == request.Lines.Count && existing.Lines.OrderBy(x => x.PurchaseLineId).Zip(request.Lines.OrderBy(x => x.PurchaseLineId), (stored, incoming) => stored.PurchaseLineId == incoming.PurchaseLineId && stored.StockIdentityId == incoming.StockIdentityId && stored.UnitDefinitionId == incoming.UnitDefinitionId && stored.QuantityText == incoming.QuantityText.Trim()).All(x => x);
    private static bool MatchesReturn(PurchaseReturnDocument existing, CreateReturnRequest request, string reason)
        => string.Equals(existing.Reason, reason, StringComparison.Ordinal) && existing.Lines.Count == request.Lines.Count && existing.Lines.OrderBy(x => x.OriginalPurchaseLineId).Zip(request.Lines.OrderBy(x => x.OriginalPurchaseLineId), (stored, incoming) => stored.OriginalPurchaseLineId == incoming.OriginalPurchaseLineId && stored.OriginalReceiptLineId == incoming.OriginalReceiptLineId && stored.StockIdentityId == incoming.StockIdentityId && stored.UnitDefinitionId == incoming.UnitDefinitionId && stored.QuantityText == incoming.QuantityText.Trim()).All(x => x);
    private static SupplierResponse MapSupplier(Supplier x) => new(x.Id, x.Code, x.NameAr, x.NameEn, x.Phone, x.Address, x.Lifecycle, x.CreatedAtUtc, x.UpdatedAtUtc);
    private static SupplierAssociationResponse MapAssociation(SupplierProductAssociation x) => new(x.Id, x.SupplierId, x.CatalogProductId, x.SupplierProductCode, x.LastBuyPrice, x.Notes, x.IsActive);
    private static PurchaseResponse MapPurchase(PurchaseDocument x) => new(x.Id, x.SupplierId, x.StoreLocationId, x.InvoiceNumber, x.InvoiceDate, x.Status, x.Subtotal, x.DiscountTotal, x.ChargesTotal, x.GrandTotal, x.Notes, x.Lines.OrderBy(l => l.LineNumber).Select(l => new PurchaseLineResponse(l.Id, l.LineNumber, l.CatalogProductId, l.UnitDefinitionId, l.QuantityText, l.BonusQuantityText, l.UnitCost, l.LineTotal, l.ExpiryDate, l.BatchReference, l.PackagingDefinitionId, l.PackagingVersionNumber)).ToList(), x.CreatedAtUtc, x.UpdatedAtUtc);
    private static ReceiptResponse MapReceipt(GoodsReceipt x) => new(x.Id, x.PurchaseDocumentId, x.IdempotencyKey, x.Status, x.FinancialStatus, x.Lines.Select(l => new ReceiptLineResponse(l.Id, l.PurchaseLineId, l.StockIdentityId, l.UnitDefinitionId, l.QuantityText, l.InventoryMovementId, l.PostingError)).ToList(), x.LastPostingError, x.CreatedAtUtc, x.PostedAtUtc);
    private static PurchaseReturnResponse MapReturn(PurchaseReturnDocument x) => new(x.Id, x.PurchaseDocumentId, x.IdempotencyKey, x.Status, x.FinancialStatus, x.Lines.Select(l => new ReturnLineResponse(l.Id, l.OriginalPurchaseLineId, l.OriginalReceiptLineId, l.QuantityText, l.InventoryMovementId, l.PostingError)).ToList(), x.LastPostingError, x.CreatedAtUtc, x.PostedAtUtc);
    private static AuditEvidence Evidence(params (string Name, object? Value)[] fields) => AuditEvidence.Fields(fields);
}
