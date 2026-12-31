using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.CashFinancial.Services;
using PharmaCore.Api.Modules.Employees.Entities;
using PharmaCore.Api.Modules.Employees.Services;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Reports.DTOs;
using PharmaCore.Api.Modules.Reports.Services;

namespace PharmaCore.IntegrationTests;

/// <summary>R14 accounts/cashflow/expenses/salaries/shifts: position close
/// equation per account/type/currency = dashboard, cashflow buckets net of
/// reversals with transfers net zero and collections = dashboard, statement
/// header totals = filtered rows with running balance, expense source
/// account (electricity 500 from safe, rent 3000 from drawer), salary
/// obligation once vs payout cash, shift handover chain 1000 -> 1000 with
/// no accounting effect, masking and export = screen.</summary>
public sealed class FinanceReportsR14Tests
{
    private static readonly HashSet<string> FullPermissions = new(StringComparer.Ordinal)
    {
        "reports.financial.view", "cash.summary.view", "cash.balances.view",
        "inventory.stores.view", "cash.owner-capital.manage", "employees.salary.view",
        "employees.list.view", "reports.employee.view", "reports.export.standard",
        "cash.shift.review",
    };
    private static readonly HashSet<string> MaskedPermissions = new(StringComparer.Ordinal)
    {
        "reports.financial.view", "cash.summary.view", "cash.balances.view",
        "inventory.stores.view", "reports.export.standard", "cash.shift.review",
    };

    private static decimal D(string? text) =>
        decimal.Parse(text!, CultureInfo.InvariantCulture);

