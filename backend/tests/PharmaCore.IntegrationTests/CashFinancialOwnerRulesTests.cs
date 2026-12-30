using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.DTOs;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.CashFinancial.Services;
using PharmaCore.Api.Modules.Customers.Entities;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;

namespace PharmaCore.IntegrationTests;

/// <summary>
/// Owner rules for CashFinancial + Customers + Identity: signed customer balance
/// (عليه/له/خالص) aggregated server-side beyond one page, free-amount collection
/// with FIFO + credit surplus + advance deposit, paying from customer credit,
/// optional customer/supplier limits (null = open), supplier overpayment credit,
/// flexible shifts, one-step expenses, and per-user discount caps.
/// Runs only against a verified disposable pharmacore_test_* database.
/// </summary>
[Collection("CashFinancialOwnerRules")]
public sealed class CashFinancialOwnerRulesTests
{
    [Fact]
    public async Task Customer_balance_collection_credit_and_limits_follow_owner_rules()
    {
        await using var fixture = await CreateFixtureAsync();
        var client = fixture.Client;

        // 30 open receivables: balance must aggregate all of them, not a 25-row page.
        var balance = await GetJsonAsync(client, $"/api/cash-financial/customers/{fixture.CustomerId}/balance");
        Assert.Equal("300", balance.GetProperty("balanceText").GetString());
        Assert.Equal("OWED_BY_CUSTOMER", balance.GetProperty("direction").GetString());
        Assert.Equal("عليه", balance.GetProperty("directionText").GetString());
        Assert.Equal("300", balance.GetProperty("owedText").GetString());
        Assert.Equal("0", balance.GetProperty("creditText").GetString());
        Assert.Equal(JsonValueKind.Null, balance.GetProperty("creditLimitText").ValueKind);
        Assert.Equal(30, balance.GetProperty("openReceivableCount").GetInt32());

        // Overpay 1500 against 300 owed: FIFO across all invoices, 1200 becomes له.
        var collection = await PostJsonAsync(client, "/api/cash-financial/collections", new
        {
            customerId = fixture.CustomerId,
            storeLocationId = fixture.StoreId,
            amountText = "1500",
            method = "CashDrawer",
            idempotencyKey = "owner-collect-overpay",
        });
        Assert.Equal("300", collection.GetProperty("customerBalanceBeforeText").GetString());
        Assert.Equal("-1200", collection.GetProperty("customerBalanceAfterText").GetString());
        Assert.Equal("OWED_TO_CUSTOMER", collection.GetProperty("customerBalanceDirectionAfter").GetString());
        Assert.Equal("1200", collection.GetProperty("creditCreatedText").GetString());
        Assert.Equal(30, collection.GetProperty("allocations").GetArrayLength());

        balance = await GetJsonAsync(client, $"/api/cash-financial/customers/{fixture.CustomerId}/balance");
        Assert.Equal("-1200", balance.GetProperty("balanceText").GetString());
        Assert.Equal("له", balance.GetProperty("directionText").GetString());

        // Advance deposit (توريد) at zero balance for a second customer.
        var deposit = await PostJsonAsync(client, "/api/cash-financial/collections", new
        {
            customerId = fixture.SecondCustomerId,
            storeLocationId = fixture.StoreId,
            amount = "1000",
            method = "VodafoneCash",
            accountId = fixture.VodafoneAccountId,
            idempotencyKey = "owner-deposit-zero",
        });
        Assert.Equal("0", deposit.GetProperty("customerBalanceBeforeText").GetString());
        Assert.Equal("-1000", deposit.GetProperty("customerBalanceAfterText").GetString());
        Assert.Equal("1000", deposit.GetProperty("creditCreatedText").GetString());

        // Pay a later sale from the له balance (CustomerCredit tender, FIFO).
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var cash = CreateCashService(scope, fixture.OwnerId);
            var settlement = await cash.PostSaleSettlementAsync(new SaleSettlementRequest(
                Guid.NewGuid(), fixture.StoreId, fixture.CustomerId, "600",
                [new SaleSettlementAllocation(SaleTenderMethod.CustomerCredit, "500"),
                 new SaleSettlementAllocation(SaleTenderMethod.CashDrawer, "100")],
                "owner-sale-from-credit"));
            Assert.Equal("500", settlement.CustomerCreditUsedText);
            Assert.Equal("-1200", settlement.CustomerBalanceBeforeText);
            Assert.Equal("-700", settlement.CustomerBalanceAfterText);
            Assert.Equal("100", settlement.CollectedText);
        }

