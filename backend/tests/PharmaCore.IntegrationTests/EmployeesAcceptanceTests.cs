using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Identity.DTOs;

namespace PharmaCore.IntegrationTests;

public sealed class EmployeesAcceptanceTests
{
    [Fact]
    public async Task Monthly_salary_snapshots_payments_and_financial_reversals_reconcile()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/employees/salaries/monthly?year=2026&month=12")).StatusCode);
        await LoginAndChangePasswordAsync(client);
        var restrictedLogin = $"salary-cashier-{Guid.NewGuid():N}"[..25];
        var restrictedCreate = await client.PostAsJsonAsync("/api/users", new CreateUserRequest(restrictedLogin, "كاشير بدون صلاحيات المرتبات"));
        Assert.Equal(HttpStatusCode.Created, restrictedCreate.StatusCode);
        var restrictedUser = await restrictedCreate.Content.ReadFromJsonAsync<JsonElement>();
        var restrictedId = restrictedUser.GetProperty("user").GetProperty("id").GetGuid();
        var temporaryPassword = restrictedUser.GetProperty("temporaryPassword").GetString()!;
        var roles = await client.GetFromJsonAsync<JsonElement>("/api/roles");
        var cashierRole = roles.EnumerateArray().Single(x => x.GetProperty("code").GetString() == "CASHIER").GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync($"/api/users/{restrictedId}/roles/{cashierRole}", null)).StatusCode);
        using var restrictedClient = CreateClient(factory);
        Assert.Equal(HttpStatusCode.OK, (await restrictedClient.PostAsJsonAsync("/api/auth/login", new LoginRequest(restrictedLogin, temporaryPassword))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await restrictedClient.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest(temporaryPassword, "SalaryCheck123!", "SalaryCheck123!"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await restrictedClient.GetAsync("/api/employees/salaries/monthly?year=2026&month=12")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await restrictedClient.GetAsync("/api/reports/operating-result?year=2026&month=12&page=1&pageSize=25")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await restrictedClient.GetAsync("/api/reports/operating-result/export.csv?year=2026&month=12")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await restrictedClient.PostAsJsonAsync("/api/employees/salaries/payments", new { obligationId = Guid.NewGuid(), accountId = Guid.NewGuid(), amountText = "1", paymentDate = "2026-12-17", idempotencyKey = Guid.NewGuid().ToString() })).StatusCode);
        var created = await client.PostAsJsonAsync("/api/employees", new { nameAr = "موظف مرتب اختباري", employeeCode = "INT-SAL-001" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var employee = await created.Content.ReadFromJsonAsync<JsonElement>();
        var employeeId = employee.GetProperty("id").GetGuid();
        Assert.Equal(JsonValueKind.Null, employee.GetProperty("monthlySalaryText").ValueKind);
        var accountId = Guid.NewGuid();
        var alternateAccountId = Guid.NewGuid();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var ownerId = await db.UserAccounts.Where(x => x.Username == "owner").Select(x => x.Id).SingleAsync();
            var store = new StoreLocation { Id = Guid.NewGuid(), Code = $"R3-SAL-{Guid.NewGuid():N}"[..20], NameAr = "مخزن اختبار الرواتب", Lifecycle = StoreLocationLifecycle.Active, CreatedByUserId = ownerId, UpdatedByUserId = ownerId, CreatedAtUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow };
            db.StoreLocations.Add(store);
            db.FinancialAccounts.Add(new FinancialAccount { Id = accountId, StoreLocationId = store.Id, Type = FinancialAccountType.CashDrawer, Name = $"درج رواتب {Guid.NewGuid():N}"[..18], Currency = "EGP", IsActive = true, CreatedByUserId = ownerId, CreatedAtUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow });
            db.FinancialAccounts.Add(new FinancialAccount { Id = alternateAccountId, StoreLocationId = store.Id, Type = FinancialAccountType.CashDrawer, Name = $"درج بديل {Guid.NewGuid():N}"[..18], Currency = "EGP", IsActive = true, CreatedByUserId = ownerId, CreatedAtUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }
        Guid salariesCategoryId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            salariesCategoryId = await db.FinancialCategories.Where(x => x.Code == "SALARIES").Select(x => x.Id).SingleAsync();
        }
        var token = employee.GetProperty("concurrencyToken").GetUInt32();
        var configuredResponse = await client.PutAsJsonAsync($"/api/employees/{employeeId}/monthly-salary", new { amountText = "1000.25", concurrencyToken = token, reason = "اتفاق الراتب الشهري" });
        Assert.Equal(HttpStatusCode.OK, configuredResponse.StatusCode);
        var configured = await configuredResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("1000.25", configured.GetProperty("monthlySalaryText").GetString());
        var preparedResponse = await client.PostAsJsonAsync("/api/employees/salaries/monthly/prepare", new { year = 2026, month = 12 });
        Assert.Equal(HttpStatusCode.OK, preparedResponse.StatusCode);
        var prepared = await preparedResponse.Content.ReadFromJsonAsync<JsonElement>();
        var obligation = prepared.GetProperty("employees").EnumerateArray().Single(x => x.GetProperty("employeeId").GetGuid() == employeeId);
        var obligationId = obligation.GetProperty("obligationId").GetGuid();
        Assert.Equal("1000.25", obligation.GetProperty("agreedAmountText").GetString());
        var laterSalary = await client.PutAsJsonAsync($"/api/employees/{employeeId}/monthly-salary", new { amountText = "1500", concurrencyToken = configured.GetProperty("concurrencyToken").GetUInt32(), reason = "تعديل الراتب للشهر القادم" });
        Assert.Equal(HttpStatusCode.OK, laterSalary.StatusCode);
        var repeatedPreparation = await client.PostAsJsonAsync("/api/employees/salaries/monthly/prepare", new { year = 2026, month = 12 });
        Assert.Equal(HttpStatusCode.OK, repeatedPreparation.StatusCode);
        Assert.Equal("1000.25", (await repeatedPreparation.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("employees").EnumerateArray().Single(x => x.GetProperty("employeeId").GetGuid() == employeeId).GetProperty("agreedAmountText").GetString());

        var firstKey = Guid.NewGuid().ToString();
        var firstRequest = new { obligationId, accountId, amountText = "400.10", paymentDate = "2026-12-17", idempotencyKey = firstKey };
        var first = await client.PostAsJsonAsync("/api/employees/salaries/payments", firstRequest);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var firstBody = await first.Content.ReadFromJsonAsync<JsonElement>();
        var repeated = await client.PostAsJsonAsync("/api/employees/salaries/payments", firstRequest);
        Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
        Assert.Equal(firstBody.GetProperty("id").GetGuid(), (await repeated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());
        var sameKeyDifferentAccount = await client.PostAsJsonAsync("/api/employees/salaries/payments", new { obligationId, accountId = alternateAccountId, amountText = "400.10", paymentDate = "2026-12-17", idempotencyKey = firstKey });
        Assert.Equal(HttpStatusCode.Conflict, sameKeyDifferentAccount.StatusCode);
        await using (var retryScope = factory.Services.CreateAsyncScope())
            Assert.Equal(1, await retryScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>().SalaryPayments.CountAsync(x => x.IdempotencyKey == firstKey));
        var tooMuch = await client.PostAsJsonAsync("/api/employees/salaries/payments", new { obligationId, accountId, amountText = "700.16", paymentDate = "2026-12-17", idempotencyKey = Guid.NewGuid().ToString() });
        Assert.Equal(HttpStatusCode.Conflict, tooMuch.StatusCode);
        var final = await client.PostAsJsonAsync("/api/employees/salaries/payments", new { obligationId, accountId, amountText = "600.15", paymentDate = "2026-12-17", idempotencyKey = Guid.NewGuid().ToString() });
        Assert.Equal(HttpStatusCode.OK, final.StatusCode);
        var summary = await client.GetFromJsonAsync<JsonElement>("/api/employees/salaries/monthly?year=2026&month=12");
        var row = summary.GetProperty("employees").EnumerateArray().Single(x => x.GetProperty("employeeId").GetGuid() == employeeId);
        Assert.Equal("1000.25", row.GetProperty("paidAmountText").GetString());
        Assert.Equal("0", row.GetProperty("remainingAmountText").GetString());

        var financialDocumentId = firstBody.GetProperty("financialDocumentId").GetGuid();
        var reversed = await client.PostAsJsonAsync($"/api/cash-financial/documents/{financialDocumentId}/reverse", new { reason = "تصحيح دفعة اختبار", idempotencyKey = Guid.NewGuid().ToString() });
        Assert.Equal(HttpStatusCode.OK, reversed.StatusCode);
        summary = await client.GetFromJsonAsync<JsonElement>("/api/employees/salaries/monthly?year=2026&month=12");
        row = summary.GetProperty("employees").EnumerateArray().Single(x => x.GetProperty("employeeId").GetGuid() == employeeId);
        Assert.Equal("600.15", row.GetProperty("paidAmountText").GetString());
        Assert.Equal("400.1", row.GetProperty("remainingAmountText").GetString());
        var operatingResult = await client.GetFromJsonAsync<JsonElement>("/api/reports/operating-result?year=2026&month=12&page=1&pageSize=25");
        var operatingPeriod = operatingResult.GetProperty("current");
        Assert.Equal("1000.25", operatingPeriod.GetProperty("monthlySalaryObligationsText").GetString());
        Assert.Equal("600.15", operatingPeriod.GetProperty("salaryPaymentsText").GetString());
        Assert.Equal("400.1", operatingPeriod.GetProperty("unpaidSalaryText").GetString());
        Assert.Equal("0", operatingPeriod.GetProperty("classifiedOperatingExpensesText").GetString());
        // Isolated fixture: no sale lines in the period, so cost coverage is
        // vacuously complete and the operating result is the salary obligation.
        Assert.True(operatingPeriod.GetProperty("costCoverageComplete").GetBoolean());
        Assert.Equal("-1000.25", operatingPeriod.GetProperty("operatingResultText").GetString());
        await using var verifyScope = factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(2, await verifyDb.SalaryPayments.CountAsync(x => x.ObligationId == obligationId));
        Assert.Equal(2, await verifyDb.FinancialDocuments.CountAsync(x => x.EmployeeId == employeeId && x.CategoryId == salariesCategoryId));
        Assert.Equal(3, await verifyDb.AccountMovements.CountAsync(x => x.AccountId == accountId));
        Assert.Equal(-600.15m, await verifyDb.AccountMovements.Where(x => x.AccountId == accountId).SumAsync(x => x.Amount));
    }

    [Fact]
    public async Task Employee_list_and_detail_return_real_xmin_and_edit_preserves_omitted_fields()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);

        var create = await client.PostAsJsonAsync("/api/employees", new
        {
            nameAr = "موظف اختبار الترحيل",
            employeeCode = "INT-EMP-001",
            phoneNumber = "01012345678",
            hiredOn = "2024-05-12"
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<JsonElement>();
        var employeeId = created.GetProperty("id").GetGuid();
        var token = created.GetProperty("concurrencyToken").GetUInt32();
        Assert.True(token > 0);
        Assert.Equal("Modern", created.GetProperty("statusSource").GetString());

        var list = await client.GetFromJsonAsync<JsonElement>("/api/employees?page=1&pageSize=25");
        var listed = list.GetProperty("items").EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == employeeId);
        Assert.True(listed.GetProperty("concurrencyToken").GetUInt32() > 0);

        var update = await client.PutAsJsonAsync($"/api/employees/{employeeId}", new
        {
            nameAr = "موظف اختبار الترحيل بعد التعديل",
            employeeCode = "INT-EMP-001",
            concurrencyToken = token
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var updated = await update.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("01012345678", updated.GetProperty("phoneNumber").GetString());
        Assert.Equal("2024-05-12", updated.GetProperty("hiredOn").GetString());

        var clearPhone = await client.PutAsJsonAsync($"/api/employees/{employeeId}", new
        {
            nameAr = "موظف اختبار الترحيل بعد المسح",
            employeeCode = "INT-EMP-001",
            phoneNumber = (string?)null,
            concurrencyToken = updated.GetProperty("concurrencyToken").GetUInt32()
        });
        Assert.Equal(HttpStatusCode.OK, clearPhone.StatusCode);
        var cleared = await clearPhone.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("phoneNumber").ValueKind);
    }

    [Fact]
    public async Task Stale_employee_update_is_rejected_and_account_lookup_is_bounded()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var create = await client.PostAsJsonAsync("/api/employees", new { nameAr = "موظف اختبار التعارض", employeeCode = "INT-EMP-002" });
        var created = await create.Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetGuid();
        var token = created.GetProperty("concurrencyToken").GetUInt32();

        var first = await client.PutAsJsonAsync($"/api/employees/{id}", new { nameAr = "التعديل الأول", employeeCode = "INT-EMP-002", concurrencyToken = token });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var current = await first.Content.ReadFromJsonAsync<JsonElement>();
        var stale = await client.PutAsJsonAsync($"/api/employees/{id}", new { nameAr = "تعديل قديم", employeeCode = "INT-EMP-002", concurrencyToken = token });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.True(current.GetProperty("concurrencyToken").GetUInt32() > token);

        var accounts = await client.GetFromJsonAsync<JsonElement>("/api/employees/accounts?page=1&pageSize=1");
        Assert.True(accounts.GetProperty("items").GetArrayLength() <= 1);
        Assert.Equal(1, accounts.GetProperty("pageSize").GetInt32());
    }

    [Fact]
    public async Task Suspending_an_employee_cannot_remove_the_last_owner_account()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var create = await client.PostAsJsonAsync("/api/employees", new { nameAr = "موظف مالك الاختبار", employeeCode = "INT-EMP-003" });
        var created = await create.Content.ReadFromJsonAsync<JsonElement>();
        var employeeId = created.GetProperty("id").GetGuid();
        var ownerId = await GetOwnerIdAsync(factory);

        var missingReason = await client.PostAsJsonAsync($"/api/employees/{employeeId}/account", new { userAccountId = ownerId, reason = "" });
        Assert.Equal(HttpStatusCode.BadRequest, missingReason.StatusCode);
        var link = await client.PostAsJsonAsync($"/api/employees/{employeeId}/account", new { userAccountId = ownerId, reason = "اختبار ربط حساب المالك" });
        Assert.Equal(HttpStatusCode.NoContent, link.StatusCode);
        var repeatedLink = await client.PostAsJsonAsync($"/api/employees/{employeeId}/account", new { userAccountId = ownerId, reason = "اختبار إعادة ربط الحساب نفسه" });
        Assert.Equal(HttpStatusCode.NoContent, repeatedLink.StatusCode);
        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/employees/{employeeId}");
        var suspend = await client.PostAsJsonAsync($"/api/employees/{employeeId}/status", new { status = "Suspended", concurrencyToken = detail.GetProperty("concurrencyToken").GetUInt32(), reason = "اختبار حماية آخر مالك" });
        Assert.Equal(HttpStatusCode.Conflict, suspend.StatusCode);

        var account = await GetOwnerAccountAsync(factory);
        Assert.Equal("Active", account.Status.ToString());
        var after = await client.GetFromJsonAsync<JsonElement>($"/api/employees/{employeeId}");
        Assert.Equal("Active", after.GetProperty("status").GetString());
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.True(await db.SecurityAuditLogs.AnyAsync(item => item.EventType == "EMPLOYEE_ACCOUNT_LINKED" && item.EmployeeId == employeeId));
        Assert.DoesNotContain(await db.SecurityAuditLogs.Select(item => new { item.BeforeJson, item.AfterJson }).ToListAsync(), item => (item.BeforeJson?.Contains("password", StringComparison.OrdinalIgnoreCase) ?? false) || (item.AfterJson?.Contains("password", StringComparison.OrdinalIgnoreCase) ?? false));
    }

    private static async Task<PharmaCoreWebApplicationFactory> CreateFactoryWithOwnerAsync()
    {
        var factory = new PharmaCoreWebApplicationFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await db.Database.MigrateAsync();
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE salary_payments, monthly_salary_obligations, financial_documents, account_movements, sale_return_lines, sale_returns, sale_lines, sale_documents, stock_movements, employees, employee_jobs, security_audit_log, user_permission_overrides, user_roles, role_permissions, user_sessions, user_credentials, user_accounts CASCADE");
        await scope.ServiceProvider.GetRequiredService<IBootstrapService>().BootstrapAsync(new BootstrapRequest("owner", "مالك اختبار الموظفين", "Owner1234!"));
        return factory;
    }

    private static HttpClient CreateClient(PharmaCoreWebApplicationFactory factory)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
        return client;
    }

    private static async Task LoginAndChangePasswordAsync(HttpClient client)
    {
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("owner", "Owner1234!"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest("Owner1234!", "Owner1234!New", "Owner1234!New"))).StatusCode);
    }

    private static async Task<Guid> GetOwnerIdAsync(PharmaCoreWebApplicationFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>().UserAccounts.Select(item => item.Id).SingleAsync();
    }

    private static async Task<PharmaCore.Api.Modules.Identity.Entities.UserAccount> GetOwnerAccountAsync(PharmaCoreWebApplicationFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>().UserAccounts.AsNoTracking().SingleAsync();
    }
}
