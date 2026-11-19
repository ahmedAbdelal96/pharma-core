using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.Api.Modules.Identity.Services;

public sealed class IdentityLifecycleService(PharmaCoreDbContext dbContext, IAuditService auditService, IClock clock, IIdentityOwnerLifecycleGuard ownerGuard) : IIdentityLifecycleService
{
    public async Task SuspendAccountAsync(Guid userAccountId, Guid? employeeId, long? legacyEmployeeId, string reason, CancellationToken cancellationToken = default)
    {
        await ownerGuard.LockAsync(cancellationToken);
        await ownerGuard.EnsureCanSuspendAsync(userAccountId, cancellationToken);
        var account = await dbContext.UserAccounts.SingleOrDefaultAsync(item => item.Id == userAccountId, cancellationToken)
            ?? throw new ApplicationNotFoundException("حساب المستخدم غير موجود.");
        var before = account.Status.ToString();
        account.Status = AccountStatus.Suspended;
        account.UpdatedAtUtc = clock.UtcNow;
        var sessions = await dbContext.UserSessions.Where(item => item.UserAccountId == userAccountId && item.RevokedAtUtc == null).ToListAsync(cancellationToken);
        foreach (var session in sessions)
        {
            session.RevokedAtUtc = clock.UtcNow;
            session.RevocationReason = "EMPLOYEE_LIFECYCLE";
        }
        auditService.Record(new AuditEventData("ACCOUNT_SUSPENDED", "identity", "account_suspend", "SUCCESS", TargetUserId: userAccountId, EmployeeId: employeeId, LegacyEmployeeId: legacyEmployeeId, Reason: reason, Before: AuditEvidence.Fields(("status", before)), After: AuditEvidence.Fields(("status", account.Status.ToString()), ("sessionsRevoked", sessions.Count))));
    }
}