        // Optional limit: set 100, an آجل sale that would pass it is blocked with numbers.
        var customer = await GetJsonAsync(client, $"/api/customers/{fixture.CustomerId}");
        var token = customer.GetProperty("concurrencyToken").GetUInt32();
        using (var put = await client.PutAsJsonAsync($"/api/customers/{fixture.CustomerId}", new
        {
            nameAr = "عميل اختبار الحسابات",
            creditEligible = true,
            creditLimitText = "100",
            concurrencyToken = token,
        }))
        {
            Assert.True(put.StatusCode == HttpStatusCode.OK, await put.Content.ReadAsStringAsync());
        }

        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var cash = CreateCashService(scope, fixture.OwnerId);
            var blocked = await Assert.ThrowsAsync<ApplicationBlockedException>(() =>
                cash.PostSaleSettlementAsync(new SaleSettlementRequest(
                    Guid.NewGuid(), fixture.StoreId, fixture.CustomerId, "1000",
                    [new SaleSettlementAllocation(SaleTenderMethod.Credit, "1000")],
                    "owner-sale-over-limit")));
            Assert.Contains("حدّه 100", blocked.Message);
            Assert.Contains("قبل الفاتورة -700", blocked.Message);
            Assert.Contains("سيصبح 300", blocked.Message);
        }

        // Clearing the limit makes it open again; the same آجل sale posts.
        customer = await GetJsonAsync(client, $"/api/customers/{fixture.CustomerId}");
        token = customer.GetProperty("concurrencyToken").GetUInt32();
        using (var put = await client.PutAsJsonAsync($"/api/customers/{fixture.CustomerId}", new
        {
            nameAr = "عميل اختبار الحسابات",
            creditEligible = true,
            clearCreditLimit = true,
            concurrencyToken = token,
        }))
        {
            Assert.True(put.StatusCode == HttpStatusCode.OK, await put.Content.ReadAsStringAsync());
            var updated = await put.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(JsonValueKind.Null, updated.GetProperty("creditLimitText").ValueKind);
        }

        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var cash = CreateCashService(scope, fixture.OwnerId);
            var settlement = await cash.PostSaleSettlementAsync(new SaleSettlementRequest(
                Guid.NewGuid(), fixture.StoreId, fixture.CustomerId, "1000",
                [new SaleSettlementAllocation(SaleTenderMethod.Credit, "1000")],
                "owner-sale-open-limit"));
            Assert.Equal("300", settlement.CustomerBalanceAfterText);

            // Return surplus beyond the receivable becomes له credit, never blocked.
            var refund = await cash.PostSaleRefundAsync(new SaleRefundRequest(
                Guid.NewGuid(), Guid.NewGuid(), fixture.StoreId, fixture.CustomerId,
                SaleTenderMethod.Credit, "400", "400", null, "owner-refund-surplus"));
            Assert.Equal("300", refund.CustomerBalanceBeforeText);
            Assert.Equal("-100", refund.CustomerBalanceAfterText);
            // No new credit entry: the 1000 receivable absorbed the 400 refund
            // and the pre-existing له balance is what makes the net -100.
            Assert.Equal("0", refund.CreditCreatedText);
        }
    }

    [Fact]
    public async Task Supplier_overpayment_and_optional_limit_follow_owner_rules()
    {
        await using var fixture = await CreateFixtureAsync();
        var client = fixture.Client;

        var statement = await GetJsonAsync(client, $"/api/cash-financial/suppliers/{fixture.SupplierId}/statement");
        Assert.Equal("1000", statement.GetProperty("balanceText").GetString());
        Assert.Equal("OWED_TO_SUPPLIER", statement.GetProperty("direction").GetString());
        Assert.Equal(JsonValueKind.Null, statement.GetProperty("maxPayableLimitText").ValueKind);

        var payment = await PostJsonAsync(client, $"/api/cash-financial/suppliers/{fixture.SupplierId}/payments", new
        {
            storeLocationId = fixture.StoreId,
            method = "CashDrawer",
            amountText = "1500",
            idempotencyKey = "owner-supplier-overpay",
        });
        Assert.Equal("1000", payment.GetProperty("supplierBalanceBeforeText").GetString());
        Assert.Equal("-500", payment.GetProperty("supplierBalanceAfterText").GetString());
        Assert.Equal("500", payment.GetProperty("creditCreatedText").GetString());

        statement = await GetJsonAsync(client, $"/api/cash-financial/suppliers/{fixture.SupplierId}/statement");
        Assert.Equal("-500", statement.GetProperty("balanceText").GetString());
        Assert.Equal("SUPPLIER_CREDIT", statement.GetProperty("direction").GetString());
        Assert.Equal("500", statement.GetProperty("creditDueText").GetString());

        // Optional supplier limit blocks posting a payable beyond it, with numbers.
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var supplier = await db.Suppliers.SingleAsync(x => x.Id == fixture.SupplierId);
            supplier.MaxPayableLimit = 100m;
            await db.SaveChangesAsync();

            var cash = CreateCashService(scope, fixture.OwnerId);
            var blocked = await Assert.ThrowsAsync<ApplicationBlockedException>(() =>
                cash.PostReceivedPurchasePayableAsync(Guid.NewGuid(), fixture.SupplierId, DateOnly.FromDateTime(DateTime.UtcNow), 1000m));
            Assert.Contains("حدّه 100", blocked.Message);
            Assert.Contains("قبل الفاتورة -500", blocked.Message);
            Assert.Contains("سيصبح 500", blocked.Message);

            supplier.MaxPayableLimit = null;
            await db.SaveChangesAsync();
            await cash.PostReceivedPurchasePayableAsync(Guid.NewGuid(), fixture.SupplierId, DateOnly.FromDateTime(DateTime.UtcNow), 1000m);
        }

        statement = await GetJsonAsync(client, $"/api/cash-financial/suppliers/{fixture.SupplierId}/statement");
        Assert.Equal("500", statement.GetProperty("balanceText").GetString());
    }

    [Fact]
    public async Task Flexible_shifts_and_one_step_expense_follow_owner_rules()
    {
        await using var fixture = await CreateFixtureAsync();
        var client = fixture.Client;

        var first = await PostJsonAsync(client, "/api/cash-financial/shifts", new
        {
            accountId = fixture.DrawerAccountId,
            openingCountText = "1000",
        });
        Assert.Equal("Open", first.GetProperty("status").GetString());

        // Opening a new shift closes the previous one without count; opening count is independent.
        var second = await PostJsonAsync(client, "/api/cash-financial/shifts", new
        {
            accountId = fixture.DrawerAccountId,
            openingCountText = "950",
        });
        Assert.Equal("950", second.GetProperty("openingCountText").GetString());

        var shifts = await GetJsonAsync(client, $"/api/cash-financial/shifts?accountId={fixture.DrawerAccountId}");
        var previous = shifts.EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == first.GetProperty("id").GetGuid());
        Assert.Equal("ClosedWithoutCount", previous.GetProperty("status").GetString());
        Assert.True(previous.GetProperty("closedWithoutCount").GetBoolean());

        // Variance is information, not a forced NeedsReview gate.
        var closed = await PostJsonAsync(client, $"/api/cash-financial/shifts/{second.GetProperty("id").GetGuid()}/close", new
        {
            countedClosingText = "900",
        });
        Assert.Equal("Closed", closed.GetProperty("status").GetString());
        Assert.Equal("-50", closed.GetProperty("varianceText").GetString());

        // Closing without a count is allowed.
        var third = await PostJsonAsync(client, "/api/cash-financial/shifts", new
        {
            accountId = fixture.DrawerAccountId,
            openingCountText = "900",
        });
        var closedWithout = await PostJsonAsync(client, $"/api/cash-financial/shifts/{third.GetProperty("id").GetGuid()}/close", new { });
        Assert.Equal("ClosedWithoutCount", closedWithout.GetProperty("status").GetString());

        // Expense type: owner types only the Arabic name; code is generated.
        var category = await PostJsonAsync(client, "/api/cash-financial/categories", new
        {
            kind = "Expense",
            nameAr = "كهرباء",
        });
        var categoryCode = category.GetProperty("code").GetString();
        Assert.False(string.IsNullOrWhiteSpace(categoryCode));

        // One-step expense from the safe: save = post, description/date optional.
        var expense = await PostJsonAsync(client, "/api/cash-financial/documents", new
        {
            kind = "Expense",
            categoryCode,
            accountId = fixture.SafeAccountId,
            amountText = "500",
            postImmediately = true,
            idempotencyKey = "owner-expense-electricity",
        });
        Assert.Equal("Posted", expense.GetProperty("status").GetString());
        Assert.Equal("كهرباء", expense.GetProperty("description").GetString());
        Assert.Equal("Safe", expense.GetProperty("accountType").GetString());
        Assert.Equal("الخزنة", expense.GetProperty("accountTypeLabelAr").GetString());
        Assert.False(expense.GetProperty("movementId").ValueKind == JsonValueKind.Null);

        // Account combobox data carries Arabic labels for Safe/VodafoneCash.
        var options = await GetJsonAsync(client, $"/api/cash-financial/accounts/options?storeLocationId={fixture.StoreId}");
        var labels = options.EnumerateArray().Select(x => x.GetProperty("typeLabelAr").GetString()).ToList();
        Assert.Contains("الخزنة", labels);
        Assert.Contains("فودافون كاش", labels);
        Assert.Contains("درج النقدية", labels);
    }

    [Fact]
    public async Task User_discount_caps_round_trip_and_clear()
    {
        await using var fixture = await CreateFixtureAsync();
        var client = fixture.Client;

        using var create = await client.PostAsJsonAsync("/api/users", new
        {
            username = "cashier-limits",
            displayName = "كاشير حدود الخصم",
            maxSalesDiscountPercent = "10",
            maxSalesDiscountAmount = "50",
        });
        Assert.True(create.StatusCode == HttpStatusCode.Created, await create.Content.ReadAsStringAsync());
        var created = await create.Content.ReadFromJsonAsync<JsonElement>();
        var user = created.GetProperty("user");
        Assert.Equal("10", user.GetProperty("maxSalesDiscountPercent").GetString());
        Assert.Equal("50", user.GetProperty("maxSalesDiscountAmount").GetString());
        var userId = user.GetProperty("id").GetGuid();

        using var update = await client.PutAsJsonAsync($"/api/users/{userId}", new
        {
            displayName = "كاشير حدود الخصم",
            clearMaxSalesDiscountPercent = true,
        });
        Assert.True(update.StatusCode == HttpStatusCode.OK, await update.Content.ReadAsStringAsync());
        var updated = await update.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, updated.GetProperty("maxSalesDiscountPercent").ValueKind);
        Assert.Equal("50", updated.GetProperty("maxSalesDiscountAmount").GetString());

        using var invalid = await client.PutAsJsonAsync($"/api/users/{userId}", new
        {
            displayName = "كاشير حدود الخصم",
            maxSalesDiscountPercent = "150",
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    private static CashFinancialService CreateCashService(AsyncServiceScope scope, Guid ownerId)
    {
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        return new CashFinancialService(
            db,
            new AllPermissionsUser(ownerId),
            scope.ServiceProvider.GetRequiredService<IAuditService>(),
            scope.ServiceProvider.GetRequiredService<IClock>(),
            scope.ServiceProvider.GetRequiredService<IPharmacyCalendar>());
    }

    private sealed class AllPermissionsUser(Guid userId) : ICurrentUserContext
    {
        public Guid? UserId => userId;
        public string? Username => "owner";
        public string? DisplayName => "مالك الاختبار";
        public Guid? SessionId => null;
        public bool MustChangePassword => false;
        public bool IsAuthenticated => true;
        public bool HasPermission(string permissionCode, long? storeId = null) => !storeId.HasValue;
        public bool HasAnyPermission(params string[] permissionCodes) => true;
    }

    private static async Task<JsonElement> GetJsonAsync(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{url}: {await response.Content.ReadAsStringAsync()}");
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<JsonElement> PostJsonAsync(HttpClient client, string url, object body)
    {
        using var response = await client.PostAsJsonAsync(url, body);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{url}: {await response.Content.ReadAsStringAsync()}");
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private sealed record Fixture(
        PharmaCoreWebApplicationFactory Factory,
        HttpClient Client,
        Guid OwnerId,
        Guid StoreId,
        Guid DrawerAccountId,
        Guid SafeAccountId,
        Guid VodafoneAccountId,
        Guid CustomerId,
        Guid SecondCustomerId,
        Guid SupplierId) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await Factory.DisposeAsync();
        }
    }

    private static async Task<Fixture> CreateFixtureAsync()
    {
        var factory = new PharmaCoreWebApplicationFactory();
        Guid ownerId;
        Guid storeId, drawerId, safeId, vodafoneId, customerId, secondCustomerId, supplierId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            await db.Database.MigrateAsync();
            await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
            await db.Database.ExecuteSqlRawAsync(
                "TRUNCATE TABLE security_audit_log, user_permission_overrides, user_roles, role_permissions, user_sessions, user_credentials, user_accounts, roles, permissions, " +
                "customer_credit_consumptions, customer_credit_entries, customer_collection_allocations, customer_receivable_adjustments, customer_receivables, customers, " +
                "supplier_payment_allocations, supplier_payable_adjustments, supplier_payables, suppliers, " +
                "financial_documents, financial_categories, cashier_shifts, account_movements, financial_accounts, store_locations CASCADE");
            // The fixture truncates categories for isolation, but the migration-seeded
            // defaults (OTHER/SALARIES/OPERATING_OTHER...) are platform reference data.
            // Restore them so later test classes in the shared disposable DB are not
            // contaminated by this fixture.
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO financial_categories
                    (id, kind, code, name_ar, is_active, is_system, is_operating_result, sort_order, created_at_utc, updated_at_utc)
                VALUES
                    ('10000000-0000-0000-0000-000000000001', 'Expense', 'RENT', 'إيجار', TRUE, TRUE, FALSE, 10, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('10000000-0000-0000-0000-000000000002', 'Expense', 'ELECTRICITY', 'كهرباء', TRUE, TRUE, FALSE, 20, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('10000000-0000-0000-0000-000000000003', 'Expense', 'WATER', 'مياه', TRUE, TRUE, FALSE, 30, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('10000000-0000-0000-0000-000000000004', 'Expense', 'INTERNET', 'إنترنت', TRUE, TRUE, FALSE, 40, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('10000000-0000-0000-0000-000000000005', 'Expense', 'MAINTENANCE', 'صيانة', TRUE, TRUE, FALSE, 50, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('10000000-0000-0000-0000-000000000006', 'Expense', 'TRANSPORTATION', 'نقل ومواصلات', TRUE, TRUE, FALSE, 60, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('10000000-0000-0000-0000-000000000007', 'Expense', 'SALARIES', 'أجور ورواتب', TRUE, TRUE, FALSE, 70, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('10000000-0000-0000-0000-000000000008', 'Expense', 'CLEANING', 'نظافة', TRUE, TRUE, FALSE, 80, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('10000000-0000-0000-0000-000000000009', 'Expense', 'OFFICE_SUPPLIES', 'مستلزمات مكتبية', TRUE, TRUE, FALSE, 90, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('10000000-0000-0000-0000-00000000000a', 'Expense', 'PAYMENT_FEES', 'رسوم تحصيل', TRUE, TRUE, FALSE, 100, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('10000000-0000-0000-0000-00000000000b', 'Expense', 'OTHER', 'مصروفات أخرى', TRUE, TRUE, FALSE, 110, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('20000000-0000-0000-0000-000000000001', 'OtherIncome', 'OPERATING_OTHER', 'دخل تشغيلي آخر', TRUE, TRUE, TRUE, 10, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP),
                    ('20000000-0000-0000-0000-000000000002', 'OtherIncome', 'NON_OPERATING_OTHER', 'إيراد غير تشغيلي', TRUE, TRUE, FALSE, 20, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP)
                ON CONFLICT (kind, code) DO NOTHING;
                """);
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var bootstrap = await scope.ServiceProvider.GetRequiredService<IBootstrapService>()
                .BootstrapAsync(new BootstrapRequest("owner", "مالك الاختبار", "Owner1234!"));
            ownerId = bootstrap.UserId;
        }

        var suffix = Guid.NewGuid().ToString("N")[..8];
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            var now = DateTimeOffset.UtcNow;
            var store = new StoreLocation { Id = Guid.NewGuid(), Code = "T" + suffix, NameAr = "صيدلية اختبار الحسابات", Lifecycle = StoreLocationLifecycle.Active, IsPrimary = false, CreatedAtUtc = now, UpdatedAtUtc = now };
            db.StoreLocations.Add(store);
            storeId = store.Id;

            FinancialAccount Account(FinancialAccountType type, string name, bool isDefault) => new()
            {
                Id = Guid.NewGuid(), StoreLocationId = storeId, Type = type, Name = name, Currency = "EGP",
                IsActive = true, IsDefault = isDefault, RequireCashierShift = false,
                CreatedAtUtc = now, UpdatedAtUtc = now, CreatedByUserId = ownerId,
            };
            var drawer = Account(FinancialAccountType.CashDrawer, "درج اختبار " + suffix, true);
            var safe = Account(FinancialAccountType.Safe, "خزنة اختبار " + suffix, true);
            var vodafone = Account(FinancialAccountType.VodafoneCash, "فودافون كاش اختبار " + suffix, true);
            db.FinancialAccounts.AddRange(drawer, safe, vodafone);
            drawerId = drawer.Id; safeId = safe.Id; vodafoneId = vodafone.Id;

            var customer = new Customer { Id = Guid.NewGuid(), Code = "C" + suffix, NameAr = "عميل اختبار الحسابات", IsActive = true, CreditEligible = true, CreditLimit = null, CreatedAtUtc = now, UpdatedAtUtc = now };
            var second = new Customer { Id = Guid.NewGuid(), Code = "D" + suffix, NameAr = "عميل توريد", IsActive = true, CreditEligible = true, CreatedAtUtc = now, UpdatedAtUtc = now };
            db.Customers.AddRange(customer, second);
            customerId = customer.Id; secondCustomerId = second.Id;
            for (var i = 0; i < 30; i++)
            {
                db.CustomerReceivables.Add(new CustomerReceivable
                {
                    Id = Guid.NewGuid(), CustomerId = customerId, SourceDocumentId = $"sale-{suffix}-{i}",
                    OriginalAmount = 10m, OutstandingAmount = 10m, OriginalAmountText = "10", OutstandingAmountText = "10",
                    IdempotencyKey = $"seed-receivable-{suffix}-{i}", CreatedAtUtc = now.AddMinutes(i), UpdatedAtUtc = now,
                });
            }

            var supplier = new Supplier { Id = Guid.NewGuid(), Code = "S" + suffix, NameAr = "مورد اختبار الحسابات", Lifecycle = SupplierLifecycle.Active, CreatedAtUtc = now, UpdatedAtUtc = now };
            db.Suppliers.Add(supplier);
            supplierId = supplier.Id;
            db.SupplierPayables.Add(new SupplierPayable
            {
                Id = Guid.NewGuid(), SupplierId = supplierId, SourceDocumentId = $"purchase-{suffix}",
                OriginalAmount = 1000m, OutstandingAmount = 1000m, OriginalAmountText = "1000", OutstandingAmountText = "1000",
                IdempotencyKey = $"seed-payable-{suffix}", BusinessDate = DateOnly.FromDateTime(DateTime.UtcNow),
                CreatedAtUtc = now, UpdatedAtUtc = now,
            });
            await db.SaveChangesAsync();
        }

        var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = true });
        client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("owner", "Owner1234!"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/change-password",
            new ChangePasswordRequest("Owner1234!", "Owner5678!", "Owner5678!"))).StatusCode);

        return new Fixture(factory, client, ownerId, storeId, drawerId, safeId, vodafoneId, customerId, secondCustomerId, supplierId);
    }
}
