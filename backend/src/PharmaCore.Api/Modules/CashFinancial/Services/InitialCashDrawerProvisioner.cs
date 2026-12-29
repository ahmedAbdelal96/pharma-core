using System.Data;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.CashFinancial.Interfaces;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Inventory.Entities;

namespace PharmaCore.Api.Modules.CashFinancial.Services;

public sealed class InitialCashDrawerProvisioner(PharmaCoreDbContext db, IAuditService audit, IClock clock) : IInitialCashDrawerProvisioner
{
    public async Task EnsurePrimaryCashDrawerAsync(Guid storeLocationId, Guid ownerUserId, CancellationToken cancellationToken = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(hashtextextended('pharmacore.first-install.cash-drawer', 0))", cancellationToken);

        var store = await db.StoreLocations.SingleOrDefaultAsync(x => x.Id == storeLocationId && x.IsPrimary && x.Lifecycle == StoreLocationLifecycle.Active, cancellationToken)
            ?? throw new ApplicationConflictException("المخزن الأساسي النشط غير موجود؛ لم يتم إنشاء درج النقدية.");
        var existing = await db.FinancialAccounts.Where(x => x.StoreLocationId == store.Id && x.Type == FinancialAccountType.CashDrawer && x.IsDefault).ToListAsync(cancellationToken);
        if (existing.Count == 1)
        {
            if (existing[0].Name != "درج الصيدلية" || !existing[0].IsActive || existing[0].RequireCashierShift)
                throw new ApplicationConflictException("إعداد درج النقدية الافتراضي الموجود مختلف؛ تهيئة أول مرة لم تغيّره.");
            await tx.CommitAsync(cancellationToken);
            return;
        }
        if (existing.Count > 1 || await db.FinancialAccounts.AnyAsync(x => x.StoreLocationId == store.Id && x.Type == FinancialAccountType.CashDrawer && x.Name == "درج الصيدلية", cancellationToken))
            throw new ApplicationConflictException("يوجد درج نقدية سابق يحتاج مراجعة قبل تهيئة الدرج الافتراضي.");
        if (!await db.UserAccounts.AnyAsync(x => x.Id == ownerUserId && x.Status == AccountStatus.Active, cancellationToken))
            throw new ApplicationConflictException("حساب مالك الصيدلية غير موجود أو غير نشط.");

        var now = clock.UtcNow;
        var account = new FinancialAccount
        {
            Id = Guid.NewGuid(), StoreLocationId = store.Id, Type = FinancialAccountType.CashDrawer,
            Name = "درج الصيدلية", Currency = "EGP", IsActive = true, IsDefault = true,
            RequireCashierShift = false, PaymentFeeMode = PaymentFeeMode.None, PaymentFeeValue = 0,
            PaymentFeeBearer = PaymentFeeBearer.Pharmacy, AllowCustomerFee = false,
            CreatedAtUtc = now, UpdatedAtUtc = now, CreatedByUserId = ownerUserId
        };
        db.FinancialAccounts.Add(account);
        audit.Record(new AuditEventData("CASH_ACCOUNT_FIRST_INSTALL_CREATED", "cash-financial", "first_install_account_create", "SUCCESS",
            ActorUserId: ownerUserId, ResourceType: "financial_account", ResourceId: account.Id.ToString(), Reason: "FIRST_INSTALL",
            After: AuditEvidence.Fields(("storeLocationId", store.Id), ("type", account.Type.ToString()), ("name", account.Name), ("isDefault", true), ("requireCashierShift", false))));
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
    }
}
