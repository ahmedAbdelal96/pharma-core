using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Identity.Errors;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.Api.Modules.Identity.Services;

public sealed class BootstrapService(
    PharmaCoreDbContext dbContext,
    IdentityCatalogSeeder catalogSeeder,
    IPasswordHasher<UserAccount> passwordHasher,
    IAuditService auditService,
    IClock clock) : IBootstrapService
{
    public async Task<BootstrapResult> BootstrapAsync(BootstrapRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.DisplayName) || !AuthService.IsPasswordStrong(request.Password))
        {
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["password"] = [IdentityErrors.PasswordPolicy] });
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(hashtextextended('pharmacore.bootstrap', 0))", cancellationToken);
        if (await dbContext.UserAccounts.AnyAsync(cancellationToken) || await dbContext.SecurityAuditLogs.AnyAsync(cancellationToken))
        {
            throw new ApplicationConflictException("التثبيت يحتوي بالفعل على بيانات هوية ولا يمكن تكرار التهيئة.");
        }

        await catalogSeeder.SeedAsync(cancellationToken);
        var ownerRole = await dbContext.Roles.SingleAsync(item => item.Code == "OWNER", cancellationToken);
        var now = clock.UtcNow;
        var account = new UserAccount { Id = Guid.NewGuid(), Username = request.Username.Trim(), NormalizedUsername = AuthService.NormalizeUsername(request.Username), DisplayName = request.DisplayName.Trim(), Status = AccountStatus.Active, CreatedAtUtc = now, UpdatedAtUtc = now };
        account.Credential = new UserCredential { Id = Guid.NewGuid(), UserAccountId = account.Id, UserAccount = account, PasswordHash = passwordHasher.HashPassword(account, request.Password), Algorithm = "aspnet_password_hasher_identity_v3", CreatedAtUtc = now, LastChangedAtUtc = now, MustChangeOnNextLogin = true };
        dbContext.UserAccounts.Add(account);
        dbContext.UserRoles.Add(new UserRole { UserAccountId = account.Id, RoleId = ownerRole.Id, AssignedAtUtc = now });
        auditService.Record(new AuditEventData("BOOTSTRAP", "identity", "bootstrap", "SUCCESS", ActorUserId: account.Id, TargetUserId: account.Id, ResourceType: "user_account", ResourceId: account.Id.ToString(), Reason: "FIRST_INSTALL_OWNER"));
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new BootstrapResult(account.Id, account.Username, now);
    }
}
