using System.Data;
using System.Globalization;
using System.Text.Json;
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
using PharmaCore.Api.Modules.ProductsCatalog.Interfaces;
using PharmaCore.Api.Modules.CashFinancial.Interfaces;
using PharmaCore.Api.Modules.CashFinancial.DTOs;
using PharmaCore.Api.Modules.CashFinancial.Entities;

namespace PharmaCore.Api.Modules.SuppliersPurchases.Services;

public sealed class SuppliersPurchasesService(
    PharmaCoreDbContext dbContext,
    IInventoryCoreService inventory,
    IProductPackagingReader packagingReader,
    ICurrentUserContext currentUser,
    IAuditService auditService,
    IClock clock,
    ICashFinancialService cashFinancial,
    IPharmacyCalendar pharmacyCalendar) : ISuppliersPurchasesService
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
            query = query.Where(x => EF.Functions.ILike(x.Code, $"%{search}%") || EF.Functions.ILike(x.NameAr, $"%{search}%") || (x.NameEn != null && EF.Functions.ILike(x.NameEn, $"%{search}%")));
        }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.NameAr).ThenBy(x => x.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        var tokens = await dbContext.Suppliers.AsNoTracking().Where(x => items.Select(i => i.Id).Contains(x.Id)).Select(x => new { x.Id, Token = EF.Property<uint>(x, "xmin") }).ToDictionaryAsync(x => x.Id, x => x.Token, cancellationToken);
        var associationCounts = await dbContext.SupplierProductAssociations.AsNoTracking().Where(x => items.Select(i => i.Id).Contains(x.SupplierId)).GroupBy(x => x.SupplierId).Select(x => new { SupplierId = x.Key, Count = x.Count() }).ToDictionaryAsync(x => x.SupplierId, x => x.Count, cancellationToken);
        return new PagedResult<SupplierResponse>(items.Select(x => MapSupplier(x, tokens[x.Id], associationCounts.GetValueOrDefault(x.Id))).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<SupplierResponse> GetSupplierAsync(Guid supplierId, CancellationToken cancellationToken = default)
    {
        Require("suppliers.view");
        var supplier = await dbContext.Suppliers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == supplierId, cancellationToken) ?? throw new ApplicationNotFoundException("المورد غير موجود.");
        var token = await dbContext.Suppliers.AsNoTracking().Where(x => x.Id == supplierId).Select(x => EF.Property<uint>(x, "xmin")).SingleAsync(cancellationToken);
        var count = await dbContext.SupplierProductAssociations.AsNoTracking().CountAsync(x => x.SupplierId == supplierId, cancellationToken);
        return MapSupplier(supplier, token, count);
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
        return MapSupplier(supplier, GetConcurrencyToken(supplier), 0);
    }

    public async Task<SupplierResponse> UpdateSupplierAsync(Guid supplierId, UpdateSupplierRequest request, CancellationToken cancellationToken = default)
    {
        Require("suppliers.edit");
        var supplier = await dbContext.Suppliers.SingleOrDefaultAsync(x => x.Id == supplierId, cancellationToken) ?? throw new ApplicationNotFoundException("المورد غير موجود.");
        var code = Required(request.Code, "code");
        if (request.ConcurrencyToken == 0) throw Validation("concurrencyToken", "رمز التزامن مطلوب.");
        if (await dbContext.Suppliers.AnyAsync(x => x.Id != supplierId && x.Code == code, cancellationToken)) throw new ApplicationConflictException("كود المورد مستخدم بالفعل.");
        dbContext.Entry(supplier).Property<uint>("xmin").OriginalValue = request.ConcurrencyToken;
        supplier.Code = code; supplier.NameAr = Required(request.NameAr, "nameAr"); supplier.NameEn = Clean(request.NameEn); supplier.Phone = Clean(request.Phone); supplier.Address = Clean(request.Address); if (request.Lifecycle != SupplierLifecycle.Blocked) supplier.LegacyReviewReason = null; supplier.Lifecycle = request.Lifecycle; supplier.UpdatedByUserId = currentUser.UserId; supplier.UpdatedAtUtc = clock.UtcNow;
        auditService.Record(new AuditEventData("SUPPLIER_UPDATED", "suppliers", "supplier_edit", "SUCCESS", ResourceType: "supplier", ResourceId: supplier.Id.ToString(), After: Evidence(("code", supplier.Code), ("lifecycle", supplier.Lifecycle.ToString()))));
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapSupplier(supplier, GetConcurrencyToken(supplier), await dbContext.SupplierProductAssociations.CountAsync(x => x.SupplierId == supplierId, cancellationToken));
    }

    public async Task<BulkSupplierLifecycleResponse> BulkSetSupplierLifecycleAsync(BulkSupplierLifecycleRequest request, CancellationToken cancellationToken = default)
    {
        Require("suppliers.edit"); var requestedIds = request.SupplierIds ?? []; var ids = requestedIds.Distinct().ToArray(); if (ids.Length == 0 || ids.Length > 200 || ids.Length != requestedIds.Count) throw Validation("supplierIds", "اختر من 1 إلى 200 مورد بدون تكرار."); if (!Enum.IsDefined(request.Lifecycle)) throw Validation("lifecycle", "حالة المورد غير مدعومة."); var reason = Required(request.Reason, "reason"); if (reason.Length > 500) throw Validation("reason", "السبب طويل أكثر من اللازم.");
        await using var tx = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken); var rows = await dbContext.Suppliers.Where(x => ids.Contains(x.Id)).OrderBy(x => x.Id).ToListAsync(cancellationToken); if (rows.Count != ids.Length) throw new ApplicationNotFoundException("بعض الموردين المحددين لم يعودوا موجودين.");
        foreach (var row in rows) { row.Lifecycle = request.Lifecycle; if (request.Lifecycle != SupplierLifecycle.Blocked) row.LegacyReviewReason = null; row.UpdatedByUserId = currentUser.UserId; row.UpdatedAtUtc = clock.UtcNow; }
        auditService.Record(new AuditEventData("SUPPLIER_LIFECYCLE_BULK_UPDATED", "suppliers", "supplier_bulk_lifecycle", "SUCCESS", Reason: reason, After: Evidence(("supplierIds", ids), ("lifecycle", request.Lifecycle.ToString()), ("changedCount", rows.Count)))); await dbContext.SaveChangesAsync(cancellationToken); await tx.CommitAsync(cancellationToken); return new(rows.Count, rows.Select(x => x.Id).ToArray(), request.Lifecycle);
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
        return MapAssociation(item, GetConcurrencyToken(item));
    }

    public async Task<PagedResult<SupplierAssociationResponse>> QueryAssociationsAsync(Guid supplierId, QuerySupplierAssociationsRequest request, CancellationToken cancellationToken = default)
    {
        Require("suppliers.associations.view");
        _ = await dbContext.Suppliers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == supplierId, cancellationToken) ?? throw new ApplicationNotFoundException("المورد غير موجود.");
        var page = request.ToPageRequest();
        var query = dbContext.SupplierProductAssociations.AsNoTracking().Where(x => x.SupplierId == supplierId);
        if (request.IsActive.HasValue) query = query.Where(x => x.IsActive == request.IsActive.Value);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.CatalogProductId).ThenBy(x => x.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        var tokens = await dbContext.SupplierProductAssociations.AsNoTracking().Where(x => items.Select(i => i.Id).Contains(x.Id)).Select(x => new { x.Id, Token = EF.Property<uint>(x, "xmin") }).ToDictionaryAsync(x => x.Id, x => x.Token, cancellationToken);
        return new PagedResult<SupplierAssociationResponse>(items.Select(x => MapAssociation(x, tokens[x.Id])).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<SupplierAssociationResponse> UpdateAssociationAsync(Guid supplierId, Guid associationId, UpdateSupplierAssociationRequest request, CancellationToken cancellationToken = default)
    {
        Require("suppliers.associations.edit");
        var item = await dbContext.SupplierProductAssociations.SingleOrDefaultAsync(x => x.Id == associationId && x.SupplierId == supplierId, cancellationToken) ?? throw new ApplicationNotFoundException("ربط المورد والصنف غير موجود.");
        if (request.ConcurrencyToken == 0) throw Validation("concurrencyToken", "رمز التزامن مطلوب.");
        dbContext.Entry(item).Property<uint>("xmin").OriginalValue = request.ConcurrencyToken;
        item.SupplierProductCode = Clean(request.SupplierProductCode); item.LastBuyPrice = request.LastBuyPrice; item.Notes = Clean(request.Notes); item.IsActive = request.IsActive; item.UpdatedAtUtc = clock.UtcNow;
        auditService.Record(new AuditEventData("SUPPLIER_PRODUCT_UPDATED", "suppliers", "supplier_product_edit", "SUCCESS", ResourceType: "supplier_product_association", ResourceId: item.Id.ToString(), After: Evidence(("isActive", item.IsActive), ("lastBuyPrice", item.LastBuyPrice))));
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapAssociation(item, GetConcurrencyToken(item));
    }

    public async Task<PagedResult<PurchaseResponse>> QueryPurchasesAsync(QueryPurchasesRequest request, CancellationToken cancellationToken = default)
    {
        Require("purchases.view");
        var page = request.ToPageRequest();
        var query = dbContext.PurchaseDocuments.AsNoTracking().AsQueryable();
        if (request.SupplierId.HasValue) query = query.Where(x => x.SupplierId == request.SupplierId.Value);
        if (!string.IsNullOrWhiteSpace(request.Status) && Enum.TryParse<PurchaseDocumentStatus>(request.Status, true, out var status)) query = query.Where(x => x.Status == status);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(x => x.UpdatedAtUtc).ThenByDescending(x => x.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        var tokens = await dbContext.PurchaseDocuments.AsNoTracking().Where(x => items.Select(i => i.Id).Contains(x.Id)).Select(x => new { x.Id, Token = EF.Property<uint>(x, "xmin") }).ToDictionaryAsync(x => x.Id, x => x.Token, cancellationToken);
        var lineCounts = await dbContext.PurchaseLines.AsNoTracking().Where(x => items.Select(i => i.Id).Contains(x.PurchaseDocumentId)).GroupBy(x => x.PurchaseDocumentId).Select(x => new { PurchaseId = x.Key, Count = x.Count() }).ToDictionaryAsync(x => x.PurchaseId, x => x.Count, cancellationToken);
        return new PagedResult<PurchaseResponse>(items.Select(x => MapPurchase(x, [], tokens[x.Id], lineCounts.GetValueOrDefault(x.Id))).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<PagedResult<LegacyPurchaseEvidenceResponse>> QueryLegacyPurchaseEvidenceAsync(QueryLegacyPurchaseEvidenceRequest request, CancellationToken cancellationToken = default)
    {
        Require("purchases.view");
        var page = request.ToPageRequest();
        var query = dbContext.LegacyPurchaseEvidence.AsNoTracking().AsQueryable();
        if (request.SupplierId.HasValue) query = query.Where(x => x.SupplierId == request.SupplierId.Value);
        if (request.From.HasValue) query = query.Where(x => x.DocumentDate >= request.From.Value);
        if (request.To.HasValue) query = query.Where(x => x.DocumentDate <= request.To.Value);
        if (!string.IsNullOrWhiteSpace(request.Kind)) query = query.Where(x => x.DocumentKind == request.Kind);
        if (!string.IsNullOrWhiteSpace(request.Search)) { var term = request.Search.Trim(); query = query.Where(x => (x.DocumentNumber != null && EF.Functions.ILike(x.DocumentNumber, $"%{term}%")) || EF.Functions.ILike(x.SourceRecordId, $"%{term}%")); }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(x => x.DocumentDate).ThenBy(x => x.SourceTable).ThenBy(x => x.SourceRecordId)
            .Skip(page.Skip).Take(page.PageSize).Select(x => new LegacyPurchaseEvidenceResponse(x.Id, x.DocumentKind, x.SourceTable, x.SourceRecordId, x.DocumentNumber, x.DocumentDate, x.HistoricalStatus, x.SupplierId, x.StoreLocationId, x.RawHeaderJson, x.MappingReviewJson,
                x.Lines.OrderBy(line => line.SourceRecordId).Select(line => new LegacyPurchaseLineEvidenceResponse(line.SourceRecordId, line.CatalogProductId, line.UnitStatus, line.RawLineJson, line.MappingReviewJson)).ToList())).ToListAsync(cancellationToken);
        return new PagedResult<LegacyPurchaseEvidenceResponse>(items, page.Page, page.PageSize, total);
    }

    public async Task<LegacyPurchaseEvidenceResponse> GetLegacyPurchaseEvidenceAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Require("purchases.view");
        return await dbContext.LegacyPurchaseEvidence.AsNoTracking().Where(x => x.Id == id).Select(x => new LegacyPurchaseEvidenceResponse(x.Id, x.DocumentKind, x.SourceTable, x.SourceRecordId, x.DocumentNumber, x.DocumentDate, x.HistoricalStatus, x.SupplierId, x.StoreLocationId, x.RawHeaderJson, x.MappingReviewJson,
            x.Lines.OrderBy(line => line.SourceRecordId).Select(line => new LegacyPurchaseLineEvidenceResponse(line.SourceRecordId, line.CatalogProductId, line.UnitStatus, line.RawLineJson, line.MappingReviewJson)).ToList())).SingleOrDefaultAsync(cancellationToken)
            ?? throw new ApplicationNotFoundException("المستند التاريخي غير موجود.");
    }

    public async Task<PurchaseResponse> GetPurchaseAsync(Guid purchaseId, CancellationToken cancellationToken = default)
    {
        Require("purchases.view");
        var item = await dbContext.PurchaseDocuments.AsNoTracking().Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == purchaseId, cancellationToken) ?? throw new ApplicationNotFoundException("فاتورة الشراء غير موجودة.");
        var token = await dbContext.PurchaseDocuments.AsNoTracking().Where(x => x.Id == purchaseId).Select(x => EF.Property<uint>(x, "xmin")).SingleAsync(cancellationToken);
        return await MapPurchaseDetailAsync(item, token, cancellationToken);
    }

    public async Task<PurchaseResponse> UpdateDraftAsync(Guid purchaseId, UpdatePurchaseRequest request, CancellationToken cancellationToken = default)
    {
        Require("purchases.edit");
        var item = await dbContext.PurchaseDocuments.Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == purchaseId, cancellationToken) ?? throw new ApplicationNotFoundException("فاتورة الشراء غير موجودة.");
        if (item.Status != PurchaseDocumentStatus.Draft) throw new ApplicationConflictException("لا يمكن تعديل فاتورة بعد إرسالها للمراجعة.");
        if (request.ConcurrencyToken == 0) throw Validation("concurrencyToken", "رمز التزامن مطلوب.");
        dbContext.Entry(item).Property<uint>("xmin").OriginalValue = request.ConcurrencyToken;
        var supplier = await dbContext.Suppliers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.SupplierId && x.Lifecycle == SupplierLifecycle.Active, cancellationToken) ?? throw new ApplicationNotFoundException("المورد غير موجود أو غير نشط.");
        var store = await dbContext.StoreLocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.StoreLocationId, cancellationToken) ?? throw new ApplicationNotFoundException("المخزن غير موجود.");
        if (store.Lifecycle != StoreLocationLifecycle.Active) throw new ApplicationBlockedException("لا يمكن تعديل مشتريات على مخزن غير نشط.", ["INV-D09"]);
        if (request.Lines.Count == 0) throw Validation("lines", "فاتورة الشراء تحتاج سطرًا واحدًا على الأقل.");
        var newLines = await BuildLinesAsync(request.Lines, cancellationToken);
        item.SupplierId = supplier.Id; item.StoreLocationId = store.Id; item.InvoiceNumber = Required(request.InvoiceNumber, "invoiceNumber"); item.InvoiceDate = request.InvoiceDate; item.Notes = Clean(request.Notes);
        var existingLines = item.Lines.OrderBy(line => line.LineNumber).ToList();
        var retainedLines = new List<PurchaseLine>(newLines.Count);
        for (var index = 0; index < newLines.Count; index++)
        {
            if (index < existingLines.Count)
            {
                CopyPurchaseLine(existingLines[index], newLines[index]);
                retainedLines.Add(existingLines[index]);
            }
            else
            {
                var addedLine = newLines[index];
                addedLine.PurchaseDocumentId = item.Id;
                addedLine.PurchaseDocument = item;
                dbContext.PurchaseLines.Add(addedLine);
                retainedLines.Add(addedLine);
            }
        }
        if (existingLines.Count > newLines.Count) dbContext.PurchaseLines.RemoveRange(existingLines.Skip(newLines.Count));
        item.Lines = retainedLines;
        item.Subtotal = newLines.Sum(x => x.LineTotal);
        ValidateDocumentAdjustments(item.Subtotal, request.DiscountTotal, request.ChargesTotal);
        item.DiscountTotal = request.DiscountTotal; item.ChargesTotal = request.ChargesTotal;
        item.GrandTotal = item.Subtotal - item.DiscountTotal + item.ChargesTotal; item.UpdatedAtUtc = clock.UtcNow;
        auditService.Record(new AuditEventData("PURCHASE_DRAFT_UPDATED", "purchases", "purchase_edit", "SUCCESS", ResourceType: "purchase_document", ResourceId: item.Id.ToString(), After: Evidence(("supplierId", item.SupplierId), ("invoiceNumber", item.InvoiceNumber), ("grandTotal", item.GrandTotal))));
        try { await dbContext.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ApplicationConflictException("الفاتورة اتعدلت من مستخدم آخر. أعد تحميلها وحاول مرة أخرى."); }
        var updatedToken = await dbContext.PurchaseDocuments.AsNoTracking().Where(document => document.Id == item.Id).Select(document => EF.Property<uint>(document, "xmin")).SingleAsync(cancellationToken);
        return MapPurchase(item, item.Lines.OrderBy(line => line.LineNumber).Select(line => new PurchaseLineResponse(line.Id, line.LineNumber, line.CatalogProductId, line.UnitDefinitionId, line.QuantityText, line.BonusQuantityText, line.UnitCost, line.LineTotal, line.ExpiryDate, line.BatchReference, line.PackagingDefinitionId, line.PackagingVersionNumber, PackagingSnapshotJson: line.PackagingSnapshotJson)).ToList(), updatedToken, item.Lines.Count);
    }

    public async Task<PurchaseResponse> CancelAsync(Guid purchaseId, CancelPurchaseRequest request, CancellationToken cancellationToken = default)
    {
        Require("purchases.cancel");
        var item = await dbContext.PurchaseDocuments.Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == purchaseId, cancellationToken) ?? throw new ApplicationNotFoundException("فاتورة الشراء غير موجودة.");
        if (request.ConcurrencyToken == 0) throw Validation("concurrencyToken", "رمز التزامن مطلوب.");
        dbContext.Entry(item).Property<uint>("xmin").OriginalValue = request.ConcurrencyToken;
        if (item.Status is PurchaseDocumentStatus.Posted or PurchaseDocumentStatus.Receiving or PurchaseDocumentStatus.PostingFailed or PurchaseDocumentStatus.Cancelled) throw new ApplicationConflictException("لا يمكن إلغاء فاتورة لها أثر استلام أو ترحيل.");
        item.Status = PurchaseDocumentStatus.Cancelled; item.LastPostingError = Clean(request.Reason); item.UpdatedAtUtc = clock.UtcNow;
        auditService.Record(new AuditEventData("PURCHASE_CANCELLED", "purchases", "purchase_cancel", "SUCCESS", ResourceType: "purchase_document", ResourceId: item.Id.ToString(), Reason: request.Reason.Trim()));
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapPurchase(item, [], GetConcurrencyToken(item), item.Lines.Count);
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
            var approvedPackaging = await packagingReader.GetApprovedSnapshotAsync(input.CatalogProductId, cancellationToken) ?? throw new ApplicationBlockedException("الصنف لا يملك تعريف عبوة معتمدًا للشراء.", ["PUR-D04"]);
            var approvedLevel = approvedPackaging.Levels.SingleOrDefault(level => level.Unit.Id == input.UnitDefinitionId);
            if (approvedLevel is null || !approvedLevel.Purchasable) throw new ApplicationBlockedException("الوحدة المختارة غير مسموح بها للشراء في تعريف العبوة المعتمد.", ["PUR-D04"]);
            var quantity = ParsePositive(input.QuantityText, "quantityText");
            if (!quantity.TryToPostgresDecimal(out var quantityDecimal)) throw new ApplicationBlockedException("الكمية لا يمكن تمثيلها ككمية تشغيلية بدون تقريب.", ["PUR-D04"]);
            var lineTotal = quantityDecimal * input.UnitCost;
            if (lineTotal < 0) throw Validation("unitCost", "سعر الشراء لا يمكن أن يكون سالبًا.");
            subtotal += lineTotal;
            lines.Add(new PurchaseLine { Id = Guid.NewGuid(), LineNumber = lineNumber++, CatalogProductId = input.CatalogProductId, UnitDefinitionId = input.UnitDefinitionId, PackagingDefinitionId = approvedPackaging.DefinitionId, PackagingVersionNumber = approvedPackaging.VersionNumber, PackagingSnapshotJson = JsonSerializer.Serialize(approvedPackaging), QuantityText = input.QuantityText.Trim(), BonusQuantityText = Clean(input.BonusQuantityText), UnitCost = input.UnitCost, LineTotal = lineTotal, ExpiryDate = input.ExpiryDate, BatchReference = Clean(input.BatchReference), LegacyCounterId = input.LegacyCounterId, LegacyQuantityRaw = input.QuantityText.Trim(), LegacyUnitRaw = input.UnitDefinitionId.ToString(), Notes = Clean(input.Notes) });
        }
        ValidateDocumentAdjustments(subtotal, request.DiscountTotal, request.ChargesTotal);
        var now = clock.UtcNow;
        var document = new PurchaseDocument { Id = Guid.NewGuid(), SupplierId = supplier.Id, StoreLocationId = request.StoreLocationId, InvoiceNumber = request.InvoiceNumber.Trim(), InvoiceDate = request.InvoiceDate, Status = PurchaseDocumentStatus.Draft, Subtotal = subtotal, DiscountTotal = request.DiscountTotal, ChargesTotal = request.ChargesTotal, GrandTotal = subtotal - request.DiscountTotal + request.ChargesTotal, Notes = Clean(request.Notes), IdempotencyKey = idempotency, CreatedByUserId = currentUser.UserId, CreatedAtUtc = now, UpdatedAtUtc = now, Lines = lines };
        dbContext.PurchaseDocuments.Add(document);
        auditService.Record(new AuditEventData("PURCHASE_DRAFT_CREATED", "purchases", "purchase_create", "SUCCESS", ResourceType: "purchase_document", ResourceId: document.Id.ToString(), After: Evidence(("supplierId", document.SupplierId), ("invoiceNumber", document.InvoiceNumber), ("grandTotal", document.GrandTotal))));
        await dbContext.SaveChangesAsync(cancellationToken);
        var createdToken = await dbContext.PurchaseDocuments.AsNoTracking().Where(item => item.Id == document.Id).Select(item => EF.Property<uint>(item, "xmin")).SingleAsync(cancellationToken);
        return MapPurchase(document, document.Lines.OrderBy(line => line.LineNumber).Select(line => new PurchaseLineResponse(line.Id, line.LineNumber, line.CatalogProductId, line.UnitDefinitionId, line.QuantityText, line.BonusQuantityText, line.UnitCost, line.LineTotal, line.ExpiryDate, line.BatchReference, line.PackagingDefinitionId, line.PackagingVersionNumber, PackagingSnapshotJson: line.PackagingSnapshotJson)).ToList(), createdToken, document.Lines.Count);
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
        var key = Required(request.IdempotencyKey, "idempotencyKey");
        await using var lockHandle = await AcquirePurchaseLockAsync(purchaseId, cancellationToken);
        var purchase = await dbContext.PurchaseDocuments.Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == purchaseId, cancellationToken) ?? throw new ApplicationNotFoundException("فاتورة الشراء غير موجودة.");
        if (purchase.Status == PurchaseDocumentStatus.PostingFailed) Require("purchases.recovery");
        var existing = await dbContext.GoodsReceipts.Include(x => x.Lines).SingleOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);
        if (existing is not null)
        {
            if (!MatchesReceipt(existing, request)) throw new ApplicationConflictException("مفتاح محضر الاستلام مستخدم بطلب مختلف.");
            if (existing.Status != GoodsReceiptStatus.PostingFailed) return MapReceipt(existing);
        }
        if (purchase.Status is not (PurchaseDocumentStatus.Approved or PurchaseDocumentStatus.Receiving or PurchaseDocumentStatus.PostingFailed)) throw new ApplicationConflictException("الفاتورة ليست جاهزة للاستلام.");
        if (string.IsNullOrWhiteSpace(request.PaymentAmountText) && request.CashDrawerAccountId.HasValue) throw Validation("paymentAmountText", "أدخل قيمة الدفعة أو اترك درج النقدية فارغًا.");
        if (!string.IsNullOrWhiteSpace(request.PaymentAmountText))
        {
            if (!request.CashDrawerAccountId.HasValue) throw Validation("cashDrawerAccountId", "اختر درج النقدية لدفعة الفاتورة.");
            if (!currentUser.HasPermission("cash.payment.record")) throw new ApplicationForbiddenException("يلزم صلاحية تسجيل دفعة مورد.");
            if (!decimal.TryParse(request.PaymentAmountText, System.Globalization.NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var requestedPayment) || requestedPayment <= 0 || requestedPayment > purchase.GrandTotal || decimal.GetBits(requestedPayment)[3] >> 16 > 4) throw Validation("paymentAmountText", "قيمة الدفعة غير صالحة أو أكبر من إجمالي الفاتورة.");
            var paymentAccount = await dbContext.FinancialAccounts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.CashDrawerAccountId && x.StoreLocationId == purchase.StoreLocationId && x.Type == FinancialAccountType.CashDrawer && x.IsActive, cancellationToken);
            if (paymentAccount is null) throw Validation("cashDrawerAccountId", "درج النقدية غير نشط أو لا يخص مخزن الفاتورة.");
            foreach (var purchaseLine in purchase.Lines)
            {
                var current = await SumReceiptQuantityAsync(purchaseLine.Id, null, cancellationToken);
                var currentInput = request.Lines.Where(x => x.PurchaseLineId == purchaseLine.Id).Select(x => ParsePositive(x.QuantityText, "quantityText")).Aggregate(ExactRational.Zero, (sum, item) => sum.Add(item));
                if (!current.Add(currentInput).Equals(ParsePositive(purchaseLine.QuantityText, "quantityText"))) throw Validation("paymentAmountText", "يمكن تسجيل دفعة الفاتورة مع الاستلام النهائي فقط بعد استلام كل الكميات.");
            }
        }
        if (request.Lines.Count == 0) throw Validation("lines", "محضر الاستلام يحتاج سطرًا واحدًا على الأقل.");
        if (existing is null && request.Lines.Any(item => string.IsNullOrWhiteSpace(item.BonusQuantityText))) throw Validation("bonusQuantityText", "سجل كمية البونص المستلمة فعليًا، واكتب صفر لو مفيش بونص.");
        var receipt = existing ?? new GoodsReceipt { Id = Guid.NewGuid(), PurchaseDocumentId = purchase.Id, IdempotencyKey = key, Status = GoodsReceiptStatus.Posting, CashDrawerAccountId = request.CashDrawerAccountId, PaymentAmountText = Clean(request.PaymentAmountText), CreatedByUserId = currentUser.UserId, CreatedAtUtc = clock.UtcNow, UpdatedAtUtc = clock.UtcNow };
        if (existing is null)
        {
            foreach (var input in request.Lines)
            {
                var line = purchase.Lines.SingleOrDefault(x => x.Id == input.PurchaseLineId) ?? throw new ApplicationNotFoundException("سطر الشراء غير موجود.");
                if (line.UnitDefinitionId != input.UnitDefinitionId) throw new ApplicationBlockedException("لا يمكن تغيير وحدة الشراء أثناء الاستلام بدون تحويل عبوة معتمد.", ["PUR-D04"]);
                var quantity = ParsePositive(input.QuantityText, "quantityText");
                if (!ExactRational.TryParseDecimal(input.BonusQuantityText, out var bonusQuantity) || bonusQuantity.IsNegative)
                    throw Validation("bonusQuantityText", "كمية البونص المستلمة لازم تكون صفر أو رقم موجب واضح.");
                var alreadyReceived = await SumReceiptQuantityAsync(line.Id, null, cancellationToken);
                var requestedTotal = alreadyReceived.Add(quantity);
                var ordered = ParsePositive(line.QuantityText, "quantityText");
                if (requestedTotal.Subtract(ordered).IsNegative is false && !requestedTotal.Subtract(ordered).IsZero) throw new ApplicationConflictException("كمية الاستلام تتجاوز كمية الشراء.");
                var alreadyReceivedBonus = await SumReceiptBonusQuantityAsync(line.Id, null, cancellationToken);
                if (input.BonusQuantityText is null) throw Validation("bonusQuantityText", "سجل كمية البونص المستلمة فعليًا، واكتب صفر لو مفيش بونص.");
                var orderedBonus = string.IsNullOrWhiteSpace(line.BonusQuantityText) ? ExactRational.Zero : ParseNonNegative(line.BonusQuantityText, "bonusQuantityText");
                if (alreadyReceivedBonus.Add(bonusQuantity).Subtract(orderedBonus).IsNegative is false && !alreadyReceivedBonus.Add(bonusQuantity).Subtract(orderedBonus).IsZero)
                    throw new ApplicationConflictException("كمية البونص المستلمة تتجاوز البونص المسجل على الفاتورة.");
                receipt.Lines.Add(new GoodsReceiptLine { Id = Guid.NewGuid(), PurchaseLineId = line.Id, StockIdentityId = input.StockIdentityId, UnitDefinitionId = input.UnitDefinitionId, QuantityText = input.QuantityText.Trim(), BonusQuantityText = input.BonusQuantityText.Trim(), CostStatus = "Unknown" });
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
                var purchaseLine = purchase.Lines.Single(x => x.Id == line.PurchaseLineId);
                var movement = await inventory.PostPurchaseReceiptAsync(new InventoryPurchaseReceiptPostingRequest(line.StockIdentityId, line.UnitDefinitionId, line.QuantityText, purchase.Id, line.PurchaseLineId, receipt.Id, line.Id, 1, $"purchase-receipt:{receipt.Id}:{line.Id}", $"استلام فاتورة {purchase.InvoiceNumber}", line.BonusQuantityText, GetAllocatedAcquisitionUnitCost(purchase, purchaseLine)), cancellationToken);
                line.InventoryMovementId = movement.Id;
                line.CostStatus = movement.CostStatus.ToString();
                line.CostAmount = movement.CostAmountText is null ? null : decimal.Parse(movement.CostAmountText, CultureInfo.InvariantCulture);
                line.CostSourceAmount = line.CostAmount;
            }
            catch (ApplicationForbiddenException)
            {
                receipt.LastPostingError = "ليس لديك صلاحية ترحيل حركة استلام المشتريات.";
                receipt.Status = GoodsReceiptStatus.PostingFailed;
                purchase.Status = PurchaseDocumentStatus.PostingFailed;
                purchase.LastPostingError = receipt.LastPostingError;
                receipt.UpdatedAtUtc = clock.UtcNow; purchase.UpdatedAtUtc = clock.UtcNow;
                await dbContext.SaveChangesAsync(cancellationToken);
                throw;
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
                var received = await SumReceiptQuantityAsync(purchaseLine.Id, receipt.Id, cancellationToken);
            var ordered = ParsePositive(purchaseLine.QuantityText, "quantityText");
            if (!received.Equals(ordered)) { allPosted = false; break; }
        }
        purchase.Status = allPosted ? PurchaseDocumentStatus.Posted : PurchaseDocumentStatus.Receiving;
        if (allPosted)
        {
            await using var financialTransaction = await dbContext.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
            try
            {
                await cashFinancial.PostReceivedPurchasePayableAsync(purchase.Id, purchase.SupplierId, purchase.InvoiceDate, purchase.GrandTotal, cancellationToken);
                if (!string.IsNullOrWhiteSpace(request.PaymentAmountText))
                {
                    if (!request.CashDrawerAccountId.HasValue || !decimal.TryParse(request.PaymentAmountText, System.Globalization.NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var paid) || paid <= 0 || paid > purchase.GrandTotal || decimal.GetBits(paid)[3] >> 16 > 4) throw Validation("paymentAmountText", "قيمة الدفعة غير صالحة أو أكبر من إجمالي الفاتورة.");
                    var payable = await dbContext.SupplierPayables.SingleAsync(x => x.SourceDocumentId == purchase.Id.ToString(), cancellationToken);
                    await cashFinancial.PaySupplierAsync(purchase.SupplierId, new SupplierPaymentRequest(purchase.StoreLocationId, FinancialAccountType.CashDrawer, request.CashDrawerAccountId, paid.ToString("0.####", CultureInfo.InvariantCulture), $"purchase-receipt-payment:{receipt.Id}", purchase.InvoiceNumber, [new SupplierPaymentAllocationRequest(payable.Id, paid.ToString("0.####", CultureInfo.InvariantCulture))]), cancellationToken);
                }
                receipt.FinancialStatus = "PayablePosted";
            }
            catch (ApplicationConflictException ex)
            {
                receipt.FinancialStatus = "FinancialReviewRequired";
                receipt.LastPostingError = ex.Message;
            }
            purchase.UpdatedAtUtc = clock.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
            await financialTransaction.CommitAsync(cancellationToken);
        }
        purchase.UpdatedAtUtc = clock.UtcNow;
        auditService.Record(new AuditEventData("PURCHASE_RECEIPT_POSTED", "purchases", "purchase_receive", "SUCCESS", ResourceType: "goods_receipt", ResourceId: receipt.Id.ToString(), SourceReference: $"Purchases:{purchase.Id}"));
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapReceipt(receipt);
    }

    public async Task<ReceiptResponse> GetReceiptAsync(Guid purchaseId, Guid receiptId, CancellationToken cancellationToken = default)
    {
        Require("purchases.view");
        var receipt = await dbContext.GoodsReceipts.AsNoTracking().Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == receiptId && x.PurchaseDocumentId == purchaseId, cancellationToken) ?? throw new ApplicationNotFoundException("محضر الاستلام غير موجود.");
        return await MapReceiptAsync(receipt, cancellationToken);
    }

    public async Task<PagedResult<ReceiptResponse>> QueryReceiptsAsync(Guid purchaseId, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        Require("purchases.view");
        _ = await dbContext.PurchaseDocuments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == purchaseId, cancellationToken) ?? throw new ApplicationNotFoundException("فاتورة الشراء غير موجودة.");
        var page = new PageRequest(pageNumber, pageSize);
        var query = dbContext.GoodsReceipts.AsNoTracking().Where(x => x.PurchaseDocumentId == purchaseId);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.Include(x => x.Lines).OrderByDescending(x => x.CreatedAtUtc).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);

        var allLineIds = items.SelectMany(x => x.Lines).Select(l => l.Id).ToList();
        var returnedRows = await dbContext.PurchaseReturnLines.AsNoTracking()
            .Where(r => allLineIds.Contains(r.OriginalReceiptLineId) && r.PurchaseReturnDocument.Status == PurchaseReturnStatus.Posted)
            .Select(r => new { r.OriginalReceiptLineId, r.QuantityText })
            .ToListAsync(cancellationToken);

        var responses = items.Select(x =>
        {
            var lines = x.Lines.Select(l =>
            {
                var received = ParsePositive(l.QuantityText, "quantityText").Add(ParseNonNegative(l.BonusQuantityText, "bonusQuantityText"));
                var returned = returnedRows
                    .Where(r => r.OriginalReceiptLineId == l.Id)
                    .Select(r => ParsePositive(r.QuantityText, "quantityText"))
                    .Aggregate(ExactRational.Zero, (sum, val) => sum.Add(val));
                var returnable = x.Status == GoodsReceiptStatus.Posted ? received.Subtract(returned) : ExactRational.Zero;
                var canViewCost = currentUser.HasPermission("reports.cost.view") || currentUser.HasPermission("purchases.financial.view");
                return new ReceiptLineResponse(l.Id, l.PurchaseLineId, l.StockIdentityId, l.UnitDefinitionId, l.QuantityText, l.InventoryMovementId, l.PostingError, FormatExact(returnable), l.BonusQuantityText, canViewCost ? l.CostStatus : "Unknown", canViewCost ? l.CostAmount?.ToString("0.0000", CultureInfo.InvariantCulture) : null);
            }).ToList();
            return new ReceiptResponse(x.Id, x.PurchaseDocumentId, x.IdempotencyKey, x.Status, x.FinancialStatus, lines, x.LastPostingError, x.CreatedAtUtc, x.PostedAtUtc);
        }).ToList();

        return new PagedResult<ReceiptResponse>(responses, page.Page, page.PageSize, total);
    }

    public async Task<ReceiptResponse> RecoverReceiptAsync(Guid purchaseId, Guid receiptId, CancellationToken cancellationToken = default)
    {
        Require("purchases.recovery");
        var receipt = await dbContext.GoodsReceipts.AsNoTracking().Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == receiptId && x.PurchaseDocumentId == purchaseId, cancellationToken) ?? throw new ApplicationNotFoundException("محضر الاستلام غير موجود.");
        if (receipt.Status != GoodsReceiptStatus.PostingFailed) throw new ApplicationConflictException("محضر الاستلام ليس في حالة فشل قابلة لإعادة المحاولة.");
        return await ReceiveAsync(purchaseId, new CreateReceiptRequest { IdempotencyKey = receipt.IdempotencyKey, CashDrawerAccountId = receipt.CashDrawerAccountId, PaymentAmountText = receipt.PaymentAmountText, Lines = receipt.Lines.Select(x => new CreateReceiptLineRequest { PurchaseLineId = x.PurchaseLineId, StockIdentityId = x.StockIdentityId, UnitDefinitionId = x.UnitDefinitionId, QuantityText = x.QuantityText, BonusQuantityText = x.BonusQuantityText }).ToList() }, cancellationToken);
    }

    public async Task<StockIdentityResponse> CreatePurchaseStockIdentityAsync(Guid purchaseId, CreatePurchaseStockIdentityRequest request, CancellationToken cancellationToken = default)
    {
        Require("purchases.receive");
        return await inventory.CreatePurchaseReceivingStockIdentityAsync(
            new InventoryPurchaseStockIdentityRequest(purchaseId, request.PurchaseLineId, request.ExpiryDate, Clean(request.BatchReference)),
            cancellationToken);
    }

    public async Task<IReadOnlyList<StockIdentityResponse>> GetEligibleStockIdentitiesAsync(Guid purchaseId, CancellationToken cancellationToken = default)
    {
        Require("purchases.receive");
        return await inventory.GetPurchaseEligibleStockIdentitiesAsync(purchaseId, cancellationToken);
    }

    public async Task<PurchaseReturnResponse> ReturnAsync(Guid purchaseId, CreateReturnRequest request, CancellationToken cancellationToken = default)
    {
        Require("purchases.return");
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
                var received = ParsePositive(receiptLine.QuantityText, "quantityText").Add(ParseNonNegative(receiptLine.BonusQuantityText, "bonusQuantityText"));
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
                var movement = await inventory.PostPurchaseReturnAsync(new InventoryPurchaseReturnPostingRequest(line.StockIdentityId, line.UnitDefinitionId, line.QuantityText, document.Id, line.Id, line.OriginalInventoryMovementId!.Value, line.OriginalReceiptLineId, 1, $"purchase-return:{document.Id}:{line.Id}", reason), cancellationToken);
                line.InventoryMovementId = movement.Id;
            }
            catch (ApplicationForbiddenException)
            {
                document.LastPostingError = "ليس لديك صلاحية ترحيل حركة مرتجع المشتريات.";
                document.Status = PurchaseReturnStatus.PostingFailed;
                document.UpdatedAtUtc = clock.UtcNow;
                await dbContext.SaveChangesAsync(cancellationToken);
                throw;
            }
            catch (Exception ex)
            {
                line.PostingError = ex.Message; document.LastPostingError = ex.Message; document.Status = PurchaseReturnStatus.PostingFailed; document.UpdatedAtUtc = clock.UtcNow; await dbContext.SaveChangesAsync(cancellationToken); return MapReturn(document);
            }
        }
        document.Status = PurchaseReturnStatus.Posted; document.PostedAtUtc = clock.UtcNow; document.FinancialStatus = "FinancialPostingPending"; document.UpdatedAtUtc = clock.UtcNow;
        var purchaseLines = await dbContext.PurchaseLines.Where(x => x.PurchaseDocumentId == document.PurchaseDocumentId).ToDictionaryAsync(x => x.Id, cancellationToken);
        var purchaseDocument = await dbContext.PurchaseDocuments.SingleAsync(item => item.Id == document.PurchaseDocumentId, cancellationToken);
        decimal returnValue = 0m;
        foreach (var returnLine in document.Lines)
        {
            var line = purchaseLines[returnLine.OriginalPurchaseLineId];
            var quantity = ParsePositive(returnLine.QuantityText, "quantityText");
            if (!quantity.TryToPostgresDecimal(out var quantityValue)) { returnValue = 0m; document.FinancialStatus = "FinancialReviewRequired"; document.LastPostingError = "كمية المرتجع لا يمكن تمثيلها بدقة مالية من غير تقريب."; break; }
            returnValue += quantityValue * GetAllocatedAcquisitionUnitCost(purchaseDocument, line);
        }
        await using var returnFinancialTransaction = returnValue > 0 ? await dbContext.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken) : null;
        if (returnValue > 0)
        {
            try
            {
                await cashFinancial.PostPurchaseReturnCreditAsync(document.PurchaseDocumentId, document.SupplierId, document.Id, pharmacyCalendar.GetBusinessDate(clock.UtcNow), returnValue, cancellationToken);
                document.FinancialStatus = "SupplierCreditPosted";
            }
            catch (ApplicationConflictException ex)
            {
                document.FinancialStatus = "FinancialReviewRequired";
                document.LastPostingError = ex.Message;
            }
        }
        auditService.Record(new AuditEventData("PURCHASE_RETURN_POSTED", "purchases", "purchase_return", "SUCCESS", ResourceType: "purchase_return_document", ResourceId: document.Id.ToString(), Reason: reason));
        await dbContext.SaveChangesAsync(cancellationToken);
        if (returnFinancialTransaction is not null) await returnFinancialTransaction.CommitAsync(cancellationToken);
        return MapReturn(document);
    }

    public async Task<PurchaseReturnResponse> GetReturnAsync(Guid purchaseId, Guid returnId, CancellationToken cancellationToken = default)
    {
        Require("purchases.view");
        var item = await dbContext.PurchaseReturnDocuments.AsNoTracking().Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == returnId && x.PurchaseDocumentId == purchaseId, cancellationToken) ?? throw new ApplicationNotFoundException("مرتجع المشتريات غير موجود.");
        return MapReturn(item);
    }

    public async Task<PagedResult<PurchaseReturnResponse>> QueryReturnsAsync(Guid purchaseId, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        Require("purchases.view");
        _ = await dbContext.PurchaseDocuments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == purchaseId, cancellationToken) ?? throw new ApplicationNotFoundException("فاتورة الشراء غير موجودة.");
        var page = new PageRequest(pageNumber, pageSize);
        var query = dbContext.PurchaseReturnDocuments.AsNoTracking().Where(x => x.PurchaseDocumentId == purchaseId);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.Include(x => x.Lines).OrderByDescending(x => x.CreatedAtUtc).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<PurchaseReturnResponse>(items.Select(MapReturn).ToList(), page.Page, page.PageSize, total);
    }

    private async Task<ExactRational> SumReceiptQuantityAsync(Guid purchaseLineId, Guid? currentReceiptId, CancellationToken cancellationToken)
    {
        var values = await dbContext.GoodsReceiptLines.AsNoTracking().Where(x => x.PurchaseLineId == purchaseLineId && (x.GoodsReceipt.Status == GoodsReceiptStatus.Posted || (currentReceiptId.HasValue && x.GoodsReceiptId == currentReceiptId.Value))).Select(x => x.QuantityText).ToListAsync(cancellationToken);
        return values.Aggregate(ExactRational.Zero, (sum, text) => sum.Add(ParsePositive(text, "quantityText")));
    }

    private async Task<ExactRational> SumReceiptBonusQuantityAsync(Guid purchaseLineId, Guid? currentReceiptId, CancellationToken cancellationToken)
    {
        var values = await dbContext.GoodsReceiptLines.AsNoTracking().Where(x => x.PurchaseLineId == purchaseLineId && (x.GoodsReceipt.Status == GoodsReceiptStatus.Posted || (currentReceiptId.HasValue && x.GoodsReceiptId == currentReceiptId.Value))).Select(x => x.BonusQuantityText).ToListAsync(cancellationToken);
        return values.Where(text => !string.IsNullOrWhiteSpace(text)).Aggregate(ExactRational.Zero, (sum, text) => sum.Add(ParseNonNegative(text, "bonusQuantityText")));
    }

    private async Task<ExactRational> SumReturnQuantityAsync(Guid receiptLineId, CancellationToken cancellationToken)
    {
        var values = await dbContext.PurchaseReturnLines.AsNoTracking().Where(x => x.OriginalReceiptLineId == receiptLineId && x.PurchaseReturnDocument.Status == PurchaseReturnStatus.Posted).Select(x => x.QuantityText).ToListAsync(cancellationToken);
        return values.Aggregate(ExactRational.Zero, (sum, text) => sum.Add(ParsePositive(text, "quantityText")));
    }

    private async Task<List<PurchaseLine>> BuildLinesAsync(IReadOnlyList<CreatePurchaseLineRequest> inputs, CancellationToken cancellationToken)
    {
        var lines = new List<PurchaseLine>();
        var lineNumber = 1;
        foreach (var input in inputs)
        {
            _ = await dbContext.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == input.CatalogProductId, cancellationToken) ?? throw new ApplicationNotFoundException("الصنف في سطر الشراء غير موجود.");
            _ = await dbContext.UnitDefinitions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == input.UnitDefinitionId, cancellationToken) ?? throw new ApplicationNotFoundException("وحدة سطر الشراء غير موجودة.");
            var approvedPackaging = await packagingReader.GetApprovedSnapshotAsync(input.CatalogProductId, cancellationToken) ?? throw new ApplicationBlockedException("الصنف لا يملك تعريف عبوة معتمدًا للشراء.", ["PUR-D04"]);
            var approvedLevel = approvedPackaging.Levels.SingleOrDefault(level => level.Unit.Id == input.UnitDefinitionId);
            if (approvedLevel is null || !approvedLevel.Purchasable) throw new ApplicationBlockedException("الوحدة المختارة غير مسموح بها للشراء في تعريف العبوة المعتمد.", ["PUR-D04"]);
            var quantity = ParsePositive(input.QuantityText, "quantityText");
            if (!quantity.TryToPostgresDecimal(out var quantityDecimal)) throw new ApplicationBlockedException("الكمية لا يمكن تمثيلها ككمية تشغيلية بدون تقريب.", ["PUR-D04"]);
            var lineTotal = quantityDecimal * input.UnitCost;
            if (lineTotal < 0) throw Validation("unitCost", "سعر الشراء لا يمكن أن يكون سالبًا.");
            lines.Add(new PurchaseLine { Id = Guid.NewGuid(), LineNumber = lineNumber++, CatalogProductId = input.CatalogProductId, UnitDefinitionId = input.UnitDefinitionId, PackagingDefinitionId = approvedPackaging.DefinitionId, PackagingVersionNumber = approvedPackaging.VersionNumber, PackagingSnapshotJson = JsonSerializer.Serialize(approvedPackaging), QuantityText = input.QuantityText.Trim(), BonusQuantityText = Clean(input.BonusQuantityText), UnitCost = input.UnitCost, LineTotal = lineTotal, ExpiryDate = input.ExpiryDate, BatchReference = Clean(input.BatchReference), LegacyCounterId = input.LegacyCounterId, LegacyQuantityRaw = input.QuantityText.Trim(), LegacyUnitRaw = input.UnitDefinitionId.ToString(), Notes = Clean(input.Notes) });
        }
        return lines;
    }

    private static void CopyPurchaseLine(PurchaseLine target, PurchaseLine source)
    {
        target.LineNumber = source.LineNumber;
        target.CatalogProductId = source.CatalogProductId;
        target.UnitDefinitionId = source.UnitDefinitionId;
        target.PackagingDefinitionId = source.PackagingDefinitionId;
        target.PackagingVersionNumber = source.PackagingVersionNumber;
        target.PackagingSnapshotJson = source.PackagingSnapshotJson;
        target.QuantityText = source.QuantityText;
        target.BonusQuantityText = source.BonusQuantityText;
        target.UnitCost = source.UnitCost;
        target.LineTotal = source.LineTotal;
        target.ExpiryDate = source.ExpiryDate;
        target.BatchReference = source.BatchReference;
        target.LegacyCounterId = source.LegacyCounterId;
        target.LegacyQuantityRaw = source.LegacyQuantityRaw;
        target.LegacyUnitRaw = source.LegacyUnitRaw;
        target.Notes = source.Notes;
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
    private static ExactRational ParseNonNegative(string? text, string field)
    {
        if (!ExactRational.TryParseDecimal(text, out var value) || value.IsNegative) throw Validation(field, "الكمية لازم تكون صفر أو رقم موجب بصيغة عشرية دقيقة.");
        return value;
    }
    private static ApplicationValidationException Validation(string field, string message) => new(new Dictionary<string, string[]> { [field] = [message] });
    private static void ValidateDocumentAdjustments(decimal subtotal, decimal discount, decimal charges)
    {
        if (discount < 0 || charges < 0 || discount > subtotal)
            throw Validation("discountTotal", "الخصم لازم يكون من صفر لإجمالي الأصناف، ومصاريف الاستحواذ لا تكون سالبة.");
        if (decimal.GetBits(discount)[3] >> 16 > 6 || decimal.GetBits(charges)[3] >> 16 > 6)
            throw Validation("chargesTotal", "الخصم ومصاريف الاستحواذ يقبلوا حتى 6 خانات عشرية.");
        if (subtotal == 0 && (discount > 0 || charges > 0))
            throw Validation("chargesTotal", "لا يمكن توزيع خصم أو مصاريف استحواذ على فاتورة بدون قيمة أصناف.");
    }

    // Supplier discount reduces acquisition cost; verified freight/other charges increase it.
    // Both use proportional-to-net-line-value allocation. The final line receives the
    // rounding remainder so the allocated document amounts reconcile exactly.
    private static decimal GetAllocatedAcquisitionUnitCost(PurchaseDocument document, PurchaseLine line)
    {
        var ordered = ParsePositive(line.QuantityText, "quantityText");
        if (!ordered.TryToPostgresDecimal(out var orderedDecimal))
            throw new ApplicationBlockedException("كمية الشراء لا يمكن تسعيرها بدون تقريب.", ["PUR-D04"]);
        var discount = AllocateDocumentAmount(document, line, document.DiscountTotal);
        var charges = AllocateDocumentAmount(document, line, document.ChargesTotal);
        var allocatedValue = line.LineTotal - discount + charges;
        if (allocatedValue < 0) throw new ApplicationDataIntegrityException("Purchase cost allocation produced a negative line acquisition value.");
        return allocatedValue / orderedDecimal;
    }

    private static decimal AllocateDocumentAmount(PurchaseDocument document, PurchaseLine target, decimal amount)
    {
        if (amount == 0 || document.Subtotal == 0) return 0;
        var ordered = document.Lines.OrderBy(item => item.LineNumber).ToList();
        decimal allocated = 0;
        for (var index = 0; index < ordered.Count; index++)
        {
            var line = ordered[index];
            var share = index == ordered.Count - 1
                ? amount - allocated
                : decimal.Round(amount * line.LineTotal / document.Subtotal, 6, MidpointRounding.AwayFromZero);
            if (line.Id == target.Id) return share;
            allocated += share;
        }
        throw new ApplicationDataIntegrityException("Purchase line was not found during acquisition cost allocation.");
    }

    private static bool MatchesPurchase(PurchaseDocument existing, CreatePurchaseRequest request)
        => existing.SupplierId == request.SupplierId && existing.StoreLocationId == request.StoreLocationId && existing.InvoiceNumber == request.InvoiceNumber.Trim() && existing.InvoiceDate == request.InvoiceDate && existing.DiscountTotal == request.DiscountTotal && existing.ChargesTotal == request.ChargesTotal && existing.Lines.Count == request.Lines.Count && existing.Lines.OrderBy(x => x.LineNumber).Zip(request.Lines, (stored, incoming) => stored.CatalogProductId == incoming.CatalogProductId && stored.UnitDefinitionId == incoming.UnitDefinitionId && stored.QuantityText == incoming.QuantityText.Trim() && stored.BonusQuantityText == Clean(incoming.BonusQuantityText) && stored.UnitCost == incoming.UnitCost && stored.ExpiryDate == incoming.ExpiryDate && stored.BatchReference == Clean(incoming.BatchReference)).All(x => x);
    private static bool MatchesReceipt(GoodsReceipt existing, CreateReceiptRequest request)
        => existing.Lines.Count == request.Lines.Count && existing.Lines.OrderBy(x => x.PurchaseLineId).Zip(request.Lines.OrderBy(x => x.PurchaseLineId), (stored, incoming) => stored.PurchaseLineId == incoming.PurchaseLineId && stored.StockIdentityId == incoming.StockIdentityId && stored.UnitDefinitionId == incoming.UnitDefinitionId && stored.QuantityText == incoming.QuantityText.Trim() && stored.BonusQuantityText == incoming.BonusQuantityText?.Trim()).All(x => x) && existing.CashDrawerAccountId == request.CashDrawerAccountId && existing.PaymentAmountText == Clean(request.PaymentAmountText);
    private static bool MatchesReturn(PurchaseReturnDocument existing, CreateReturnRequest request, string reason)
        => string.Equals(existing.Reason, reason, StringComparison.Ordinal) && existing.Lines.Count == request.Lines.Count && existing.Lines.OrderBy(x => x.OriginalPurchaseLineId).Zip(request.Lines.OrderBy(x => x.OriginalPurchaseLineId), (stored, incoming) => stored.OriginalPurchaseLineId == incoming.OriginalPurchaseLineId && stored.OriginalReceiptLineId == incoming.OriginalReceiptLineId && stored.StockIdentityId == incoming.StockIdentityId && stored.UnitDefinitionId == incoming.UnitDefinitionId && stored.QuantityText == incoming.QuantityText.Trim()).All(x => x);
    private async Task<PurchaseResponse> MapPurchaseDetailAsync(PurchaseDocument item, uint token, CancellationToken cancellationToken)
    {
        var receiptRows = await dbContext.GoodsReceiptLines.AsNoTracking().Where(x => x.PurchaseLine.PurchaseDocumentId == item.Id && x.GoodsReceipt.Status == GoodsReceiptStatus.Posted).Select(x => new { x.PurchaseLineId, x.QuantityText }).ToListAsync(cancellationToken);
        var returnRows = await dbContext.PurchaseReturnLines.AsNoTracking().Where(x => x.OriginalPurchaseLine.PurchaseDocumentId == item.Id && x.PurchaseReturnDocument.Status == PurchaseReturnStatus.Posted).Select(x => new { x.OriginalPurchaseLineId, x.QuantityText }).ToListAsync(cancellationToken);
        var lines = item.Lines.OrderBy(x => x.LineNumber).Select(line =>
        {
            var received = receiptRows.Where(x => x.PurchaseLineId == line.Id).Select(x => ParsePositive(x.QuantityText, "quantityText")).Aggregate(ExactRational.Zero, (sum, value) => sum.Add(value));
            var returned = returnRows.Where(x => x.OriginalPurchaseLineId == line.Id).Select(x => ParsePositive(x.QuantityText, "quantityText")).Aggregate(ExactRational.Zero, (sum, value) => sum.Add(value));
            var ordered = ParsePositive(line.QuantityText, "quantityText");
            return new PurchaseLineResponse(line.Id, line.LineNumber, line.CatalogProductId, line.UnitDefinitionId, line.QuantityText, line.BonusQuantityText, line.UnitCost, line.LineTotal, line.ExpiryDate, line.BatchReference, line.PackagingDefinitionId, line.PackagingVersionNumber, FormatExact(received), FormatExact(ordered.Subtract(received)), FormatExact(received.Subtract(returned)), line.PackagingSnapshotJson);
        }).ToList();
        var receiptCount = await dbContext.GoodsReceipts.AsNoTracking().CountAsync(x => x.PurchaseDocumentId == item.Id, cancellationToken);
        var returnCount = await dbContext.PurchaseReturnDocuments.AsNoTracking().CountAsync(x => x.PurchaseDocumentId == item.Id, cancellationToken);
        return MapPurchase(item, lines, token, item.Lines.Count, receiptCount, returnCount);
    }

    private async Task<ReceiptResponse> MapReceiptAsync(GoodsReceipt x, CancellationToken cancellationToken)
    {
        var lineIds = x.Lines.Select(l => l.Id).ToList();
        var returnedRows = await dbContext.PurchaseReturnLines.AsNoTracking()
            .Where(r => lineIds.Contains(r.OriginalReceiptLineId) && r.PurchaseReturnDocument.Status == PurchaseReturnStatus.Posted)
            .Select(r => new { r.OriginalReceiptLineId, r.QuantityText })
            .ToListAsync(cancellationToken);

        var lines = x.Lines.Select(l =>
        {
            var received = ParsePositive(l.QuantityText, "quantityText").Add(ParseNonNegative(l.BonusQuantityText, "bonusQuantityText"));
            var returned = returnedRows
                .Where(r => r.OriginalReceiptLineId == l.Id)
                .Select(r => ParsePositive(r.QuantityText, "quantityText"))
                .Aggregate(ExactRational.Zero, (sum, val) => sum.Add(val));
            var returnable = x.Status == GoodsReceiptStatus.Posted ? received.Subtract(returned) : ExactRational.Zero;
            var canViewCost = currentUser.HasPermission("reports.cost.view") || currentUser.HasPermission("purchases.financial.view");
            return new ReceiptLineResponse(l.Id, l.PurchaseLineId, l.StockIdentityId, l.UnitDefinitionId, l.QuantityText, l.InventoryMovementId, l.PostingError, FormatExact(returnable), l.BonusQuantityText, canViewCost ? l.CostStatus : "Unknown", canViewCost ? l.CostAmount?.ToString("0.0000", CultureInfo.InvariantCulture) : null);
        }).ToList();

        return new ReceiptResponse(x.Id, x.PurchaseDocumentId, x.IdempotencyKey, x.Status, x.FinancialStatus, lines, x.LastPostingError, x.CreatedAtUtc, x.PostedAtUtc);
    }

    private static SupplierResponse MapSupplier(Supplier x, uint token = 0, int associationCount = 0) => new(x.Id, x.Code, x.NameAr, x.NameEn, x.Phone, x.Address, x.Lifecycle, x.CreatedAtUtc, x.UpdatedAtUtc, token, associationCount, x.Mobile, x.Telephone, x.CompanyCode, x.LegacySourceId, x.LegacyActiveRaw, x.LegacyDeletedRaw, x.LegacyReviewReason);
    private static SupplierAssociationResponse MapAssociation(SupplierProductAssociation x, uint token = 0) => new(x.Id, x.SupplierId, x.CatalogProductId, x.SupplierProductCode, x.LastBuyPrice, x.Notes, x.IsActive, x.UpdatedAtUtc, token, x.LegacySourceId, x.LegacyBuyPriceRaw, x.LegacyTaxPriceRaw, x.LegacySellPriceRaw, x.LegacyDiscount1Raw, x.LegacyDiscount2Raw, x.LegacyDiscount3Raw, x.LegacyReviewReason);
    private static PurchaseResponse MapPurchase(PurchaseDocument x) => MapPurchase(x, x.Lines.OrderBy(l => l.LineNumber).Select(l => new PurchaseLineResponse(l.Id, l.LineNumber, l.CatalogProductId, l.UnitDefinitionId, l.QuantityText, l.BonusQuantityText, l.UnitCost, l.LineTotal, l.ExpiryDate, l.BatchReference, l.PackagingDefinitionId, l.PackagingVersionNumber, PackagingSnapshotJson: l.PackagingSnapshotJson)).ToList(), 0, x.Lines.Count);
    private static PurchaseResponse MapPurchase(PurchaseDocument x, IReadOnlyList<PurchaseLineResponse> lines, uint token, int lineCount, int receiptCount = 0, int returnCount = 0) => new(x.Id, x.SupplierId, x.StoreLocationId, x.InvoiceNumber, x.InvoiceDate, x.Status, x.Subtotal, x.DiscountTotal, x.ChargesTotal, x.GrandTotal, x.Notes, lines, x.CreatedAtUtc, x.UpdatedAtUtc, token, receiptCount, returnCount, x.LastPostingError);
    private ReceiptResponse MapReceipt(GoodsReceipt x)
    {
        var canViewCost = currentUser.HasPermission("reports.cost.view") || currentUser.HasPermission("purchases.financial.view");
        return new ReceiptResponse(x.Id, x.PurchaseDocumentId, x.IdempotencyKey, x.Status, x.FinancialStatus, x.Lines.Select(l => new ReceiptLineResponse(l.Id, l.PurchaseLineId, l.StockIdentityId, l.UnitDefinitionId, l.QuantityText, l.InventoryMovementId, l.PostingError, x.Status == GoodsReceiptStatus.Posted ? l.QuantityText : "0", l.BonusQuantityText, canViewCost ? l.CostStatus : "Unknown", canViewCost ? l.CostAmount?.ToString("0.0000", CultureInfo.InvariantCulture) : null)).ToList(), x.LastPostingError, x.CreatedAtUtc, x.PostedAtUtc);
    }
    private static PurchaseReturnResponse MapReturn(PurchaseReturnDocument x) => new(x.Id, x.PurchaseDocumentId, x.IdempotencyKey, x.Status, x.FinancialStatus, x.Lines.Select(l => new ReturnLineResponse(l.Id, l.OriginalPurchaseLineId, l.OriginalReceiptLineId, l.QuantityText, l.InventoryMovementId, l.PostingError)).ToList(), x.LastPostingError, x.CreatedAtUtc, x.PostedAtUtc);
    private static string FormatExact(ExactRational value) => value.Denominator == System.Numerics.BigInteger.One ? value.Numerator.ToString(CultureInfo.InvariantCulture) : value.ToString();
    private uint GetConcurrencyToken<TEntity>(TEntity entity) where TEntity : class => dbContext.Entry(entity).Property<uint>("xmin").CurrentValue;
    private static AuditEvidence Evidence(params (string Name, object? Value)[] fields) => AuditEvidence.Fields(fields);
}
