using System.Data;
using System.Globalization;
using System.Numerics;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Interfaces;

namespace PharmaCore.Api.Modules.ProductsCatalog.Services;

public sealed class ProductPackagingService(
    PharmaCoreDbContext dbContext,
    IAuditService auditService,
    ICurrentUserContext currentUser,
    IClock clock) : IProductPackagingService, IProductPackagingReader
{
    public async Task<PagedResult<UnitDefinitionResponse>> QueryUnitsAsync(QueryUnitDefinitionsRequest request, CancellationToken cancellationToken = default)
    {
        var query = dbContext.UnitDefinitions.AsNoTracking();
        var search = Clean(request.Search);
        if (search is not null) query = query.Where(item => EF.Functions.ILike(item.NameAr, $"%{search}%") || (item.NameEn != null && EF.Functions.ILike(item.NameEn, $"%{search}%")) || (item.Code != null && EF.Functions.ILike(item.Code, $"%{search}%")));
        if (request.Lifecycle.HasValue) query = query.Where(item => item.Lifecycle == request.Lifecycle.Value);
        var page = new PageRequest(request.Page, request.PageSize);
        var total = await query.CountAsync(cancellationToken);
        var units = await query.OrderBy(item => item.NameAr).ThenBy(item => item.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<UnitDefinitionResponse>(units.Select(MapUnit).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<UnitDefinitionResponse> CreateUnitAsync(CreateUnitDefinitionRequest request, CancellationToken cancellationToken = default)
    {
        EnsurePermission("products.packaging.edit");
        var name = Clean(request.NameAr) ?? throw new ApplicationValidationException(new Dictionary<string, string[]> { ["nameAr"] = ["اسم الوحدة بالعربية مطلوب."] });
        var code = Clean(request.Code);
        if (code is not null && await dbContext.UnitDefinitions.AnyAsync(item => item.Code == code, cancellationToken)) throw new ApplicationConflictException("كود الوحدة مستخدم بالفعل.");
        var now = clock.UtcNow;
        var unit = new UnitDefinition { Id = Guid.NewGuid(), NameAr = name, NameEn = Clean(request.NameEn), Code = code, Lifecycle = UnitDefinitionLifecycle.Active, Provenance = "MODERN", CreatedByUserId = currentUser.UserId, UpdatedByUserId = currentUser.UserId, CreatedAtUtc = now, UpdatedAtUtc = now };
        dbContext.UnitDefinitions.Add(unit);
        auditService.Record(new AuditEventData("PRODUCT_UNIT_CREATED", "products", "packaging_unit_create", "SUCCESS", ResourceType: "unit_definition", ResourceId: unit.Id.ToString(), After: SafeUnit(unit)));
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapUnit(unit);
    }

    public async Task<PagedResult<ProductPackagingHistoryItemResponse>> QueryHistoryAsync(Guid productId, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        _ = await dbContext.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(item => item.Id == productId, cancellationToken) ?? throw new ApplicationNotFoundException("الصنف غير موجود.");
        var page = new PageRequest(pageNumber, pageSize);
        var query = dbContext.ProductPackagingDefinitions.AsNoTracking().Where(item => item.CatalogProductId == productId);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(item => item.VersionNumber).Skip(page.Skip).Take(page.PageSize).Select(item => new ProductPackagingHistoryItemResponse(item.Id, item.VersionNumber, item.Status, item.ValidationStatus, item.EffectiveFromUtc, item.EffectiveToUtc, item.CreatedAtUtc, item.ApprovedByUserId)).ToListAsync(cancellationToken);
        return new PagedResult<ProductPackagingHistoryItemResponse>(items, page.Page, page.PageSize, total);
    }

    public async Task<ProductPackagingDefinitionResponse> GetAsync(Guid productId, Guid? definitionId = null, CancellationToken cancellationToken = default)
    {
        var query = dbContext.ProductPackagingDefinitions.AsNoTracking().Where(item => item.CatalogProductId == productId).Include(item => item.Levels).ThenInclude(item => item.UnitDefinition);
        var definition = definitionId.HasValue ? await query.SingleOrDefaultAsync(item => item.Id == definitionId.Value, cancellationToken) : await query.OrderByDescending(item => item.Status == PackagingDefinitionStatus.Approved).ThenByDescending(item => item.VersionNumber).FirstOrDefaultAsync(cancellationToken);
        if (definition is null) throw new ApplicationNotFoundException("لا توجد تعريفات عبوة للصنف حتى الآن.");
        var concurrencyToken = (await dbContext.ProductPackagingDefinitions.AsNoTracking()
            .Where(item => item.Id == definition.Id)
            .Select(item => new { item.Id, Token = EF.Property<uint>(item, "xmin") })
            .SingleAsync(cancellationToken)).Token;
        return MapDefinition(definition, ValidateLevels(definition.Levels), concurrencyToken);
    }

    public async Task<ProductPackagingDefinitionResponse> CreateDraftAsync(Guid productId, CreatePackagingDefinitionRequest request, CancellationToken cancellationToken = default)
    {
        EnsurePermission("products.packaging.edit");
        _ = await dbContext.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(item => item.Id == productId, cancellationToken) ?? throw new ApplicationNotFoundException("الصنف غير موجود.");
        var units = await ValidateRequestedLevelsAsync(request.Levels, cancellationToken);
        var validation = ValidateLevels(request.Levels, units);
        if (validation.Status == PackagingValidationStatus.Invalid) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["levels"] = validation.Errors.ToArray() });
        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var version = (await dbContext.ProductPackagingDefinitions.Where(item => item.CatalogProductId == productId).Select(item => (int?)item.VersionNumber).MaxAsync(cancellationToken) ?? 0) + 1;
        var now = clock.UtcNow;
        var definition = new ProductPackagingDefinition { Id = Guid.NewGuid(), CatalogProductId = productId, VersionNumber = version, Status = PackagingDefinitionStatus.Draft, ValidationStatus = validation.Status, Provenance = "MODERN", CreatedByUserId = currentUser.UserId, UpdatedByUserId = currentUser.UserId, CreatedAtUtc = now, UpdatedAtUtc = now };
        definition.Levels = request.Levels.OrderBy(item => item.LevelOrder).Select(item => new ProductPackagingLevel { Id = Guid.NewGuid(), ProductPackagingDefinitionId = definition.Id, UnitDefinitionId = item.UnitDefinitionId, LevelOrder = item.LevelOrder, UnitsPerReferenceUnit = item.UnitsPerReferenceUnit, Sellable = item.Sellable, Purchasable = item.Purchasable, SourceEvidenceStatus = "MODERN_EXPLICIT" }).ToList();
        dbContext.ProductPackagingDefinitions.Add(definition);
        auditService.Record(new AuditEventData("PRODUCT_PACKAGING_DRAFT_CREATED", "products", "packaging_draft_create", "SUCCESS", ResourceType: "product_packaging_definition", ResourceId: definition.Id.ToString(), Reason: Clean(request.Reason), After: SafeDefinition(definition, request.Levels, units)));
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(productId, definition.Id, cancellationToken);
    }

    public async Task<ProductPackagingDefinitionResponse> ApproveAsync(Guid productId, Guid definitionId, ApprovePackagingDefinitionRequest request, CancellationToken cancellationToken = default)
    {
        EnsurePermission("products.packaging.approve");
        if (string.IsNullOrWhiteSpace(request.Reason)) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["reason"] = ["سبب اعتماد العبوة مطلوب."] });
        var definition = await dbContext.ProductPackagingDefinitions.Include(item => item.Levels).ThenInclude(item => item.UnitDefinition).SingleOrDefaultAsync(item => item.Id == definitionId && item.CatalogProductId == productId, cancellationToken) ?? throw new ApplicationNotFoundException("تعريف العبوة غير موجود.");
        if (definition.Status != PackagingDefinitionStatus.Draft) throw new ApplicationConflictException("لا يمكن اعتماد تعريف عبوة غير موجود في حالة مسودة.");
        var validation = ValidateLevels(definition.Levels);
        if (validation.Status != PackagingValidationStatus.Valid) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["levels"] = validation.Errors.Count > 0 ? validation.Errors.ToArray() : ["تعريف العبوة يحتاج مراجعة قبل الاعتماد."] });
        try
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            dbContext.Entry(definition).Property<uint>("xmin").OriginalValue = request.ConcurrencyToken;
            var previous = await dbContext.ProductPackagingDefinitions.Where(item => item.CatalogProductId == productId && item.Status == PackagingDefinitionStatus.Approved && item.Id != definitionId).ToListAsync(cancellationToken);
            var before = SafeDefinition(definition, definition.Levels, definition.Levels.Select(item => item.UnitDefinition));
            foreach (var item in previous) { item.Status = PackagingDefinitionStatus.Superseded; item.EffectiveToUtc = clock.UtcNow; item.UpdatedAtUtc = clock.UtcNow; }
            // The partial unique index permits one approved version only. Persist the
            // supersession before promoting the new draft so PostgreSQL never has to
            // evaluate two Approved rows in one SaveChanges batch.
            await SaveWithConcurrencyAsync(cancellationToken);
            definition.Status = PackagingDefinitionStatus.Approved;
            definition.ValidationStatus = PackagingValidationStatus.Valid;
            definition.EffectiveFromUtc = clock.UtcNow;
            definition.ApprovedByUserId = currentUser.UserId;
            definition.UpdatedByUserId = currentUser.UserId;
            definition.UpdatedAtUtc = clock.UtcNow;
            definition.ApprovalReason = request.Reason.Trim();
            auditService.Record(new AuditEventData("PRODUCT_PACKAGING_APPROVED", "products", "packaging_approve", "SUCCESS", ResourceType: "product_packaging_definition", ResourceId: definition.Id.ToString(), Reason: request.Reason.Trim(), Before: before, After: SafeDefinition(definition, definition.Levels, definition.Levels.Select(item => item.UnitDefinition))));
            await SaveWithConcurrencyAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            var concurrencyToken = (await dbContext.ProductPackagingDefinitions.AsNoTracking()
                .Where(item => item.Id == definition.Id)
                .Select(item => new { item.Id, Token = EF.Property<uint>(item, "xmin") })
                .SingleAsync(cancellationToken)).Token;
            return MapDefinition(definition, validation, concurrencyToken);
        }
        catch (PostgresException exception) when (IsApprovalConcurrencyFailure(exception))
        {
            throw new ApplicationConflictException("تعذر اعتماد الإصدار بسبب اعتماد متزامن. أعد تحميل سجل الإصدارات وحاول مرة أخرى.");
        }
        catch (InvalidOperationException exception) when (FindPostgresException(exception) is { } postgres && IsApprovalConcurrencyFailure(postgres))
        {
            throw new ApplicationConflictException("تعذر اعتماد الإصدار بسبب اعتماد متزامن. أعد تحميل سجل الإصدارات وحاول مرة أخرى.");
        }
    }

    public async Task<PackagingConversionResponse> PreviewAsync(Guid productId, PackagingConversionRequest request, CancellationToken cancellationToken = default)
    {
        var definition = await FindDefinitionAsync(productId, request.DefinitionId, cancellationToken);
        var validation = ValidateLevels(definition.Levels);
        if (validation.Status != PackagingValidationStatus.Valid) return InvalidConversion(definition, request, validation.Errors.FirstOrDefault() ?? "تعريف العبوة غير صالح.");
        return Convert(definition, request);
    }

    public async Task<ProductPackagingSnapshotResponse?> GetApprovedSnapshotAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        var definition = await dbContext.ProductPackagingDefinitions.AsNoTracking().Where(item => item.CatalogProductId == productId && item.Status == PackagingDefinitionStatus.Approved).Include(item => item.Levels).ThenInclude(item => item.UnitDefinition).SingleOrDefaultAsync(cancellationToken);
        return definition is null ? null : new ProductPackagingSnapshotResponse(productId, definition.Id, definition.VersionNumber, definition.Levels.OrderBy(item => item.LevelOrder).Select(MapLevel).ToList(), "تم حفظ تعريف العبوة والـconversion factor كلقطة ثابتة وقت الاعتماد.");
    }

    public async Task<PackagingConversionResponse> ConvertAsync(Guid productId, PackagingConversionRequest request, CancellationToken cancellationToken = default)
    {
        request.DefinitionId = null;
        return await PreviewAsync(productId, request, cancellationToken);
    }

    private async Task<ProductPackagingDefinition> FindDefinitionAsync(Guid productId, Guid? definitionId, CancellationToken cancellationToken)
    {
        var query = dbContext.ProductPackagingDefinitions.Where(item => item.CatalogProductId == productId).Include(item => item.Levels).ThenInclude(item => item.UnitDefinition);
        var definition = definitionId.HasValue ? await query.SingleOrDefaultAsync(item => item.Id == definitionId.Value, cancellationToken) : await query.Where(item => item.Status == PackagingDefinitionStatus.Approved).SingleOrDefaultAsync(cancellationToken);
        if (definition is null) throw new ApplicationNotFoundException("لا يوجد تعريف عبوة معتمد لهذا الصنف.");
        return definition;
    }

    private async Task<IReadOnlyList<UnitDefinition>> ValidateRequestedLevelsAsync(IReadOnlyList<PackagingLevelRequest> levels, CancellationToken cancellationToken)
    {
        if (levels.Count is < 1 or > 3) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["levels"] = ["العبوة تحتاج من مستوى إلى ثلاثة مستويات بالترتيب."] });
        var ids = levels.Select(item => item.UnitDefinitionId).ToArray();
        if (ids.Distinct().Count() != ids.Length) { /* repeated names are allowed; repeated rows are not */ }
        var units = await dbContext.UnitDefinitions.Where(item => ids.Contains(item.Id)).ToListAsync(cancellationToken);
        if (units.Count != ids.Distinct().Count()) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["levels"] = ["إحدى الوحدات غير موجودة."] });
        if (units.Any(item => item.Lifecycle != UnitDefinitionLifecycle.Active)) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["levels"] = ["لا يمكن استخدام وحدة موقوفة في تعريف جديد."] });
        return units;
    }

    private static PackagingValidationResponse ValidateLevels(IReadOnlyList<PackagingLevelRequest> levels, IReadOnlyList<UnitDefinition> units)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        var ordered = levels.OrderBy(item => item.LevelOrder).ToList();
        if (ordered.Count is < 1 or > 3 || ordered.Select(item => item.LevelOrder).SequenceEqual(Enumerable.Range(1, ordered.Count)) is false) errors.Add("مستويات العبوة يجب أن تبدأ من 1 ومن غير فجوات.");
        if (ordered.Count > 0 && ordered[0].UnitsPerReferenceUnit != 1m) errors.Add("معامل المستوى الأول يجب أن يساوي 1 لأنه الوحدة المرجعية.");
        if (ordered.Any(item => item.UnitsPerReferenceUnit <= 0)) errors.Add("معامل التحويل يجب أن يكون أكبر من صفر.");
        if (ordered.Count == 3 && !IsIntegerRatio(ordered[2].UnitsPerReferenceUnit, ordered[1].UnitsPerReferenceUnit)) warnings.Add("المستوى الثالث لا ينتج عددًا صحيحًا من وحدات المستوى الثاني؛ سيظهر التحويل ككسر دقيق ولن يتم التقريب تلقائيًا.");
        if (units.Count != ordered.Select(item => item.UnitDefinitionId).Distinct().Count()) errors.Add("وحدة واحدة أو أكثر غير موجودة.");
        return new PackagingValidationResponse(errors.Count > 0 ? PackagingValidationStatus.Invalid : PackagingValidationStatus.Valid, errors, warnings);
    }

    private static PackagingValidationResponse ValidateLevels(IEnumerable<ProductPackagingLevel> levels)
    {
        var materialized = levels.ToList();
        return ValidateLevels(materialized.Select(item => new PackagingLevelRequest { LevelOrder = item.LevelOrder, UnitDefinitionId = item.UnitDefinitionId, UnitsPerReferenceUnit = item.UnitsPerReferenceUnit, Sellable = item.Sellable, Purchasable = item.Purchasable }).ToList(), materialized.Select(item => item.UnitDefinition).ToList());
    }

    private static PackagingConversionResponse Convert(ProductPackagingDefinition definition, PackagingConversionRequest request)
    {
        var from = definition.Levels.SingleOrDefault(item => item.LevelOrder == request.FromLevel);
        var to = definition.Levels.SingleOrDefault(item => item.LevelOrder == request.ToLevel);
        if (from is null || to is null) return InvalidConversion(definition, request, "المستوى المطلوب غير موجود في تعريف العبوة.");
        var result = Rational.FromDecimal(request.Quantity).Multiply(Rational.FromDecimal(to.UnitsPerReferenceUnit)).Divide(Rational.FromDecimal(from.UnitsPerReferenceUnit));
        var exactDecimal = result.TryToDecimal(out var value);
        return new PackagingConversionResponse(exactDecimal ? "EXACT" : "EXACT_RATIONAL", FormatDecimal(request.Quantity), request.FromLevel, request.ToLevel, result.Numerator.ToString(), result.Denominator.ToString(), exactDecimal ? FormatDecimal(value) : null, !exactDecimal, exactDecimal ? "النتيجة محسوبة بدقة من تعريف العبوة." : "النتيجة محفوظة ككسر دقيق؛ لا يتم التقريب تلقائيًا.", definition.Id, definition.VersionNumber);
    }

    private static PackagingConversionResponse InvalidConversion(ProductPackagingDefinition definition, PackagingConversionRequest request, string message)
        => new("UNRESOLVED", FormatDecimal(request.Quantity), request.FromLevel, request.ToLevel, null, null, null, false, message, definition.Id, definition.VersionNumber);

    private ProductPackagingDefinitionResponse MapDefinition(ProductPackagingDefinition definition, PackagingValidationResponse validation, uint? concurrencyToken = null)
        => new(definition.Id, definition.CatalogProductId, definition.VersionNumber, definition.Status, definition.ValidationStatus, definition.Provenance, definition.EffectiveFromUtc, definition.EffectiveToUtc, definition.Levels.OrderBy(item => item.LevelOrder).Select(MapLevel).ToList(), validation, definition.CreatedByUserId, definition.ApprovedByUserId, definition.CreatedAtUtc, definition.UpdatedAtUtc, concurrencyToken ?? GetConcurrencyToken(definition));

    private UnitDefinitionResponse MapUnit(UnitDefinition unit) => new(unit.Id, unit.NameAr, unit.NameEn, unit.Code, unit.Lifecycle, unit.Provenance, CanViewLegacyEvidence() ? unit.LegacySourceId : null);

    private ProductPackagingLevelResponse MapLevel(ProductPackagingLevel level) => new(level.Id, level.LevelOrder, MapUnit(level.UnitDefinition), FormatDecimal(level.UnitsPerReferenceUnit), level.Sellable, level.Purchasable, level.SourceEvidenceStatus);

    private uint GetConcurrencyToken(ProductPackagingDefinition definition) => dbContext.Entry(definition).Property<uint>("xmin").CurrentValue;

    private static object SafeUnit(UnitDefinition unit) => new { unit.Id, unit.NameAr, unit.NameEn, unit.Code, unit.Provenance };

    private static object SafeDefinition(ProductPackagingDefinition definition, IEnumerable<ProductPackagingLevel> levels, IEnumerable<UnitDefinition> units)
        => new { definition.Id, definition.CatalogProductId, definition.VersionNumber, definition.Status, levels = levels.Select(level => new { level.LevelOrder, unitId = level.UnitDefinitionId, unitName = units.FirstOrDefault(unit => unit.Id == level.UnitDefinitionId)?.NameAr, level.UnitsPerReferenceUnit, level.Sellable, level.Purchasable }).ToArray() };

    private static object SafeDefinition(ProductPackagingDefinition definition, IEnumerable<PackagingLevelRequest> levels, IEnumerable<UnitDefinition> units)
        => new { definition.Id, definition.CatalogProductId, definition.VersionNumber, definition.Status, levels = levels.Select(level => new { level.LevelOrder, unitId = level.UnitDefinitionId, unitName = units.FirstOrDefault(unit => unit.Id == level.UnitDefinitionId)?.NameAr, level.UnitsPerReferenceUnit, level.Sellable, level.Purchasable }).ToArray() };

    private void EnsurePermission(string permission)
    {
        if (!currentUser.HasPermission(permission)) throw new ApplicationForbiddenException("لا تملك الصلاحية المطلوبة لإدارة تعريفات العبوة.");
    }

    private bool CanViewLegacyEvidence() => currentUser.HasPermission("legacy.staging.view") || currentUser.HasPermission("products.import");

    private async Task SaveWithConcurrencyAsync(CancellationToken cancellationToken)
    {
        try { await dbContext.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ApplicationConflictException("تعريف العبوة اتعدل من مستخدم آخر. أعد تحميل الصفحة وراجع النسخة الجديدة."); }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException postgres && IsApprovalConcurrencyFailure(postgres)) { throw new ApplicationConflictException("تعذر اعتماد الإصدار بسبب اعتماد متزامن. أعد تحميل سجل الإصدارات وحاول مرة أخرى."); }
    }

    private static bool IsApprovalConcurrencyFailure(PostgresException exception)
        => exception.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.UniqueViolation;

    private static PostgresException? FindPostgresException(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres) return postgres;
        }
        return null;
    }

    private static bool IsIntegerRatio(decimal numerator, decimal denominator)
        => denominator != 0 && decimal.Truncate(numerator / denominator) == numerator / denominator;

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string FormatDecimal(decimal value) => value.ToString("G29", CultureInfo.InvariantCulture);

    private readonly record struct Rational(BigInteger Numerator, BigInteger Denominator)
    {
        public static Rational FromDecimal(decimal value)
        {
            var bits = decimal.GetBits(value);
            var unscaled = new BigInteger((uint)bits[0]) | (new BigInteger((uint)bits[1]) << 32) | (new BigInteger((uint)bits[2]) << 64);
            if ((bits[3] & int.MinValue) != 0) unscaled = -unscaled;
            var scale = (bits[3] >> 16) & 0x7F;
            return Reduce(new Rational(unscaled, BigInteger.Pow(10, scale)));
        }

        public Rational Multiply(Rational other) => Reduce(new Rational(Numerator * other.Numerator, Denominator * other.Denominator));

        public Rational Divide(Rational other) => other.Numerator == 0 ? throw new DivideByZeroException() : Reduce(new Rational(Numerator * other.Denominator, Denominator * other.Numerator));

        public bool TryToDecimal(out decimal value)
        {
            var denominator = Denominator;
            var twos = 0;
            var fives = 0;
            while (denominator % 2 == 0) { denominator /= 2; twos++; }
            while (denominator % 5 == 0) { denominator /= 5; fives++; }
            if (denominator != 1 || Math.Max(twos, fives) > 28) { value = default; return false; }
            try { value = decimal.Divide((decimal)Numerator, (decimal)Denominator); return true; }
            catch (Exception) { value = default; return false; }
        }

        private static Rational Reduce(Rational value)
        {
            var gcd = BigInteger.GreatestCommonDivisor(BigInteger.Abs(value.Numerator), BigInteger.Abs(value.Denominator));
            var denominator = value.Denominator / gcd;
            var numerator = value.Numerator / gcd;
            return denominator < 0 ? new Rational(-numerator, -denominator) : new Rational(numerator, denominator);
        }
    }
}
