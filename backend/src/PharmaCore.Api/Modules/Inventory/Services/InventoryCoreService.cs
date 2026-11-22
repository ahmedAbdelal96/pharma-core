using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Inventory.DTOs;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Inventory.Interfaces;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Interfaces;

namespace PharmaCore.Api.Modules.Inventory.Services;

public sealed class InventoryCoreService(
    PharmaCoreDbContext dbContext,
    IProductsCatalogReader productsReader,
    IProductPackagingReader packagingReader,
    ICurrentUserContext currentUser,
    IAuditService auditService,
    IClock clock) : IInventoryCoreService
{
    private static readonly IReadOnlyList<string> OpeningDecisionCodes =
        ["INV-D03", "INV-D04", "INV-D06", "INV-D09", "INV-D12"];

    private static readonly IReadOnlyList<string> PostingDecisionCodes =
        ["INV-D03", "INV-D04", "INV-D06", "INV-D07", "INV-D08", "INV-D09", "INV-D11", "INV-D12"];

    public async Task<PagedResult<StoreLocationResponse>> QueryStoresAsync(QueryStoreLocationsRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.stores.view");
        var page = request.ToPageRequest();
        var query = dbContext.StoreLocations.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(item => item.NameAr.Contains(search) || (item.NameEn != null && item.NameEn.Contains(search)) || (item.Code != null && item.Code.Contains(search)));
        }
        if (request.Lifecycle.HasValue) query = query.Where(item => item.Lifecycle == request.Lifecycle.Value);
        var total = await query.CountAsync(cancellationToken);
        var stores = await query.OrderBy(item => item.NameAr).ThenBy(item => item.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        var tokens = await dbContext.StoreLocations.AsNoTracking().Where(item => stores.Select(store => store.Id).Contains(item.Id)).Select(item => new { item.Id, Token = EF.Property<uint>(item, "xmin") }).ToDictionaryAsync(item => item.Id, item => item.Token, cancellationToken);
        return new PagedResult<StoreLocationResponse>(stores.Select(item => MapStore(item, tokens[item.Id])).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<StoreLocationResponse> CreateStoreDraftAsync(CreateStoreLocationDraftRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.stores.manage");
        var code = Clean(request.Code);
        var name = Clean(request.NameAr);
        if (code is null || name is null) throw Validation("store", "كود واسم المخزن مطلوبان.");
        if (await dbContext.StoreLocations.AnyAsync(item => item.Code == code, cancellationToken)) throw new ApplicationConflictException("كود المخزن مستخدم بالفعل.");
        if (request.LegacySourceSystem is not null || request.LegacySourceTable is not null || request.LegacySourceId is not null)
        {
            if (string.IsNullOrWhiteSpace(request.LegacySourceSystem) || string.IsNullOrWhiteSpace(request.LegacySourceTable) || string.IsNullOrWhiteSpace(request.LegacySourceId))
                throw Validation("legacySource", "هوية المصدر القديم تحتاج النظام والجدول والمعرّف معًا.");
            if (await dbContext.StoreLocations.AnyAsync(item => item.LegacySourceSystem == request.LegacySourceSystem && item.LegacySourceTable == request.LegacySourceTable && item.LegacySourceId == request.LegacySourceId, cancellationToken))
                throw new ApplicationConflictException("هوية المخزن القديمة مستخدمة بالفعل.");
        }
        var now = clock.UtcNow;
        var store = new StoreLocation
        {
            Id = Guid.NewGuid(), Code = code, NameAr = name, NameEn = Clean(request.NameEn), Lifecycle = StoreLocationLifecycle.Draft,
            LegacySourceSystem = Clean(request.LegacySourceSystem), LegacySourceTable = Clean(request.LegacySourceTable), LegacySourceId = Clean(request.LegacySourceId), LegacyActiveRaw = Clean(request.LegacyActiveRaw),
            CreatedByUserId = currentUser.UserId, UpdatedByUserId = currentUser.UserId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        dbContext.StoreLocations.Add(store);
        auditService.Record(new AuditEventData("INVENTORY_STORE_DRAFT_CREATED", "inventory", "store_draft_create", "SUCCESS", ResourceType: "store_location", ResourceId: store.Id.ToString(), After: Evidence(("code", store.Code), ("nameAr", store.NameAr), ("lifecycle", store.Lifecycle.ToString()), ("legacySourceId", store.LegacySourceId))));
        await SaveAsync(cancellationToken);
        return MapStore(store, GetConcurrencyToken(store));
    }

    public async Task<StoreLocationResponse> ActivateStoreAsync(Guid storeId, uint concurrencyToken, CancellationToken cancellationToken = default)
    {
        Require("inventory.stores.manage");
        var store = await dbContext.StoreLocations.SingleOrDefaultAsync(item => item.Id == storeId, cancellationToken) ?? throw new ApplicationNotFoundException("المخزن غير موجود.");
        if (GetConcurrencyToken(store) != concurrencyToken) throw new ApplicationConflictException("بيانات المخزن اتغيرت من مستخدم آخر. أعد تحميل الصفحة.");
        throw new ApplicationBlockedException("لا يمكن تفعيل المخزن قبل اعتماد نطاق الفروع ومعنى سجلات Stores القديمة.", ["INV-D09"]);
    }

    public async Task<PagedResult<StockIdentityResponse>> QueryStockIdentitiesAsync(QueryStockIdentitiesRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.stock.view");
        var page = request.ToPageRequest();
        var query = dbContext.StockIdentities.AsNoTracking().Include(item => item.StoreLocation).Include(item => item.Balance).AsQueryable();
        if (request.ProductId.HasValue) query = query.Where(item => item.CatalogProductId == request.ProductId.Value);
        if (request.StoreLocationId.HasValue) query = query.Where(item => item.StoreLocationId == request.StoreLocationId.Value);
        if (request.BatchIdentityStatus.HasValue) query = query.Where(item => item.BatchIdentityStatus == request.BatchIdentityStatus.Value);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(item => item.StoreLocationId).ThenBy(item => item.CatalogProductId).ThenBy(item => item.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        var tokens = await dbContext.StockIdentities.AsNoTracking().Where(item => items.Select(identity => identity.Id).Contains(item.Id)).Select(item => new { item.Id, Token = EF.Property<uint>(item, "xmin") }).ToDictionaryAsync(item => item.Id, item => item.Token, cancellationToken);
        return new PagedResult<StockIdentityResponse>(items.Select(item => MapIdentity(item, tokens[item.Id])).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<StockIdentityResponse> CreateStockIdentityAsync(CreateStockIdentityRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.reconcile");
        _ = await productsReader.GetAsync(request.CatalogProductId, cancellationToken);
        var store = await dbContext.StoreLocations.SingleOrDefaultAsync(item => item.Id == request.StoreLocationId, cancellationToken) ?? throw new ApplicationNotFoundException("المخزن غير موجود.");
        var unit = await dbContext.UnitDefinitions.AsNoTracking().SingleOrDefaultAsync(item => item.Id == request.UnitDefinitionId, cancellationToken) ?? throw new ApplicationNotFoundException("وحدة المخزون غير موجودة.");
        if (unit.Lifecycle != UnitDefinitionLifecycle.Active) throw Validation("unitDefinitionId", "لا يمكن استخدام وحدة موقوفة في هوية مخزون.");
        var requestedProvenance = Clean(request.Provenance)?.ToUpperInvariant() ?? "MODERN";
        if (requestedProvenance is not ("MODERN" or "LEGACY")) throw Validation("provenance", "مصدر هوية المخزون يجب أن يكون MODERN أو LEGACY.");
        var approvedPackaging = await packagingReader.GetApprovedSnapshotAsync(request.CatalogProductId, cancellationToken);
        if (requestedProvenance == "MODERN" && (approvedPackaging is null || approvedPackaging.Levels.All(level => level.Unit.Id != request.UnitDefinitionId)))
            throw Validation("unitDefinitionId", "وحدة هوية المخزون يجب أن تكون ضمن تعريف العبوة المعتمد للصنف.");
        if (requestedProvenance == "LEGACY" && (string.IsNullOrWhiteSpace(request.LegacySourceSystem) || string.IsNullOrWhiteSpace(request.LegacySourceTable) || string.IsNullOrWhiteSpace(request.LegacySourceId)))
            throw Validation("legacySource", "هوية Legacy تحتاج النظام والجدول ومعرّف المصدر معًا.");
        var sourceIdentityKey = requestedProvenance == "LEGACY"
            ? BuildSourceIdentityKey(request.LegacySourceSystem!, request.LegacySourceTable!, request.LegacySourceId!)
            : null;
        var batchReference = Clean(request.BatchReference);
        if (request.BatchIdentityStatus == BatchIdentityStatus.Verified && batchReference is null) throw Validation("batchReference", "هوية التشغيلة المعتمدة تحتاج رقم تشغيلة.");
        if (request.BatchIdentityStatus != BatchIdentityStatus.Verified && batchReference is not null) throw Validation("batchReference", "لا يمكن حفظ رقم تشغيلة قبل إثبات حالة التشغيلة.");
        var key = BuildIdentityKey(request.CatalogProductId, request.StoreLocationId, request.UnitDefinitionId, request.ExpiryDate, request.BatchIdentityStatus, batchReference);
        if (requestedProvenance == "MODERN" && await dbContext.StockIdentities.AnyAsync(item => item.Provenance == "MODERN" && item.StockIdentityKey == key, cancellationToken))
            throw new ApplicationConflictException("هوية المخزون موجودة بالفعل لنفس المنتج والمخزن والوحدة والأبعاد المثبتة.");
        if (sourceIdentityKey is not null && await dbContext.StockIdentities.AnyAsync(item => item.Provenance == "LEGACY_EVIDENCE" && item.SourceIdentityKey == sourceIdentityKey, cancellationToken))
            throw new ApplicationConflictException("صف المصدر القديم مستخدم بالفعل؛ لا يمكن إنشاء هوية Legacy مكررة.");
        var now = clock.UtcNow;
        var identity = new StockIdentity
        {
            Id = Guid.NewGuid(), CatalogProductId = request.CatalogProductId, StoreLocationId = request.StoreLocationId, UnitDefinitionId = request.UnitDefinitionId,
            ExpiryDate = request.ExpiryDate, BatchIdentityStatus = request.BatchIdentityStatus, BatchReference = batchReference, LegacyCounterId = request.LegacyCounterId,
            StockIdentityKey = key, SourceIdentityKey = sourceIdentityKey, Provenance = requestedProvenance == "LEGACY" ? "LEGACY_EVIDENCE" : "MODERN", LegacySourceSystem = Clean(request.LegacySourceSystem), LegacySourceTable = Clean(request.LegacySourceTable), LegacySourceId = Clean(request.LegacySourceId),
            CreatedByUserId = currentUser.UserId, UpdatedByUserId = currentUser.UserId, CreatedAtUtc = now, UpdatedAtUtc = now, StoreLocation = store
        };
        dbContext.StockIdentities.Add(identity);
        auditService.Record(new AuditEventData("INVENTORY_STOCK_IDENTITY_CREATED", "inventory", "stock_identity_create", "SUCCESS", ResourceType: "stock_identity", ResourceId: identity.Id.ToString(), StoreScopeId: null, After: Evidence(("productId", identity.CatalogProductId), ("storeLocationId", identity.StoreLocationId), ("unitDefinitionId", identity.UnitDefinitionId), ("expiryDate", identity.ExpiryDate), ("batchIdentityStatus", identity.BatchIdentityStatus.ToString()), ("legacyCounterId", identity.LegacyCounterId))));
        await SaveAsync(cancellationToken);
        return MapIdentity(identity, GetConcurrencyToken(identity));
    }

    public async Task<PagedResult<OpeningBaselineResponse>> QueryOpeningBaselinesAsync(QueryOpeningBaselinesRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.reconcile");
        var page = request.ToPageRequest();
        var query = dbContext.OpeningStockBaselines.AsNoTracking().AsQueryable();
        if (request.StockIdentityId.HasValue) query = query.Where(item => item.StockIdentityId == request.StockIdentityId.Value);
        if (request.Status.HasValue) query = query.Where(item => item.Status == request.Status.Value);
        if (request.ReconciliationStatus.HasValue) query = query.Where(item => item.ReconciliationStatus == request.ReconciliationStatus.Value);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(item => item.CreatedAtUtc).ThenByDescending(item => item.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        var tokens = await dbContext.OpeningStockBaselines.AsNoTracking().Where(item => items.Select(baseline => baseline.Id).Contains(item.Id)).Select(item => new { item.Id, Token = EF.Property<uint>(item, "xmin") }).ToDictionaryAsync(item => item.Id, item => item.Token, cancellationToken);
        return new PagedResult<OpeningBaselineResponse>(items.Select(item => MapBaseline(item, tokens[item.Id])).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<OpeningBaselineResponse> CreateOpeningBaselineAsync(CreateOpeningBaselineRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.opening.prepare");
        var identity = await dbContext.StockIdentities.AsNoTracking()
            .Where(item => item.Id == request.StockIdentityId)
            .Select(item => new { item.Id, item.UnitDefinitionId })
            .SingleOrDefaultAsync(cancellationToken) ?? throw new ApplicationNotFoundException("هوية المخزون غير موجودة.");
        var rawQuantityText = Clean(request.RawQuantityText) ?? throw Validation("rawQuantityText", "الكمية مطلوبة كنص عشري.");
        var mappingVersion = Clean(request.MappingVersion) ?? throw Validation("mappingVersion", "إصدار التعيين مطلوب.");
        var idempotencyKey = Clean(request.IdempotencyKey) ?? throw Validation("idempotencyKey", "مفتاح إعادة المحاولة مطلوب.");
        var existingRow = await dbContext.OpeningStockBaselines.AsNoTracking()
            .Where(item => item.IdempotencyKey == idempotencyKey)
            .Select(item => new
            {
                item.Id, item.StockIdentityId, item.UnitDefinitionId, item.SourceType, item.Status, item.ReconciliationStatus,
                item.RawQuantityText, item.NormalizedQuantity, item.SourceSystem, item.SourceTable, item.SourceRecordId,
                item.SourceSnapshotReference, item.SourceSnapshotAtUtc, item.MappingVersion, item.IdempotencyKey,
                item.DecisionCodes, item.Reason, item.CreatedAtUtc, item.UpdatedAtUtc, item.ApprovedAtUtc
            })
            .SingleOrDefaultAsync(cancellationToken);
        var existing = existingRow is null ? null : new OpeningBaselineLookup(
            existingRow.Id, existingRow.StockIdentityId, existingRow.UnitDefinitionId, existingRow.SourceType, existingRow.Status, existingRow.ReconciliationStatus,
            existingRow.RawQuantityText, existingRow.NormalizedQuantity, existingRow.SourceSystem, existingRow.SourceTable, existingRow.SourceRecordId,
            existingRow.SourceSnapshotReference, existingRow.SourceSnapshotAtUtc, existingRow.MappingVersion, existingRow.IdempotencyKey,
            existingRow.DecisionCodes, existingRow.Reason, existingRow.CreatedAtUtc, existingRow.UpdatedAtUtc, existingRow.ApprovedAtUtc);
        if (existing is not null)
        {
            var existingTokenValue = await dbContext.Database.SqlQueryRaw<long>(
                "SELECT xmin::text::bigint AS \"Value\" FROM opening_stock_baselines WHERE id = {0}", existing.Id)
                .SingleAsync(cancellationToken);
            var existingToken = checked((uint)existingTokenValue);
            if (MatchesOpeningRequest(existing, request, rawQuantityText, mappingVersion, idempotencyKey)) return MapBaseline(existing, existingToken);
            throw new ApplicationConflictException("مفتاح إعادة المحاولة مستخدم بطلب مختلف.");
        }
        if (!TryParseDecimal(rawQuantityText, out var quantity)) throw Validation("rawQuantityText", "الكمية يجب أن تكون رقمًا عشريًا نصيًا صحيحًا بدون فقد دقة.");
        var unitId = request.UnitDefinitionId;
        if (unitId != identity.UnitDefinitionId) throw Validation("unitDefinitionId", "وحدة الرصيد لا تطابق وحدة هوية المخزون.");
        if (request.SourceType == OpeningSourceType.LegacySnapshot && (string.IsNullOrWhiteSpace(request.SourceSystem) || string.IsNullOrWhiteSpace(request.SourceTable) || string.IsNullOrWhiteSpace(request.SourceRecordId)))
            throw Validation("source", "لقطة Legacy تحتاج النظام والجدول ومعرّف المصدر.");
        var now = clock.UtcNow;
        var baseline = new OpeningStockBaseline
        {
            Id = Guid.NewGuid(), StockIdentityId = identity.Id, UnitDefinitionId = unitId, SourceType = request.SourceType, Status = OpeningBaselineStatus.Draft,
            ReconciliationStatus = ReconciliationStatus.Pending, RawQuantityText = rawQuantityText, NormalizedQuantity = quantity,
            SourceSystem = Clean(request.SourceSystem), SourceTable = Clean(request.SourceTable), SourceRecordId = Clean(request.SourceRecordId), SourceSnapshotReference = Clean(request.SourceSnapshotReference), SourceSnapshotAtUtc = request.SourceSnapshotAtUtc,
            MappingVersion = mappingVersion, IdempotencyKey = idempotencyKey, DecisionCodes = string.Join(',', OpeningDecisionCodes), Reason = Clean(request.Reason), CreatedByUserId = currentUser.UserId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        dbContext.OpeningStockBaselines.Add(baseline);
        auditService.Record(new AuditEventData("INVENTORY_OPENING_BASELINE_DRAFT_CREATED", "inventory", "opening_baseline_create", "SUCCESS", ResourceType: "opening_stock_baseline", ResourceId: baseline.Id.ToString(), Reason: baseline.Reason, SourceReference: baseline.SourceSnapshotReference, After: Evidence(("stockIdentityId", baseline.StockIdentityId), ("rawQuantityText", baseline.RawQuantityText), ("sourceType", baseline.SourceType.ToString()), ("mappingVersion", baseline.MappingVersion), ("status", baseline.Status.ToString()), ("decisionCodes", OpeningDecisionCodes))));
        try
        {
            await SaveAsync(cancellationToken);
        }
        catch (ApplicationConflictException)
        {
            DiscardPendingInsertState();
            throw new ApplicationConflictException("تم حفظ طلب مطابق بالتزامن؛ أعد قراءة رصيد البداية باستخدام مفتاح إعادة المحاولة.");
        }
        return MapBaseline(baseline, GetConcurrencyToken(baseline));
    }

    public async Task<OpeningBaselineResponse> ApproveOpeningBaselineAsync(Guid baselineId, uint concurrencyToken, string reason, CancellationToken cancellationToken = default)
    {
        Require("inventory.opening.approve");
        var baseline = await dbContext.OpeningStockBaselines.SingleOrDefaultAsync(item => item.Id == baselineId, cancellationToken) ?? throw new ApplicationNotFoundException("رصيد البداية غير موجود.");
        if (GetConcurrencyToken(baseline) != concurrencyToken) throw new ApplicationConflictException("رصيد البداية اتغير من مستخدم آخر. أعد تحميله.");
        if (string.IsNullOrWhiteSpace(reason)) throw Validation("reason", "سبب اعتماد رصيد البداية مطلوب.");
        throw new ApplicationBlockedException("اعتماد رصيد البداية محجوب حتى اعتماد سياسة مصدر الرصيد والوحدة والدقة والـcutover.", OpeningDecisionCodes);
    }

    public async Task<PagedResult<StockMovementResponse>> QueryMovementsAsync(QueryStockMovementsRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.history.view");
        var page = request.ToPageRequest();
        var query = dbContext.StockMovements.AsNoTracking();
        if (request.StockIdentityId.HasValue) query = query.Where(item => item.StockIdentityId == request.StockIdentityId.Value);
        if (request.StoreLocationId.HasValue) query = query.Where(item => item.StoreLocationId == request.StoreLocationId.Value);
        if (request.MovementType.HasValue) query = query.Where(item => item.MovementType == request.MovementType.Value);
        if (request.State.HasValue) query = query.Where(item => item.State == request.State.Value);
        if (request.FromUtc.HasValue) query = query.Where(item => item.EffectiveAtUtc >= request.FromUtc.Value);
        if (request.ToUtc.HasValue) query = query.Where(item => item.EffectiveAtUtc < request.ToUtc.Value);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(item => item.EffectiveAtUtc).ThenByDescending(item => item.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<StockMovementResponse>(items.Select(MapMovement).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<StockMovementResponse> PostMovementAsync(PostStockMovementRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.stock.adjust");
        if (!TryParseDecimal(request.QuantityText, out var quantity) || quantity == 0m) throw Validation("quantityText", "كمية الحركة يجب أن تكون رقمًا عشريًا نصيًا غير صفري.");
        if (string.IsNullOrWhiteSpace(request.SourceModule) || string.IsNullOrWhiteSpace(request.SourceDocumentId) || string.IsNullOrWhiteSpace(request.IdempotencyKey)) throw Validation("source", "مصدر الحركة ومفتاح إعادة المحاولة مطلوبان.");
        _ = await dbContext.StockIdentities.AsNoTracking().SingleOrDefaultAsync(item => item.Id == request.StockIdentityId, cancellationToken) ?? throw new ApplicationNotFoundException("هوية المخزون غير موجودة.");
        throw new ApplicationBlockedException("ترحيل حركة المخزون محجوب حتى اعتماد سياسة الكمية والوحدة والـbatch/expiry ونطاق المخزن والـcutover.", PostingDecisionCodes);
    }

    public async Task<PagedResult<StockCountSessionResponse>> QueryCountSessionsAsync(QueryStockCountSessionsRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.count.view");
        var page = request.ToPageRequest();
        var query = dbContext.StockCountSessions.AsNoTracking().AsQueryable();
        if (request.StoreLocationId.HasValue) query = query.Where(item => item.StoreLocationId == request.StoreLocationId.Value);
        if (request.Status.HasValue) query = query.Where(item => item.Status == request.Status.Value);
        var total = await query.CountAsync(cancellationToken);
        var sessions = await query.OrderByDescending(item => item.CreatedAtUtc).ThenByDescending(item => item.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        var sessionIds = sessions.Select(item => item.Id).ToArray();
        var lineCounts = await dbContext.StockCountLines.AsNoTracking().Where(item => sessionIds.Contains(item.StockCountSessionId)).GroupBy(item => item.StockCountSessionId).Select(group => new { SessionId = group.Key, Count = group.Count() }).ToDictionaryAsync(item => item.SessionId, item => item.Count, cancellationToken);
        var tokens = await dbContext.StockCountSessions.AsNoTracking().Where(item => sessionIds.Contains(item.Id)).Select(item => new { item.Id, Token = EF.Property<uint>(item, "xmin") }).ToDictionaryAsync(item => item.Id, item => item.Token, cancellationToken);
        var linePageSize = new PageRequest(request.LinePage, request.LinePageSize).PageSize;
        var responses = sessions.Select(item => MapCount(item, [], lineCounts.GetValueOrDefault(item.Id), request.LinePage, linePageSize, tokens[item.Id])).ToList();
        return new PagedResult<StockCountSessionResponse>(responses, page.Page, page.PageSize, total);
    }

    public async Task<StockCountSessionResponse> GetCountSessionAsync(Guid sessionId, QueryStockCountLinesRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.count.view");
        var session = await dbContext.StockCountSessions.AsNoTracking().SingleOrDefaultAsync(item => item.Id == sessionId, cancellationToken)
            ?? throw new ApplicationNotFoundException("جلسة الجرد غير موجودة.");
        var page = request.ToPageRequest();
        var linesQuery = dbContext.StockCountLines.AsNoTracking().Where(item => item.StockCountSessionId == sessionId);
        var totalLines = await linesQuery.CountAsync(cancellationToken);
        var lines = await linesQuery.OrderBy(item => item.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        var token = (await dbContext.StockCountSessions.AsNoTracking()
            .Where(item => item.Id == sessionId)
            .Select(item => new { item.Id, Token = EF.Property<uint>(item, "xmin") })
            .SingleAsync(cancellationToken)).Token;
        return MapCount(session, lines, totalLines, page.Page, page.PageSize, token);
    }

    public async Task<StockCountSessionResponse> CreateCountSessionAsync(CreateStockCountSessionRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.count.perform");
        _ = await dbContext.StoreLocations.AsNoTracking().SingleOrDefaultAsync(item => item.Id == request.StoreLocationId, cancellationToken) ?? throw new ApplicationNotFoundException("المخزن غير موجود.");
        var now = clock.UtcNow;
        var session = new StockCountSession { Id = Guid.NewGuid(), StoreLocationId = request.StoreLocationId, Status = StockCountSessionStatus.Draft, ScopeReference = Clean(request.ScopeReference), ExpectedAsOfUtc = request.ExpectedAsOfUtc, Reason = Clean(request.Reason), CreatedByUserId = currentUser.UserId, CreatedAtUtc = now, UpdatedAtUtc = now };
        dbContext.StockCountSessions.Add(session);
        auditService.Record(new AuditEventData("INVENTORY_COUNT_SESSION_CREATED", "inventory", "count_session_create", "SUCCESS", ResourceType: "stock_count_session", ResourceId: session.Id.ToString(), Reason: session.Reason, After: Evidence(("storeLocationId", session.StoreLocationId), ("status", session.Status.ToString()), ("scopeReference", session.ScopeReference))));
        await SaveAsync(cancellationToken);
        return MapCount(session, [], 0, 1, 25, GetConcurrencyToken(session));
    }

    public async Task<StockCountSessionResponse> AddCountLineAsync(Guid sessionId, AddStockCountLineRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.count.perform");
        if (!TryParseDecimal(request.CountedQuantityText, out var countedQuantity)) throw Validation("countedQuantityText", "الكمية المعدودة يجب أن تكون رقمًا عشريًا نصيًا صحيحًا.");
        var session = await dbContext.StockCountSessions.SingleOrDefaultAsync(item => item.Id == sessionId, cancellationToken) ?? throw new ApplicationNotFoundException("جلسة الجرد غير موجودة.");
        if (session.Status is not (StockCountSessionStatus.Draft or StockCountSessionStatus.InProgress)) throw new ApplicationConflictException("لا يمكن تعديل جلسة جرد بعد دخولها مرحلة المراجعة.");
        var identity = await dbContext.StockIdentities.Include(item => item.Balance).SingleOrDefaultAsync(item => item.Id == request.StockIdentityId, cancellationToken) ?? throw new ApplicationNotFoundException("هوية المخزون غير موجودة.");
        if (identity.StoreLocationId != session.StoreLocationId) throw Validation("stockIdentityId", "هوية المخزون لا تتبع مخزن جلسة الجرد.");
        var line = await dbContext.StockCountLines.SingleOrDefaultAsync(item => item.StockCountSessionId == session.Id && item.StockIdentityId == identity.Id, cancellationToken);
        if (line is null)
        {
            line = new StockCountLine { Id = Guid.NewGuid(), StockCountSessionId = session.Id, StockIdentityId = identity.Id, CountedQuantityText = request.CountedQuantityText.Trim(), CountedQuantity = countedQuantity, ExpectedQuantity = identity.Balance?.Quantity, VarianceQuantity = identity.Balance is null ? null : countedQuantity - identity.Balance.Quantity, ReviewState = "PENDING_REVIEW", CreatedAtUtc = clock.UtcNow, UpdatedAtUtc = clock.UtcNow };
            dbContext.StockCountLines.Add(line);
        }
        else
        {
            line.CountedQuantityText = request.CountedQuantityText.Trim(); line.CountedQuantity = countedQuantity; line.VarianceQuantity = line.ExpectedQuantity.HasValue ? countedQuantity - line.ExpectedQuantity.Value : null; line.UpdatedAtUtc = clock.UtcNow;
        }
        session.Status = StockCountSessionStatus.InProgress; session.UpdatedAtUtc = clock.UtcNow;
        auditService.Record(new AuditEventData("INVENTORY_COUNT_LINE_RECORDED", "inventory", "count_line_record", "SUCCESS", ResourceType: "stock_count_line", ResourceId: line.Id.ToString(), Reason: session.Reason, After: Evidence(("sessionId", session.Id), ("stockIdentityId", line.StockIdentityId), ("countedQuantityText", line.CountedQuantityText), ("expectedQuantity", line.ExpectedQuantity), ("varianceQuantity", line.VarianceQuantity))));
        await SaveAsync(cancellationToken);
        var linePage = new PageRequest(1, 25);
        var totalLines = await dbContext.StockCountLines.AsNoTracking().CountAsync(item => item.StockCountSessionId == session.Id, cancellationToken);
        var lines = await dbContext.StockCountLines.AsNoTracking().Where(item => item.StockCountSessionId == session.Id).OrderBy(item => item.Id).Take(linePage.PageSize).ToListAsync(cancellationToken);
        return MapCount(session, lines, totalLines, linePage.Page, linePage.PageSize, GetConcurrencyToken(session));
    }

    public async Task<StockCountSessionResponse> ApproveCountSessionAsync(Guid sessionId, uint concurrencyToken, string reason, CancellationToken cancellationToken = default)
    {
        Require("inventory.reconcile");
        var session = await dbContext.StockCountSessions.SingleOrDefaultAsync(item => item.Id == sessionId, cancellationToken) ?? throw new ApplicationNotFoundException("جلسة الجرد غير موجودة.");
        if (GetConcurrencyToken(session) != concurrencyToken) throw new ApplicationConflictException("جلسة الجرد اتغيرت من مستخدم آخر. أعد تحميلها.");
        if (string.IsNullOrWhiteSpace(reason)) throw Validation("reason", "سبب مراجعة جلسة الجرد مطلوب.");
        throw new ApplicationBlockedException("اعتماد فروق الجرد محجوب حتى اعتماد سياسة الدقة والسالب والـbatch/expiry.", ["INV-D04", "INV-D07", "INV-D08"]);
    }

    public async Task<InventoryReconciliationResponse> GetReconciliationAsync(CancellationToken cancellationToken = default)
    {
        Require("inventory.reconcile");
        var draft = await dbContext.OpeningStockBaselines.CountAsync(item => item.Status == OpeningBaselineStatus.Draft, cancellationToken);
        var blocked = await dbContext.OpeningStockBaselines.CountAsync(item => item.Status == OpeningBaselineStatus.Blocked, cancellationToken);
        var approved = await dbContext.OpeningStockBaselines.CountAsync(item => item.Status == OpeningBaselineStatus.Approved || item.Status == OpeningBaselineStatus.Activated, cancellationToken);
        var posted = await dbContext.StockMovements.CountAsync(item => item.State == StockMovementState.Posted, cancellationToken);
        var counts = await dbContext.StockCountSessions.CountAsync(item => item.Status == StockCountSessionStatus.Draft || item.Status == StockCountSessionStatus.InProgress || item.Status == StockCountSessionStatus.Review, cancellationToken);
        return new InventoryReconciliationResponse(draft, blocked, approved, posted, counts, PostingDecisionCodes, "BLOCKED_PENDING_APPROVAL", "الترحيل التشغيلي متوقف حتى اعتماد قرارات Inventory المفتوحة؛ الأدلة والمسودات محفوظة بدون تغيير الرصيد.");
    }

    private static StoreLocationResponse MapStore(StoreLocation item, uint concurrencyToken) => new(item.Id, item.Code ?? string.Empty, item.NameAr, item.NameEn, item.Lifecycle, item.LegacySourceSystem, item.LegacySourceTable, item.LegacySourceId, item.LegacyActiveRaw, item.CreatedAtUtc, item.UpdatedAtUtc, concurrencyToken);

    private static StockIdentityResponse MapIdentity(StockIdentity item, uint concurrencyToken)
    {
        var status = item.Provenance == "LEGACY_EVIDENCE"
            ? InventoryStockStatus.UnresolvedUnit
            : item.Balance?.Status ?? (item.StoreLocation.Lifecycle == StoreLocationLifecycle.Active ? InventoryStockStatus.NotEstablished : InventoryStockStatus.UnresolvedStore);
        return new StockIdentityResponse(item.Id, item.CatalogProductId, item.StoreLocationId, item.UnitDefinitionId, item.ExpiryDate, item.BatchIdentityStatus, item.BatchReference, item.LegacyCounterId, item.Provenance, item.SourceIdentityKey, item.LegacySourceSystem, item.LegacySourceTable, item.LegacySourceId, status, item.Balance is null ? null : FormatDecimal(item.Balance.Quantity), item.Balance?.EvidenceSource ?? "NO_APPROVED_OPENING_BALANCE", item.Balance?.AsOfUtc, concurrencyToken);
    }

    private static OpeningBaselineResponse MapBaseline(OpeningStockBaseline item, uint concurrencyToken) => MapBaselineResponse(item, concurrencyToken);

    private static OpeningBaselineResponse MapBaseline(OpeningBaselineLookup item, uint concurrencyToken)
        => new(item.Id, item.StockIdentityId, item.UnitDefinitionId, item.SourceType, item.Status, item.ReconciliationStatus, item.RawQuantityText, item.NormalizedQuantity.HasValue ? FormatDecimal(item.NormalizedQuantity.Value) : null, item.SourceSystem, item.SourceTable, item.SourceRecordId, item.SourceSnapshotReference, item.SourceSnapshotAtUtc, item.MappingVersion, item.IdempotencyKey, SplitCodes(item.DecisionCodes), item.Reason, item.CreatedAtUtc, item.UpdatedAtUtc, item.ApprovedAtUtc, concurrencyToken);

    private static OpeningBaselineResponse MapBaselineResponse(OpeningStockBaseline item, uint concurrencyToken) => new(item.Id, item.StockIdentityId, item.UnitDefinitionId, item.SourceType, item.Status, item.ReconciliationStatus, item.RawQuantityText, item.NormalizedQuantity.HasValue ? FormatDecimal(item.NormalizedQuantity.Value) : null, item.SourceSystem, item.SourceTable, item.SourceRecordId, item.SourceSnapshotReference, item.SourceSnapshotAtUtc, item.MappingVersion, item.IdempotencyKey, SplitCodes(item.DecisionCodes), item.Reason, item.CreatedAtUtc, item.UpdatedAtUtc, item.ApprovedAtUtc, concurrencyToken);

    private static StockMovementResponse MapMovement(StockMovement item) => new(item.Id, item.StockIdentityId, item.CatalogProductId, item.StoreLocationId, item.UnitDefinitionId, FormatDecimal(item.Quantity), item.MovementType, item.State, item.SourceModule, item.SourceDocumentId, item.SourceLineId, item.PostingVersion, item.IdempotencyKey, item.Reason, item.CorrelationId, item.EffectiveAtUtc, item.CreatedAtUtc, item.PostedAtUtc);

    private static StockCountSessionResponse MapCount(StockCountSession item, IReadOnlyList<StockCountLine> lines, int lineCount, int linePage, int linePageSize, uint concurrencyToken)
        => new(item.Id, item.StoreLocationId, item.Status, item.ScopeReference, item.ExpectedAsOfUtc, item.Reason, lines.OrderBy(line => line.Id).Select(line => new StockCountLineResponse(line.Id, line.StockIdentityId, line.CountedQuantityText, line.CountedQuantity.HasValue ? FormatDecimal(line.CountedQuantity.Value) : null, line.ExpectedQuantity.HasValue ? FormatDecimal(line.ExpectedQuantity.Value) : null, line.VarianceQuantity.HasValue ? FormatDecimal(line.VarianceQuantity.Value) : null, line.ReviewState)).ToList(), item.CreatedAtUtc, item.UpdatedAtUtc, concurrencyToken, lineCount, linePage, linePageSize, linePageSize == 0 ? 0 : (int)Math.Ceiling(lineCount / (double)linePageSize));

    private void Require(string permission)
    {
        if (!currentUser.HasPermission(permission)) throw new ApplicationForbiddenException("لا تملك الصلاحية المطلوبة لإدارة مخزون الصيدلية.");
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try { await dbContext.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ApplicationConflictException("السجل اتغير من مستخدم آخر. أعد تحميل البيانات وحاول مرة أخرى."); }
        catch (DbUpdateException exception) when (FindPostgresException(exception) is { } postgres && IsConcurrencyOrUniqueFailure(postgres)) { throw new ApplicationConflictException("يوجد سجل مخزون مطابق بالفعل أو حدث تعارض متزامن."); }
        catch (InvalidOperationException exception) when (FindPostgresException(exception) is { } postgres && IsConcurrencyOrUniqueFailure(postgres)) { throw new ApplicationConflictException("يوجد سجل مخزون مطابق بالفعل أو حدث تعارض متزامن."); }
    }

    private void DiscardPendingInsertState()
    {
        dbContext.ChangeTracker.Clear();
    }

    private static ApplicationValidationException Validation(string field, string message) => new(new Dictionary<string, string[]> { [field] = [message] });

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string BuildIdentityKey(Guid productId, Guid storeId, Guid unitId, DateOnly? expiry, BatchIdentityStatus batchStatus, string? batchReference)
        => $"{productId:N}|{storeId:N}|{unitId:N}|{(expiry?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "NULL")}|{batchStatus}|{batchReference ?? "NULL"}";

    private static string BuildSourceIdentityKey(string sourceSystem, string sourceTable, string sourceRecordId)
        => $"{sourceSystem.Trim()}|{sourceTable.Trim()}|{sourceRecordId.Trim()}";

    private static bool TryParseDecimal(string? text, out decimal value)
        => decimal.TryParse(text?.Trim(), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out value);

    private static string FormatDecimal(decimal value) => value.ToString("G29", CultureInfo.InvariantCulture);

    private static bool IsConcurrencyOrUniqueFailure(PostgresException exception)
        => exception.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.UniqueViolation;

    private static PostgresException? FindPostgresException(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres) return postgres;
        }

        return null;
    }

    private static bool MatchesOpeningRequest(OpeningBaselineLookup existing, CreateOpeningBaselineRequest request, string rawQuantityText, string mappingVersion, string idempotencyKey)
        => existing.IdempotencyKey == idempotencyKey
            && existing.StockIdentityId == request.StockIdentityId
            && existing.UnitDefinitionId == request.UnitDefinitionId
            && existing.SourceType == request.SourceType
            && existing.RawQuantityText == rawQuantityText
            && existing.MappingVersion == mappingVersion
            && existing.SourceSystem == Clean(request.SourceSystem)
            && existing.SourceTable == Clean(request.SourceTable)
            && existing.SourceRecordId == Clean(request.SourceRecordId)
            && existing.SourceSnapshotReference == Clean(request.SourceSnapshotReference)
            && existing.SourceSnapshotAtUtc == request.SourceSnapshotAtUtc
            && existing.Reason == Clean(request.Reason);

    private static IReadOnlyList<string> SplitCodes(string? value) => string.IsNullOrWhiteSpace(value) ? [] : value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static AuditEvidence Evidence(params (string Name, object? Value)[] fields) => AuditEvidence.Fields(fields);

    private uint GetConcurrencyToken<TEntity>(TEntity entity) where TEntity : class => dbContext.Entry(entity).Property<uint>("xmin").CurrentValue;

    private sealed record OpeningBaselineLookup(
        Guid Id,
        Guid StockIdentityId,
        Guid UnitDefinitionId,
        OpeningSourceType SourceType,
        OpeningBaselineStatus Status,
        ReconciliationStatus ReconciliationStatus,
        string RawQuantityText,
        decimal? NormalizedQuantity,
        string? SourceSystem,
        string? SourceTable,
        string? SourceRecordId,
        string? SourceSnapshotReference,
        DateTimeOffset? SourceSnapshotAtUtc,
        string MappingVersion,
        string IdempotencyKey,
        string? DecisionCodes,
        string? Reason,
        DateTimeOffset CreatedAtUtc,
        DateTimeOffset UpdatedAtUtc,
        DateTimeOffset? ApprovedAtUtc);
}
