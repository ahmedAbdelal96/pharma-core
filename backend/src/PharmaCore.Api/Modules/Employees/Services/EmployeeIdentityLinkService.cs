using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Employees.Interfaces;

namespace PharmaCore.Api.Modules.Employees.Services;

public sealed class EmployeeIdentityLinkService(PharmaCoreDbContext dbContext) : IEmployeeIdentityLinkService
{
    public async Task LinkAsync(Guid employeeId, Guid userAccountId, CancellationToken cancellationToken = default)
    {
        var employee = await dbContext.Employees.SingleOrDefaultAsync(item => item.Id == employeeId, cancellationToken)
            ?? throw new ApplicationNotFoundException("الموظف غير موجود.");
        if (employee.UserAccountId.HasValue && employee.UserAccountId != userAccountId)
        {
            throw new ApplicationConflictException("الموظف مرتبط بحساب مستخدم آخر.");
        }

        var existing = await dbContext.Employees.AnyAsync(item => item.UserAccountId == userAccountId && item.Id != employeeId, cancellationToken);
        if (existing)
        {
            throw new ApplicationConflictException("حساب المستخدم مرتبط بموظف آخر.");
        }

        employee.UserAccountId = userAccountId;
        employee.UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    public async Task UnlinkAsync(Guid employeeId, Guid userAccountId, CancellationToken cancellationToken = default)
    {
        var employee = await dbContext.Employees.SingleOrDefaultAsync(item => item.Id == employeeId && item.UserAccountId == userAccountId, cancellationToken);
        if (employee is null)
        {
            return;
        }

        employee.UserAccountId = null;
        employee.UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    public async Task<IReadOnlyDictionary<Guid, Guid>> GetEmployeeIdsByUserAccountIdsAsync(IEnumerable<Guid> userAccountIds, CancellationToken cancellationToken = default)
    {
        var ids = userAccountIds.Distinct().ToArray();
        if (ids.Length == 0)
        {
            return new Dictionary<Guid, Guid>();
        }

        return await dbContext.Employees.AsNoTracking()
            .Where(item => item.UserAccountId.HasValue && ids.Contains(item.UserAccountId.Value))
            .ToDictionaryAsync(item => item.UserAccountId!.Value, item => item.Id, cancellationToken);
    }
}
