using System.Data;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Inventory.Interfaces;

namespace PharmaCore.Api.Modules.Inventory.Services;

public sealed class InitialStoreProvisioner(PharmaCoreDbContext db, IAuditService audit, IClock clock) : IInitialStoreProvisioner
{
    public async Task<Guid> EnsurePrimaryPharmacyStoreAsync(Guid ownerUserId, CancellationToken cancellationToken = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(hashtextextended('pharmacore.first-install.store', 0))", cancellationToken);

        var existing = await db.StoreLocations.SingleOrDefaultAsync(x => x.Code == "MAIN", cancellationToken);
        if (existing is not null)
        {
            if (existing.NameAr != "الصيدلية" || existing.Lifecycle != StoreLocationLifecycle.Active || !existing.IsPrimary
                || existing.LegacySourceSystem is not null || existing.LegacySourceTable is not null || existing.LegacySourceId is not null)
                throw new ApplicationConflictException("بيانات المخزن الأساسي الموجود لا تطابق تهيئة PharmaCore الأولى؛ لم يتم تعديلها.");
            await tx.CommitAsync(cancellationToken);
            return existing.Id;
        }

        if (await db.StoreLocations.AnyAsync(x => x.IsPrimary, cancellationToken))
            throw new ApplicationConflictException("يوجد مخزن أساسي بالفعل. تهيئة أول مرة لن تغيّر المخزن الموجود.");
        if (!await db.UserAccounts.AnyAsync(x => x.Id == ownerUserId && x.Status == AccountStatus.Active, cancellationToken))
            throw new ApplicationConflictException("حساب مالك الصيدلية غير موجود أو غير نشط.");

        var now = clock.UtcNow;
        var store = new StoreLocation
        {
            Id = Guid.NewGuid(), Code = "MAIN", NameAr = "الصيدلية", Lifecycle = StoreLocationLifecycle.Active,
            IsPrimary = true, CreatedByUserId = ownerUserId, UpdatedByUserId = ownerUserId,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        db.StoreLocations.Add(store);
        audit.Record(new AuditEventData("INVENTORY_STORE_FIRST_INSTALL_CREATED", "inventory", "first_install_store_create", "SUCCESS",
            ActorUserId: ownerUserId, ResourceType: "store_location", ResourceId: store.Id.ToString(), Reason: "FIRST_INSTALL",
            After: AuditEvidence.Fields(("code", store.Code), ("nameAr", store.NameAr), ("lifecycle", store.Lifecycle.ToString()), ("isPrimary", true))));
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return store.Id;
    }
}