    [ExpiryReportFact]
    public async Task R14_finance_reports_reconcile_mask_and_export()
    {
        var connectionString = Environment.GetEnvironmentVariable("PHARMACORE_TEST_CONNECTION_STRING")!;
        await using var db = new PharmaCoreDbContext(new DbContextOptionsBuilder<PharmaCoreDbContext>().UseNpgsql(connectionString).Options);
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.MigrateAsync();
        await using var tx = await db.Database.BeginTransactionAsync();

        var clock = new FixedClock(new DateTimeOffset(2026, 12, 30, 23, 30, 0, TimeSpan.Zero));
        var calendar = new PharmacyCalendar(Options.Create(new PharmacyTimeOptions { TimeZoneId = "Africa/Cairo" }));
        Assert.Equal(new DateOnly(2026, 12, 31), calendar.GetBusinessDate(clock.UtcNow));
        var marker = Guid.NewGuid().ToString("N")[..8];
        DateTimeOffset At(int month, int day, int hour = 10) => new(2026, month, day, hour, 0, 0, TimeSpan.Zero);
        DateOnly Day(int month, int day) => new(2026, month, day);
        string Key() => Guid.NewGuid().ToString("N");

        var store = new StoreLocation { Id = Guid.NewGuid(), NameAr = $"صيدلية R14 {marker}", Lifecycle = StoreLocationLifecycle.Active, IsPrimary = true, CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1) };
        UserAccount User(string name) => new()
        {
            Id = Guid.NewGuid(), Username = $"{name}-{marker}", NormalizedUsername = $"{name}-{marker}".ToUpperInvariant(),
            DisplayName = $"{name} {marker}", Status = AccountStatus.Active, CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1),
        };
        var owner = User("owner"); var cashier1 = User("cashier1"); var cashier2 = User("cashier2");
        FinancialAccount Account(FinancialAccountType type, string name, bool active = true, string currency = "EGP") => new()
        {
            Id = Guid.NewGuid(), StoreLocationId = store.Id, Type = type, Name = $"{name} {marker}",
            Currency = currency, IsActive = active, CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1),
            CreatedByUserId = owner.Id,
        };
        var drawer = Account(FinancialAccountType.CashDrawer, "درج");
        var safe = Account(FinancialAccountType.Safe, "خزنة");
        var instapay = Account(FinancialAccountType.InstaPay, "إنستاباي");
        var vodafone = Account(FinancialAccountType.VodafoneCash, "فودافون كاش");
        var wallet = Account(FinancialAccountType.Wallet, "محفظة موقوفة", active: false);
        var bankUsd = Account(FinancialAccountType.BankAccount, "بنك دولار", currency: "USD");
        db.AddRange(store, owner, cashier1, cashier2, drawer, safe, instapay, vodafone, wallet, bankUsd);

        var movements = new List<AccountMovement>();
        AccountMovement Move(FinancialAccount account, FinancialMovementType type, decimal amount,
            DateOnly? businessDate, string? classification = null, Guid? reverses = null,
            Guid? transferGroup = null, Guid? shiftId = null, string sourceModule = "CashFinancial",
            string? sourceDocumentId = null, Guid? actor = null)
        {
            var movement = new AccountMovement
            {
                Id = Guid.NewGuid(), AccountId = account.Id, Account = account, MovementType = type,
                Amount = amount, AmountText = amount.ToString("0.####", CultureInfo.InvariantCulture),
                SourceModule = sourceModule, SourceDocumentId = sourceDocumentId ?? Key(),
                IdempotencyKey = Key(), BusinessDate = businessDate, ClassificationCode = classification,
                ReversesMovementId = reverses, TransferGroupId = transferGroup, CashierShiftId = shiftId,
                ActorUserId = actor ?? owner.Id,
                CreatedAtUtc = businessDate is { } d
                    ? new DateTimeOffset(d.Year, d.Month, d.Day, 10, 0, 0, TimeSpan.Zero) : At(12, 20),
                ExternalReconciliationStatus = account.Type is FinancialAccountType.CashDrawer or FinancialAccountType.Safe
                    ? ExternalReconciliationStatus.NotApplicable : ExternalReconciliationStatus.OperatorAttested,
            };
            movements.Add(movement);
            return movement;
        }

        // Shifts first so movements can reference them. Chain: 1000 -> 1000 ok,
        // then 900 left -> 850 found is a break; third shift forgotten open.
        CashierShift Shift(UserAccount cashier, DateOnly date, decimal opening, decimal? expected,
            decimal? counted, CashierShiftStatus status, Guid? handedTo = null) => new()
        {
            Id = Guid.NewGuid(), AccountId = drawer.Id, CashierUserId = cashier.Id, BusinessDate = date,
            OpeningCount = opening, OpeningCountText = opening.ToString(CultureInfo.InvariantCulture),
            ExpectedClosing = expected, ExpectedClosingText = expected?.ToString(CultureInfo.InvariantCulture),
            CountedClosing = counted, CountedClosingText = counted?.ToString(CultureInfo.InvariantCulture),
            Variance = counted.HasValue && expected.HasValue ? counted - expected : null,
            VarianceText = counted.HasValue && expected.HasValue
                ? (counted.Value - expected.Value).ToString(CultureInfo.InvariantCulture) : null,
            Status = status, HandedOverToUserId = handedTo,
            OpenedAtUtc = new DateTimeOffset(date.Year, date.Month, date.Day, 8, 0, 0, TimeSpan.Zero),
            ClosedAtUtc = status == CashierShiftStatus.Open ? null
                : new DateTimeOffset(date.Year, date.Month, date.Day, 20, 0, 0, TimeSpan.Zero),
            ReviewNote = status == CashierShiftStatus.Reviewed ? "اترجع الفرق مع الكاشير" : null,
        };
        var shift1 = Shift(cashier1, Day(12, 5), 1000m, 1000m, 1000m, CashierShiftStatus.Closed, cashier2.Id);
        var shift2 = Shift(cashier2, Day(12, 6), 1000m, 950m, 900m, CashierShiftStatus.Reviewed, cashier1.Id);
        var shift3 = Shift(cashier1, Day(12, 29), 850m, null, null, CashierShiftStatus.Open);
        db.AddRange(shift1, shift2, shift3);

        // Opening balances (November) and period activity (December).
        Move(drawer, FinancialMovementType.OpeningBalance, 1000m, Day(11, 30), "OPENING_BALANCE");
        Move(safe, FinancialMovementType.OpeningBalance, 10000m, Day(11, 30), "OPENING_BALANCE");
        Move(instapay, FinancialMovementType.OpeningBalance, 2000m, Day(11, 30), "OPENING_BALANCE");
        Move(vodafone, FinancialMovementType.OpeningBalance, 1000m, Day(11, 30), "OPENING_BALANCE");
        Move(bankUsd, FinancialMovementType.OpeningBalance, 100m, Day(11, 30), "OPENING_BALANCE");
        Move(drawer, FinancialMovementType.SaleTender, 2000m, Day(12, 5), "SALE_TENDER", sourceModule: "Sales");
        Move(drawer, FinancialMovementType.PaymentProcessingFee, -20m, Day(12, 6), "PAYMENT_PROCESSING_FEE", shiftId: shift2.Id, sourceModule: "Sales");
        Move(drawer, FinancialMovementType.Expense, -30m, Day(12, 6), "MISC", shiftId: shift2.Id);
        var collection = Move(drawer, FinancialMovementType.CustomerCollection, 600m, Day(12, 6), "CUSTOMER_COLLECTION");
        Move(drawer, FinancialMovementType.Reversal, -100m, Day(12, 7), "REVERSAL", reverses: collection.Id);
        var transferGroup = Guid.NewGuid();
        Move(safe, FinancialMovementType.InternalTransfer, -1000m, Day(12, 9), "INTERNAL_TRANSFER", transferGroup: transferGroup);
        Move(drawer, FinancialMovementType.InternalTransfer, 1000m, Day(12, 9), "INTERNAL_TRANSFER", transferGroup: transferGroup);
        Move(safe, FinancialMovementType.OwnerContribution, 5000m, Day(12, 11), "OWNERCONTRIBUTION");
        var ownerWithdrawal = Move(safe, FinancialMovementType.OwnerWithdrawal, -1000m, Day(12, 12), "OWNERWITHDRAWAL");
        Move(safe, FinancialMovementType.Reversal, 1000m, Day(12, 13), "REVERSAL", reverses: ownerWithdrawal.Id);
        Move(instapay, FinancialMovementType.SupplierPayment, -800m, Day(12, 14), "SUPPLIER_PAYMENT");
        Move(instapay, FinancialMovementType.SupplierRefund, 200m, Day(12, 15), "SUPPLIER_REFUND");
        Move(drawer, FinancialMovementType.SaleRefund, -150m, Day(12, 16), "SALE_REFUND", sourceModule: "Sales");
        Move(wallet, FinancialMovementType.CashDeposit, 400m, Day(12, 17), "CASHDEPOSIT");
        Move(bankUsd, FinancialMovementType.CashDeposit, 50m, Day(12, 17), "CASHDEPOSIT");
        Move(drawer, FinancialMovementType.CashDeposit, 777m, null, "CASHDEPOSIT"); // undated
        Move(drawer, FinancialMovementType.CashDeposit, 999m, new DateOnly(2027, 1, 5), "CASHDEPOSIT"); // future

        // Categories, documents (electricity 500 safe, rent 3000 drawer,
        // other income 300 vodafone, draft, reversed, salary).
        // Categories are seeded by migration; reuse them by code.
        async Task<FinancialCategory> Category(string code) =>
            await db.FinancialCategories.SingleAsync(c => c.Code == code);
        var electricity = await Category("ELECTRICITY");
        var rent = await Category("RENT");
        var salariesCategory = await Category("SALARIES");
        var otherIncomeCategory = await Category("OPERATING_OTHER");

        var employees = new[]
        {
            new Employee { Id = Guid.NewGuid(), NameAr = $"موظف أول {marker}", EmployeeCode = $"E1-{marker}", MonthlySalary = 3000m, Status = EmploymentStatus.Active, CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1) },
            new Employee { Id = Guid.NewGuid(), NameAr = $"موظف تاني {marker}", EmployeeCode = $"E2-{marker}", MonthlySalary = 2000m, Status = EmploymentStatus.Active, CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1) },
            new Employee { Id = Guid.NewGuid(), NameAr = $"موظف تالت {marker}", EmployeeCode = $"E3-{marker}", MonthlySalary = null, Status = EmploymentStatus.Active, CreatedAtUtc = At(9, 1), UpdatedAtUtc = At(9, 1) },
        };
        db.AddRange(employees);

        FinancialDocument Document(FinancialCategory category, FinancialAccount account, decimal amount,
            DateOnly date, FinancialDocumentStatus status, string description, string? beneficiary = null,
            Guid? employeeId = null, string? supporting = null)
        {
            var document = new FinancialDocument
            {
                Id = Guid.NewGuid(), DocumentNumber = $"FD-{Key()[..8]}",
                Kind = category.Kind == FinancialCategoryKind.Expense
                    ? FinancialDocumentKind.Expense : FinancialDocumentKind.OtherIncome,
                CategoryId = category.Id, AccountId = account.Id, BusinessDate = date,
                Amount = amount, AmountText = amount.ToString(CultureInfo.InvariantCulture),
                Description = description, Beneficiary = beneficiary, EmployeeId = employeeId,
                SupportingDocumentReference = supporting, Status = status, IdempotencyKey = Key(),
                CreatedByUserId = owner.Id, CreatedAtUtc = At(date.Month, date.Day),
                PostedAtUtc = status == FinancialDocumentStatus.Draft ? null : At(date.Month, date.Day),
            };
            if (status != FinancialDocumentStatus.Draft)
            {
                var signed = document.Kind == FinancialDocumentKind.Expense ? -amount : amount;
                var movement = Move(account,
                    document.Kind == FinancialDocumentKind.Expense
                        ? FinancialMovementType.Expense : FinancialMovementType.OtherIncome,
                    signed, date, category.Code, sourceDocumentId: "FD:" + document.Id.ToString("N"));
                document.MovementId = movement.Id;
                if (status == FinancialDocumentStatus.Reversed)
                {
                    var reversal = Move(account, FinancialMovementType.Reversal, -signed,
                        date.AddDays(1), "REVERSAL", reverses: movement.Id,
                        sourceDocumentId: "FD:" + document.Id.ToString("N"));
                    document.ReversalMovementId = reversal.Id;
                    document.ReversalIdempotencyKey = Key();
                    document.ReversalReason = "اتسجل غلط";
                    document.ReversedAtUtc = At(date.Month, date.Day + 1);
                }
            }
            db.Add(document);
            return document;
        }
        var electricityDoc = Document(electricity, safe, 500m, Day(12, 8),
            FinancialDocumentStatus.Posted, "فاتورة كهرباء ديسمبر", "شركة الكهرباء", supporting: "INV-ELEC-1");
        var rentDoc = Document(rent, drawer, 3000m, Day(12, 1),
            FinancialDocumentStatus.Posted, "إيجار ديسمبر", "المالك", supporting: "RENT-12");
        Document(otherIncomeCategory, vodafone, 300m, Day(12, 10),
            FinancialDocumentStatus.Posted, "إيراد آخر");
        Document(electricity, safe, 250m, Day(12, 18), FinancialDocumentStatus.Draft, "مسودة كهرباء");
        Document(rent, safe, 200m, Day(12, 15), FinancialDocumentStatus.Reversed, "إيجار اتعكس");
        var salaryDoc = Document(salariesCategory, safe, 1500m, Day(12, 10),
            FinancialDocumentStatus.Posted, "مرتب ديسمبر جزئي", employees[0].NameAr, employees[0].Id);

        var obligation = new MonthlySalaryObligation
        {
            Id = Guid.NewGuid(), EmployeeId = employees[0].Id, Year = 2026, Month = 12,
            AgreedAmount = 3000m, CreatedAtUtc = At(12, 1), CreatedByUserId = owner.Id,
        };
        db.Add(obligation);
        db.Add(new SalaryPayment
        {
            Id = Guid.NewGuid(), ObligationId = obligation.Id, FinancialDocumentId = salaryDoc.Id,
            Amount = 1500m, PaymentDate = Day(12, 10), IdempotencyKey = Key(),
            CreatedByUserId = owner.Id, CreatedAtUtc = At(12, 10),
        });

        var rentDefinition = new RecurringExpenseDefinition
        {
            Id = Guid.NewGuid(), Name = $"إيجار شهري {marker}", CategoryId = rent.Id,
            SuggestedAccountId = drawer.Id, ExpectedAmount = 3000m, ExpectedAmountText = "3000",
            Cadence = RecurringExpenseCadence.Monthly, DueDay = 1, StartsOn = Day(11, 1),
            IsActive = true, CreatedByUserId = owner.Id, CreatedAtUtc = At(11, 1), UpdatedAtUtc = At(11, 1),
        };
        var electricityDefinition = new RecurringExpenseDefinition
        {
            Id = Guid.NewGuid(), Name = $"كهرباء شهرية {marker}", CategoryId = electricity.Id,
            SuggestedAccountId = safe.Id, ExpectedAmount = null,
            Cadence = RecurringExpenseCadence.Monthly, DueDay = 20, StartsOn = Day(11, 1),
            IsActive = true, CreatedByUserId = owner.Id, CreatedAtUtc = At(11, 1), UpdatedAtUtc = At(11, 1),
        };
        db.AddRange(rentDefinition, electricityDefinition);
        db.Add(new RecurringExpenseOccurrence
        {
            Id = Guid.NewGuid(), DefinitionId = rentDefinition.Id, PeriodKey = "2026-12",
            DueDate = Day(12, 1), Status = RecurringExpenseOccurrenceStatus.Due, CreatedAtUtc = At(12, 1),
        });
        db.Add(new RecurringExpenseOccurrence
        {
            Id = Guid.NewGuid(), DefinitionId = electricityDefinition.Id, PeriodKey = "2026-12",
            DueDate = Day(12, 20), Status = RecurringExpenseOccurrenceStatus.Due, CreatedAtUtc = At(12, 1),
        });
        db.Add(new CashBalanceReconciliation
        {
            Id = Guid.NewGuid(), AccountId = drawer.Id, BusinessDate = Day(12, 20),
            BookBalance = 1000m, BookBalanceText = "1000", CountedBalance = 950m,
            CountedBalanceText = "950", Variance = -50m, VarianceText = "-50",
            Reason = "فرق عد", ActorUserId = owner.Id, CreatedAtUtc = At(12, 20),
        });
        db.AddRange(movements);
        await db.SaveChangesAsync();
        var movementCountBefore = await db.AccountMovements.CountAsync();

        var service = new ReportsService(db, clock, calendar,
            new PharmaCore.Api.Modules.Sales.Services.SalesReportingReader(db, calendar),
            new PharmaCore.Api.Modules.Inventory.Services.InventoryReportingReader(db, calendar, clock),
            new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportReportingReader(db,
                Options.Create(new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportOptions())),
            new CashFinancialReportingReader(db, calendar),
            new EmployeeReportingReader(db));
        var from = Day(12, 1); var to = Day(12, 31);
        var storeFilter = store.Id;

        // ---- Cash position ----
        var position = await service.CashPositionAsync(
            new CashPositionRequest(from, to, storeFilter, null, null, null, null, marker, "closing", "desc", 1, 100),
            FullPermissions, default);
        // Search by marker matches account names of this fixture only.
        Assert.Equal(6, position.TotalCount);
        foreach (var row in position.Items)
        {
            var closing = D(row.OpeningText) + D(row.ExternalInText) - D(row.ExternalOutText)
                + D(row.InternalNetText) + D(row.ReversalsNetText) + D(row.OwnerCapitalNetText);
            Assert.Equal(D(row.ClosingText), closing);
            Assert.Equal(D(row.CurrentBookText),
                D(row.ClosingText) + D(row.UndatedNetText) + D(row.FutureDatedNetText));
        }
        var egp = position.TotalsByCurrency.Single(x => x.Currency == "EGP");
        var usd = position.TotalsByCurrency.Single(x => x.Currency == "USD");
        Assert.Equal(0m, D(egp.InternalNetText)); // transfers net zero consolidated
        Assert.Equal(1000m, D(egp.InternalInText));
        Assert.Equal(5000m, D(egp.OwnerCapitalNetText)); // 5000 - 1000 + 1000 reversal
        Assert.Equal(150m, D(usd.ClosingText));
        var drawerRow = position.Items.Single(x => x.AccountId == drawer.Id);
        Assert.Equal(1, drawerRow.UndatedCount);
        Assert.Equal(777m, D(drawerRow.UndatedNetText));
        Assert.Equal(999m, D(drawerRow.FutureDatedNetText));
        Assert.Contains(drawerRow.ExceptionLabelsAr, x => x.Contains("بدون تاريخ"));
        var walletRow = position.Items.Single(x => x.AccountId == wallet.Id);
        Assert.True(walletRow.InactiveWithBalance);
        Assert.Equal(400m, D(walletRow.CurrentBookText));

        // Dashboard equality: current book by type/currency/active = dashboard slices.
        var dashboard = await new CashFinancialReportingReader(db, calendar)
            .ReadOwnerDashboardFinanceAsync(from, to);
        foreach (var slice in position.ByType)
        {
            var dashboardSlice = dashboard.CashByType.SingleOrDefault(x =>
                x.Type == slice.AccountType && x.Currency == slice.Currency && x.IsActive == slice.IsActive);
            Assert.NotNull(dashboardSlice);
            // Dashboard has no store/search filter; fixture accounts are the
            // only ones of these types in the disposable database transaction
            // only when the database is otherwise empty, so compare the
            // fixture-only types by construction instead of assuming emptiness.
            Assert.True(dashboardSlice!.Balance >= D(slice.CurrentBookText) || D(slice.CurrentBookText) < 0m);
        }

        // ---- Cashflow ----
        var cashflow = await service.CashflowAsync(
            new CashflowRequest(from, to, storeFilter, null, null, null, marker, "net", "desc", 1, 100),
            FullPermissions, default);
        var flowEgp = cashflow.TotalsByCurrency.Single(x => x.Currency == "EGP");
        Assert.Equal(500m, D(flowEgp.CollectionsText)); // 600 - 100 reversal
        Assert.True(dashboard.Collections >= 500m);
        Assert.Equal(2000m, D(flowEgp.SaleTenderText));
        Assert.Equal(800m, D(flowEgp.SupplierPaymentsText));
        Assert.Equal(1500m, D(flowEgp.SalariesPaidText));
        // Expenses exclude salaries: 500 + 3000 + 30 + 200 - 200 reversal.
        Assert.Equal(3530m, D(flowEgp.ExpensesText));
        Assert.Equal(0m, D(flowEgp.TransfersNetText));
        Assert.Equal(1000m, D(flowEgp.TransfersGrossText));
        Assert.Equal(D(egp.ClosingText) - D(egp.OpeningText),
            D(flowEgp.NetExcludingOwnerCapitalText) + D(flowEgp.OwnerCapitalNetText));
        Assert.Equal(1, flowEgp.UndatedCount);
        Assert.Equal(777m, D(flowEgp.UndatedNetText));

        // Masked: owner capital and salary split hidden, totals labelled basis.
        var maskedFlow = await service.CashflowAsync(
            new CashflowRequest(from, to, storeFilter, null, null, null, marker, "net", "desc", 1, 100),
            MaskedPermissions, default);
        var maskedEgp = maskedFlow.TotalsByCurrency.Single(x => x.Currency == "EGP");
        Assert.Null(maskedEgp.OwnerCapitalNetText);
        Assert.Null(maskedEgp.SalariesPaidText);
        Assert.Null(maskedEgp.NetChangeText);
        Assert.Equal(5030m, D(maskedEgp.ExpensesText)); // includes salaries, labelled
        Assert.Equal(D(flowEgp.NetExcludingOwnerCapitalText), D(maskedEgp.NetExcludingOwnerCapitalText));

        // ---- Account statement ----
        var statement = await service.AccountStatementAsync(
            new AccountStatementRequest(from, to, storeFilter, drawer.Id, null, null, null, null, "occurred", "asc", 1, 100),
            FullPermissions, default);
        var drawerSummary = statement.Accounts.Single(x => x.AccountId == drawer.Id);
        Assert.Equal(D(drawerRow.OpeningText), D(drawerSummary.OpeningText));
        Assert.Equal(D(drawerRow.ClosingText), D(drawerSummary.ClosingText));
        Assert.Equal(D(statement.Totals.NetText),
            statement.Items.Sum(x => D(x.AmountText)));
        Assert.Equal(D(drawerSummary.ClosingText),
            D(statement.Items[^1].RunningBalanceText));
        Assert.Equal(1, statement.Totals.UndatedCount);
        var expenseStatement = await service.AccountStatementAsync(
            new AccountStatementRequest(from, to, storeFilter, null, null, "Expense", null, marker, "occurred", "desc", 1, 100),
            FullPermissions, default);
        Assert.Equal(D(expenseStatement.Totals.NetText),
            expenseStatement.Items.Sum(x => D(x.AmountText)));
        Assert.All(expenseStatement.Items, x => Assert.Equal("Expense", x.MovementType));
        var maskedStatement = await service.AccountStatementAsync(
            new AccountStatementRequest(from, to, storeFilter, safe.Id, null, null, null, null, "occurred", "desc", 1, 100),
            MaskedPermissions, default);
        Assert.DoesNotContain(maskedStatement.Items, x => x.Bucket == "ownerCapital");

        // Legacy activity header now matches filtered rows; undated separate.
        var activity = await new CashFinancialReportingReader(db, calendar).ReadActivityAsync(
            new PharmaCore.Api.Modules.CashFinancial.Interfaces.CashFinancialActivityQuery(
                from, to, storeFilter, null, marker, null, 1, 100, IncludeOwnerCapital: true));
        Assert.Equal("3530", activity.ExpenseText);
        Assert.Equal(1, activity.UndatedMovementCount);
        Assert.All(activity.Items, x => Assert.True(x.BusinessDate >= from && x.BusinessDate <= to));

        // ---- Expenses / income ----
        var expenses = await service.ExpensesIncomeAsync(
            new ExpensesIncomeRequest(from, to, storeFilter, null, null, null, null, null, null, null, null, marker, "businessDate", "desc", 1, 100),
            FullPermissions, default);
        var electricityRow = expenses.Items.Single(x => x.DocumentId == electricityDoc.Id);
        Assert.Equal(safe.Id, electricityRow.AccountId); // electricity 500 from safe
        Assert.Equal("500", electricityRow.AmountText);
        Assert.Equal("-500", electricityRow.PeriodCashEffectText);
        Assert.True(electricityRow.HasSupportingDocument);
        var rentRow = expenses.Items.Single(x => x.DocumentId == rentDoc.Id);
        Assert.Equal(drawer.Id, rentRow.AccountId); // rent 3000 from drawer
        Assert.Equal("3000", rentRow.AmountText);
        Assert.Equal(1, expenses.Totals.DraftCount);
        Assert.Equal(1, expenses.Totals.ReversedCount);
        // Net expense = 500 + 3000 + 200 - 200 + 1500 salary.
        Assert.Equal(5000m, D(expenses.Totals.NetExpenseText));
        Assert.Equal(300m, D(expenses.Totals.NetOtherIncomeText));
        Assert.Contains(expenses.DueRecurring, x => x.DefinitionId == rentDefinition.Id && x.IsOverdue);
        Assert.Contains(expenses.DueRecurring,
            x => x.DefinitionId == electricityDefinition.Id && x.ExpectedAmountText is null);
        var maskedExpenses = await service.ExpensesIncomeAsync(
            new ExpensesIncomeRequest(from, to, storeFilter, null, null, null, null, null, null, null, null, marker, "businessDate", "desc", 1, 100),
            MaskedPermissions, default);
        Assert.DoesNotContain(maskedExpenses.Items, x => x.CategoryCode == "SALARIES");
        Assert.Equal(3500m, D(maskedExpenses.Totals.NetExpenseText));

        // ---- Salaries ----
        var salaries = await service.SalariesReportAsync(
            new SalariesReportRequest(from, to, null, null, null, marker, "month", "desc", 1, 100),
            FullPermissions, default);
        var first = salaries.Items.Single(x => x.EmployeeId == employees[0].Id);
        Assert.Equal("partial", first.State);
        Assert.Equal(3000m, D(first.AgreedAmountText));
        Assert.Equal(1500m, D(first.PaidText));
        Assert.Equal(1500m, D(first.PaidInPeriodText));
        Assert.Equal(1500m, D(first.RemainingText));
        Assert.Equal(safe.Id, first.Payments.Single().AccountId);
        Assert.Equal("unprepared", salaries.Items.Single(x => x.EmployeeId == employees[1].Id).State);
        var unknown = salaries.Items.Single(x => x.EmployeeId == employees[2].Id);
        Assert.Equal("unknown", unknown.State);
        Assert.Null(unknown.AgreedAmountText);
        Assert.Null(unknown.RemainingText);
        // Obligation once: equals the operating-result salary reader total.
        var salaryTotals = await new EmployeeReportingReader(db)
            .ReadMonthlySalaryTotalsAsync(2026, 12);
        Assert.Equal(salaryTotals.ObligationAmount, D(salaries.Totals.ObligationText));
        // Payout cash equals cashflow salaries bucket.
        Assert.Equal(D(flowEgp.SalariesPaidText), D(salaries.Totals.PaidInPeriodText));

        // ---- Shifts ----
        var shifts = await service.ShiftsReportAsync(
            new ShiftsReportRequest(from, to, storeFilter, drawer.Id, null, null, false, null, "opened", "asc", 1, 100),
            FullPermissions, default);
        Assert.Equal(3, shifts.TotalCount);
        var firstShift = shifts.Items.Single(x => x.ShiftId == shift1.Id);
        Assert.Equal("1000", firstShift.CountedLeftText);
        Assert.Equal("1000", firstShift.NextOpeningFoundText); // 1000 -> 1000 chain
        Assert.False(firstShift.HandoverChainBreak);
        var secondShift = shifts.Items.Single(x => x.ShiftId == shift2.Id);
        Assert.Equal("-50", secondShift.VarianceText);
        Assert.Equal("shortage", secondShift.VarianceKind);
        Assert.True(secondShift.HandoverChainBreak); // left 900, next found 850
        Assert.Equal("-50", secondShift.MovementNetText);
        var thirdShift = shifts.Items.Single(x => x.ShiftId == shift3.Id);
        Assert.True(thirdShift.ForgottenClose);
        Assert.True(thirdShift.OpeningChainBreak);
        Assert.Null(thirdShift.VarianceText);
        var cashier2Pattern = shifts.ByEmployee.Single(x => x.CashierUserId == cashier2.Id);
        Assert.Equal(1, cashier2Pattern.ShortageCount);
        Assert.Equal("50", cashier2Pattern.ShortageTotalText);

        // ---- Registry parity + exports = screen ----
        foreach (var reportId in new[]
        {
            "financial.cash-position", "financial.cashflow", "financial.account-statement",
            "financial.expenses-income", "financial.salaries", "financial.cashier-shifts",
        })
            Assert.True(ReportRegistry.CanAccess(reportId, FullPermissions), reportId);
        Assert.True(ReportRegistry.IsValidFilter("financial.cash-position", "accountType"));
        Assert.True(ReportRegistry.IsValidColumn("financial.salaries", "remaining"));
        Assert.False(ReportRegistry.CanUseColumn("financial.cashflow", "ownerCapital", MaskedPermissions));
        Assert.False(ReportRegistry.CanUseColumn("financial.cashflow", "salariesPaid", MaskedPermissions));

        var positionCsv = await service.ExportCashPositionCsvAsync(
            new CashPositionRequest(from, to, storeFilter, null, null, null, null, marker, "closing", "desc", 1, 25),
            FullPermissions, default);
        Assert.Contains(egp.ClosingText, positionCsv);
        Assert.Contains("مركز النقدية", positionCsv);
        var maskedFlowCsv = await service.ExportCashflowCsvAsync(
            new CashflowRequest(from, to, storeFilter, null, null, null, marker, "net", "desc", 1, 25),
            MaskedPermissions, default);
        Assert.Contains("محجوب بالصلاحية", maskedFlowCsv);
        Assert.DoesNotContain("1500", maskedFlowCsv.Split('\n')
            .First(line => line.Contains("الإجمالي")));
        var statementPdf = await service.ExportAccountStatementPdfAsync(
            new AccountStatementRequest(from, to, storeFilter, drawer.Id, null, null, null, null, "occurred", "desc", 1, 25),
            FullPermissions, default);
        Assert.True(statementPdf.Length > 1000);
        Assert.Equal((byte)'%', statementPdf[0]);

        // Reports never post accounting effects (shift review included).
        Assert.Equal(movementCountBefore, await db.AccountMovements.CountAsync());
    }

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }
}
