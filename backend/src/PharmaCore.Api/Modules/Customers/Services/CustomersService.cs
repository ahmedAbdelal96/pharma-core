using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Customers.DTOs;
using PharmaCore.Api.Modules.Customers.Entities;
using PharmaCore.Api.Modules.Customers.Interfaces;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.Api.Modules.Customers.Services;

public sealed class CustomersService(PharmaCoreDbContext db, ICurrentUserContext user, IAuditService audit, IClock clock) : ICustomersService
{
    public async Task<PagedResult<CustomerResponse>> QueryAsync(QueryCustomersRequest request, CancellationToken cancellationToken = default)
    {
        Require("customers.view");
        var page = request.ToPageRequest();
        var query = db.Customers.AsNoTracking();
        var search = Clean(request.Search);
        if (search is not null) query = query.Where(x => EF.Functions.ILike(x.NameAr, $"%{search}%") || EF.Functions.ILike(x.Code, $"%{search}%") || (x.NameEn != null && EF.Functions.ILike(x.NameEn, $"%{search}%")) || (x.Phone != null && EF.Functions.ILike(x.Phone, $"%{search}%")) || (x.Mobile != null && EF.Functions.ILike(x.Mobile, $"%{search}%")) || (x.Telephone != null && EF.Functions.ILike(x.Telephone, $"%{search}%")));
        if (request.ActiveOnly == true && !request.IncludeInactive) query = query.Where(x => x.IsActive);
        if (request.ActiveOnly == false) query = query.Where(x => !x.IsActive);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.NameAr).ThenBy(x => x.Id).Skip(page.Skip).Take(page.PageSize).Select(x => new { Customer = x, Token = EF.Property<uint>(x, "xmin") }).ToListAsync(cancellationToken);
        return new PagedResult<CustomerResponse>(items.Select(x => Map(x.Customer, x.Token)).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<CustomerResponse> GetAsync(Guid customerId, CancellationToken cancellationToken = default)
    {
        Require("customers.view");
        var row = await db.Customers.AsNoTracking().Where(x => x.Id == customerId).Select(x => new { Customer = x, Token = EF.Property<uint>(x, "xmin") }).SingleOrDefaultAsync(cancellationToken) ?? throw new ApplicationNotFoundException("العميل غير موجود.");
        return Map(row.Customer, row.Token);
    }

    public async Task<CustomerResponse> CreateAsync(CreateCustomerRequest request, CancellationToken cancellationToken = default)
    {
        Require("customers.create");
        var code = Clean(request.Code) ?? throw Validation("code", "كود العميل مطلوب.");
        var name = Clean(request.NameAr) ?? throw Validation("nameAr", "اسم العميل مطلوب.");
        // Optional limit: null = open/unlimited, never a creation blocker.
        var limit = ParseLimit(request.CreditLimitText);
        if (await db.Customers.AnyAsync(x => x.Code == code, cancellationToken)) throw new ApplicationConflictException("كود العميل مستخدم بالفعل.");
        var now = clock.UtcNow;
        var entity = new Customer { Id = Guid.NewGuid(), Code = code, NameAr = name, Phone = Clean(request.Phone), IsActive = true, CreditEligible = request.CreditEligible, CreditLimit = limit, CreatedByUserId = user.UserId, UpdatedByUserId = user.UserId, CreatedAtUtc = now, UpdatedAtUtc = now };
        db.Customers.Add(entity);
        audit.Record(new AuditEventData("CUSTOMER_CREATED", "customers", "customer_create", "SUCCESS", ResourceType: "customer", ResourceId: entity.Id.ToString(), After: AuditEvidence.Fields(("code", entity.Code), ("nameAr", entity.NameAr), ("creditEligible", entity.CreditEligible), ("creditLimit", entity.CreditLimit))));
        await db.SaveChangesAsync(cancellationToken);
        return Map(entity, db.Entry(entity).Property<uint>("xmin").CurrentValue);
    }

    public async Task<CustomerResponse> UpdateAsync(Guid customerId, UpdateCustomerRequest request, CancellationToken cancellationToken = default)
    {
        Require("customers.edit");
        var entity = await db.Customers.SingleOrDefaultAsync(x => x.Id == customerId, cancellationToken) ?? throw new ApplicationNotFoundException("العميل غير موجود.");
        db.Entry(entity).Property<uint>("xmin").OriginalValue = request.ConcurrencyToken;
        var limit = ParseLimit(request.CreditLimitText);
        var eligible = request.CreditEligible ?? entity.CreditEligible;
        var before = new { entity.NameAr, entity.IsActive, entity.CreditEligible, entity.CreditLimit };
        entity.NameAr = Clean(request.NameAr) ?? throw Validation("nameAr", "اسم العميل مطلوب."); entity.Phone = Clean(request.Phone); entity.IsActive = request.IsActive ?? entity.IsActive; if (request.IsActive.HasValue) entity.LegacyLifecycleReviewRequired = false; entity.CreditEligible = eligible;
        // Limit is independent of eligibility: set it, clear it to open, or keep it.
        entity.CreditLimit = request.ClearCreditLimit ? null : limit ?? entity.CreditLimit;
        entity.UpdatedByUserId = user.UserId; entity.UpdatedAtUtc = clock.UtcNow;
        audit.Record(new AuditEventData("CUSTOMER_UPDATED", "customers", "customer_edit", "SUCCESS", ResourceType: "customer", ResourceId: entity.Id.ToString(),
            Before: AuditEvidence.Fields(("nameAr", before.NameAr), ("isActive", before.IsActive), ("creditEligible", before.CreditEligible), ("creditLimit", before.CreditLimit)),
            After: AuditEvidence.Fields(("nameAr", entity.NameAr), ("isActive", entity.IsActive), ("creditEligible", entity.CreditEligible), ("creditLimit", entity.CreditLimit))));
        try { await db.SaveChangesAsync(cancellationToken); } catch (DbUpdateConcurrencyException) { throw new ApplicationConflictException("بيانات العميل اتغيرت من مستخدم آخر. أعد تحميلها."); }
        return Map(entity, db.Entry(entity).Property<uint>("xmin").CurrentValue);
    }

    public async Task<BulkCustomerLifecycleResponse> BulkSetLifecycleAsync(BulkCustomerLifecycleRequest request, CancellationToken cancellationToken = default)
    {
        Require("customers.edit"); var requestedIds = request.CustomerIds ?? []; var ids = requestedIds.Distinct().ToArray(); if (ids.Length == 0 || ids.Length > 200 || ids.Length != requestedIds.Count) throw Validation("customerIds", "اختر من 1 إلى 200 عميل بدون تكرار."); var reason = Clean(request.Reason) ?? throw Validation("reason", "سبب مراجعة الحالة مطلوب."); if (reason.Length > 500) throw Validation("reason", "السبب طويل أكثر من اللازم.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken); var rows = await db.Customers.Where(x => ids.Contains(x.Id)).OrderBy(x => x.Id).ToListAsync(cancellationToken); if (rows.Count != ids.Length) throw new ApplicationNotFoundException("بعض العملاء المحددين لم يعودوا موجودين.");
        foreach (var row in rows) { row.IsActive = request.IsActive; row.LegacyLifecycleReviewRequired = false; row.UpdatedByUserId = user.UserId; row.UpdatedAtUtc = clock.UtcNow; }
        audit.Record(new AuditEventData("CUSTOMER_LIFECYCLE_BULK_UPDATED", "customers", "customer_bulk_lifecycle", "SUCCESS", Reason: reason, After: AuditEvidence.Fields(("customerIds", ids), ("isActive", request.IsActive), ("changedCount", rows.Count)))); await db.SaveChangesAsync(cancellationToken); await tx.CommitAsync(cancellationToken); return new(rows.Count, rows.Select(x => x.Id).ToArray(), request.IsActive);
    }

    private void Require(string permission) { if (!user.HasPermission(permission)) throw new ApplicationForbiddenException(); }
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static decimal? ParseLimit(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (!decimal.TryParse(value.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var parsed) || parsed < 0m || decimal.GetBits(parsed)[3] >> 16 > 4) throw Validation("creditLimitText", "حد الائتمان غير صالح أو يحتوي دقة غير مدعومة.");
        return parsed;
    }
    private static ApplicationValidationException Validation(string field, string message) => new(new Dictionary<string, string[]> { [field] = [message] });
    private static CustomerResponse Map(Customer x, uint concurrencyToken) => new(x.Id, x.Code, x.NameAr, x.Phone, x.IsActive, x.CreditEligible, x.CreditLimit?.ToString("0.####", CultureInfo.InvariantCulture), x.CreatedAtUtc, x.UpdatedAtUtc, concurrencyToken, x.NameEn, x.Mobile, x.Telephone, x.Address, x.LegacySourceId, x.LegacyActiveRaw, x.LegacyDeletedRaw, x.LegacyLifecycleReviewRequired);
}
