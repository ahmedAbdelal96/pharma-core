using System.Diagnostics;
using System.Security.Cryptography;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Modules.LegacyImport.Services;

namespace PharmaCore.IntegrationTests;

public sealed class LegacyImportSqlServerAcceptanceTests
{
    [Fact]
    public async Task LocalDb_backup_is_restored_read_only_and_read_as_staging_evidence()
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var localDb = new[] { "170", "160", "150" }
            .Select(version => Path.Combine(programFiles, "Microsoft SQL Server", version, "Tools", "Binn", "SqlLocalDB.exe"))
            .FirstOrDefault(File.Exists);
        if (localDb is null)
            throw Xunit.Sdk.SkipException.ForSkip("The guarded real SQL Server restore gate requires LocalDB on the test host.");

        StartLocalDb(localDb);
        var suffix = Guid.NewGuid().ToString("N");
        var sourceDatabase = $"PharmaCoreLegacyFixture_{suffix}";
        var unrelatedAnalysisDatabase = $"PharmaCoreLegacyImport_Unrelated_{suffix}";
        var root = Path.Combine(Path.GetTempPath(), $"pharmacore-legacy-reader-{suffix}");
        var backupDirectory = Path.Combine(root, "backups");
        var analysisDirectory = Path.Combine(root, "analysis");
        Directory.CreateDirectory(backupDirectory);
        Directory.CreateDirectory(analysisDirectory);
        var backupPath = Path.Combine(backupDirectory, "sanitized.bak");
        var localConnection = "Server=(localdb)\\MSSQLLocalDB;Integrated Security=True;TrustServerCertificate=True";
        string? analysisDatabase = null;
        try
        {
            await ExecuteAsync(localConnection, "master", $"CREATE DATABASE [{unrelatedAnalysisDatabase}]");
            await ExecuteAsync(localConnection, "master", $"CREATE DATABASE [{sourceDatabase}]");
            await ExecuteAsync(localConnection, sourceDatabase, """
                CREATE TABLE dbo.Products (product_id bigint NOT NULL PRIMARY KEY, product_name_ar nvarchar(200) NULL, product_code nvarchar(100) NULL, product_print_barcode int NULL, product_unit1 bigint NULL, product_unit2 bigint NULL, product_unit3 bigint NULL, product_unit1_2 decimal(18,3) NULL, product_unit1_3 decimal(18,3) NULL, sell_price decimal(18,3) NULL, unit2_sell_price decimal(18,3) NULL, unit3_sell_price decimal(18,3) NULL, buy_price decimal(18,3) NULL, tax_price decimal(18,3) NULL, active int NULL, deleted int NULL, product_has_expire int NULL);
                CREATE TABLE dbo.Product_Amount (pa_id bigint NOT NULL PRIMARY KEY, store_id bigint NOT NULL, product_id bigint NOT NULL, counter_id bigint NOT NULL, amount decimal(18,3) NULL, buy_price decimal(18,3) NULL, sell_price decimal(18,3) NULL, tax_price decimal(18,3) NULL);
                CREATE TABLE dbo.Product_units (unit_id bigint NOT NULL PRIMARY KEY, unit_name_ar nvarchar(200) NOT NULL, unit_name_en nvarchar(200) NULL, deleted int NULL);
                CREATE TABLE dbo.Stores (store_id bigint NOT NULL PRIMARY KEY, store_code nvarchar(100) NULL, store_name_ar nvarchar(200) NULL, store_name_en nvarchar(200) NULL, active int NULL);
                CREATE TABLE dbo.Companys (company_id bigint NOT NULL PRIMARY KEY, co_name_ar nvarchar(200) NULL, co_name_en nvarchar(200) NULL);
                CREATE TABLE dbo.Product_groups (group_id bigint NOT NULL PRIMARY KEY, group_name_ar nvarchar(200) NULL, group_name_en nvarchar(200) NULL);
                CREATE TABLE dbo.Product_description (pd_id bigint NOT NULL PRIMARY KEY, pd_name_ar nvarchar(200) NULL, pd_name_en nvarchar(200) NULL);
                CREATE TABLE dbo.Customer (customer_id bigint NOT NULL PRIMARY KEY, customer_name_ar nvarchar(200) NULL, customer_name_en nvarchar(200) NULL);
                CREATE TABLE dbo.Vendor (vendor_id bigint NOT NULL PRIMARY KEY, vendor_name_ar nvarchar(200) NULL, vendor_name_en nvarchar(200) NULL);
                CREATE TABLE dbo.Product_Vendor (PV_id bigint NOT NULL PRIMARY KEY, product_id bigint NULL, vendor_id bigint NULL);
                CREATE TABLE dbo.Gedo_customers (gc_id bigint NOT NULL PRIMARY KEY);
                CREATE TABLE dbo.Gedo_Vendors (gv_id bigint NOT NULL PRIMARY KEY);
                CREATE TABLE dbo.Gedo_Financial (gf_id bigint NOT NULL PRIMARY KEY);
                CREATE TABLE dbo.Account_Tree (account_id bigint NOT NULL PRIMARY KEY, account_name_ar nvarchar(200) NULL, account_name_en nvarchar(200) NULL);
                CREATE TABLE dbo.Cash_depots (cash_depot_id bigint NOT NULL PRIMARY KEY, cash_depot_name_ar nvarchar(200) NULL, cash_depot_name_en nvarchar(200) NULL);
                CREATE TABLE dbo.Co_bank (bank_id bigint NOT NULL PRIMARY KEY, bank_name_ar nvarchar(200) NULL, bank_name_en nvarchar(200) NULL);
                CREATE TABLE dbo.Tuning_accounts_reason (Tuning_accounts_reason_id bigint NOT NULL PRIMARY KEY, Tuning_accounts_reason_name_ar nvarchar(200) NULL, Tuning_accounts_reason_name_en nvarchar(200) NULL);
                CREATE TABLE dbo.Purchase_header (purchase_id bigint NOT NULL PRIMARY KEY, bill_number nvarchar(100) NULL, vendor_id bigint NULL, store_id bigint NULL);
                CREATE TABLE dbo.Purchase_details (details_id bigint NOT NULL, purchase_id bigint NOT NULL);
                CREATE TABLE dbo.Back_purchase_header (back_purchase_id bigint NOT NULL PRIMARY KEY, bill_number nvarchar(100) NULL);
                CREATE TABLE dbo.Back_purchase_details (back_purchase_id bigint NOT NULL, details_id bigint NOT NULL);
                CREATE TABLE dbo.Temp_Purchase_header (temp_purchase_id bigint NOT NULL PRIMARY KEY, bill_number nvarchar(100) NULL);
                CREATE TABLE dbo.Temp_Purchase_details (details_id bigint NOT NULL, temp_purchase_id bigint NOT NULL);
                CREATE TABLE dbo.Sales_header (sales_id bigint NOT NULL PRIMARY KEY, bill_number nvarchar(100) NULL, customer_id bigint NULL, store_id bigint NULL);
                CREATE TABLE dbo.Sales_details (sales_id bigint NOT NULL, details_id bigint NOT NULL);
                CREATE TABLE dbo.Back_sales_header (back_sales_id bigint NOT NULL PRIMARY KEY, bill_number nvarchar(100) NULL, customer_id bigint NULL, store_id bigint NULL);
                CREATE TABLE dbo.Back_Sales_details (back_sales_details_id bigint NOT NULL PRIMARY KEY);
                CREATE TABLE dbo.Sale_classes (sale_class_id bigint NOT NULL PRIMARY KEY, sale_class_name nvarchar(200) NULL);
                CREATE TABLE dbo.Employee (emp_id bigint NOT NULL PRIMARY KEY, emp_code nvarchar(100) NULL, emp_name_ar nvarchar(200) NULL, emp_name_en nvarchar(200) NULL, job_id bigint NULL, monthly_salary decimal(18,4) NULL);
                INSERT dbo.Stores(store_id, store_code, store_name_ar, store_name_en, active) VALUES (1, N'S-1', N'مخزن اختبار', N'Test Store', 1);
                INSERT dbo.Product_units(unit_id, unit_name_ar, unit_name_en, deleted) VALUES (1, N'علبة', N'Box', 1);
                INSERT dbo.Products(product_id, product_name_ar, product_code, product_print_barcode, product_unit1, sell_price, unit2_sell_price, unit3_sell_price, buy_price, tax_price, active, deleted, product_has_expire) VALUES (101, N'صنف fixture', N'FX-101', 1, 1, 15, 5, 1, 10, 0, 1, 0, 1);
                INSERT dbo.Product_Amount(pa_id, store_id, product_id, counter_id, amount, buy_price, sell_price, tax_price) VALUES (501, 1, 101, 1, 12.500, 10, 15, 0);
                INSERT dbo.Employee(emp_id, emp_code, emp_name_ar, emp_name_en, job_id, monthly_salary) VALUES (701, N'EMP-701', N'موظف مصدر اختبار', N'Source Employee', 1, 12345.6700);
                """);
            await ExecuteAsync(localConnection, "master", $"BACKUP DATABASE [{sourceDatabase}] TO DISK = N'{SqlLiteral(backupPath)}' WITH INIT, COPY_ONLY");
            await ExecuteAsync(localConnection, sourceDatabase, "UPDATE dbo.Products SET product_name_ar = N'صنف fixture أحدث'");
            await Task.Delay(TimeSpan.FromSeconds(2));
            await ExecuteAsync(localConnection, "master", $"BACKUP DATABASE [{sourceDatabase}] TO DISK = N'{SqlLiteral(backupPath)}' WITH NOINIT, COPY_ONLY");
            var exportPath = Environment.GetEnvironmentVariable("PHARMACORE_EXPORT_LEGACY_FIXTURE_PATH");
            if (!string.IsNullOrWhiteSpace(exportPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(exportPath)!);
                File.Copy(backupPath, exportPath, overwrite: true);
            }

            var backupHash = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(backupPath))).ToLowerInvariant();
            analysisDatabase = $"PharmaCoreLegacyImport_{backupHash[..16]}";
            var reader = new SqlServerLegacySourceReader(Options.Create(new LegacyImportOptions
            {
                BackupDirectory = backupDirectory,
                AnalysisDirectory = analysisDirectory,
                SqlServerConnectionString = localConnection,
                SourceLineageId = "fixture-localdb"
            }));
            var snapshot = await reader.ReadBackupAsync(backupPath);

            Assert.True(snapshot.IsReadOnlyVerified);
            Assert.Equal(2, snapshot.BackupSetPosition);
            Assert.Single(snapshot.Products);
            Assert.Equal("101", snapshot.Products[0].SourceRecordId);
            Assert.Equal("صنف fixture أحدث", snapshot.Products[0].NameAr);
            Assert.Single(snapshot.Inventory);
            Assert.Equal("12.500", snapshot.Inventory[0].RawQuantityText);
            var employeeRows = new List<PharmaCore.Api.Modules.LegacyImport.Interfaces.LegacyBusinessSourceRow>();
            Assert.NotNull(snapshot.BusinessStreamFactory);
            await foreach (var row in snapshot.BusinessStreamFactory!(CancellationToken.None))
                if (row.SourceTable == "Employee") employeeRows.Add(row);
            var stagedEmployee = Assert.Single(employeeRows);
            Assert.Equal("701", stagedEmployee.SourceRecordId);
            Assert.DoesNotContain("monthly_salary", stagedEmployee.RawDataJson, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("12345.67", stagedEmployee.RawDataJson, StringComparison.Ordinal);
            Assert.StartsWith("PharmaCoreLegacyImport_", snapshot.AnalysisDatabaseName, StringComparison.Ordinal);
            Assert.True(await DatabaseExistsAsync(localConnection, unrelatedAnalysisDatabase));
            analysisDatabase = snapshot.AnalysisDatabaseName;
        }
        finally
        {
            if (analysisDatabase is not null)
                await ExecuteAsync(localConnection, "master", $"IF DB_ID('{analysisDatabase}') IS NOT NULL BEGIN ALTER DATABASE [{analysisDatabase}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{analysisDatabase}]; END");
            await ExecuteAsync(localConnection, "master", $"IF DB_ID('{sourceDatabase}') IS NOT NULL BEGIN ALTER DATABASE [{sourceDatabase}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{sourceDatabase}]; END");
            await ExecuteAsync(localConnection, "master", $"IF DB_ID('{unrelatedAnalysisDatabase}') IS NOT NULL BEGIN ALTER DATABASE [{unrelatedAnalysisDatabase}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{unrelatedAnalysisDatabase}]; END");
            SqlConnection.ClearAllPools();
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    private static void StartLocalDb(string executable)
    {
        using var process = Process.Start(new ProcessStartInfo(executable, "start MSSQLLocalDB") { UseShellExecute = false, CreateNoWindow = true });
        process?.WaitForExit(30_000);
    }

    private static async Task ExecuteAsync(string connectionString, string database, string sql)
    {
        var builder = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = database };
        await using var connection = new SqlConnection(builder.ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = 300 };
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<bool> DatabaseExistsAsync(string connectionString, string database)
    {
        var builder = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "master" };
        await using var connection = new SqlConnection(builder.ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand("SELECT CASE WHEN DB_ID(@database) IS NULL THEN 0 ELSE 1 END", connection);
        command.Parameters.AddWithValue("database", database);
        return Convert.ToInt32(await command.ExecuteScalarAsync()) == 1;
    }

    private static string SqlLiteral(string value) => value.Replace("'", "''", StringComparison.Ordinal);
}
