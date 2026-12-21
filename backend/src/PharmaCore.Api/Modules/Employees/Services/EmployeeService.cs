using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Employees.DTOs;
using PharmaCore.Api.Modules.Employees.Entities;
using PharmaCore.Api.Modules.Employees.Interfaces;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.Api.Modules.Employees.Services;

public sealed class EmployeeService(
    PharmaCoreDbContext dbContext,
    IIdentityPublicReadService identityRead,
    IIdentityLifecycleService identityLifecycle,
    IEmployeeIdentityLinkService linkService,
    IAuditService auditService,
    IAuditQueryService auditQuery,
    ICurrentUserContext currentUser,
    IClock clock) : IEmployeeService
{
    public async Task<PagedResult<EmployeeListResponse>> QueryAsync(QueryEmployeesRequest request, CancellationToken cancellationToken = default)
    {
        var query = dbContext.Employees.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            var legacyId = long.TryParse(search, out var parsedLegacyId) ? parsedLegacyId : (long?)null;
            query = query.Where(item => (item.EmployeeCode != null && item.EmployeeCode.Contains(search)) || item.NameAr.Contains(search) || (item.NameEn != null && item.NameEn.Contains(search)) || (legacyId.HasValue && item.LegacyEmployeeId == legacyId.Value));
        }
        if (request.Status.HasValue) query = query.Where(item => item.Status == request.Status.Value);
        if (request.JobId.HasValue) query = query.Where(item => item.JobId == request.JobId.Value);
        if (request.HasAccount.HasValue) query = query.Where(item => request.HasAccount.Value ? item.UserAccountId.HasValue : !item.UserAccountId.HasValue);
        var page = request.ToPageRequest();
        var total = await query.CountAsync(cancellationToken);
        var employees = await query.OrderBy(item => item.NameAr).ThenBy(item => item.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        var tokens = await dbContext.Employees.AsNoTracking().Where(item => employees.Select(employee => employee.Id).Contains(item.Id)).Select(item => new { item.Id, Token = EF.Property<uint>(item, "xmin") }).ToDictionaryAsync(item => item.Id, item => item.Token, cancellationToken);
        return new PagedResult<EmployeeListResponse>(await MapListAsync(employees, tokens, CanViewSalary(), cancellationToken), page.Page, page.PageSize, total);
    }

    public async Task<EmployeeResponse> GetAsync(Guid employeeId, CancellationToken cancellationToken = default)
    {
        var employee = await dbContext.Employees.SingleOrDefaultAsync(item => item.Id == employeeId, cancellationToken) ?? throw new ApplicationNotFoundException("الموظف غير موجود.");
        var account = employee.UserAccountId.HasValue ? await identityRead.GetUserAccountSummaryAsync(employee.UserAccountId.Value, cancellationToken) : null;
        var job = employee.JobId.HasValue ? await dbContext.Jobs.AsNoTracking().SingleOrDefaultAsync(item => item.Id == employee.JobId.Value, cancellationToken) : null;
        var includeSensitive = currentUser.HasPermission("employees.sensitive.view");
        if (includeSensitive)
        {
            auditService.Record(new AuditEventData("EMPLOYEE_SENSITIVE_VIEWED", "employees", "employee_detail", "SUCCESS", EmployeeId: employee.Id, LegacyEmployeeId: employee.LegacyEmployeeId, ResourceType: "employee", ResourceId: employee.Id.ToString(), Reason: "SENSITIVE_PERMISSION"));
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        return Map(employee, job, account, includeSensitive, CanViewSalary());
    }

    public async Task<EmployeeResponse> CreateAsync(CreateEmployeeRequest request, CancellationToken cancellationToken = default)
    {
        Validate(request.NameAr, request.EmployeeCode);
        await EnsureCodeAvailableAsync(request.EmployeeCode, null, cancellationToken);
        await EnsureJobAsync(request.JobId, cancellationToken);
        var now = clock.UtcNow;
        var employee = new Employee { Id = Guid.NewGuid(), NameAr = request.NameAr.Trim(), EmployeeCode = request.EmployeeCode.Trim(), NameEn = Clean(request.NameEn), PhoneNumber = Clean(request.PhoneNumber), HiredOn = request.HiredOn, JobId = request.JobId, Status = EmploymentStatus.Active, StatusSource = EmploymentStatusSource.Modern, LegacyIsActive = false, CreatedAtUtc = now, UpdatedAtUtc = now };
        dbContext.Employees.Add(employee);
        auditService.Record(new AuditEventData("EMPLOYEE_CREATED", "employees", "employee_create", "SUCCESS", EmployeeId: employee.Id, ResourceType: "employee", ResourceId: employee.Id.ToString(), After: SafeEvidence(employee)));
        await dbContext.SaveChangesAsync(cancellationToken);
        return Map(employee, null, null, currentUser.HasPermission("employees.sensitive.view"), CanViewSalary());
    }

    public async Task<EmployeeResponse> UpdateAsync(Guid employeeId, UpdateEmployeeRequest request, CancellationToken cancellationToken = default)
    {
        Validate(request.NameAr, request.EmployeeCode);
        var employee = await dbContext.Employees.SingleOrDefaultAsync(item => item.Id == employeeId, cancellationToken) ?? throw new ApplicationNotFoundException("الموظف غير موجود.");
        await EnsureCodeAvailableAsync(request.EmployeeCode, employeeId, cancellationToken);
        if (request.JobIdProvided) await EnsureJobAsync(request.JobId, cancellationToken);
        if (request.PhoneNumberProvided && !currentUser.HasPermission("employees.sensitive.view")) throw new ApplicationForbiddenException("لا تملك صلاحية تعديل بيانات الاتصال الحساسة.");
        var before = SafeEvidence(employee);
        dbContext.Entry(employee).Property<uint>("xmin").OriginalValue = request.ConcurrencyToken;
        employee.NameAr = request.NameAr.Trim(); employee.EmployeeCode = request.EmployeeCode.Trim();
        if (request.NameEnProvided) employee.NameEn = Clean(request.NameEn);
        if (request.PhoneNumberProvided) employee.PhoneNumber = Clean(request.PhoneNumber);
        if (request.HiredOnProvided) employee.HiredOn = request.HiredOn;
        if (request.JobIdProvided) employee.JobId = request.JobId;
        employee.UpdatedAtUtc = clock.UtcNow;
        auditService.Record(new AuditEventData("EMPLOYEE_UPDATED", "employees", "employee_edit", "SUCCESS", EmployeeId: employee.Id, LegacyEmployeeId: employee.LegacyEmployeeId, ResourceType: "employee", ResourceId: employee.Id.ToString(), Before: before, After: SafeEvidence(employee)));
        await SaveWithConcurrencyAsync(cancellationToken);
        return await GetAsync(employeeId, cancellationToken);
    }

    public async Task<EmployeeResponse> SetMonthlySalaryAsync(Guid employeeId, SetMonthlySalaryRequest request, CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission("employees.salary.manage")) throw new ApplicationForbiddenException();
        if (string.IsNullOrWhiteSpace(request.Reason)) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["reason"] = ["سبب تعديل الراتب مطلوب."] });
        decimal? amount = null;
        if (!string.IsNullOrWhiteSpace(request.AmountText))
        {
            if (!decimal.TryParse(request.AmountText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var parsed) || parsed <= 0 || (decimal.GetBits(parsed)[3] >> 16 & 0x7F) > 4)
                throw new ApplicationValidationException(new Dictionary<string, string[]> { ["amountText"] = ["اكتب راتبًا شهريًا موجبًا حتى 4 منازل عشرية، أو اتركه فارغًا لإزالة الإعداد الحالي."] });
            amount = parsed;
        }
        var employee = await dbContext.Employees.SingleOrDefaultAsync(x => x.Id == employeeId, cancellationToken) ?? throw new ApplicationNotFoundException("الموظف غير موجود.");
        dbContext.Entry(employee).Property<uint>("xmin").OriginalValue = request.ConcurrencyToken;
        var before = employee.MonthlySalary?.ToString("0.####", CultureInfo.InvariantCulture);
        employee.MonthlySalary = amount;
        employee.UpdatedAtUtc = clock.UtcNow;
        auditService.Record(new AuditEventData("EMPLOYEE_MONTHLY_SALARY_CHANGED", "employees", "employee_salary_config", "SUCCESS", EmployeeId: employee.Id, LegacyEmployeeId: employee.LegacyEmployeeId, ResourceType: "employee", ResourceId: employee.Id.ToString(), Reason: request.Reason.Trim(), Before: AuditEvidence.Fields(("monthlySalaryText", before)), After: AuditEvidence.Fields(("monthlySalaryText", amount?.ToString("0.####", CultureInfo.InvariantCulture)))));
        await SaveWithConcurrencyAsync(cancellationToken);
        return await GetAsync(employeeId, cancellationToken);
    }

    public async Task<EmployeeResponse> ChangeStatusAsync(Guid employeeId, ChangeEmployeeStatusRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Reason)) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["reason"] = ["سبب تغيير الحالة مطلوب."] });
        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var employee = await dbContext.Employees.SingleOrDefaultAsync(item => item.Id == employeeId, cancellationToken) ?? throw new ApplicationNotFoundException("الموظف غير موجود.");
        dbContext.Entry(employee).Property<uint>("xmin").OriginalValue = request.ConcurrencyToken;
        var before = employee.Status;
        employee.Status = request.Status; employee.UpdatedAtUtc = clock.UtcNow;
        if (request.Status is EmploymentStatus.Suspended or EmploymentStatus.Retired or EmploymentStatus.Deactivated && employee.UserAccountId.HasValue)
        {
            await identityLifecycle.SuspendAccountAsync(employee.UserAccountId.Value, employee.Id, employee.LegacyEmployeeId, request.Reason.Trim(), cancellationToken);
        }
        auditService.Record(new AuditEventData("EMPLOYEE_STATUS_CHANGED", "employees", "employee_status", "SUCCESS", EmployeeId: employee.Id, LegacyEmployeeId: employee.LegacyEmployeeId, TargetUserId: employee.UserAccountId, Reason: request.Reason.Trim(), Before: AuditEvidence.Fields(("status", before.ToString())), After: AuditEvidence.Fields(("status", request.Status.ToString()))));
        await SaveWithConcurrencyAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(employeeId, cancellationToken);
    }

    public async Task LinkAccountAsync(Guid employeeId, LinkEmployeeAccountRequest request, CancellationToken cancellationToken = default)
    {
        EnsureReason(request.Reason);
        var summary = await identityRead.GetUserAccountSummaryAsync(request.UserAccountId, cancellationToken) ?? throw new ApplicationNotFoundException("حساب المستخدم غير موجود.");
        if (!string.Equals(summary.Status, "Active", StringComparison.Ordinal)) throw new ApplicationConflictException("لا يمكن ربط موظف بحساب غير نشط.");
        await linkService.LinkAsync(employeeId, request.UserAccountId, cancellationToken);
        var employee = await dbContext.Employees.AsNoTracking().SingleAsync(item => item.Id == employeeId, cancellationToken);
        auditService.Record(new AuditEventData("EMPLOYEE_ACCOUNT_LINKED", "employees", "employee_account_link", "SUCCESS", TargetUserId: request.UserAccountId, EmployeeId: employeeId, LegacyEmployeeId: employee.LegacyEmployeeId, Reason: request.Reason, After: AuditEvidence.Fields(("username", summary.Username))));
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UnlinkAccountAsync(Guid employeeId, string reason, CancellationToken cancellationToken = default)
    {
        EnsureReason(reason);
        var employee = await dbContext.Employees.SingleOrDefaultAsync(item => item.Id == employeeId, cancellationToken) ?? throw new ApplicationNotFoundException("الموظف غير موجود.");
        if (!employee.UserAccountId.HasValue) return;
        var oldAccount = employee.UserAccountId.Value;
        await linkService.UnlinkAsync(employeeId, oldAccount, cancellationToken);
        auditService.Record(new AuditEventData("EMPLOYEE_ACCOUNT_UNLINKED", "employees", "employee_account_unlink", "SUCCESS", TargetUserId: oldAccount, EmployeeId: employeeId, LegacyEmployeeId: employee.LegacyEmployeeId, Reason: reason));
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<JobResponse>> GetJobsAsync(CancellationToken cancellationToken = default)
        => await dbContext.Jobs.AsNoTracking().Where(item => item.IsActive).OrderBy(item => item.Code).Select(item => new JobResponse(item.Id, item.LegacyJobId, item.Code, item.NameAr, item.NameEn, item.IsActive)).ToListAsync(cancellationToken);

    public async Task<PagedResult<UserAccountSummaryResponse>> GetAccountsAsync(QueryEmployeeAccountsRequest request, CancellationToken cancellationToken = default)
        => MapAccounts(await identityRead.QueryUserAccountSummariesAsync(new QueryUserAccountSummariesRequest(request.Page, request.PageSize, request.Search), cancellationToken));

    public Task<PagedResult<AuditEventResponse>> GetHistoryAsync(Guid employeeId, int page, int pageSize, CancellationToken cancellationToken = default)
        => auditQuery.QueryAsync(currentUser.UserId!.Value, new AuditQueryRequest(page, pageSize, EmployeeId: employeeId), cancellationToken);

    private async Task<IReadOnlyList<EmployeeListResponse>> MapListAsync(IReadOnlyList<Employee> employees, IReadOnlyDictionary<Guid, uint> tokens, bool includeSalary, CancellationToken cancellationToken)
    {
        var accountIds = employees.Where(item => item.UserAccountId.HasValue).Select(item => item.UserAccountId!.Value).Distinct().ToArray();
        var accounts = await identityRead.GetUserAccountSummariesByIdsAsync(accountIds, cancellationToken);
        var accountMap = accounts.Where(item => accountIds.Contains(item.Id)).ToDictionary(item => item.Id);
        var jobIds = employees.Where(item => item.JobId.HasValue).Select(item => item.JobId!.Value).Distinct().ToArray();
        var jobs = await dbContext.Jobs.AsNoTracking().Where(item => jobIds.Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken);
        return employees.Select(item => new EmployeeListResponse(item.Id, item.LegacyEmployeeId, item.EmployeeCode, item.NameAr, item.NameEn, item.Status, item.StatusSource, item.JobId.HasValue && jobs.TryGetValue(item.JobId.Value, out var job) ? MapJob(job) : null, item.UserAccountId.HasValue && accountMap.TryGetValue(item.UserAccountId.Value, out var account) ? MapAccount(account) : null, tokens.GetValueOrDefault(item.Id), includeSalary ? Format(item.MonthlySalary) : null)).ToList();
    }

    private EmployeeResponse Map(Employee employee, Job? job, UserAccountSummary? account, bool includeSensitive, bool includeSalary) => new(employee.Id, employee.LegacyEmployeeId, employee.EmployeeCode, employee.NameAr, employee.NameEn, includeSensitive ? employee.PhoneNumber : null, employee.HiredOn, employee.Status, employee.StatusSource, employee.LegacyIsActive, job is null ? null : MapJob(job), account is null ? null : MapAccount(account), TokenFromEntry(employee), employee.CreatedAtUtc, employee.UpdatedAtUtc, includeSalary ? Format(employee.MonthlySalary) : null);
    private static string? Format(decimal? value) => value?.ToString("0.####", CultureInfo.InvariantCulture);
    private bool CanViewSalary() => currentUser.HasPermission("employees.salary.view") || currentUser.HasPermission("employees.salary.manage");
    private static JobResponse MapJob(Job item) => new(item.Id, item.LegacyJobId, item.Code, item.NameAr, item.NameEn, item.IsActive);
    private static UserAccountSummaryResponse MapAccount(UserAccountSummary item) => new(item.Id, item.Username, item.DisplayName, item.Status);
    private uint TokenFromEntry(Employee item) => dbContext.Entry(item).Property<uint>("xmin").CurrentValue;
    private AuditEvidence SafeEvidence(Employee item) => AuditEvidence.Fields(("employeeCode", item.EmployeeCode), ("nameAr", item.NameAr), ("nameEn", item.NameEn), ("hiredOn", item.HiredOn), ("jobId", item.JobId), ("status", item.Status.ToString()));
    private static void EnsureReason(string? reason) { if (string.IsNullOrWhiteSpace(reason)) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["reason"] = ["سبب الإجراء مطلوب."] }); }
    private static PagedResult<UserAccountSummaryResponse> MapAccounts(PagedResult<UserAccountSummary> result) => new(result.Items.Select(MapAccount).ToList(), result.Page, result.PageSize, result.TotalCount);
    private async Task EnsureCodeAvailableAsync(string code, Guid? currentId, CancellationToken cancellationToken) { if (await dbContext.Employees.AnyAsync(item => item.EmployeeCode == code.Trim() && item.Id != currentId, cancellationToken)) throw new ApplicationConflictException("كود الموظف مستخدم بالفعل."); }
    private async Task EnsureJobAsync(Guid? jobId, CancellationToken cancellationToken) { if (jobId.HasValue && !await dbContext.Jobs.AnyAsync(item => item.Id == jobId.Value && item.IsActive, cancellationToken)) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["jobId"] = ["الوظيفة غير موجودة أو غير متاحة."] }); }
    private static void Validate(string nameAr, string code) { var errors = new Dictionary<string, string[]>(); if (string.IsNullOrWhiteSpace(nameAr)) errors["nameAr"] = ["اسم الموظف بالعربية مطلوب."]; if (string.IsNullOrWhiteSpace(code)) errors["employeeCode"] = ["كود الموظف مطلوب."]; if (errors.Count > 0) throw new ApplicationValidationException(errors); }
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private async Task SaveWithConcurrencyAsync(CancellationToken cancellationToken) { try { await dbContext.SaveChangesAsync(cancellationToken); } catch (DbUpdateConcurrencyException) { throw new ApplicationConflictException("تم تعديل الموظف من مستخدم آخر. أعد تحميل البيانات ثم حاول مرة أخرى."); } }
}
