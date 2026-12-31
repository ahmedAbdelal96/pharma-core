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
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Services;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;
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
        var balance = CanViewSupplierBalance() ? await SupplierBalanceAsync(supplierId, cancellationToken) : (decimal?)null;
        return MapSupplier(supplier, token, count) with
        {
            OutstandingBalance = balance,
            PayableBalance = Text(balance), CurrentPayableBalance = Text(balance), PayableBalanceText = Text(balance)
        };
    }

    public async Task<SupplierResponse> CreateSupplierAsync(CreateSupplierRequest request, CancellationToken cancellationToken = default)
    {
        Require("suppliers.create");
        var code = Required(request.Code, "code");
        var name = Required(request.NameAr, "nameAr");
        if (await dbContext.Suppliers.AnyAsync(x => x.Code == code, cancellationToken)) throw new ApplicationConflictException("كود المورد مستخدم بالفعل.");
        var now = clock.UtcNow;
        var supplier = new Supplier { Id = Guid.NewGuid(), Code = code, NameAr = name, NameEn = Clean(request.NameEn), Phone = Clean(request.Phone), Address = Clean(request.Address), MaxPayableLimit = ValidateMaxPayableLimit(request.MaxPayableLimit), CreatedByUserId = currentUser.UserId, UpdatedByUserId = currentUser.UserId, CreatedAtUtc = now, UpdatedAtUtc = now };
        dbContext.Suppliers.Add(supplier);
        auditService.Record(new AuditEventData("SUPPLIER_CREATED", "suppliers", "supplier_create", "SUCCESS", ResourceType: "supplier", ResourceId: supplier.Id.ToString(), After: Evidence(("code", supplier.Code), ("nameAr", supplier.NameAr), ("maxPayableLimit", supplier.MaxPayableLimit))));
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
        supplier.Code = code; supplier.NameAr = Required(request.NameAr, "nameAr"); supplier.NameEn = Clean(request.NameEn); supplier.Phone = Clean(request.Phone); supplier.Address = Clean(request.Address); supplier.MaxPayableLimit = ValidateMaxPayableLimit(request.MaxPayableLimit); if (request.Lifecycle != SupplierLifecycle.Blocked) supplier.LegacyReviewReason = null; supplier.Lifecycle = request.Lifecycle; supplier.UpdatedByUserId = currentUser.UserId; supplier.UpdatedAtUtc = clock.UtcNow;
        auditService.Record(new AuditEventData("SUPPLIER_UPDATED", "suppliers", "supplier_edit", "SUCCESS", ResourceType: "supplier", ResourceId: supplier.Id.ToString(), After: Evidence(("code", supplier.Code), ("lifecycle", supplier.Lifecycle.ToString()), ("maxPayableLimit", supplier.MaxPayableLimit))));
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
        var productNames = await dbContext.CatalogProducts.AsNoTracking().Where(x => items.Select(i => i.CatalogProductId).Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr, cancellationToken);
        return new PagedResult<SupplierAssociationResponse>(items.Select(x => MapAssociation(x, tokens[x.Id], productNames.GetValueOrDefault(x.CatalogProductId))).ToList(), page.Page, page.PageSize, total);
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
        if (request.From.HasValue) query = query.Where(x => x.InvoiceDate >= request.From.Value);
        if (request.To.HasValue) query = query.Where(x => x.InvoiceDate <= request.To.Value);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(x => x.InvoiceDate).ThenByDescending(x => x.UpdatedAtUtc).ThenByDescending(x => x.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        var tokens = await dbContext.PurchaseDocuments.AsNoTracking().Where(x => items.Select(i => i.Id).Contains(x.Id)).Select(x => new { x.Id, Token = EF.Property<uint>(x, "xmin") }).ToDictionaryAsync(x => x.Id, x => x.Token, cancellationToken);
        var lineCounts = await dbContext.PurchaseLines.AsNoTracking().Where(x => items.Select(i => i.Id).Contains(x.PurchaseDocumentId)).GroupBy(x => x.PurchaseDocumentId).Select(x => new { PurchaseId = x.Key, Count = x.Count() }).ToDictionaryAsync(x => x.PurchaseId, x => x.Count, cancellationToken);
        var supplierNames = await dbContext.Suppliers.AsNoTracking().Where(x => items.Select(i => i.SupplierId).Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr, cancellationToken);
        return new PagedResult<PurchaseResponse>(items.Select(x => MapPurchase(x, [], tokens[x.Id], lineCounts.GetValueOrDefault(x.Id), supplierNameAr: supplierNames.GetValueOrDefault(x.SupplierId))).ToList(), page.Page, page.PageSize, total);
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
        var canViewAll = currentUser.HasPermission("purchases.view");
        var canWorkHeld = currentUser.HasPermission("purchases.create") || currentUser.HasPermission("purchases.edit");
        if (!canViewAll && !canWorkHeld) throw new ApplicationForbiddenException("ليس لديك صلاحية عرض فاتورة الشراء.");
        var item = await dbContext.PurchaseDocuments.AsNoTracking().Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == purchaseId, cancellationToken) ?? throw new ApplicationNotFoundException("فاتورة الشراء غير موجودة.");
        // A create/edit-only employee may reopen the held invoice they are working on,
        // but that must not become a back door into posted purchase history.
        if (!canViewAll && item.Status != PurchaseDocumentStatus.Held)
            throw new ApplicationForbiddenException("صلاحية إنشاء أو تعديل المشتريات تفتح الفواتير المعلقة فقط. عرض الفواتير المرحلة يحتاج صلاحية عرض المشتريات.");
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
        item.SupplierId = supplier.Id; item.StoreLocationId = store.Id; item.InvoiceNumber = Required(request.InvoiceNumber, "invoiceNumber"); item.SupplierInvoiceNumber = Clean(request.SupplierInvoiceNumber); item.PaymentMode = NormalizePaymentMode(request.PaymentMode); item.PaidAmount = request.PaidAmount; item.InvoiceDate = request.InvoiceDate; item.Notes = Clean(request.Notes); item.UpdatedByUserId = currentUser.UserId;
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
        return MapPurchase(item, item.Lines.OrderBy(line => line.LineNumber).Select(line => MapLine(line)).ToList(), updatedToken, item.Lines.Count);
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
        var lines = await BuildLinesAsync(request.Lines, cancellationToken);
        decimal subtotal = lines.Sum(x => x.LineTotal);
        ValidateDocumentAdjustments(subtotal, request.DiscountTotal, request.ChargesTotal);
        var now = clock.UtcNow;
        var document = new PurchaseDocument { Id = Guid.NewGuid(), SupplierId = supplier.Id, StoreLocationId = request.StoreLocationId, InvoiceNumber = request.InvoiceNumber.Trim(), SupplierInvoiceNumber = Clean(request.SupplierInvoiceNumber), PaymentMode = NormalizePaymentMode(request.PaymentMode), PaidAmount = request.PaidAmount, InvoiceDate = request.InvoiceDate, Status = PurchaseDocumentStatus.Draft, Subtotal = subtotal, DiscountTotal = request.DiscountTotal, ChargesTotal = request.ChargesTotal, GrandTotal = subtotal - request.DiscountTotal + request.ChargesTotal, Notes = Clean(request.Notes), IdempotencyKey = idempotency, CreatedByUserId = currentUser.UserId, CreatedAtUtc = now, UpdatedAtUtc = now, Lines = lines };
        dbContext.PurchaseDocuments.Add(document);
        auditService.Record(new AuditEventData("PURCHASE_DRAFT_CREATED", "purchases", "purchase_create", "SUCCESS", ResourceType: "purchase_document", ResourceId: document.Id.ToString(), After: Evidence(("supplierId", document.SupplierId), ("invoiceNumber", document.InvoiceNumber), ("grandTotal", document.GrandTotal))));
        await dbContext.SaveChangesAsync(cancellationToken);
        var createdToken = await dbContext.PurchaseDocuments.AsNoTracking().Where(item => item.Id == document.Id).Select(item => EF.Property<uint>(item, "xmin")).SingleAsync(cancellationToken);
        return MapPurchase(document, document.Lines.OrderBy(line => line.LineNumber).Select(line => MapLine(line)).ToList(), createdToken, document.Lines.Count);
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

    public Task<ReceiptResponse> ReceiveAsync(Guid purchaseId, CreateReceiptRequest request, CancellationToken cancellationToken = default)
        => ReceiveCoreAsync(purchaseId, request, atomicSave: false, cancellationToken);

    // atomicSave is the one-button «حفظ» path: the caller (SavePurchaseAsync)
    // owns ONE transaction on the shared DbContext covering the document,
    // stock, payable/payment, supplier-item memory and audit. In that mode
    // receipt failures propagate (no persisted PostingFailed half-state) and
    // the caller posts the payable/payment itself, so nothing here commits
    // or swallows a failure. The standalone administrative receive keeps its
    // recoverable PostingFailed lifecycle unchanged.
    private async Task<ReceiptResponse> ReceiveCoreAsync(Guid purchaseId, CreateReceiptRequest request, bool atomicSave, CancellationToken cancellationToken)
    {
        Require("purchases.receive");
        var key = Required(request.IdempotencyKey, "idempotencyKey");
        // Atomic save already serializes on its idempotency/held + supplier
        // transaction locks, and no other caller can address the document
        // mid-save; taking the separate session lock there would only add a
        // lock-ordering hazard against administrative receive/edit.
        await using var lockHandle = atomicSave
            ? (IAsyncDisposable?)null
            : await AcquirePurchaseLockAsync(purchaseId, cancellationToken);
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
                var movement = await inventory.PostPurchaseReceiptAsync(new InventoryPurchaseReceiptPostingRequest(line.StockIdentityId, line.UnitDefinitionId, line.QuantityText, purchase.Id, line.PurchaseLineId, receipt.Id, line.Id, 1, $"purchase-receipt:{receipt.Id}:{line.Id}", $"استلام فاتورة {purchase.InvoiceNumber}", line.BonusQuantityText, GetAllocatedAcquisitionUnitCost(purchase, purchaseLine)), cancellationToken, useExistingTransaction: atomicSave);
                line.InventoryMovementId = movement.Id;
                line.CostStatus = movement.CostStatus.ToString();
                line.CostAmount = movement.CostAmountText is null ? null : decimal.Parse(movement.CostAmountText, CultureInfo.InvariantCulture);
                line.CostSourceAmount = line.CostAmount;
            }
            catch (ApplicationForbiddenException)
            {
                if (atomicSave) throw;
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
                if (atomicSave) throw;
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
        // In atomic-save mode the caller posts payable + payment in the same
        // transaction right after this returns; FinancialStatus stays
        // FinancialPostingPending until it does, and any failure there rolls
        // this receipt and its stock movements back with everything else.
        if (allPosted && !atomicSave)
        {
            await using var financialTransaction = await dbContext.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
            try
            {
                var immediatePayment = !string.IsNullOrWhiteSpace(request.PaymentAmountText)
                    && decimal.TryParse(request.PaymentAmountText, System.Globalization.NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var parsedPayment)
                    ? parsedPayment : 0m;
                await cashFinancial.PostReceivedPurchasePayableAsync(purchase.Id, purchase.SupplierId, purchase.InvoiceDate, purchase.GrandTotal, cancellationToken, immediatePayment);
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
        // All-or-nothing, same pattern as the one-button purchase save:
        // return document + stock movements + supplier credit + audit
        // commit together or not at all. A legacy PostingFailed document
        // (persisted by the pre-atomic path) still resumes in place:
        // posted lines are skipped and the credit key is idempotent.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var committed = false;
        try
        {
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
                // Inside the return transaction: a failure on any line rolls
                // back the document, earlier stock movements and the supplier
                // credit together. Retrying the same idempotency key then
                // starts clean and posts exactly once; no PostingFailed
                // half-state is persisted for new returns.
                var movement = await inventory.PostPurchaseReturnAsync(new InventoryPurchaseReturnPostingRequest(line.StockIdentityId, line.UnitDefinitionId, line.QuantityText, document.Id, line.Id, line.OriginalInventoryMovementId!.Value, line.OriginalReceiptLineId, 1, $"purchase-return:{document.Id}:{line.Id}", reason), cancellationToken, useExistingTransaction: true);
                line.InventoryMovementId = movement.Id;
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
                // Credit per returned unit spreads the payable over paid + bonus
                // units, so returning bonus units never credits money not paid:
                // buy 10 + 2 bonus for 800 => each returned unit credits 800/12.
                var paidQuantity = ParsePositive(line.QuantityText, "quantityText");
                var bonusQuantity = string.IsNullOrWhiteSpace(line.BonusQuantityText) ? ExactRational.Zero : ParseNonNegative(line.BonusQuantityText, "bonusQuantityText");
                var totalQuantity = paidQuantity.Add(bonusQuantity);
                if (!totalQuantity.TryToPostgresDecimal(out var totalQuantityValue) || totalQuantityValue == 0) { returnValue = 0m; document.FinancialStatus = "FinancialReviewRequired"; document.LastPostingError = "كمية الشراء والبونص لا يمكن تمثيلها بدقة مالية من غير تقريب."; break; }
                var allocatedValue = GetAllocatedAcquisitionUnitCost(purchaseDocument, line) * (paidQuantity.TryToPostgresDecimal(out var paidValue) ? paidValue : 0m);
                returnValue += quantityValue * allocatedValue / totalQuantityValue;
            }
            returnValue = decimal.Round(returnValue, 4, MidpointRounding.AwayFromZero);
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
            await transaction.CommitAsync(cancellationToken);
            committed = true;
            return MapReturn(document);
        }
        catch
        {
            if (!committed)
            {
                try { await transaction.RollbackAsync(CancellationToken.None); }
                catch { /* connection already broken: PostgreSQL rolls back on close */ }
                dbContext.ChangeTracker.Clear();
            }
            throw;
        }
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
            var (unitCost, lineTotal) = PriceLegacyLine(input, quantity);
            lines.Add(new PurchaseLine { Id = Guid.NewGuid(), LineNumber = lineNumber++, CatalogProductId = input.CatalogProductId, UnitDefinitionId = input.UnitDefinitionId, PackagingDefinitionId = approvedPackaging.DefinitionId, PackagingVersionNumber = approvedPackaging.VersionNumber, PackagingSnapshotJson = JsonSerializer.Serialize(approvedPackaging), QuantityText = input.QuantityText.Trim(), BonusQuantityText = Clean(input.BonusQuantityText), PublicPrice = input.PublicPrice, DiscountPercent = input.PublicPrice.HasValue ? input.DiscountPercent ?? 0m : input.DiscountPercent, UnitCost = unitCost, LineTotal = lineTotal, ExpiryDate = input.ExpiryDate, BatchReference = Clean(input.BatchReference), LegacyCounterId = input.LegacyCounterId, LegacyQuantityRaw = input.QuantityText.Trim(), LegacyUnitRaw = input.UnitDefinitionId.ToString(), Notes = Clean(input.Notes) });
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
        target.PublicPrice = source.PublicPrice;
        target.DiscountPercent = source.DiscountPercent;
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

    // ===== Owner one-button purchase flow (2026-12-30) =====

    public async Task<SupplierProductLookupResponse> SupplierProductLookupAsync(Guid supplierId, string? search, int take = 20, CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission("purchases.view") && !currentUser.HasPermission("purchases.create") && !currentUser.HasPermission("purchases.edit"))
            throw new ApplicationForbiddenException("ليس لديك صلاحية عرض المشتريات.");
        var supplier = await dbContext.Suppliers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == supplierId, cancellationToken)
            ?? throw new ApplicationNotFoundException("المورد غير موجود. اختر المورد أولًا.");
        take = Math.Clamp(take, 1, 50);
        var term = Clean(search);
        var query = dbContext.CatalogProducts.AsNoTracking().Where(x => x.Lifecycle == ProductLifecycle.Active);
        List<CatalogProduct> products;
        if (term is null)
        {
            // Combobox opened empty: supplier's known items first, then catalog.
            var knownIds = await dbContext.SupplierProductAssociations.AsNoTracking()
                .Where(x => x.SupplierId == supplierId && x.IsActive)
                .OrderByDescending(x => x.LastTermsAtUtc).ThenByDescending(x => x.UpdatedAtUtc)
                .Select(x => x.CatalogProductId).Take(take).ToListAsync(cancellationToken);
            products = await query.Where(x => knownIds.Contains(x.Id)).ToListAsync(cancellationToken);
            products = knownIds.Select(id => products.SingleOrDefault(x => x.Id == id)).Where(x => x is not null).Cast<CatalogProduct>().ToList();
            if (products.Count < take)
            {
                var rest = await query.Where(x => !knownIds.Contains(x.Id)).OrderBy(x => x.NameAr)
                    .Take(take - products.Count).ToListAsync(cancellationToken);
                products.AddRange(rest);
            }
        }
        else
        {
            var normalized = term.Trim().Normalize(System.Text.NormalizationForm.FormC).ToUpperInvariant();
            var identifierIds = await dbContext.ProductIdentifiers.AsNoTracking()
                .Where(x => x.ReviewState != "REJECTED" && (x.NormalizedValue == normalized || EF.Functions.ILike(x.RawValue, $"%{term}%")))
                .Select(x => x.CatalogProductId).Distinct().ToListAsync(cancellationToken);
            var supplierCodeIds = await dbContext.SupplierProductAssociations.AsNoTracking()
                .Where(x => x.SupplierId == supplierId && x.SupplierProductCode != null && EF.Functions.ILike(x.SupplierProductCode, $"%{term}%"))
                .Select(x => x.CatalogProductId).Distinct().ToListAsync(cancellationToken);
            var exactBarcodeIds = await dbContext.ProductIdentifiers.AsNoTracking()
                .Where(x => x.ReviewState != "REJECTED" && x.NormalizedValue == normalized)
                .Select(x => x.CatalogProductId).Distinct().ToListAsync(cancellationToken);
            products = await query
                .Where(x => EF.Functions.ILike(x.NameAr, $"%{term}%")
                    || (x.NameEn != null && EF.Functions.ILike(x.NameEn, $"%{term}%"))
                    || identifierIds.Contains(x.Id) || supplierCodeIds.Contains(x.Id))
                .OrderByDescending(x => exactBarcodeIds.Contains(x.Id)).ThenBy(x => x.NameAr).ThenBy(x => x.Id)
                .Take(take).ToListAsync(cancellationToken);
        }

        var productIds = products.Select(x => x.Id).ToArray();
        var associations = await dbContext.SupplierProductAssociations.AsNoTracking()
            .Where(x => x.SupplierId == supplierId && productIds.Contains(x.CatalogProductId))
            .ToDictionaryAsync(x => x.CatalogProductId, cancellationToken);
        var identifiers = await dbContext.ProductIdentifiers.AsNoTracking()
            .Where(x => productIds.Contains(x.CatalogProductId) && x.ReviewState != "REJECTED")
            .OrderBy(x => x.Kind).ToListAsync(cancellationToken);
        var snapshots = await packagingReader.GetApprovedSnapshotsAsync(productIds, cancellationToken);
        var activePrices = await dbContext.ProductSalePrices.AsNoTracking()
            .Where(x => productIds.Contains(x.CatalogProductId) && x.Status == SalePriceStatus.Active && x.EffectiveToUtc == null)
            .ToListAsync(cancellationToken);

        var items = products.Select(product =>
        {
            associations.TryGetValue(product.Id, out var association);
            var snapshot = snapshots.GetValueOrDefault(product.Id);
            var prices = activePrices.Where(x => x.CatalogProductId == product.Id).ToList();
            var levels = snapshot?.Levels.OrderBy(x => x.LevelOrder).ToList() ?? [];
            var baseLevel = levels.FirstOrDefault();
            var catalogBase = baseLevel is null ? null
                : prices.FirstOrDefault(x => x.UnitDefinitionId == baseLevel.Unit.Id && x.PriceKind == SalePriceKind.Base)
                  ?? prices.FirstOrDefault(x => x.UnitDefinitionId == baseLevel.Unit.Id);
            // Supplier-item memory wins for the purchase line; catalog is fallback.
            var basePublic = association?.LastPublicPrice ?? catalogBase?.Price;
            var units = levels.Select(level =>
            {
                var factor = decimal.Parse(level.UnitsPerReferenceUnit, CultureInfo.InvariantCulture);
                var manual = prices.FirstOrDefault(x => x.UnitDefinitionId == level.Unit.Id && x.PriceKind == SalePriceKind.ManualFixed);
                ExactRational? exact = null;
                SalePriceKind? kind = null;
                string? warning = null;
                if (level.LevelOrder == 1 && basePublic.HasValue)
                {
                    exact = ExactRational.FromDecimal(basePublic.Value);
                    kind = SalePriceKind.Base;
                }
                else if (manual is not null && association?.LastPublicPrice is null)
                {
                    exact = ExactRational.FromDecimal(manual.Price);
                    kind = SalePriceKind.ManualFixed;
                    if (basePublic.HasValue)
                        warning = ProductPricingCalculator.ManualFixedWarning(level.Unit.NameAr, manual.Price, basePublic.Value, factor);
                }
                else if (basePublic.HasValue)
                {
                    exact = ProductPricingCalculator.DerivedUnitPrice(basePublic.Value, factor);
                    kind = SalePriceKind.Derived;
                    if (manual is not null)
                        warning = ProductPricingCalculator.ManualFixedWarning(level.Unit.NameAr, manual.Price, basePublic.Value, factor);
                }
                return new SupplierProductLookupUnitResponse(level.Unit.Id, level.Unit.NameAr, level.LevelOrder,
                    level.UnitsPerReferenceUnit, level.Sellable, level.Purchasable,
                    kind.HasValue ? SalePriceKindAliasJsonConverter.PriceKindText(kind.Value) : null,
                    level.LevelOrder == 1 ? null : baseLevel?.Unit.Id,
                    exact.HasValue ? ProductPricingCalculator.DisplayText(exact.Value) : null,
                    exact?.Numerator.ToString(CultureInfo.InvariantCulture),
                    exact?.Denominator.ToString(CultureInfo.InvariantCulture), warning,
                    level.Unit.NameAr,
                    exact.HasValue ? ProductPricingCalculator.DisplayText(exact.Value) : null, kind);
            }).ToList();
            var defaultUnit = levels.FirstOrDefault(x => x.Purchasable) ?? baseLevel;
            return new SupplierProductLookupItemResponse(product.Id, product.NameAr, product.NameEn, product.IsExpiryTracked,
                identifiers.FirstOrDefault(x => x.CatalogProductId == product.Id)?.RawValue,
                defaultUnit?.Unit.Id,
                association?.LastPublicPrice ?? catalogBase?.Price,
                Text(association?.LastDiscountPercent), association?.LastBuyPrice, association?.LastTermsAtUtc,
                units, snapshot is null ? "الصنف لا يملك تعريف وحدات معتمدًا؛ أكمل وحداته قبل الشراء." : null,
                product.Id, Text(association?.LastPublicPrice ?? catalogBase?.Price),
                defaultUnit?.Unit.Id, defaultUnit?.Unit.NameAr, association?.LastDiscountPercent);
        }).ToList();

        var balance = CanViewSupplierBalance() ? await SupplierBalanceAsync(supplierId, cancellationToken) : (decimal?)null;
        return new SupplierProductLookupResponse(supplier.Id, supplier.NameAr, Text(balance), Text(supplier.MaxPayableLimit), items, balance, supplier.MaxPayableLimit);
    }

    public async Task<PurchaseResponse> HoldPurchaseAsync(SavePurchaseRequest request, CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission("purchases.create") && !currentUser.HasPermission("purchases.edit"))
            throw new ApplicationForbiddenException("ليس لديك صلاحية إنشاء أو تعليق فاتورة شراء.");
        var supplier = await RequireActiveSupplierAsync(request.SupplierId, cancellationToken);
        var store = await ResolveStoreAsync(request.StoreLocationId, cancellationToken);
        // Idempotent retry of the same hold request returns the parked invoice
        // instead of hitting the unique idempotency index.
        var holdKey = Clean(request.IdempotencyKey);
        if (!request.Id.HasValue && holdKey is not null)
        {
            var existingHold = await dbContext.PurchaseDocuments.AsNoTracking().SingleOrDefaultAsync(x => x.IdempotencyKey == holdKey, cancellationToken);
            if (existingHold is not null)
            {
                if (existingHold.Status == PurchaseDocumentStatus.Held)
                    return await DetailWithBalancesAsync(existingHold.Id, null, null, [], cancellationToken);
                throw new ApplicationConflictException("مفتاح تعليق الفاتورة مستخدم بالفعل لفاتورة غير معلقة.");
            }
        }
        var built = await BuildOwnerLinesAsync(request.Lines, supplier.Id, enforceExpiry: false, allowIncomplete: true, cancellationToken);
        var balanceBefore = await SupplierBalanceAsync(supplier.Id, cancellationToken);

        PurchaseDocument document;
        if (request.Id.HasValue)
        {
            document = await dbContext.PurchaseDocuments.Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == request.Id.Value, cancellationToken)
                ?? throw new ApplicationNotFoundException("الفاتورة المعلقة غير موجودة.");
            if (document.Status != PurchaseDocumentStatus.Held)
                throw new ApplicationConflictException("الفاتورة دي مش معلقة؛ التعليق والتعديل متاحين للفواتير المعلقة فقط.");
            CheckConcurrency(document, request.ConcurrencyToken);
            await ValidateOrderAllocationsForHeldEditAsync(document.Id, built, cancellationToken);
            dbContext.PurchaseLines.RemoveRange(document.Lines);
            document.Lines = [];
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        else
        {
            document = new PurchaseDocument
            {
                Id = Guid.NewGuid(), InvoiceNumber = string.Empty,
                IdempotencyKey = Clean(request.IdempotencyKey) ?? $"owner-hold:{Guid.NewGuid():N}",
                CreatedByUserId = currentUser.UserId, CreatedAtUtc = clock.UtcNow
            };
            dbContext.PurchaseDocuments.Add(document);
        }
        ApplyOwnerHeader(document, request, supplier.Id, store.Id);
        document.Status = PurchaseDocumentStatus.Held;
        document.HeldByUserId = currentUser.UserId;
        document.HeldAtUtc = clock.UtcNow;
        document.PaidAmount = request.PaidAmount;
        foreach (var line in built) { line.Line.PurchaseDocumentId = document.Id; line.Line.PurchaseDocument = document; dbContext.PurchaseLines.Add(line.Line); }
        document.Lines = built.Select(x => x.Line).ToList();
        ApplyTotals(document, built, request);
        await EnsureInvoiceNumberUniqueAsync(document, cancellationToken);
        await SyncOrderAllocationsAsync(document, built, PurchaseOrderAllocationStatus.Reserved, cancellationToken);
        auditService.Record(new AuditEventData("PURCHASE_HELD", "purchases", "purchase_hold", "SUCCESS",
            ResourceType: "purchase_document", ResourceId: document.Id.ToString(),
            After: Evidence(("supplierId", document.SupplierId), ("grandTotal", document.GrandTotal), ("lineCount", built.Count))));
        await dbContext.SaveChangesAsync(cancellationToken);
        var warnings = new List<string>();
        var previewAfter = balanceBefore + document.GrandTotal - document.PaidAmount;
        if (supplier.MaxPayableLimit.HasValue && previewAfter > supplier.MaxPayableLimit.Value)
            warnings.Add($"تنبيه: لو حفظت الفاتورة دي هيبقى عليك للمورد {Money(previewAfter)} جنيه، وحدّه الأقصى {Money(supplier.MaxPayableLimit.Value)} جنيه. الفاتورة معلقة ومفيش حاجة اترحلت.");
        return await DetailWithBalancesAsync(document.Id, balanceBefore, previewAfter, warnings, cancellationToken);
    }

    public async Task<PurchaseResponse> UpdateHeldPurchaseAsync(Guid purchaseId, SavePurchaseRequest request, CancellationToken cancellationToken = default)
    {
        request.Id = purchaseId;
        return await HoldPurchaseAsync(request, cancellationToken);
    }

    public async Task DeleteHeldPurchaseAsync(Guid purchaseId, CancellationToken cancellationToken = default)
    {
        // Held invoices: create-or-edit (an employee who held it can delete it
        // without posted-edit permission). Posted edit stays purchases.edit.
        if (!currentUser.HasPermission("purchases.create") && !currentUser.HasPermission("purchases.edit"))
            throw new ApplicationForbiddenException("ليس لديك صلاحية حذف فاتورة معلقة.");
        var document = await dbContext.PurchaseDocuments.Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == purchaseId, cancellationToken)
            ?? throw new ApplicationNotFoundException("الفاتورة المعلقة غير موجودة.");
        if (document.Status != PurchaseDocumentStatus.Held)
            throw new ApplicationConflictException("الحذف الكامل متاح للفاتورة المعلقة فقط؛ الفاتورة المحفوظة لها أثر مخزون وحساب مورد.");
        await ReleaseOrderAllocationsAsync(document.Id, cancellationToken);
        auditService.Record(new AuditEventData("PURCHASE_HELD_DELETED", "purchases", "purchase_hold_delete", "SUCCESS",
            ResourceType: "purchase_document", ResourceId: document.Id.ToString(),
            Before: Evidence(("supplierId", document.SupplierId), ("grandTotal", document.GrandTotal), ("lineCount", document.Lines.Count))));
        dbContext.PurchaseLines.RemoveRange(document.Lines);
        dbContext.PurchaseDocuments.Remove(document);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    // «حفظ» is ONE all-or-nothing transaction on the shared DbContext:
    // purchase document + lines, stock identities/movements/balances/cost,
    // supplier payable + immediate payment, supplier-item last price/discount
    // memory (+ catalog price refresh) and every audit row either all commit
    // or all roll back. SaveChanges calls inside only flush within the
    // transaction. A failure therefore leaves no stock, no payable/payment,
    // no memory change, no partial audit and no false Posted state: a new
    // invoice simply does not exist yet and a held invoice stays held, so
    // retrying with the same idempotency key (or the same held id) is safe
    // and posts exactly once. Advisory transaction locks serialize retries
    // of the same key / held invoice and saves against the same supplier
    // (balance + limit + memory), in that fixed order.
    public async Task<PurchaseResponse> SavePurchaseAsync(SavePurchaseRequest request, CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission("purchases.create") && !currentUser.HasPermission("purchases.edit"))
            throw new ApplicationForbiddenException("ليس لديك صلاحية إنشاء فاتورة شراء.");
        Require("purchases.receive");
        if (!currentUser.HasPermission("inventory.purchase.receive"))
            throw new ApplicationForbiddenException("ليس لديك صلاحية ترحيل استلام المشتريات للمخزون.");
        if (request.Lines.Count == 0) throw Validation("lines", "فاتورة الشراء تحتاج صنفًا واحدًا على الأقل قبل الحفظ.");

        var idempotency = Clean(request.IdempotencyKey);
        Guid? replayPurchaseId = null;
        Guid savedPurchaseId = Guid.Empty;
        decimal? balanceBefore = null;
        decimal? balanceAfter = null;
        var warnings = new List<string>();

        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var committed = false;
        try
        {
            if (request.Id.HasValue)
                await AdvisoryTransactionLockAsync($"pharmacore:owner-save-held:{request.Id.Value:N}", cancellationToken);
            else if (idempotency is not null)
                await AdvisoryTransactionLockAsync($"pharmacore:owner-save:{idempotency}", cancellationToken);

            PurchaseDocument? heldDocument = null;
            if (request.Id.HasValue)
            {
                heldDocument = await dbContext.PurchaseDocuments.Include(x => x.Lines)
                    .SingleOrDefaultAsync(x => x.Id == request.Id.Value, cancellationToken)
                    ?? throw new ApplicationNotFoundException("الفاتورة المعلقة غير موجودة.");
                if (heldDocument.Status == PurchaseDocumentStatus.Posted)
                {
                    // Retry of an already-saved held invoice: return the
                    // original posting, never post it twice.
                    if (heldDocument.SupplierId != request.SupplierId)
                        throw new ApplicationConflictException("الفاتورة دي اتحفظت واترحلت بالفعل لمورد مختلف؛ راجعها من قائمة المشتريات.");
                    replayPurchaseId = heldDocument.Id;
                }
                else if (heldDocument.Status != PurchaseDocumentStatus.Held)
                    throw new ApplicationConflictException("الحفظ المباشر متاح لفاتورة جديدة أو معلقة فقط.");
            }
            else if (idempotency is not null)
            {
                var existing = await dbContext.PurchaseDocuments.AsNoTracking()
                    .SingleOrDefaultAsync(x => x.IdempotencyKey == idempotency, cancellationToken);
                if (existing is not null)
                {
                    if (existing.Status != PurchaseDocumentStatus.Posted)
                        throw new ApplicationConflictException("مفتاح حفظ الفاتورة مستخدم بالفعل لفاتورة غير مرحلة.");
                    if (existing.SupplierId != request.SupplierId
                        || (request.StoreLocationId.HasValue && existing.StoreLocationId != request.StoreLocationId.Value))
                        throw new ApplicationConflictException("مفتاح حفظ الفاتورة مستخدم بالفعل لفاتورة مختلفة؛ استخدم مفتاحًا جديدًا لفاتورة جديدة.");
                    replayPurchaseId = existing.Id;
                }
            }

            if (replayPurchaseId is null)
            {
                var supplier = await RequireActiveSupplierAsync(request.SupplierId, cancellationToken);
                await AdvisoryTransactionLockAsync($"pharmacore:supplier-purchase-save:{supplier.Id:N}", cancellationToken);
                var store = await ResolveStoreAsync(request.StoreLocationId, cancellationToken);
                var built = await BuildOwnerLinesAsync(request.Lines, supplier.Id, enforceExpiry: true, allowIncomplete: false, cancellationToken);
                var subtotal = built.Sum(x => x.Line.LineTotal);
                ValidateDocumentAdjustments(subtotal, request.DiscountTotal, request.ChargesTotal);
                var grandTotal = subtotal - request.DiscountTotal + request.ChargesTotal;
                if (grandTotal <= 0) throw Validation("lines", "إجمالي الفاتورة لازم يكون أكبر من صفر عشان تترحل على حساب المورد.");
                var (paymentMode, paidAmount) = ResolvePayment(request.PaymentMode, request.PaidAmount, grandTotal);
                balanceBefore = await SupplierBalanceAsync(supplier.Id, cancellationToken);
                balanceAfter = balanceBefore + grandTotal - paidAmount;
                CheckSupplierLimit(supplier, balanceBefore.Value, grandTotal - paidAmount, balanceAfter.Value);
                FinancialAccount? paymentAccount = null;
                if (paidAmount > 0)
                {
                    if (!currentUser.HasPermission("cash.payment.record"))
                        throw new ApplicationForbiddenException("يلزم صلاحية تسجيل دفعة مورد عشان تحفظ فاتورة كاش أو جزئي.");
                    paymentAccount = await ResolvePaymentAccountAsync(store.Id, request.CashDrawerAccountId ?? request.PaymentAccountId, cancellationToken);
                }

                PurchaseDocument document;
                if (heldDocument is not null)
                {
                    document = heldDocument;
                    CheckConcurrency(document, request.ConcurrencyToken);
                    await ValidateOrderAllocationsForHeldEditAsync(document.Id, built, cancellationToken);
                    dbContext.PurchaseLines.RemoveRange(document.Lines);
                    document.Lines = [];
                    // Flush only: still inside the transaction, so a later
                    // failure restores the held invoice exactly as it was.
                    await dbContext.SaveChangesAsync(cancellationToken);
                }
                else
                {
                    document = new PurchaseDocument
                    {
                        Id = Guid.NewGuid(), InvoiceNumber = string.Empty,
                        IdempotencyKey = idempotency ?? $"owner-save:{Guid.NewGuid():N}",
                        CreatedByUserId = currentUser.UserId, CreatedAtUtc = clock.UtcNow
                    };
                    dbContext.PurchaseDocuments.Add(document);
                }
                ApplyOwnerHeader(document, request, supplier.Id, store.Id);
                document.PaymentMode = paymentMode;
                document.PaidAmount = 0m;
                // Internal receiving path requires Approved; the employee sees one «حفظ».
                document.Status = PurchaseDocumentStatus.Approved;
                document.ApprovedByUserId = currentUser.UserId;
                document.ApprovedAtUtc = clock.UtcNow;
                foreach (var line in built) { line.Line.PurchaseDocumentId = document.Id; line.Line.PurchaseDocument = document; dbContext.PurchaseLines.Add(line.Line); }
                document.Lines = built.Select(x => x.Line).ToList();
                ApplyTotals(document, built, request);
                await EnsureInvoiceNumberUniqueAsync(document, cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);

                var receiptLines = new List<CreateReceiptLineRequest>();
                foreach (var line in built)
                {
                    // Stock identity is derived server-side from product/store/unit/
                    // expiry/batch; the client never supplies StockIdentityId here.
                    var identity = await inventory.CreatePurchaseReceivingStockIdentityAsync(
                        new InventoryPurchaseStockIdentityRequest(document.Id, line.Line.Id, line.Line.ExpiryDate, line.Line.BatchReference), cancellationToken);
                    receiptLines.Add(new CreateReceiptLineRequest
                    {
                        PurchaseLineId = line.Line.Id, StockIdentityId = identity.Id,
                        UnitDefinitionId = line.Line.UnitDefinitionId, QuantityText = line.Line.QuantityText,
                        BonusQuantityText = line.Line.BonusQuantityText ?? "0"
                    });
                }
                var receipt = await ReceiveCoreAsync(document.Id, new CreateReceiptRequest
                {
                    IdempotencyKey = $"owner-save-receipt:{document.Id:N}", Lines = receiptLines
                }, atomicSave: true, cancellationToken);
                if (receipt.Status != GoodsReceiptStatus.Posted)
                    throw new ApplicationConflictException($"ترحيل مخزون الفاتورة لم يكتمل: {receipt.LastPostingError}");

                // Payable + immediate payment, still the same transaction.
                // The supplier limit is checked net of the immediate payment,
                // so a cash invoice never trips a limit it does not increase.
                await cashFinancial.PostReceivedPurchasePayableAsync(
                    document.Id, supplier.Id, document.InvoiceDate, document.GrandTotal, cancellationToken, paidAmount);
                if (paidAmount > 0 && paymentAccount is not null)
                {
                    var payable = await dbContext.SupplierPayables
                        .SingleOrDefaultAsync(x => x.SourceDocumentId == document.Id.ToString(), cancellationToken)
                        ?? throw new ApplicationConflictException("رصيد الفاتورة على حساب المورد لم يظهر؛ لم يتم حفظ الفاتورة، حاول مرة أخرى.");
                    await cashFinancial.PaySupplierAsync(supplier.Id, new SupplierPaymentRequest(
                        store.Id, paymentAccount.Type, paymentAccount.Id,
                        paidAmount.ToString("0.####", CultureInfo.InvariantCulture),
                        $"owner-save-payment:{document.Id:N}", document.SupplierInvoiceNumber ?? document.InvoiceNumber,
                        [new SupplierPaymentAllocationRequest(payable.Id, paidAmount.ToString("0.####", CultureInfo.InvariantCulture))]), cancellationToken);
                    document.PaidAmount = paidAmount;
                }
                var receiptEntity = await dbContext.GoodsReceipts.SingleAsync(x => x.Id == receipt.Id, cancellationToken);
                receiptEntity.FinancialStatus = "PayablePosted";
                receiptEntity.UpdatedAtUtc = clock.UtcNow;

                warnings.AddRange(await UpdateSupplierMemoryAndCatalogAsync(supplier.Id, built, cancellationToken, document.Id));

                document.Status = PurchaseDocumentStatus.Posted;
                document.PostedByUserId = currentUser.UserId;
                document.PostedAtUtc = clock.UtcNow;
                document.UpdatedByUserId = currentUser.UserId;
                document.UpdatedAtUtc = clock.UtcNow;
                document.LastPostingError = null;
                await SyncOrderAllocationsAsync(document, built, PurchaseOrderAllocationStatus.Posted, cancellationToken);
                auditService.Record(new AuditEventData("PURCHASE_SAVED_POSTED", "purchases", "purchase_save", "SUCCESS",
                    ResourceType: "purchase_document", ResourceId: document.Id.ToString(),
                    After: Evidence(("supplierId", supplier.Id), ("grandTotal", document.GrandTotal), ("paymentMode", paymentMode),
                        ("paidAmount", document.PaidAmount), ("supplierBalanceBefore", balanceBefore), ("supplierBalanceAfter", balanceAfter))));
                await dbContext.SaveChangesAsync(cancellationToken);
                savedPurchaseId = document.Id;
            }

            await transaction.CommitAsync(cancellationToken);
            committed = true;
        }
        catch
        {
            if (!committed)
            {
                // Roll back every flushed stage; the change tracker must not
                // resurrect rolled-back entities on a later SaveChanges.
                try { await transaction.RollbackAsync(CancellationToken.None); }
                catch { /* connection already broken: PostgreSQL rolls back on close */ }
                dbContext.ChangeTracker.Clear();
            }
            throw;
        }

        return await DetailWithBalancesAsync(replayPurchaseId ?? savedPurchaseId, balanceBefore, balanceAfter, warnings, cancellationToken);
    }

    private async Task AdvisoryTransactionLockAsync(string key, CancellationToken cancellationToken)
        => await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);

    public async Task<PurchaseResponse> UpdatePostedPurchaseAsync(Guid purchaseId, UpdatePostedPurchaseRequest request, CancellationToken cancellationToken = default)
    {
        Require("purchases.edit");
        await using var lockHandle = await AcquirePurchaseLockAsync(purchaseId, cancellationToken);
        // All-or-nothing, same pattern as the one-button purchase save:
        // compensating stock movements, supplier-payable adjustment,
        // extra payment, edited document/lines, supplier memory and
        // audit commit together or not at all. Idempotency keys are
        // derived from the concurrency token, so a retry after a
        // rollback replays cleanly and a retry after commit is stopped
        // by the stale-token conflict.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var committed = false;
        try
        {
            var document = await dbContext.PurchaseDocuments.Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == purchaseId, cancellationToken)
                ?? throw new ApplicationNotFoundException("فاتورة الشراء غير موجودة.");
            if (document.Status != PurchaseDocumentStatus.Posted)
                throw new ApplicationConflictException("التعديل المباشر ده للفواتير المحفوظة المرحلة فقط؛ المعلقة تتعدل من التعليق.");
            if (request.ConcurrencyToken is null or 0) throw Validation("concurrencyToken", "رمز التزامن مطلوب لتعديل فاتورة مرحلة.");
            dbContext.Entry(document).Property<uint>("xmin").OriginalValue = request.ConcurrencyToken.Value;
            if (request.SupplierId != document.SupplierId)
                throw new ApplicationConflictException("لا يمكن تغيير المورد في فاتورة مرحلة؛ اعمل مرتجع للمورد الأصلي وفاتورة جديدة للمورد الصحيح.");
            if (request.StoreLocationId.HasValue && request.StoreLocationId.Value != document.StoreLocationId)
                throw new ApplicationConflictException("لا يمكن تغيير مخزن فاتورة مرحلة.");
            if (request.Lines.Count == 0) throw Validation("lines", "فاتورة الشراء تحتاج صنفًا واحدًا على الأقل.");
            if (await dbContext.PurchaseReturnDocuments.AsNoTracking().AnyAsync(x => x.PurchaseDocumentId == purchaseId && x.Status == PurchaseReturnStatus.Posted, cancellationToken))
                throw new ApplicationConflictException("الفاتورة عليها مرتجع مرحل؛ عدّل عن طريق مرتجع أو فاتورة جديدة عشان الحسابات متتلخبطش.");

            var supplier = await RequireActiveSupplierAsync(document.SupplierId, cancellationToken);
            var built = await BuildOwnerLinesAsync(request.Lines, supplier.Id, enforceExpiry: true, allowIncomplete: false, cancellationToken);
            var subtotal = built.Sum(x => x.Line.LineTotal);
            ValidateDocumentAdjustments(subtotal, request.DiscountTotal, request.ChargesTotal);
            var newGrandTotal = subtotal - request.DiscountTotal + request.ChargesTotal;
            if (newGrandTotal <= 0) throw Validation("lines", "إجمالي الفاتورة بعد التعديل لازم يكون أكبر من صفر.");
            var (paymentMode, newPaidAmount) = ResolvePayment(request.PaymentMode ?? document.PaymentMode, request.PaidAmount, newGrandTotal);
            if (newPaidAmount < document.PaidAmount)
                throw new ApplicationConflictException($"الدفعة المسجلة {Money(document.PaidAmount)} جنيه أكبر من الدفعة بعد التعديل {Money(newPaidAmount)} جنيه؛ رد الفرق من حسابات الموردين الأول.");
            var balanceBefore = await SupplierBalanceAsync(supplier.Id, cancellationToken);
            var unpaidDelta = (newGrandTotal - newPaidAmount) - (document.GrandTotal - document.PaidAmount);
            var balanceAfter = balanceBefore + unpaidDelta;
            CheckSupplierLimit(supplier, balanceBefore, unpaidDelta, balanceAfter);
            var payable = await dbContext.SupplierPayables.SingleOrDefaultAsync(x => x.SourceDocumentId == document.Id.ToString(), cancellationToken)
                ?? throw new ApplicationConflictException("رصيد الفاتورة على حساب المورد غير موجود؛ راجع الحسابات قبل تعديل الفاتورة.");
            FinancialAccount? paymentAccount = null;
            var paidDelta = newPaidAmount - document.PaidAmount;
            if (paidDelta > 0)
            {
                if (!currentUser.HasPermission("cash.payment.record"))
                    throw new ApplicationForbiddenException("يلزم صلاحية تسجيل دفعة مورد لزيادة دفعة فاتورة مرحلة.");
                paymentAccount = await ResolvePaymentAccountAsync(document.StoreLocationId, request.CashDrawerAccountId ?? request.PaymentAccountId, cancellationToken);
            }

            // Match new lines to posted lines by id, else product+unit+expiry+batch.
            var oldLines = document.Lines.OrderBy(x => x.LineNumber).ToList();
            var matchedOldIds = new HashSet<Guid>();
            var plans = new List<PostedEditPlan>();
            foreach (var item in built)
            {
                var old = (item.InputId.HasValue ? oldLines.SingleOrDefault(x => x.Id == item.InputId.Value && !matchedOldIds.Contains(x.Id)) : null)
                    ?? oldLines.FirstOrDefault(x => !matchedOldIds.Contains(x.Id)
                        && x.CatalogProductId == item.Line.CatalogProductId && x.UnitDefinitionId == item.Line.UnitDefinitionId
                        && x.ExpiryDate == item.Line.ExpiryDate && x.BatchReference == item.Line.BatchReference);
                if (old is not null)
                {
                    matchedOldIds.Add(old.Id);
                    if (old.CatalogProductId != item.Line.CatalogProductId || old.UnitDefinitionId != item.Line.UnitDefinitionId
                        || old.ExpiryDate != item.Line.ExpiryDate || old.BatchReference != item.Line.BatchReference)
                        throw new ApplicationConflictException($"سطر «{item.ProductNameAr}»: تغيير الصنف أو الوحدة أو الصلاحية أو التشغيلة في فاتورة مرحلة يتم بحذف السطر وإضافة سطر جديد، مش بتعديل نفس السطر.");
                }
                plans.Add(new PostedEditPlan(old, item));
            }
            foreach (var removed in oldLines.Where(x => !matchedOldIds.Contains(x.Id) && ParseQuantityOrZero(x.QuantityText).IsZero == false))
                plans.Add(new PostedEditPlan(removed, null));

            foreach (var plan in plans)
            {
                var oldQty = plan.Old is null ? ExactRational.Zero : TotalQuantity(plan.Old);
                var newQty = plan.New is null ? ExactRational.Zero : TotalQuantity(plan.New.Line);
                plan.QuantityDelta = newQty.Subtract(oldQty);
                plan.ValueDelta = (plan.New?.Line.LineTotal ?? 0m) - (plan.Old?.LineTotal ?? 0m);
                if (!plan.QuantityDelta.IsZero && plan.ValueDelta != 0
                    && plan.QuantityDelta.IsNegative != (plan.ValueDelta < 0))
                    throw new ApplicationConflictException("تعديل بيغيّر الكمية والقيمة في اتجاهين عكس بعض في نفس السطر؛ قسّمه على تعديلين عشان تكلفة المخزون تفضل مظبوطة.");
            }

            if (plans.Any(x => !x.QuantityDelta.IsZero && !x.QuantityDelta.IsNegative)
                && !currentUser.HasPermission("inventory.purchase.receive"))
                throw new ApplicationForbiddenException("ليس لديك صلاحية ترحيل استلام المشتريات للمخزون.");
            if (plans.Any(x => x.QuantityDelta.IsNegative)
                && !currentUser.HasPermission("inventory.purchase.return"))
                throw new ApplicationForbiddenException("ليس لديك صلاحية ترحيل مرتجع المشتريات من المخزون.");
            // Pre-check stock for decreases before posting anything.
            var receiptLines = await dbContext.GoodsReceiptLines.Include(x => x.GoodsReceipt)
                .Where(x => oldLines.Select(l => l.Id).Contains(x.PurchaseLineId) && x.GoodsReceipt.Status == GoodsReceiptStatus.Posted)
                .OrderByDescending(x => x.GoodsReceipt.CreatedAtUtc).ToListAsync(cancellationToken);
            foreach (var plan in plans.Where(x => x.QuantityDelta.IsNegative))
            {
                var receiptLine = receiptLines.FirstOrDefault(x => x.PurchaseLineId == plan.Old!.Id && x.InventoryMovementId.HasValue)
                    ?? throw new ApplicationConflictException("سطر مرحل بدون حركة مخزون موثقة؛ لا يمكن تقليله بأمان.");
                plan.ReceiptLine = receiptLine;
                var balance = await dbContext.StockBalances.AsNoTracking().SingleOrDefaultAsync(x => x.StockIdentityId == receiptLine.StockIdentityId, cancellationToken);
                var available = balance is null ? ExactRational.Zero
                    : ExactRational.TryCreate(System.Numerics.BigInteger.Parse(balance.ExactQuantityNumerator ?? "0", CultureInfo.InvariantCulture),
                        System.Numerics.BigInteger.Parse(balance.ExactQuantityDenominator ?? "1", CultureInfo.InvariantCulture), out var exact)
                        ? exact : ExactRational.FromDecimal(balance.Quantity ?? 0m);
                var decrease = plan.QuantityDelta.Multiply(ExactRational.FromDecimal(-1m));
                if (available.Subtract(decrease).IsNegative)
                    throw new ApplicationConflictException($"المخزون المتاح من «{plan.ProductName}» أقل من الكمية المطلوب تقليلها؛ غالبًا اتباع جزء منها. اعمل مرتجع أو جرد بدل التعديل المباشر.");
            }

            var beforeEvidence = Evidence(("grandTotal", document.GrandTotal), ("paidAmount", document.PaidAmount),
                ("lines", oldLines.Select(x => $"{x.CatalogProductId}:{x.QuantityText}+{x.BonusQuantityText ?? "0"}:{x.LineTotal.ToString(CultureInfo.InvariantCulture)}").ToArray()));
            var reason = Clean(request.Reason) ?? "تعديل فاتورة مشتريات مرحلة";
            var editKey = $"purchase-edit:{document.Id:N}:{request.ConcurrencyToken.Value}";

            // Stock increases: additional receipt movement(s).
            var increases = plans.Where(x => !x.QuantityDelta.IsZero && !x.QuantityDelta.IsNegative).ToList();
            if (increases.Count > 0)
            {
                Require("purchases.receive");
                // Internal receiving state so stock identities derive server-side;
                // restored to Posted when the edit persists.
                document.Status = PurchaseDocumentStatus.Receiving;
                document.UpdatedAtUtc = clock.UtcNow;
                // Added lines must exist before server-side identity derivation.
                foreach (var plan in increases.Where(x => x.Old is null))
                {
                    plan.New!.Line.PurchaseDocumentId = document.Id;
                    plan.New.Line.PurchaseDocument = document;
                    dbContext.PurchaseLines.Add(plan.New.Line);
                }
                await dbContext.SaveChangesAsync(cancellationToken);
                var receipt = new GoodsReceipt
                {
                    Id = Guid.NewGuid(), PurchaseDocumentId = document.Id, IdempotencyKey = $"{editKey}:receipt",
                    Status = GoodsReceiptStatus.Posting, FinancialStatus = "AdjustmentPosted",
                    CreatedByUserId = currentUser.UserId, CreatedAtUtc = clock.UtcNow, UpdatedAtUtc = clock.UtcNow
                };
                foreach (var plan in increases)
                {
                    var targetLine = plan.Old ?? plan.New!.Line;
                    var identity = await inventory.CreatePurchaseReceivingStockIdentityAsync(
                        new InventoryPurchaseStockIdentityRequest(document.Id, targetLine.Id, targetLine.ExpiryDate, targetLine.BatchReference), cancellationToken);
                    plan.StockIdentityId = identity.Id;
                    var deltaPaid = PaidQuantity(plan.New!.Line).Subtract(plan.Old is null ? ExactRational.Zero : PaidQuantity(plan.Old));
                    var deltaBonus = BonusQuantity(plan.New.Line).Subtract(plan.Old is null ? ExactRational.Zero : BonusQuantity(plan.Old));
                    string paidText, bonusText;
                    decimal unitCost;
                    if (!deltaPaid.IsZero && !deltaPaid.IsNegative && !deltaBonus.IsNegative)
                    {
                        paidText = FormatQuantity(deltaPaid); bonusText = FormatQuantity(deltaBonus);
                        unitCost = deltaPaid.TryToPostgresDecimal(out var paidValue) && paidValue != 0 ? plan.ValueDelta / paidValue : 0m;
                    }
                    else
                    {
                        paidText = FormatQuantity(plan.QuantityDelta); bonusText = "0";
                        unitCost = plan.QuantityDelta.TryToPostgresDecimal(out var totalValue) && totalValue != 0 ? plan.ValueDelta / totalValue : 0m;
                    }
                    var receiptLine = new GoodsReceiptLine
                    {
                        Id = Guid.NewGuid(), GoodsReceiptId = receipt.Id, PurchaseLineId = targetLine.Id,
                        StockIdentityId = identity.Id, UnitDefinitionId = targetLine.UnitDefinitionId,
                        QuantityText = paidText, BonusQuantityText = bonusText, CostStatus = "Unknown"
                    };
                    receipt.Lines.Add(receiptLine);
                    plan.AdditionalReceiptLine = receiptLine;
                    plan.AdditionalUnitCost = unitCost;
                }
                dbContext.GoodsReceipts.Add(receipt);
                await dbContext.SaveChangesAsync(cancellationToken);
                foreach (var plan in increases)
                {
                    var receiptLine = plan.AdditionalReceiptLine!;
                    var movement = await inventory.PostPurchaseReceiptAsync(new InventoryPurchaseReceiptPostingRequest(
                        receiptLine.StockIdentityId, receiptLine.UnitDefinitionId, receiptLine.QuantityText,
                        document.Id, receiptLine.PurchaseLineId, receipt.Id, receiptLine.Id, 1,
                        $"{editKey}:receipt:{receiptLine.Id:N}", reason, receiptLine.BonusQuantityText, plan.AdditionalUnitCost), cancellationToken, useExistingTransaction: true);
                    receiptLine.InventoryMovementId = movement.Id;
                    receiptLine.CostStatus = movement.CostStatus.ToString();
                }
                receipt.Status = GoodsReceiptStatus.Posted;
                receipt.PostedAtUtc = clock.UtcNow;
                receipt.UpdatedAtUtc = clock.UtcNow;
                await dbContext.SaveChangesAsync(cancellationToken);
            }

            // Stock decreases: compensating return movement(s), credit handled once below.
            var decreases = plans.Where(x => x.QuantityDelta.IsNegative).ToList();
            if (decreases.Count > 0)
            {
                Require("purchases.return");
                var returnDocument = new PurchaseReturnDocument
                {
                    Id = Guid.NewGuid(), PurchaseDocumentId = document.Id, SupplierId = document.SupplierId,
                    StoreLocationId = document.StoreLocationId, IdempotencyKey = $"{editKey}:return", Reason = reason,
                    Status = PurchaseReturnStatus.Posting, FinancialStatus = "AdjustmentPosted",
                    CreatedByUserId = currentUser.UserId, CreatedAtUtc = clock.UtcNow, UpdatedAtUtc = clock.UtcNow
                };
                foreach (var plan in decreases)
                {
                    var decrease = plan.QuantityDelta.Multiply(ExactRational.FromDecimal(-1m));
                    returnDocument.Lines.Add(new PurchaseReturnLine
                    {
                        Id = Guid.NewGuid(), OriginalPurchaseLineId = plan.Old!.Id,
                        OriginalReceiptLineId = plan.ReceiptLine!.Id, StockIdentityId = plan.ReceiptLine.StockIdentityId,
                        UnitDefinitionId = plan.Old.UnitDefinitionId, QuantityText = FormatQuantity(decrease),
                        OriginalInventoryMovementId = plan.ReceiptLine.InventoryMovementId
                    });
                }
                dbContext.PurchaseReturnDocuments.Add(returnDocument);
                await dbContext.SaveChangesAsync(cancellationToken);
                foreach (var line in returnDocument.Lines)
                {
                    var movement = await inventory.PostPurchaseReturnAsync(new InventoryPurchaseReturnPostingRequest(
                        line.StockIdentityId, line.UnitDefinitionId, line.QuantityText, returnDocument.Id, line.Id,
                        line.OriginalInventoryMovementId!.Value, line.OriginalReceiptLineId, 1,
                        $"{editKey}:return:{line.Id:N}", reason), cancellationToken, useExistingTransaction: true);
                    line.InventoryMovementId = movement.Id;
                }
                returnDocument.Status = PurchaseReturnStatus.Posted;
                returnDocument.PostedAtUtc = clock.UtcNow;
                returnDocument.UpdatedAtUtc = clock.UtcNow;
                await dbContext.SaveChangesAsync(cancellationToken);
            }

            // Supplier account adjustment. CashFinancial exposes no adjustment API
            // yet and its adjustment rows are credit-only (amount > 0), so a
            // decrease mirrors its return-credit shape and an increase posts an
            // additional payable row linked to this document + edit key.
            SupplierPayable? extraPayable = null;
            if (unpaidDelta < 0)
            {
                var adjustmentKey = $"{editKey}:payable";
                if (!await dbContext.SupplierPayableAdjustments.AnyAsync(x => x.IdempotencyKey == adjustmentKey, cancellationToken))
                {
                    var credit = -unpaidDelta;
                    dbContext.SupplierPayableAdjustments.Add(new SupplierPayableAdjustment
                    {
                        Id = Guid.NewGuid(), SupplierPayableId = payable.Id, SourceDocumentId = document.Id.ToString(),
                        Amount = credit, AmountText = credit.ToString("0.####", CultureInfo.InvariantCulture),
                        IdempotencyKey = adjustmentKey, Reason = reason, CreatedAtUtc = clock.UtcNow
                    });
                    payable.OutstandingAmount += unpaidDelta;
                    payable.OutstandingAmountText = payable.OutstandingAmount.ToString("0.####", CultureInfo.InvariantCulture);
                    payable.UpdatedAtUtc = clock.UtcNow;
                    await dbContext.SaveChangesAsync(cancellationToken);
                }
            }
            else if (unpaidDelta > 0)
            {
                var extraSource = $"{document.Id}:edit:{request.ConcurrencyToken.Value}";
                extraPayable = await dbContext.SupplierPayables.SingleOrDefaultAsync(x => x.SourceDocumentId == extraSource, cancellationToken);
                if (extraPayable is null)
                {
                    extraPayable = new SupplierPayable
                    {
                        Id = Guid.NewGuid(), SupplierId = supplier.Id, SourceDocumentId = extraSource,
                        OriginalAmount = unpaidDelta, OutstandingAmount = unpaidDelta,
                        OriginalAmountText = unpaidDelta.ToString("0.####", CultureInfo.InvariantCulture),
                        OutstandingAmountText = unpaidDelta.ToString("0.####", CultureInfo.InvariantCulture),
                        IdempotencyKey = $"{editKey}:payable", BusinessDate = document.InvoiceDate,
                        CreatedAtUtc = clock.UtcNow, UpdatedAtUtc = clock.UtcNow
                    };
                    dbContext.SupplierPayables.Add(extraPayable);
                    await dbContext.SaveChangesAsync(cancellationToken);
                }
            }
            if (paidDelta > 0 && paymentAccount is not null)
            {
                var allocations = new List<SupplierPaymentAllocationRequest>();
                var remaining = paidDelta;
                foreach (var row in new[] { payable, extraPayable }.Where(x => x is not null).Cast<SupplierPayable>())
                {
                    var take = Math.Min(remaining, Math.Max(0m, row.OutstandingAmount));
                    if (take > 0) allocations.Add(new SupplierPaymentAllocationRequest(row.Id, take.ToString("0.####", CultureInfo.InvariantCulture)));
                    remaining -= take;
                    if (remaining == 0) break;
                }
                if (remaining != 0)
                    throw new ApplicationConflictException("رصيد الفاتورة على حساب المورد لا يكفي لتوزيع الدفعة الإضافية.");
                await cashFinancial.PaySupplierAsync(supplier.Id, new SupplierPaymentRequest(
                    document.StoreLocationId, paymentAccount.Type, paymentAccount.Id,
                    paidDelta.ToString("0.####", CultureInfo.InvariantCulture), $"{editKey}:payment",
                    document.SupplierInvoiceNumber ?? document.InvoiceNumber, allocations), cancellationToken);
            }

            // Persist edited document/lines. Removed lines stay as zero-quantity
            // rows because receipt history references them.
            var finalLines = new List<PurchaseLine>();
            var lineNumber = 1;
            foreach (var plan in plans)
            {
                if (plan.New is null)
                {
                    var removed = plan.Old!;
                    removed.LineNumber = lineNumber++;
                    removed.QuantityText = "0";
                    removed.BonusQuantityText = null;
                    removed.LineTotal = 0m;
                    removed.Notes = Clean($"{removed.Notes} أُلغي بتعديل مرحل: {reason}");
                    finalLines.Add(removed);
                    continue;
                }
                var target = plan.Old ?? plan.New.Line;
                if (plan.Old is not null) CopyPurchaseLine(target, plan.New.Line);
                target.LineNumber = lineNumber++;
                target.PurchaseDocumentId = document.Id;
                target.PurchaseDocument = document;
                if (plan.Old is null && dbContext.Entry(target).State == EntityState.Detached) dbContext.PurchaseLines.Add(target);
                finalLines.Add(target);
            }
            document.Lines = finalLines;
            document.SupplierInvoiceNumber = Clean(request.SupplierInvoiceNumber) ?? document.SupplierInvoiceNumber;
            document.InvoiceDate = request.InvoiceDate ?? document.InvoiceDate;
            document.Notes = Clean(request.Notes) ?? document.Notes;
            document.PaymentMode = paymentMode;
            document.PaidAmount = newPaidAmount;
            document.Subtotal = subtotal;
            document.DiscountTotal = request.DiscountTotal;
            document.ChargesTotal = request.ChargesTotal;
            document.GrandTotal = newGrandTotal;
            document.Status = PurchaseDocumentStatus.Posted;
            document.UpdatedByUserId = currentUser.UserId;
            document.UpdatedAtUtc = clock.UtcNow;
            var warnings = new List<string>();
            // Inside the edit transaction like the purchase save: if the
            // supplier-memory/catalog refresh fails, the whole edit rolls
            // back instead of committing stock/finance without the memory.
            warnings.AddRange(await UpdateSupplierMemoryAndCatalogAsync(supplier.Id, built, cancellationToken, purchaseId));
            await SyncOrderAllocationsAfterPostedEditAsync(document, plans, cancellationToken);
            auditService.Record(new AuditEventData("PURCHASE_POSTED_EDITED", "purchases", "purchase_edit_posted", "SUCCESS",
                ResourceType: "purchase_document", ResourceId: document.Id.ToString(), Reason: reason,
                Before: beforeEvidence,
                After: Evidence(("grandTotal", document.GrandTotal), ("paidAmount", document.PaidAmount),
                    ("supplierBalanceBefore", balanceBefore), ("supplierBalanceAfter", balanceAfter),
                    ("lines", finalLines.Select(x => $"{x.CatalogProductId}:{x.QuantityText}+{x.BonusQuantityText ?? "0"}:{x.LineTotal.ToString(CultureInfo.InvariantCulture)}").ToArray()))));
            try { await dbContext.SaveChangesAsync(cancellationToken); }
            catch (DbUpdateConcurrencyException) { throw new ApplicationConflictException("الفاتورة اتعدلت من مستخدم آخر. أعد تحميلها وحاول مرة أخرى."); }
            await transaction.CommitAsync(cancellationToken);
            committed = true;
            return await DetailWithBalancesAsync(document.Id, balanceBefore, balanceAfter, warnings, cancellationToken);
        }
        catch
        {
            if (!committed)
            {
                try { await transaction.RollbackAsync(CancellationToken.None); }
                catch { /* connection already broken: PostgreSQL rolls back on close */ }
                dbContext.ChangeTracker.Clear();
            }
            throw;
        }
    }


    private async Task ValidateOrderAllocationsForHeldEditAsync(Guid purchaseDocumentId, IReadOnlyList<BuiltOwnerLine> built, CancellationToken cancellationToken)
    {
        var allocations = await dbContext.PurchaseOrderAllocations.AsNoTracking()
            .Include(x => x.PurchaseOrderLine)
            .Where(x => x.PurchaseDocumentId == purchaseDocumentId).ToListAsync(cancellationToken);
        if (allocations.Count == 0) return;
        foreach (var allocation in allocations)
        {
            var orderLine = allocation.PurchaseOrderLine;
            var matching = built.Where(x => x.Line.CatalogProductId == orderLine.CatalogProductId
                && x.Line.UnitDefinitionId == orderLine.UnitDefinitionId).ToList();
            var quantity = matching.Aggregate(ExactRational.Zero, (sum, x) => sum.Add(PaidQuantity(x.Line)));
            var bonus = matching.Aggregate(ExactRational.Zero, (sum, x) => sum.Add(BonusQuantity(x.Line)));
            var allocatedQuantity = PurchaseOrderService.ReadRational(allocation.QuantityNumerator, allocation.QuantityDenominator);
            var allocatedBonus = PurchaseOrderService.ReadRational(allocation.BonusNumerator, allocation.BonusDenominator);
            if (!quantity.Equals(allocatedQuantity) || !bonus.Equals(allocatedBonus))
                throw new ApplicationConflictException("الفاتورة دي حاجزة كمية من طلبية نواقص؛ تغيير الصنف أو الكمية أو البونص يتم بحذف الفاتورة المعلقة والاستلام من الطلبية من جديد، عشان المتبقي ما يتلخبطش.");
        }
    }

    private async Task SyncOrderAllocationsAsync(PurchaseDocument document, IReadOnlyList<BuiltOwnerLine> built,
        PurchaseOrderAllocationStatus status, CancellationToken cancellationToken)
    {
        var allocations = await dbContext.PurchaseOrderAllocations
            .Include(x => x.PurchaseOrderLine).ThenInclude(x => x.PurchaseOrder)
            .Where(x => x.PurchaseDocumentId == document.Id).ToListAsync(cancellationToken);
        if (allocations.Count == 0) return;
        var used = new HashSet<Guid>();
        foreach (var allocation in allocations)
        {
            var match = built.FirstOrDefault(x => !used.Contains(x.Line.Id)
                && x.Line.CatalogProductId == allocation.PurchaseOrderLine.CatalogProductId
                && x.Line.UnitDefinitionId == allocation.PurchaseOrderLine.UnitDefinitionId
                && PaidQuantity(x.Line).Equals(PurchaseOrderService.ReadRational(allocation.QuantityNumerator, allocation.QuantityDenominator)));
            if (match is not null)
            {
                used.Add(match.Line.Id);
                allocation.PurchaseLineId = match.Line.Id;
            }
            allocation.Status = status;
            allocation.UpdatedAtUtc = clock.UtcNow;
        }
        foreach (var order in allocations.Select(x => x.PurchaseOrderLine.PurchaseOrder).DistinctBy(x => x.Id))
        {
            var lines = await dbContext.PurchaseOrderLines.Include(x => x.Allocations)
                .Where(x => x.PurchaseOrderId == order.Id).ToListAsync(cancellationToken);
            order.Lines = lines;
            PurchaseOrderService.RecomputeStatus(order);
            order.UpdatedByUserId = currentUser.UserId;
            order.UpdatedAtUtc = clock.UtcNow;
        }
    }

    private async Task ReleaseOrderAllocationsAsync(Guid purchaseDocumentId, CancellationToken cancellationToken)
    {
        var allocations = await dbContext.PurchaseOrderAllocations
            .Include(x => x.PurchaseOrderLine).ThenInclude(x => x.PurchaseOrder)
            .Where(x => x.PurchaseDocumentId == purchaseDocumentId).ToListAsync(cancellationToken);
        if (allocations.Count == 0) return;
        var orders = allocations.Select(x => x.PurchaseOrderLine.PurchaseOrder).DistinctBy(x => x.Id).ToList();
        foreach (var allocation in allocations)
        {
            auditService.Record(new AuditEventData("PURCHASE_ORDER_ALLOCATION_RELEASED", "purchases", "purchase_order_allocation_release", "SUCCESS",
                ActorUserId: currentUser.UserId, ResourceType: "purchase_order", ResourceId: allocation.PurchaseOrderLine.PurchaseOrderId.ToString(),
                After: Evidence(("purchaseDocumentId", purchaseDocumentId), ("orderLineId", allocation.PurchaseOrderLineId))));
            allocation.PurchaseOrderLine.Allocations.Remove(allocation);
            dbContext.PurchaseOrderAllocations.Remove(allocation);
        }
        foreach (var order in orders)
        {
            var lines = await dbContext.PurchaseOrderLines.Include(x => x.Allocations)
                .Where(x => x.PurchaseOrderId == order.Id).ToListAsync(cancellationToken);
            order.Lines = lines;
            PurchaseOrderService.RecomputeStatus(order);
            order.UpdatedByUserId = currentUser.UserId;
            order.UpdatedAtUtc = clock.UtcNow;
        }
    }

    private async Task SyncOrderAllocationsAfterPostedEditAsync(PurchaseDocument document, IReadOnlyList<PostedEditPlan> plans, CancellationToken cancellationToken)
    {
        var allocations = await dbContext.PurchaseOrderAllocations
            .Include(x => x.PurchaseOrderLine).ThenInclude(x => x.PurchaseOrder)
            .Where(x => x.PurchaseDocumentId == document.Id).ToListAsync(cancellationToken);
        if (allocations.Count == 0) return;
        foreach (var allocation in allocations)
        {
            var plan = plans.FirstOrDefault(x => x.Old is not null && x.Old.Id == allocation.PurchaseLineId)
                ?? plans.FirstOrDefault(x => x.Old is not null
                    && x.Old.CatalogProductId == allocation.PurchaseOrderLine.CatalogProductId
                    && x.Old.UnitDefinitionId == allocation.PurchaseOrderLine.UnitDefinitionId);
            if (plan is null) continue;
            var newQuantity = plan.New is null ? ExactRational.Zero : PaidQuantity(plan.New.Line);
            var newBonus = plan.New is null ? ExactRational.Zero : BonusQuantity(plan.New.Line);
            var orderLine = allocation.PurchaseOrderLine;
            var otherAllocated = await dbContext.PurchaseOrderAllocations.AsNoTracking()
                .Where(x => x.PurchaseOrderLineId == orderLine.Id && x.Id != allocation.Id).ToListAsync(cancellationToken);
            var otherQuantity = otherAllocated.Aggregate(ExactRational.Zero,
                (sum, x) => sum.Add(PurchaseOrderService.ReadRational(x.QuantityNumerator, x.QuantityDenominator)));
            var ordered = PurchaseOrderService.ReadRational(orderLine.OrderedNumerator, orderLine.OrderedDenominator);
            if (PurchaseOrderService.Compare(otherQuantity.Add(newQuantity), ordered) > 0)
                throw new ApplicationConflictException("تعديل الفاتورة هيخلي المستلم أكبر من كمية الطلبية؛ عدّل كمية الطلبية الأول أو قلل كمية الفاتورة.");
            allocation.QuantityNumerator = newQuantity.Numerator.ToString(CultureInfo.InvariantCulture);
            allocation.QuantityDenominator = newQuantity.Denominator.ToString(CultureInfo.InvariantCulture);
            allocation.BonusNumerator = newBonus.Numerator.ToString(CultureInfo.InvariantCulture);
            allocation.BonusDenominator = newBonus.Denominator.ToString(CultureInfo.InvariantCulture);
            allocation.Status = PurchaseOrderAllocationStatus.Posted;
            allocation.UpdatedAtUtc = clock.UtcNow;
        }
        foreach (var order in allocations.Select(x => x.PurchaseOrderLine.PurchaseOrder).DistinctBy(x => x.Id))
        {
            var lines = await dbContext.PurchaseOrderLines.Include(x => x.Allocations)
                .Where(x => x.PurchaseOrderId == order.Id).ToListAsync(cancellationToken);
            order.Lines = lines;
            PurchaseOrderService.RecomputeStatus(order);
            order.UpdatedByUserId = currentUser.UserId;
            order.UpdatedAtUtc = clock.UtcNow;
        }
    }

    private sealed class PostedEditPlan(PurchaseLine? old, BuiltOwnerLine? @new)
    {
        public PurchaseLine? Old { get; } = old;
        public BuiltOwnerLine? New { get; } = @new;
        public ExactRational QuantityDelta { get; set; }
        public decimal ValueDelta { get; set; }
        public GoodsReceiptLine? ReceiptLine { get; set; }
        public GoodsReceiptLine? AdditionalReceiptLine { get; set; }
        public Guid StockIdentityId { get; set; }
        public decimal AdditionalUnitCost { get; set; }
        public string ProductName => New?.ProductNameAr ?? Old?.CatalogProductId.ToString() ?? string.Empty;
    }

    private sealed record BuiltOwnerLine(
        PurchaseLine Line, Guid? InputId, string ProductNameAr, ExactRational PublicExact,
        decimal DiscountPercent, decimal Factor, Guid BaseUnitDefinitionId);

    private async Task<List<BuiltOwnerLine>> BuildOwnerLinesAsync(
        IReadOnlyList<SavePurchaseLineRequest> inputs, Guid supplierId,
        bool enforceExpiry, bool allowIncomplete, CancellationToken cancellationToken)
    {
        var productIds = inputs.Select(x => x.CatalogProductId).Distinct().ToArray();
        var products = await dbContext.CatalogProducts.AsNoTracking()
            .Where(x => productIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, cancellationToken);
        var snapshots = await packagingReader.GetApprovedSnapshotsAsync(productIds, cancellationToken);
        var associations = await dbContext.SupplierProductAssociations.AsNoTracking()
            .Where(x => x.SupplierId == supplierId && productIds.Contains(x.CatalogProductId))
            .ToDictionaryAsync(x => x.CatalogProductId, cancellationToken);
        var activePrices = await dbContext.ProductSalePrices.AsNoTracking()
            .Where(x => productIds.Contains(x.CatalogProductId) && x.Status == SalePriceStatus.Active && x.EffectiveToUtc == null)
            .ToListAsync(cancellationToken);

        var inputIds = inputs.Where(x => x.Id.HasValue).Select(x => x.Id!.Value).ToList();
        if (inputIds.Distinct().Count() != inputIds.Count)
            throw Validation("lines", "لا يمكن تكرار نفس سطر الفاتورة.");
        var built = new List<BuiltOwnerLine>();
        var expiryErrors = new Dictionary<string, string[]>();
        for (var index = 0; index < inputs.Count; index++)
        {
            var input = inputs[index];
            var lineNumber = index + 1;
            if (!products.TryGetValue(input.CatalogProductId, out var product))
                throw Validation($"lines[{index}].catalogProductId", $"سطر {lineNumber}: الصنف غير موجود.");
            if (product.Lifecycle != ProductLifecycle.Active)
                throw Validation($"lines[{index}].catalogProductId", $"سطر {lineNumber}: الصنف «{product.NameAr}» غير نشط ولا يمكن شراؤه.");
            var snapshot = snapshots.GetValueOrDefault(product.Id)
                ?? throw new ApplicationBlockedException($"سطر {lineNumber}: الصنف «{product.NameAr}» لا يملك تعريف وحدات معتمدًا للشراء.", ["PUR-D04"]);
            var levels = snapshot.Levels.OrderBy(x => x.LevelOrder).ToList();
            var baseLevel = levels[0];
            var level = input.UnitDefinitionId.HasValue
                ? levels.SingleOrDefault(x => x.Unit.Id == input.UnitDefinitionId.Value)
                : levels.FirstOrDefault(x => x.Purchasable);
            if (level is null)
                throw Validation($"lines[{index}].unitDefinitionId", $"سطر {lineNumber}: اختر وحدة شراء معتمدة للصنف «{product.NameAr}».");
            if (!level.Purchasable)
                throw Validation($"lines[{index}].unitDefinitionId", $"سطر {lineNumber}: وحدة «{level.Unit.NameAr}» غير مسموح بشرائها للصنف «{product.NameAr}».");
            var factor = decimal.Parse(level.UnitsPerReferenceUnit, CultureInfo.InvariantCulture);

            var quantityText = Clean(input.QuantityText)
                ?? (input.Quantity.HasValue ? input.Quantity.Value.ToString(CultureInfo.InvariantCulture) : null);
            ExactRational quantity;
            if (quantityText is null || !ExactRational.TryParseDecimal(quantityText, out quantity) || quantity.IsNegative
                || (quantity.IsZero && !allowIncomplete))
                throw Validation($"lines[{index}].quantityText", $"سطر {lineNumber} ({product.NameAr}): اكتب كمية موجبة واضحة.");
            var bonusText = Clean(input.BonusQuantityText)
                ?? (input.BonusQuantity.HasValue ? input.BonusQuantity.Value.ToString(CultureInfo.InvariantCulture) : null);
            var bonus = ExactRational.Zero;
            if (bonusText is not null && (!ExactRational.TryParseDecimal(bonusText, out bonus) || bonus.IsNegative))
                throw Validation($"lines[{index}].bonusQuantityText", $"سطر {lineNumber} ({product.NameAr}): كمية البونص لازم تكون صفر أو رقم موجب.");

            if (enforceExpiry && product.IsExpiryTracked && input.ExpiryDate is null)
                expiryErrors[$"lines[{index}].expiryDate"] =
                    [$"سطر {lineNumber} ({product.NameAr}): الصنف ده بيتعامل بتاريخ صلاحية، اكتب تاريخ الصلاحية قبل الحفظ."];

            associations.TryGetValue(product.Id, out var association);
            var prices = activePrices.Where(x => x.CatalogProductId == product.Id).ToList();
            var catalogBase = prices.FirstOrDefault(x => x.UnitDefinitionId == baseLevel.Unit.Id && x.PriceKind == SalePriceKind.Base)
                ?? prices.FirstOrDefault(x => x.UnitDefinitionId == baseLevel.Unit.Id);
            var manual = prices.FirstOrDefault(x => x.UnitDefinitionId == level.Unit.Id && x.PriceKind == SalePriceKind.ManualFixed);

            ExactRational? publicExact = null;
            if (!string.IsNullOrWhiteSpace(input.PublicPriceText))
            {
                if (!ProductPricingCalculator.TryParseExactPrice(input.PublicPriceText, out var parsed))
                    throw Validation($"lines[{index}].publicPriceText", $"سطر {lineNumber} ({product.NameAr}): سعر الجمهور غير صالح.");
                publicExact = parsed;
            }
            else if (input.PublicPrice is > 0)
            {
                publicExact = ExactRational.FromDecimal(input.PublicPrice.Value);
            }
            else if (association?.LastPublicPrice is > 0)
            {
                publicExact = ProductPricingCalculator.DerivedUnitPrice(association.LastPublicPrice.Value, factor);
            }
            else if (manual is not null && level.LevelOrder > 1)
            {
                publicExact = ExactRational.FromDecimal(manual.Price);
            }
            else if (catalogBase is not null)
            {
                publicExact = ProductPricingCalculator.DerivedUnitPrice(catalogBase.Price, factor);
            }

            var discount = input.DiscountPercent ?? association?.LastDiscountPercent;
            if (publicExact is null && input.UnitCost is > 0)
            {
                discount ??= 0m;
                if (discount.Value >= 100)
                    throw Validation($"lines[{index}].discountPercent", $"سطر {lineNumber} ({product.NameAr}): خصم 100% مع سعر شراء يدوي لا يمكن حساب سعر الجمهور منه؛ اكتب سعر الجمهور.");
                publicExact = ExactRational.FromDecimal(input.UnitCost.Value)
                    .Divide(ProductPricingCalculator.NetUnitCost(ExactRational.FromDecimal(1m), discount.Value));
            }
            if (publicExact is null)
            {
                if (!allowIncomplete)
                    throw Validation($"lines[{index}].publicPrice", $"سطر {lineNumber} ({product.NameAr}): اكتب سعر الجمهور، مفيش سعر محفوظ للصنف ده من المورد ده.");
                publicExact = ExactRational.Zero;
                discount ??= 0m;
            }
            discount ??= 0m;
            if (discount.Value is < 0 or > 100)
                throw Validation($"lines[{index}].discountPercent", $"سطر {lineNumber} ({product.NameAr}): نسبة الخصم لازم تكون من صفر إلى 100.");

            var netExact = publicExact.Value.IsZero
                ? ExactRational.Zero
                : ProductPricingCalculator.NetUnitCost(publicExact.Value, discount.Value);
            var line = new PurchaseLine
            {
                Id = input.Id ?? Guid.NewGuid(),
                LineNumber = lineNumber,
                CatalogProductId = product.Id,
                UnitDefinitionId = level.Unit.Id,
                PackagingDefinitionId = snapshot.DefinitionId,
                PackagingVersionNumber = snapshot.VersionNumber,
                PackagingSnapshotJson = JsonSerializer.Serialize(snapshot),
                QuantityText = FormatQuantity(quantity),
                BonusQuantityText = bonus.IsZero ? null : FormatQuantity(bonus),
                PublicPrice = publicExact.Value.IsZero ? null : ProductPricingCalculator.ToStoredDecimal(publicExact.Value),
                DiscountPercent = discount.Value,
                UnitCost = netExact.IsZero ? 0m : decimal.Round(
                    (decimal)netExact.Numerator / (decimal)netExact.Denominator, 6, MidpointRounding.AwayFromZero),
                // Payable is for the paid quantity only; bonus enters stock free.
                LineTotal = ProductPricingCalculator.LineTotal(quantity, netExact),
                ExpiryDate = input.ExpiryDate,
                BatchReference = Clean(input.BatchReference),
                LegacyQuantityRaw = FormatQuantity(quantity),
                LegacyUnitRaw = level.Unit.Id.ToString(),
                Notes = Clean(input.Notes)
            };
            built.Add(new BuiltOwnerLine(line, input.Id, product.NameAr, publicExact.Value, discount.Value, factor, baseLevel.Unit.Id));
        }
        if (expiryErrors.Count > 0) throw new ApplicationValidationException(expiryErrors);
        return built;
    }

    private async Task<List<string>> UpdateSupplierMemoryAndCatalogAsync(
        Guid supplierId, IReadOnlyList<BuiltOwnerLine> built, CancellationToken cancellationToken, Guid? purchaseDocumentId = null)
    {
        var warnings = new List<string>();
        var now = clock.UtcNow;
        foreach (var item in built.Where(x => !x.PublicExact.IsZero))
        {
            var basePublicExact = item.PublicExact.Multiply(ExactRational.FromDecimal(item.Factor));
            var basePublic = ProductPricingCalculator.ToStoredDecimal(basePublicExact);
            var association = await dbContext.SupplierProductAssociations
                .SingleOrDefaultAsync(x => x.SupplierId == supplierId && x.CatalogProductId == item.Line.CatalogProductId, cancellationToken);
            if (association is null)
            {
                association = new SupplierProductAssociation
                {
                    Id = Guid.NewGuid(), SupplierId = supplierId, CatalogProductId = item.Line.CatalogProductId,
                    Provenance = "MODERN", IsActive = true, CreatedAtUtc = now, UpdatedAtUtc = now
                };
                dbContext.SupplierProductAssociations.Add(association);
            }
            association.LastPublicPrice = basePublic;
            association.LastDiscountPercent = item.DiscountPercent;
            association.LastBuyPrice = decimal.Round(basePublic * (1m - item.DiscountPercent / 100m), 6, MidpointRounding.AwayFromZero);
            association.LastTermsAtUtc = now;
            association.LastPurchaseLineId = item.Line.Id;
            association.IsActive = true;
            association.UpdatedAtUtc = now;
        }
        // Catalog base refresh once per product (last line wins).
        foreach (var item in built.Where(x => !x.PublicExact.IsZero)
                     .GroupBy(x => x.Line.CatalogProductId).Select(group => group.Last()))
        {
            var basePublicExact = item.PublicExact.Multiply(ExactRational.FromDecimal(item.Factor));
            var basePublic = ProductPricingCalculator.ToStoredDecimal(basePublicExact);
            // Printed price changed on the invoice: refresh catalog Base +
            // Derived, preserve ManualFixed with a warning.
            var snapshot = await packagingReader.GetApprovedSnapshotAsync(item.Line.CatalogProductId, cancellationToken);
            if (snapshot is null) continue;
            var levels = snapshot.Levels.OrderBy(x => x.LevelOrder).ToList();
            var active = await dbContext.ProductSalePrices
                .Where(x => x.CatalogProductId == item.Line.CatalogProductId && x.Status == SalePriceStatus.Active && x.EffectiveToUtc == null)
                .ToListAsync(cancellationToken);
            var currentBase = active.FirstOrDefault(x => x.UnitDefinitionId == item.BaseUnitDefinitionId && x.PriceKind == SalePriceKind.Base)
                ?? active.FirstOrDefault(x => x.UnitDefinitionId == item.BaseUnitDefinitionId);
            if (currentBase is not null && currentBase.Price == basePublic && currentBase.PriceKind == SalePriceKind.Base) continue;
            var product = await dbContext.CatalogProducts.SingleAsync(x => x.Id == item.Line.CatalogProductId, cancellationToken);
            foreach (var old in active.Where(x => x.UnitDefinitionId == item.BaseUnitDefinitionId))
            {
                old.Status = SalePriceStatus.Retired;
                old.EffectiveToUtc = now;
            }
            var newBasePrice = new ProductSalePrice
            {
                Id = Guid.NewGuid(), CatalogProductId = product.Id, UnitDefinitionId = item.BaseUnitDefinitionId,
                Price = basePublic, PriceKind = SalePriceKind.Base, BaseUnitDefinitionId = null,
                Currency = "EGP", Status = SalePriceStatus.Active, EffectiveFromUtc = now,
                CreatedByUserId = currentUser.UserId, CreatedAtUtc = now, CatalogProduct = product,
                UnitDefinition = await dbContext.UnitDefinitions.SingleAsync(x => x.Id == item.BaseUnitDefinitionId, cancellationToken)
            };
            dbContext.ProductSalePrices.Add(newBasePrice);
            var labelIdentifier = await dbContext.ProductIdentifiers.AsNoTracking()
                .Where(x => x.CatalogProductId == product.Id && x.Kind == "PrintBarcode" && x.ReviewState != "REJECTED" && x.ReviewState != "COLLISION")
                .OrderBy(x => x.RawValue).FirstOrDefaultAsync(cancellationToken);
            dbContext.ProductLabelPrintQueueItems.Add(new ProductLabelPrintQueueItem
            {
                Id = Guid.NewGuid(), CatalogProductId = product.Id, UnitDefinitionId = item.BaseUnitDefinitionId,
                ProductSalePriceId = newBasePrice.Id, PriceTextSnapshot = basePublic.ToString("0.####", CultureInfo.InvariantCulture),
                BarcodeValueSnapshot = labelIdentifier?.RawValue, BarcodeKind = labelIdentifier?.Kind,
                ItemCodeSnapshot = await PharmaCore.Api.Modules.ProductsCatalog.Services.ProductLabelCodes.ResolveItemCodeAsync(dbContext, product, cancellationToken),
                SupplierIdSnapshot = supplierId,
                SupplierCodeSnapshot = (await PharmaCore.Api.Modules.ProductsCatalog.Services.ProductLabelCodes.ResolveSupplierAsync(dbContext, supplierId, cancellationToken)).SupplierCode,
                Quantity = 1,
                Status = ProductLabelQueueStatus.Pending, Source = "Purchase",
                SourceReferenceId = purchaseDocumentId?.ToString() ?? newBasePrice.Id.ToString(),
                CreatedByUserId = currentUser.UserId!.Value, CreatedAtUtc = now,
                ExpiryDateSnapshot = item.Line.ExpiryDate, BatchReferenceSnapshot = item.Line.BatchReference
            });
            foreach (var level in levels.Where(x => x.LevelOrder > 1 && x.Sellable))
            {
                var existing = active.FirstOrDefault(x => x.UnitDefinitionId == level.Unit.Id);
                var factor = decimal.Parse(level.UnitsPerReferenceUnit, CultureInfo.InvariantCulture);
                if (existing is { PriceKind: SalePriceKind.ManualFixed })
                {
                    if (ProductPricingCalculator.ManualFixedWarning(level.Unit.NameAr, existing.Price, basePublic, factor) is { } warning)
                        warnings.Add(warning);
                    continue;
                }
                if (existing is not null) { existing.Status = SalePriceStatus.Retired; existing.EffectiveToUtc = now; }
                dbContext.ProductSalePrices.Add(new ProductSalePrice
                {
                    Id = Guid.NewGuid(), CatalogProductId = product.Id, UnitDefinitionId = level.Unit.Id,
                    Price = ProductPricingCalculator.ToStoredDecimal(ProductPricingCalculator.DerivedUnitPrice(basePublic, factor)),
                    PriceKind = SalePriceKind.Derived, BaseUnitDefinitionId = item.BaseUnitDefinitionId,
                    Currency = "EGP", Status = SalePriceStatus.Active, EffectiveFromUtc = now,
                    CreatedByUserId = currentUser.UserId, CreatedAtUtc = now, CatalogProduct = product,
                    UnitDefinition = await dbContext.UnitDefinitions.SingleAsync(x => x.Id == level.Unit.Id, cancellationToken)
                });
            }
        }
        await dbContext.SaveChangesAsync(cancellationToken);
        return warnings;
    }

    private async Task<Supplier> RequireActiveSupplierAsync(Guid supplierId, CancellationToken cancellationToken)
        => await dbContext.Suppliers.SingleOrDefaultAsync(x => x.Id == supplierId && x.Lifecycle == SupplierLifecycle.Active, cancellationToken)
           ?? throw new ApplicationNotFoundException("المورد غير موجود أو غير نشط. اختر المورد أولًا.");

    private async Task<StoreLocation> ResolveStoreAsync(Guid? storeLocationId, CancellationToken cancellationToken)
    {
        var store = storeLocationId.HasValue
            ? await dbContext.StoreLocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == storeLocationId.Value, cancellationToken)
            : await dbContext.StoreLocations.AsNoTracking()
                .Where(x => x.Lifecycle == StoreLocationLifecycle.Active)
                .OrderByDescending(x => x.IsPrimary).ThenBy(x => x.NameAr).FirstOrDefaultAsync(cancellationToken);
        if (store is null) throw new ApplicationNotFoundException("المخزن غير موجود؛ فعّل مخزنًا أساسيًا أو اختر المخزن.");
        if (store.Lifecycle != StoreLocationLifecycle.Active)
            throw new ApplicationBlockedException("لا يمكن الشراء على مخزن غير نشط.", ["INV-D09"]);
        return store;
    }

    private async Task<FinancialAccount> ResolvePaymentAccountAsync(Guid storeLocationId, Guid? accountId, CancellationToken cancellationToken)
    {
        if (accountId.HasValue)
        {
            return await dbContext.FinancialAccounts.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == accountId.Value && x.StoreLocationId == storeLocationId && x.IsActive, cancellationToken)
                ?? throw Validation("cashDrawerAccountId", "حساب الدفع المختار غير نشط أو لا يخص مخزن الفاتورة.");
        }
        var drawers = await dbContext.FinancialAccounts.AsNoTracking()
            .Where(x => x.StoreLocationId == storeLocationId && x.Type == FinancialAccountType.CashDrawer && x.IsActive)
            .OrderByDescending(x => x.IsDefault).ToListAsync(cancellationToken);
        if (drawers.Count == 0)
            throw Validation("cashDrawerAccountId", "مفيش درج نقدية نشط في المخزن ده؛ اختر حساب الدفع أو فعّل درجًا.");
        if (drawers.Count > 1 && !drawers[0].IsDefault)
            throw Validation("cashDrawerAccountId", "في أكتر من درج نقدية؛ اختر الدرج اللي الدفعة طلعت منه.");
        return drawers[0];
    }

    private void ApplyOwnerHeader(PurchaseDocument document, SavePurchaseRequest request, Guid supplierId, Guid storeLocationId)
    {
        document.SupplierId = supplierId;
        document.StoreLocationId = storeLocationId;
        document.InvoiceNumber = Clean(request.InvoiceNumber) ?? (string.IsNullOrWhiteSpace(document.InvoiceNumber)
            ? $"PUR-{pharmacyCalendar.GetBusinessDate(clock.UtcNow):yyyyMMdd}-{document.Id.ToString("N")[..8].ToUpperInvariant()}"
            : document.InvoiceNumber);
        document.SupplierInvoiceNumber = Clean(request.SupplierInvoiceNumber) ?? document.SupplierInvoiceNumber;
        document.InvoiceDate = request.InvoiceDate ?? pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        document.PaymentMode = NormalizePaymentMode(request.PaymentMode);
        document.Notes = Clean(request.Notes);
        document.UpdatedByUserId = currentUser.UserId;
        document.UpdatedAtUtc = clock.UtcNow;
    }

    private static void ApplyTotals(PurchaseDocument document, IReadOnlyList<BuiltOwnerLine> built, SavePurchaseRequest request)
    {
        document.Subtotal = built.Sum(x => x.Line.LineTotal);
        ValidateDocumentAdjustments(document.Subtotal, request.DiscountTotal, request.ChargesTotal);
        document.DiscountTotal = request.DiscountTotal;
        document.ChargesTotal = request.ChargesTotal;
        document.GrandTotal = document.Subtotal - document.DiscountTotal + document.ChargesTotal;
    }

    private async Task EnsureInvoiceNumberUniqueAsync(PurchaseDocument document, CancellationToken cancellationToken)
    {
        if (await dbContext.PurchaseDocuments.AsNoTracking().AnyAsync(x => x.Id != document.Id
            && x.SupplierId == document.SupplierId && x.StoreLocationId == document.StoreLocationId
            && x.InvoiceNumber == document.InvoiceNumber, cancellationToken))
            throw new ApplicationConflictException($"رقم الفاتورة {document.InvoiceNumber} مستخدم لهذا المورد والمخزن.");
    }

    private async Task<PurchaseResponse> DetailWithBalancesAsync(
        Guid purchaseId, decimal? balanceBefore, decimal? balanceAfter, IReadOnlyList<string> warnings, CancellationToken cancellationToken)
    {
        var item = await dbContext.PurchaseDocuments.AsNoTracking().Include(x => x.Lines)
            .SingleOrDefaultAsync(x => x.Id == purchaseId, cancellationToken)
            ?? throw new ApplicationNotFoundException("فاتورة الشراء غير موجودة.");
        var token = await dbContext.PurchaseDocuments.AsNoTracking().Where(x => x.Id == purchaseId)
            .Select(x => EF.Property<uint>(x, "xmin")).SingleAsync(cancellationToken);
        var detail = await MapPurchaseDetailAsync(item, token, cancellationToken);
        var canView = CanViewSupplierBalance();
        var afterValue = balanceAfter ?? detail.SupplierBalanceAfterValue;
        return detail with
        {
            SupplierBalanceBefore = canView ? Text(balanceBefore) : null,
            SupplierBalanceBeforeValue = canView ? balanceBefore : null,
            SupplierBalanceAfter = canView ? Text(afterValue) : null,
            SupplierBalanceAfterValue = canView ? afterValue : null,
            Warnings = warnings
        };
    }

    private bool CanViewSupplierBalance()
        => currentUser.HasPermission("purchases.financial.view")
           || currentUser.HasPermission("purchases.create")
           || currentUser.HasPermission("purchases.edit")
           || currentUser.HasPermission("purchases.receive");

    private async Task<decimal> SupplierBalanceAsync(Guid supplierId, CancellationToken cancellationToken)
        => await dbContext.SupplierPayables.AsNoTracking()
            .Where(x => x.SupplierId == supplierId).SumAsync(x => x.OutstandingAmount, cancellationToken);

    private static void CheckSupplierLimit(Supplier supplier, decimal balanceBefore, decimal unpaidAmount, decimal balanceAfter)
    {
        if (supplier.MaxPayableLimit.HasValue && balanceAfter > supplier.MaxPayableLimit.Value)
            throw new ApplicationConflictException(
                $"الفاتورة دي هتعدي الحد الأقصى للمورد «{supplier.NameAr}»: عليك له دلوقتي {Money(balanceBefore)} جنيه، والفاتورة هتزود {Money(unpaidAmount)} جنيه آجل، فيبقى عليك {Money(balanceAfter)} جنيه وحدّه الأقصى {Money(supplier.MaxPayableLimit.Value)} جنيه. علّق الفاتورة وارفع حد المورد من ملفه لو عايز تكمل، أو ادفع جزء أكبر.");
    }

    private static (string Mode, decimal PaidAmount) ResolvePayment(string? paymentMode, decimal paidAmount, decimal grandTotal)
    {
        var mode = NormalizePaymentMode(paymentMode);
        if (paidAmount < 0 || decimal.GetBits(paidAmount)[3] >> 16 > 4)
            throw Validation("paidAmount", "قيمة الدفعة لازم تكون صفر أو مبلغ موجب حتى 4 منازل عشرية.");
        switch (mode)
        {
            case "Credit":
                if (paidAmount != 0) throw Validation("paidAmount", "الفاتورة الآجل دفعتها صفر؛ لو دفعت جزء اختر «جزئي» ولو دفعت الكل اختر «كاش».");
                return (mode, 0m);
            case "Cash":
                var paid = paidAmount == 0 ? grandTotal : paidAmount;
                if (paid != grandTotal) throw Validation("paidAmount", $"الفاتورة الكاش بتتدفع كاملة {Money(grandTotal)} جنيه؛ لو دفعت جزء اختر «جزئي».");
                return (mode, paid);
            default:
                if (paidAmount <= 0) throw Validation("paidAmount", "اكتب قيمة الجزء المدفوع، أو اختر «آجل» لو مش هتدفع دلوقتي.");
                if (paidAmount > grandTotal) throw Validation("paidAmount", $"الدفعة أكبر من إجمالي الفاتورة {Money(grandTotal)} جنيه.");
                return paidAmount == grandTotal ? ("Cash", paidAmount) : (mode, paidAmount);
        }
    }

    internal static string NormalizePaymentMode(string? paymentMode)
    {
        var value = Clean(paymentMode);
        if (value is null) return "Credit";
        return value.ToLowerInvariant() switch
        {
            "credit" or "آجل" or "اجل" => "Credit",
            "cash" or "كاش" or "نقدي" => "Cash",
            "partial" or "جزئي" => "Partial",
            _ => throw Validation("paymentMode", "طريقة الدفع لازم تكون آجل أو كاش أو جزئي.")
        };
    }

    private static decimal? ValidateMaxPayableLimit(decimal? limit)
    {
        if (limit.HasValue && (limit.Value < 0 || decimal.GetBits(limit.Value)[3] >> 16 > 4))
            throw Validation("maxPayableLimit", "الحد الأقصى للمورد لازم يكون مبلغًا موجبًا أو يترك فارغًا بلا حد.");
        return limit;
    }

    private static (decimal UnitCost, decimal LineTotal) PriceLegacyLine(CreatePurchaseLineRequest input, ExactRational quantity)
    {
        if (input.PublicPrice.HasValue)
        {
            if (input.PublicPrice.Value <= 0) throw Validation("publicPrice", "سعر الجمهور يجب أن يكون موجبًا.");
            var discount = input.DiscountPercent ?? 0m;
            if (discount is < 0 or > 100) throw Validation("discountPercent", "نسبة الخصم لازم تكون من صفر إلى 100.");
            var net = ProductPricingCalculator.NetUnitCost(ExactRational.FromDecimal(input.PublicPrice.Value), discount);
            var unitCost = decimal.Round((decimal)net.Numerator / (decimal)net.Denominator, 6, MidpointRounding.AwayFromZero);
            return (unitCost, ProductPricingCalculator.LineTotal(quantity, net));
        }
        if (input.DiscountPercent.HasValue)
            throw Validation("publicPrice", "اكتب سعر الجمهور مع نسبة الخصم عشان النظام يحسب سعر الشراء.");
        // Stored unit cost is numeric(20,6): reject finer input instead
        // of letting the database round it silently.
        if (decimal.GetBits(input.UnitCost)[3] >> 16 > 6)
            throw Validation("unitCost", "سعر الشراء يقبل 6 خانات عشرية كحد أقصى؛ اكتبه بدقة أقل أو استخدم سعر الجمهور والخصم.");
        if (!quantity.TryToPostgresDecimal(out var quantityDecimal))
            throw new ApplicationBlockedException("الكمية لا يمكن تمثيلها ككمية تشغيلية بدون تقريب.", ["PUR-D04"]);
        var lineTotal = quantityDecimal * input.UnitCost;
        if (lineTotal < 0) throw Validation("unitCost", "سعر الشراء لا يمكن أن يكون سالبًا.");
        return (input.UnitCost, lineTotal);
    }

    private void CheckConcurrency(PurchaseDocument document, uint? concurrencyToken)
    {
        // Held invoices may be reopened by the next employee, but a stale screen
        // must not silently overwrite a newer edit. The frontend sends the token
        // it loaded; when present it must still match the row version.
        if (!concurrencyToken.HasValue || concurrencyToken.Value == 0) return;
        var current = dbContext.Entry(document).Property<uint>("xmin").CurrentValue;
        if (current != concurrencyToken.Value)
            throw new ApplicationConflictException("الفاتورة المعلقة اتعدلت من مستخدم آخر بعد ما فتحتها. أعد تحميلها وراجع التعديل قبل الحفظ.");
    }

    private static ExactRational ParseQuantityOrZero(string? text)
        => ExactRational.TryParseDecimal(text, out var value) ? value : ExactRational.Zero;
    private static ExactRational PaidQuantity(PurchaseLine line) => ParseQuantityOrZero(line.QuantityText);
    private static ExactRational BonusQuantity(PurchaseLine line) => ParseQuantityOrZero(line.BonusQuantityText);
    private static ExactRational TotalQuantity(PurchaseLine line) => PaidQuantity(line).Add(BonusQuantity(line));
    private static string FormatQuantity(ExactRational value)
        => value.TryToDecimal(out var number)
            ? number.ToString("G29", CultureInfo.InvariantCulture)
            : value.ToString();
    private static string Money(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    private static string? Text(decimal? value) => value?.ToString("0.####", CultureInfo.InvariantCulture);
    // Full stored precision (unit cost can carry 6 places); never the
    // 4-place money display format above.
    private static string ExactText(decimal value) => value.ToString("G29", CultureInfo.InvariantCulture);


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
        => existing.SupplierId == request.SupplierId && existing.StoreLocationId == request.StoreLocationId && existing.InvoiceNumber == request.InvoiceNumber.Trim() && existing.InvoiceDate == request.InvoiceDate && existing.DiscountTotal == request.DiscountTotal && existing.ChargesTotal == request.ChargesTotal && existing.Lines.Count == request.Lines.Count && existing.Lines.OrderBy(x => x.LineNumber).Zip(request.Lines, (stored, incoming) => stored.CatalogProductId == incoming.CatalogProductId && stored.UnitDefinitionId == incoming.UnitDefinitionId && stored.QuantityText == incoming.QuantityText.Trim() && stored.BonusQuantityText == Clean(incoming.BonusQuantityText) && stored.PublicPrice == incoming.PublicPrice && stored.DiscountPercent == (incoming.PublicPrice.HasValue ? incoming.DiscountPercent ?? 0m : incoming.DiscountPercent) && (incoming.PublicPrice.HasValue || stored.UnitCost == incoming.UnitCost) && stored.ExpiryDate == incoming.ExpiryDate && stored.BatchReference == Clean(incoming.BatchReference)).All(x => x);
    private static bool MatchesReceipt(GoodsReceipt existing, CreateReceiptRequest request)
        => existing.Lines.Count == request.Lines.Count && existing.Lines.OrderBy(x => x.PurchaseLineId).Zip(request.Lines.OrderBy(x => x.PurchaseLineId), (stored, incoming) => stored.PurchaseLineId == incoming.PurchaseLineId && stored.StockIdentityId == incoming.StockIdentityId && stored.UnitDefinitionId == incoming.UnitDefinitionId && stored.QuantityText == incoming.QuantityText.Trim() && stored.BonusQuantityText == incoming.BonusQuantityText?.Trim()).All(x => x) && existing.CashDrawerAccountId == request.CashDrawerAccountId && existing.PaymentAmountText == Clean(request.PaymentAmountText);
    private static bool MatchesReturn(PurchaseReturnDocument existing, CreateReturnRequest request, string reason)
        => string.Equals(existing.Reason, reason, StringComparison.Ordinal) && existing.Lines.Count == request.Lines.Count && existing.Lines.OrderBy(x => x.OriginalPurchaseLineId).Zip(request.Lines.OrderBy(x => x.OriginalPurchaseLineId), (stored, incoming) => stored.OriginalPurchaseLineId == incoming.OriginalPurchaseLineId && stored.OriginalReceiptLineId == incoming.OriginalReceiptLineId && stored.StockIdentityId == incoming.StockIdentityId && stored.UnitDefinitionId == incoming.UnitDefinitionId && stored.QuantityText == incoming.QuantityText.Trim()).All(x => x);
    private async Task<PurchaseResponse> MapPurchaseDetailAsync(PurchaseDocument item, uint token, CancellationToken cancellationToken)
    {
        var receiptRows = await dbContext.GoodsReceiptLines.AsNoTracking().Where(x => x.PurchaseLine.PurchaseDocumentId == item.Id && x.GoodsReceipt.Status == GoodsReceiptStatus.Posted).Select(x => new { x.PurchaseLineId, x.QuantityText }).ToListAsync(cancellationToken);
        var returnRows = await dbContext.PurchaseReturnLines.AsNoTracking().Where(x => x.OriginalPurchaseLine.PurchaseDocumentId == item.Id && x.PurchaseReturnDocument.Status == PurchaseReturnStatus.Posted).Select(x => new { x.OriginalPurchaseLineId, x.QuantityText }).ToListAsync(cancellationToken);
        var productRows = await dbContext.CatalogProducts.AsNoTracking().Where(x => item.Lines.Select(l => l.CatalogProductId).Contains(x.Id)).ToDictionaryAsync(x => x.Id, cancellationToken);
        var productNames = productRows.ToDictionary(x => x.Key, x => x.Value.NameAr);
        var unitNames = await dbContext.UnitDefinitions.AsNoTracking().Where(x => item.Lines.Select(l => l.UnitDefinitionId).Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr, cancellationToken);
        var lines = item.Lines.OrderBy(x => x.LineNumber).Select(line =>
        {
            var received = receiptRows.Where(x => x.PurchaseLineId == line.Id).Select(x => ParsePositive(x.QuantityText, "quantityText")).Aggregate(ExactRational.Zero, (sum, value) => sum.Add(value));
            var returned = returnRows.Where(x => x.OriginalPurchaseLineId == line.Id).Select(x => ParsePositive(x.QuantityText, "quantityText")).Aggregate(ExactRational.Zero, (sum, value) => sum.Add(value));
            var ordered = ExactRational.TryParseDecimal(line.QuantityText, out var parsedOrdered) ? parsedOrdered : ExactRational.Zero;
            return MapLine(line, FormatExact(received), FormatExact(ordered.Subtract(received)), FormatExact(received.Subtract(returned)),
                productNames.GetValueOrDefault(line.CatalogProductId), unitNames.GetValueOrDefault(line.UnitDefinitionId),
                productRows.GetValueOrDefault(line.CatalogProductId)?.IsExpiryTracked ?? false);
        }).ToList();
        var receiptCount = await dbContext.GoodsReceipts.AsNoTracking().CountAsync(x => x.PurchaseDocumentId == item.Id, cancellationToken);
        var returnCount = await dbContext.PurchaseReturnDocuments.AsNoTracking().CountAsync(x => x.PurchaseDocumentId == item.Id, cancellationToken);
        var supplier = await dbContext.Suppliers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == item.SupplierId, cancellationToken);
        var balanceAfter = CanViewSupplierBalance() ? await SupplierBalanceAsync(item.SupplierId, cancellationToken) : (decimal?)null;
        return MapPurchase(item, lines, token, item.Lines.Count, receiptCount, returnCount, supplier?.NameAr) with
        {
            SupplierBalanceAfter = Text(balanceAfter),
            SupplierBalanceAfterValue = balanceAfter,
            SupplierMaxPayableLimit = Text(supplier?.MaxPayableLimit),
            SupplierMaxPayableLimitValue = supplier?.MaxPayableLimit
        };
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

    private static SupplierResponse MapSupplier(Supplier x, uint token = 0, int associationCount = 0) => new(x.Id, x.Code, x.NameAr, x.NameEn, x.Phone, x.Address, x.Lifecycle, x.CreatedAtUtc, x.UpdatedAtUtc, token, associationCount, x.Mobile, x.Telephone, x.CompanyCode, x.LegacySourceId, x.LegacyActiveRaw, x.LegacyDeletedRaw, x.LegacyReviewReason, Text(x.MaxPayableLimit), null, Text(x.MaxPayableLimit), x.MaxPayableLimit);
    private static SupplierAssociationResponse MapAssociation(SupplierProductAssociation x, uint token = 0, string? productNameAr = null) => new(x.Id, x.SupplierId, x.CatalogProductId, x.SupplierProductCode, x.LastBuyPrice, x.Notes, x.IsActive, x.UpdatedAtUtc, token, x.LegacySourceId, x.LegacyBuyPriceRaw, x.LegacyTaxPriceRaw, x.LegacySellPriceRaw, x.LegacyDiscount1Raw, x.LegacyDiscount2Raw, x.LegacyDiscount3Raw, x.LegacyReviewReason, x.LastPublicPrice, x.LastDiscountPercent, x.LastTermsAtUtc, x.LastPurchaseLineId, Text(x.LastPublicPrice), Text(x.LastDiscountPercent), productNameAr);
    private static PurchaseLineResponse MapLine(PurchaseLine line, string? received = null, string? outstanding = null, string? returnable = null, string? productNameAr = null, string? unitNameAr = null, bool isExpiryTracked = false)
    {
        decimal? publicLineTotal = null;
        if (line.PublicPrice.HasValue
            && ExactRational.TryParseDecimal(line.QuantityText, out var quantity)
            && ExactRational.TryParseDecimal(string.IsNullOrWhiteSpace(line.BonusQuantityText) ? "0" : line.BonusQuantityText, out var bonus))
            publicLineTotal = ProductPricingCalculator.LineTotal(quantity.Add(bonus), ExactRational.FromDecimal(line.PublicPrice.Value));
        return new PurchaseLineResponse(line.Id, line.LineNumber, line.CatalogProductId, line.UnitDefinitionId, line.QuantityText, line.BonusQuantityText, line.UnitCost, line.LineTotal, line.ExpiryDate, line.BatchReference, line.PackagingDefinitionId, line.PackagingVersionNumber, received, outstanding, returnable, line.PackagingSnapshotJson, Text(line.PublicPrice), Text(line.DiscountPercent), publicLineTotal, productNameAr, unitNameAr, isExpiryTracked, line.PublicPrice, line.DiscountPercent, ExactText(line.UnitCost), ExactText(line.LineTotal));
    }
    private static PurchaseResponse MapPurchase(PurchaseDocument x) => MapPurchase(x, x.Lines.OrderBy(l => l.LineNumber).Select(l => MapLine(l)).ToList(), 0, x.Lines.Count);
    private static PurchaseResponse MapPurchase(PurchaseDocument x, IReadOnlyList<PurchaseLineResponse> lines, uint token, int lineCount, int receiptCount = 0, int returnCount = 0, string? supplierNameAr = null)
    {
        decimal? saleValue = lines.Count > 0 && lines.All(l => l.PublicLineTotal.HasValue) ? lines.Sum(l => l.PublicLineTotal!.Value) : null;
        return new PurchaseResponse(x.Id, x.SupplierId, x.StoreLocationId, x.InvoiceNumber, x.InvoiceDate, x.Status, x.Subtotal, x.DiscountTotal, x.ChargesTotal, x.GrandTotal, x.Notes, lines, x.CreatedAtUtc, x.UpdatedAtUtc, token, receiptCount, returnCount, x.LastPostingError,
            x.SupplierInvoiceNumber, x.PaymentMode, Text(x.PaidAmount)!, null, null, null, saleValue,
            saleValue.HasValue ? saleValue.Value - x.GrandTotal : null, null,
            x.CreatedByUserId, x.UpdatedByUserId, x.HeldByUserId, x.HeldAtUtc, x.PostedByUserId, x.PostedAtUtc,
            supplierNameAr, x.PaidAmount, null, null, null,
            Text(saleValue), saleValue.HasValue ? Text(saleValue.Value - x.GrandTotal) : null);
    }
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
