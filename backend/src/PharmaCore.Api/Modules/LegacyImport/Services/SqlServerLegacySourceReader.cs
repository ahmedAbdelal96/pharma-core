using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Runtime.CompilerServices;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Modules.LegacyImport.Interfaces;

namespace PharmaCore.Api.Modules.LegacyImport.Services;

public sealed class LegacyImportOptions
{
    public string BackupDirectory { get; set; } = string.Empty;
    public string AnalysisDirectory { get; set; } = string.Empty;
    public string SqlServerConnectionString { get; set; } = string.Empty;
    public string SourceLineageId { get; set; } = "legacy-pharmacy-sqlserver";
    public string AnalysisDatabasePrefix { get; set; } = "PharmaCoreLegacyImport";
    public string Mode { get; set; } = "PostCutover";
    public long MaxUploadBytes { get; set; } = 5L * 1024 * 1024 * 1024;
    public int UploadRetentionDays { get; set; } = 30;
    public int AnalysisRetentionDays { get; set; } = 14;
}

public sealed class SqlServerLegacySourceReader(IOptions<LegacyImportOptions> options) : ILegacySourceReader
{
    private readonly LegacyImportOptions settings = options.Value;

    public async Task<LegacySourceSnapshotData> ReadBackupAsync(string backupFilePath, CancellationToken cancellationToken = default)
        => await ReadBackupCoreAsync(backupFilePath, null, cancellationToken);

    /// <summary>
    /// Reads one explicitly selected backup set for isolated source-compatibility verification.
    /// The application importer uses <see cref="ReadBackupAsync"/>, which always selects the newest full set.
    /// This method is not exposed through an application endpoint.
    /// </summary>
    public async Task<LegacySourceSnapshotData> ReadBackupSetForVerificationAsync(string backupFilePath, int backupSetPosition, CancellationToken cancellationToken = default)
    {
        if (backupSetPosition < 1) throw new ArgumentOutOfRangeException(nameof(backupSetPosition));
        return await ReadBackupCoreAsync(backupFilePath, backupSetPosition, cancellationToken);
    }

    private async Task<LegacySourceSnapshotData> ReadBackupCoreAsync(string backupFilePath, int? requestedPosition, CancellationToken cancellationToken)
    {
        var file = new FileInfo(backupFilePath);
        if (!file.Exists || !string.Equals(file.Extension, ".bak", StringComparison.OrdinalIgnoreCase))
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["backupFileName"] = ["ملف النسخة الاحتياطية غير موجود أو ليس ملف SQL Server بصيغة .bak."] });

        EnsureLocalSqlServer();
        var fingerprint = await ComputeFingerprintAsync(file.FullName, cancellationToken);
        var masterBuilder = new SqlConnectionStringBuilder(settings.SqlServerConnectionString) { InitialCatalog = "master" };
        await using var master = new SqlConnection(masterBuilder.ConnectionString);
        await master.OpenAsync(cancellationToken);

        var header = await ReadBackupHeaderAsync(master, file.FullName, requestedPosition, cancellationToken);
        var databaseName = BuildDatabaseName(fingerprint, header.Position);
        await CleanupExpiredAnalysisDatabasesAsync(master, databaseName, cancellationToken);
        if (!await DatabaseExistsAsync(master, databaseName, cancellationToken))
            await RestoreDatabaseAsync(master, file.FullName, databaseName, header, cancellationToken);
        await MarkDatabaseReadOnlyAsync(master, databaseName, cancellationToken);

        var sourceBuilder = new SqlConnectionStringBuilder(settings.SqlServerConnectionString) { InitialCatalog = databaseName };
        await using var source = new SqlConnection(sourceBuilder.ConnectionString);
        await source.OpenAsync(cancellationToken);
        await VerifyReadOnlyAsync(source, databaseName, cancellationToken);

        var productColumns = await ReadColumnsAsync(source, "Products", cancellationToken);
        var inventoryColumns = await ReadColumnsAsync(source, "Product_Amount", cancellationToken);
        EnsureRequiredColumn(productColumns, "product_id", "Products");
        EnsureRequiredColumn(inventoryColumns, "store_id", "Product_Amount");
        EnsureRequiredColumn(inventoryColumns, "product_id", "Product_Amount");
        EnsureRequiredColumn(inventoryColumns, "counter_id", "Product_Amount");

        var companyColumns = await ReadColumnsAsync(source, "Companys", cancellationToken);
        var groupColumns = await ReadColumnsAsync(source, "Product_groups", cancellationToken);
        var descriptionColumns = await ReadColumnsAsync(source, "Product_description", cancellationToken);
        var unitColumns = await ReadColumnsAsync(source, "Product_units", cancellationToken);
        var storeColumns = await ReadColumnsAsync(source, "Stores", cancellationToken);
        var businessTables = new (string Table, string[] Keys, string[] Names)[]
        {
            ("Customer", ["customer_id"], ["customer_name_ar", "customer_name_en"]),
            ("Vendor", ["vendor_id"], ["vendor_name_ar", "vendor_name_en"]),
            ("Companys", ["company_id"], ["co_name_ar", "co_name_en"]),
            ("Product_Vendor", ["PV_id", "product_id", "vendor_id"], []),
            ("Gedo_customers", ["gc_id"], []),
            ("Gedo_Vendors", ["gv_id"], []),
            ("Gedo_Financial", ["gf_id"], []),
            ("Account_Tree", ["account_id"], ["account_name_ar", "account_name_en"]),
            ("Cash_depots", ["cash_depot_id"], ["cash_depot_name_ar", "cash_depot_name_en"]),
            ("Co_bank", ["bank_id"], ["bank_name_ar", "bank_name_en"]),
            ("Tuning_accounts_reason", ["Tuning_accounts_reason_id"], ["Tuning_accounts_reason_name_ar", "Tuning_accounts_reason_name_en"]),
            ("Purchase_header", ["purchase_id"], ["bill_number"]),
            ("Purchase_details", ["details_id", "purchase_id"], []),
            ("Back_purchase_header", ["back_purchase_id"], ["bill_number"]),
            ("Back_purchase_details", ["back_purchase_id", "details_id"], []),
            ("Temp_Purchase_header", ["temp_purchase_id"], ["bill_number"]),
            ("Temp_Purchase_details", ["details_id", "temp_purchase_id"], []),
            ("Sales_header", ["sales_id"], ["bill_number"]),
            ("Sales_details", ["sales_id", "details_id"], []),
            ("Back_sales_header", ["back_sales_id"], ["bill_number"]),
            ("Back_Sales_details", ["back_sales_details_id"], []),
            ("Sale_classes", ["sale_class_id"], ["sale_class_name"]),
            ("Employee", ["emp_id"], ["emp_name_ar", "emp_name_en"]),
            ("Shortcoming", ["id"], [])
        };
        var businessColumns = new Dictionary<string, IReadOnlySet<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in businessTables)
        {
            var columns = await ReadColumnsAsync(source, item.Table, cancellationToken);
            foreach (var key in item.Keys) EnsureRequiredColumn(columns, key, item.Table);
            businessColumns.Add(item.Table, columns);
        }
        EnsureRequiredColumn(unitColumns, "unit_id", "Product_units");
        var products = await ReadProductsAsync(source, productColumns, companyColumns, groupColumns, descriptionColumns, unitColumns, cancellationToken);
        var inventory = await ReadInventoryAsync(source, inventoryColumns, cancellationToken);
        var units = await ReadUnitDefinitionsAsync(source, unitColumns, cancellationToken);
        var stores = await ReadStoresAsync(source, storeColumns, cancellationToken);
        var archiveTables = await ReadCompleteArchiveMetadataAsync(source, cancellationToken);
        var schemaFingerprint = Hash(string.Join("\n", archiveTables.Select(table => $"{table.TableName}:{table.SchemaJson}")));
        var sourceDatabaseName = header.DatabaseName ?? databaseName;

        return new LegacySourceSnapshotData(
            settings.SourceLineageId,
            sourceDatabaseName,
            file.Name,
            fingerprint,
            databaseName,
            schemaFingerprint,
            true,
            header.Position,
            header.BackupStartedAtUtc,
            products,
            inventory,
            units,
            stores,
            [],
            archiveTables,
            [])
        {
            ArchiveStreamFactory = token => StreamArchiveRowsAsync(sourceBuilder.ConnectionString, databaseName, archiveTables, token),
            BusinessStreamFactory = token => StreamBusinessRowsAsync(sourceBuilder.ConnectionString, databaseName, businessTables, token)
        };
    }

    private static async Task<IReadOnlyList<LegacyArchiveTableSource>> ReadCompleteArchiveMetadataAsync(SqlConnection connection, CancellationToken cancellationToken)
    {
        var tableNames = new List<string>();
        var unsupportedSchemas = new List<string>();
        await using (var command = new SqlCommand("SELECT s.name, t.name FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id WHERE t.is_ms_shipped=0 ORDER BY s.name, t.name", connection))
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            while (await reader.ReadAsync(cancellationToken))
            {
                if (string.Equals(reader.GetString(0), "dbo", StringComparison.OrdinalIgnoreCase)) tableNames.Add(reader.GetString(1));
                else unsupportedSchemas.Add(reader.GetString(0));
            }
        if (unsupportedSchemas.Count > 0)
            throw new InvalidOperationException($"Legacy archive found tables outside dbo ({string.Join(", ", unsupportedSchemas.Distinct(StringComparer.OrdinalIgnoreCase))}); import stopped to avoid an incomplete archive.");

        var tables = new List<LegacyArchiveTableSource>(tableNames.Count);
        foreach (var tableName in tableNames)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var columns = new List<(string Name, string Type, short MaxLength, byte Precision, byte Scale, bool Nullable, int? PrimaryKeyOrdinal)>();
            const string schemaSql = """
                SELECT c.name, ty.name, c.max_length, c.precision, c.scale, c.is_nullable, ic.key_ordinal
                FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id
                JOIN sys.columns c ON c.object_id=t.object_id JOIN sys.types ty ON ty.user_type_id=c.user_type_id
                LEFT JOIN sys.indexes i ON i.object_id=t.object_id AND i.is_primary_key=1
                LEFT JOIN sys.index_columns ic ON ic.object_id=t.object_id AND ic.index_id=i.index_id AND ic.column_id=c.column_id
                WHERE s.name='dbo' AND t.name=@table ORDER BY c.column_id
                """;
            await using (var schemaCommand = new SqlCommand(schemaSql, connection))
            {
                schemaCommand.Parameters.AddWithValue("table", tableName);
                await using var schemaReader = await schemaCommand.ExecuteReaderAsync(cancellationToken);
                while (await schemaReader.ReadAsync(cancellationToken))
                    columns.Add((schemaReader.GetString(0), schemaReader.GetString(1), schemaReader.GetInt16(2), schemaReader.GetByte(3), schemaReader.GetByte(4), schemaReader.GetBoolean(5), schemaReader.IsDBNull(6) ? null : Convert.ToInt32(schemaReader.GetValue(6), CultureInfo.InvariantCulture)));
            }
            if (columns.Count == 0) throw new InvalidOperationException($"Legacy table schema could not be read: dbo.{tableName}");

            var excluded = columns.Select(column => column.Name).Where(IsSensitiveColumn).ToArray();
            var schemaJson = JsonSerializer.Serialize(columns.Select(column => new
            {
                name = column.Name, sqlType = column.Type, maxLength = column.MaxLength, precision = column.Precision,
                scale = column.Scale, nullable = column.Nullable, primaryKeyOrdinal = column.PrimaryKeyOrdinal,
                preserved = !IsSensitiveColumn(column.Name)
            }));
            await using var countCommand = new SqlCommand($"SELECT COUNT_BIG(*) FROM dbo.{QuoteIdentifier(tableName)}", connection) { CommandTimeout = 180 };
            var count = Convert.ToInt64(await countCommand.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
            tables.Add(new LegacyArchiveTableSource(tableName, schemaJson, count, excluded));
        }
        return tables;
    }

    private static async IAsyncEnumerable<LegacyArchiveRowSource> StreamArchiveRowsAsync(
        string connectionString, string databaseName, IReadOnlyList<LegacyArchiveTableSource> tables,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await VerifyReadOnlyAsync(connection, databaseName, cancellationToken);
        foreach (var table in tables)
        {
            var tableName = table.TableName;
            using var schema = JsonDocument.Parse(table.SchemaJson);
            var columns = schema.RootElement.EnumerateArray().Select(column => new
            {
                Name = column.GetProperty("name").GetString()!,
                Preserved = column.GetProperty("preserved").GetBoolean(),
                KeyOrdinal = column.GetProperty("primaryKeyOrdinal").ValueKind == JsonValueKind.Null ? (int?)null : column.GetProperty("primaryKeyOrdinal").GetInt32()
            }).ToArray();
            var included = columns.Where(column => column.Preserved).ToArray();
            var keyColumns = columns.Where(column => column.Preserved && column.KeyOrdinal.HasValue).OrderBy(column => column.KeyOrdinal).Select(column => column.Name).ToArray();
            var select = $"SELECT {(included.Length == 0 ? "1 AS [__empty_row]" : string.Join(", ", included.Select(column => QuoteIdentifier(column.Name))))} FROM dbo.{QuoteIdentifier(tableName)}";
            if (keyColumns.Length > 0) select += $" ORDER BY {string.Join(", ", keyColumns.Select(QuoteIdentifier))}";
            await using (var rowCommand = new SqlCommand(select, connection) { CommandTimeout = 180 })
            await using (var rowReader = await rowCommand.ExecuteReaderAsync(cancellationToken))
            {
                long ordinal = 0;
                while (await rowReader.ReadAsync(cancellationToken))
                {
                    ordinal++;
                    var data = new Dictionary<string, string?>(StringComparer.Ordinal);
                    for (var index = 0; index < rowReader.FieldCount; index++)
                    {
                        if (rowReader.GetName(index) == "__empty_row") continue;
                        var value = rowReader.IsDBNull(index) ? null : rowReader.GetValue(index);
                        data[rowReader.GetName(index)] = value switch
                        {
                            null => null,
                            byte[] bytes => Convert.ToBase64String(bytes),
                            DateTime date => date.ToString("O", CultureInfo.InvariantCulture),
                            DateTimeOffset date => date.ToString("O", CultureInfo.InvariantCulture),
                            IFormattable formatted => formatted.ToString(null, CultureInfo.InvariantCulture),
                            _ => Convert.ToString(value, CultureInfo.InvariantCulture)
                        };
                    }
                    var key = keyColumns.Length == 0 ? null : JsonSerializer.Serialize(keyColumns.ToDictionary(column => column, column => data.GetValueOrDefault(column), StringComparer.Ordinal));
                    var json = JsonSerializer.Serialize(data);
                    yield return new LegacyArchiveRowSource(tableName, ordinal, key, Hash(json), json);
                }
            }
        }
    }

    private static bool IsSensitiveColumn(string name)
    {
        var normalized = name.Replace("_", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal).ToLowerInvariant();
        return normalized.Contains("password", StringComparison.Ordinal) || normalized.Contains("passwd", StringComparison.Ordinal) ||
            normalized.Contains("pwd", StringComparison.Ordinal) || normalized.Contains("secret", StringComparison.Ordinal) ||
            normalized.Contains("token", StringComparison.Ordinal) || normalized.Contains("passwordhash", StringComparison.Ordinal);
    }

    private static async IAsyncEnumerable<LegacyBusinessSourceRow> StreamBusinessRowsAsync(
        string connectionString,
        string databaseName,
        IReadOnlyList<(string Table, string[] Keys, string[] Names)> tables,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await VerifyReadOnlyAsync(connection, databaseName, cancellationToken);
        foreach (var (table, keys, displayFields) in tables)
        {
            var select = table switch
            {
                "Customer" => $"SELECT c.*, (SELECT COUNT_BIG(*) FROM dbo.Sales_header sh WHERE sh.customer_id=c.customer_id) AS legacy_sales_header_count FROM dbo.Customer c ORDER BY {string.Join(", ", keys.Select(key => "c." + QuoteIdentifier(key)))}",
                "Vendor" => $"SELECT v.*, (SELECT COUNT_BIG(*) FROM dbo.Purchase_header ph WHERE ph.vendor_id=v.vendor_id) AS legacy_purchase_header_count FROM dbo.Vendor v ORDER BY {string.Join(", ", keys.Select(key => "v." + QuoteIdentifier(key)))}",
                // Historical attribution only. Never stage employee passwords, usernames, permissions, salary, or contact data.
                "Employee" => "SELECT emp_id, emp_code, emp_name_ar, emp_name_en, job_id FROM dbo.Employee ORDER BY emp_id",
                _ => $"SELECT * FROM [dbo].{QuoteIdentifier(table)} ORDER BY {string.Join(", ", keys.Select(QuoteIdentifier))}"
            };
            await using var command = new SqlCommand(select, connection) { CommandTimeout = 120 };
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var data = new Dictionary<string, string?>(StringComparer.Ordinal);
                for (var index = 0; index < reader.FieldCount; index++)
                {
                    var value = reader.IsDBNull(index) ? null : reader.GetValue(index);
                    data[reader.GetName(index)] = value switch
                    {
                        null => null,
                        DateTime date => date.ToString("O", CultureInfo.InvariantCulture),
                        DateTimeOffset date => date.ToString("O", CultureInfo.InvariantCulture),
                        IFormattable formatted => formatted.ToString(null, CultureInfo.InvariantCulture),
                        _ => Convert.ToString(value, CultureInfo.InvariantCulture)
                    };
                }
                var keyValues = keys.ToDictionary(key => key, key => data.GetValueOrDefault(key), StringComparer.OrdinalIgnoreCase);
                if (keys.Any(key => string.IsNullOrWhiteSpace(data.GetValueOrDefault(key)))) continue;
                var sourceId = keys.Count() == 1
                    ? data[keys[0]]!
                    : string.Join("|", keys.Select(key => $"{key}={data[key]}"));
                var keyJson = JsonSerializer.Serialize(keyValues);
                var rawJson = JsonSerializer.Serialize(data);
                var displayName = displayFields.Select(field => data.GetValueOrDefault(field)).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
                yield return new LegacyBusinessSourceRow(table, sourceId, keyJson, Hash(rawJson), displayName, rawJson);
            }
        }
    }

    private async Task<IReadOnlyList<LegacyStoreSourceRow>> ReadStoresAsync(SqlConnection connection, IReadOnlySet<string> columns, CancellationToken cancellationToken)
    {
        EnsureRequiredColumn(columns, "store_id", "Stores");
        var projection = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["store_id"] = "store_id", ["store_code"] = "store_code", ["store_name_ar"] = "name_ar",
            ["store_name_en"] = "name_en", ["active"] = "active"
        };
        var sql = $"SELECT {BuildProjection(columns, projection, "s")}, (SELECT COUNT_BIG(*) FROM dbo.Product_Amount pa WHERE pa.store_id=s.store_id) AS inventory_row_count, (SELECT COUNT_BIG(*) FROM dbo.Sales_header h WHERE h.store_id=s.store_id) AS sales_header_count, (SELECT COUNT_BIG(*) FROM dbo.Purchase_header h WHERE h.store_id=s.store_id) AS purchase_header_count FROM dbo.Stores s ORDER BY s.store_id";
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = 120 };
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var rows = new List<LegacyStoreSourceRow>();
        while (await reader.ReadAsync(cancellationToken))
        {
            var id = Long(Value(reader, "store_id"))?.ToString(CultureInfo.InvariantCulture);
            if (string.IsNullOrWhiteSpace(id)) continue;
            rows.Add(new LegacyStoreSourceRow(id, Text(Value(reader, "store_code")), Text(Value(reader, "name_ar")), Text(Value(reader, "name_en")), Text(Value(reader, "active")),
                Int(Value(reader, "inventory_row_count")), Int(Value(reader, "sales_header_count")), Int(Value(reader, "purchase_header_count"))));
        }
        return rows;
    }

    private async Task CleanupExpiredAnalysisDatabasesAsync(SqlConnection connection, string currentDatabaseName, CancellationToken cancellationToken)
    {
        var prefix = Sanitize(settings.AnalysisDatabasePrefix) + "_";
        var retentionDays = Math.Clamp(settings.AnalysisRetentionDays, 1, 365);
        await using var list = new SqlCommand("SELECT name FROM sys.databases WHERE LEFT(name, LEN(@prefix)) = @prefix AND name <> @current AND is_read_only = 1 AND state = 0 AND create_date < DATEADD(day, -@days, SYSUTCDATETIME())", connection);
        list.Parameters.AddWithValue("prefix", prefix);
        list.Parameters.AddWithValue("current", currentDatabaseName);
        list.Parameters.AddWithValue("days", retentionDays);
        var expired = new List<string>();
        await using (var reader = await list.ExecuteReaderAsync(cancellationToken))
            while (await reader.ReadAsync(cancellationToken)) expired.Add(reader.GetString(0));

        foreach (var name in expired)
        {
            await using var drop = new SqlCommand($"ALTER DATABASE {QuoteIdentifier(name)} SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE {QuoteIdentifier(name)}", connection) { CommandTimeout = 180 };
            await drop.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private async Task<IReadOnlyList<LegacyProductSourceRow>> ReadProductsAsync(SqlConnection connection, IReadOnlySet<string> columns, IReadOnlySet<string> companyColumns, IReadOnlySet<string> groupColumns, IReadOnlySet<string> descriptionColumns, IReadOnlySet<string> unitColumns, CancellationToken cancellationToken)
    {
        var projection = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["product_id"] = "product_id", ["product_name_ar"] = "name_ar", ["product_name_en"] = "name_en",
            ["product_scientific_name"] = "scientific_name", ["product_code"] = "product_code", ["product_fast_code"] = "fast_code",
            ["product_int_code"] = "internal_code", ["product_print_barcode"] = "print_barcode_flag_raw", ["company_id"] = "company_id",
            ["group_id"] = "group_id", ["pd_id"] = "description_id", ["site_id"] = "site_id", ["product_unit1"] = "unit1",
            ["product_unit2"] = "unit2", ["product_unit3"] = "unit3", ["product_unit1_2"] = "unit1_part2", ["product_unit1_3"] = "unit1_part3",
            ["product_sale_unit"] = "sale_unit", ["sell_price"] = "sell_price", ["unit2_sell_price"] = "unit2_sell_price", ["unit3_sell_price"] = "unit3_sell_price", ["buy_price"] = "buy_price", ["tax_price"] = "tax_price",
            ["active"] = "active", ["deleted"] = "deleted", ["product_has_expire"] = "has_expiry",
            ["product_unit1_sale"] = "unit1_sale", ["product_drug"] = "drug", ["amount_zero"] = "amount_zero",
            ["product_minus"] = "minus", ["product_made"] = "made"
        };
        for (var codeIndex = 1; codeIndex <= 14; codeIndex++) projection[$"product_int_code{codeIndex}"] = $"internal_code{codeIndex}";
        var joins = new List<string>();
        var extraProjection = new List<string>();
        AddLookup("Companys", "c", "company_id", "company_id", "co_name_ar", "company_name_ar", "co_name_en", "company_name_en", companyColumns);
        AddLookup("Product_groups", "g", "group_id", "group_id", "group_name_ar", "group_name_ar", "group_name_en", "group_name_en", groupColumns);
        AddLookup("Product_description", "d", "pd_id", "pd_id", "pd_name_ar", "description_name_ar", "pd_name_en", "description_name_en", descriptionColumns);
        AddUnitLookup("u1", "product_unit1", "unit1_name");
        AddUnitLookup("u2", "product_unit2", "unit2_name");
        AddUnitLookup("u3", "product_unit3", "unit3_name");
        // The lookup tables are small and indexed. Loop joins avoid the large hash
        // memory grant that can stall a LocalDB restore on pharmacy workstations.
        var sql = $"SELECT {BuildProjection(columns, projection, "p")}{(extraProjection.Count > 0 ? ", " + string.Join(", ", extraProjection) : string.Empty)} FROM [dbo].[Products] p {string.Join(" ", joins)} ORDER BY p.[product_id] OPTION (LOOP JOIN, MAXDOP 1)";
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = 180 };
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var rows = new List<LegacyProductSourceRow>();
        while (await reader.ReadAsync(cancellationToken))
        {
            var values = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["product_id"] = Value(reader, "product_id"), ["name_ar"] = Value(reader, "name_ar"), ["name_en"] = Value(reader, "name_en"),
                ["scientific_name"] = Value(reader, "scientific_name"), ["product_code"] = Value(reader, "product_code"), ["fast_code"] = Value(reader, "fast_code"),
                ["internal_code"] = Value(reader, "internal_code"), ["print_barcode_flag_raw"] = Value(reader, "print_barcode_flag_raw"), ["company_id"] = Value(reader, "company_id"),
                ["group_id"] = Value(reader, "group_id"), ["description_id"] = Value(reader, "description_id"), ["site_id"] = Value(reader, "site_id"),
                ["unit1"] = Value(reader, "unit1"), ["unit2"] = Value(reader, "unit2"), ["unit3"] = Value(reader, "unit3"),
                ["unit1_part2"] = Value(reader, "unit1_part2"), ["unit1_part3"] = Value(reader, "unit1_part3"), ["sale_unit"] = Value(reader, "sale_unit"),
                ["sell_price"] = Value(reader, "sell_price"), ["unit2_sell_price"] = Value(reader, "unit2_sell_price"), ["unit3_sell_price"] = Value(reader, "unit3_sell_price"), ["buy_price"] = Value(reader, "buy_price"), ["tax_price"] = Value(reader, "tax_price"),
                ["active"] = Value(reader, "active"), ["deleted"] = Value(reader, "deleted"), ["has_expiry"] = Value(reader, "has_expiry"),
                ["unit1_sale"] = Value(reader, "unit1_sale"), ["drug"] = Value(reader, "drug"), ["amount_zero"] = Value(reader, "amount_zero"),
                ["minus"] = Value(reader, "minus"), ["made"] = Value(reader, "made"),
                ["company_name_ar"] = Value(reader, "company_name_ar"), ["company_name_en"] = Value(reader, "company_name_en"),
                ["group_name_ar"] = Value(reader, "group_name_ar"), ["group_name_en"] = Value(reader, "group_name_en"),
                ["description_name_ar"] = Value(reader, "description_name_ar"), ["description_name_en"] = Value(reader, "description_name_en"),
                ["unit1_name"] = Value(reader, "unit1_name"), ["unit2_name"] = Value(reader, "unit2_name"), ["unit3_name"] = Value(reader, "unit3_name")
            };
            var identifierCandidates = new List<LegacyIdentifierSourceValue>();
            AddIdentifier(identifierCandidates, "ProductCode", "product_code", values["product_code"]);
            AddIdentifier(identifierCandidates, "FastCode", "product_fast_code", values["fast_code"]);
            AddIdentifier(identifierCandidates, "InternalCode", "product_int_code", values["internal_code"]);
            for (var codeIndex = 1; codeIndex <= 14; codeIndex++) AddIdentifier(identifierCandidates, "InternalCode", $"product_int_code{codeIndex}", Value(reader, $"internal_code{codeIndex}"));
            values["identifier_candidates"] = identifierCandidates;
            foreach (var keyName in new[] { "company_name_ar", "company_name_en", "group_name_ar", "group_name_en", "description_name_ar", "description_name_en", "unit1_name", "unit2_name", "unit3_name", "unit1_sale", "drug", "amount_zero", "minus", "made" })
                values[keyName] = values.GetValueOrDefault(keyName);
            var key = Convert.ToString(values["product_id"], CultureInfo.InvariantCulture) ?? string.Empty;
            var canonicalKey = JsonSerializer.Serialize(new Dictionary<string, object?> { ["product_id"] = key });
            var canonical = JsonSerializer.Serialize(values, new JsonSerializerOptions { WriteIndented = false });
            rows.Add(new LegacyProductSourceRow(
                key, canonicalKey, Hash(canonical), Text(values["name_ar"]), Text(values["name_en"]), Text(values["scientific_name"]),
                Text(values["product_code"]), Text(values["fast_code"]), Text(values["internal_code"]), Text(values["print_barcode_flag_raw"]),
                Long(values["company_id"]), Long(values["group_id"]), Long(values["description_id"]), Long(values["site_id"]),
                Text(values["unit1"]), Text(values["unit2"]), Text(values["unit3"]), Text(values["unit1_part2"]), Text(values["unit1_part3"]),
                Text(values["sale_unit"]), DecimalText(values["sell_price"]), DecimalText(values["buy_price"]), DecimalText(values["tax_price"]),
                Text(values["active"]), Text(values["deleted"]), Text(values["has_expiry"]))
            {
                IdentifierCandidates = identifierCandidates,
                CompanyNameAr = Text(values["company_name_ar"]), CompanyNameEn = Text(values["company_name_en"]),
                GroupNameAr = Text(values["group_name_ar"]), GroupNameEn = Text(values["group_name_en"]),
                DescriptionNameAr = Text(values["description_name_ar"]), DescriptionNameEn = Text(values["description_name_en"]),
                Unit1Name = Text(values["unit1_name"]), Unit2Name = Text(values["unit2_name"]), Unit3Name = Text(values["unit3_name"]),
                Unit1SaleRaw = Text(values["unit1_sale"]), DrugRaw = Text(values["drug"]), AmountZeroRaw = Text(values["amount_zero"]),
                MinusRaw = Text(values["minus"]), MadeRaw = Text(values["made"]),
                Unit2SellPriceText = DecimalText(values["unit2_sell_price"]), Unit3SellPriceText = DecimalText(values["unit3_sell_price"])
            });
        }
        return rows;

        void AddLookup(string table, string alias, string sourceId, string lookupId, string nameAr, string outputAr, string nameEn, string outputEn, IReadOnlySet<string> lookupColumns)
        {
            if (columns.Contains(sourceId) && lookupColumns.Contains(lookupId) && lookupColumns.Contains(nameAr))
            {
                joins.Add($"LEFT JOIN [dbo].[{table}] {alias} ON {alias}.[{lookupId}] = p.[{sourceId}]");
                extraProjection.Add($"{alias}.[{nameAr}] AS [{outputAr}]");
                extraProjection.Add(lookupColumns.Contains(nameEn) ? $"{alias}.[{nameEn}] AS [{outputEn}]" : $"CAST(NULL AS nvarchar(200)) AS [{outputEn}]");
            }
            else
            {
                extraProjection.Add($"CAST(NULL AS nvarchar(200)) AS [{outputAr}]");
                extraProjection.Add($"CAST(NULL AS nvarchar(200)) AS [{outputEn}]");
            }
        }

        void AddUnitLookup(string alias, string productField, string output)
        {
            if (columns.Contains(productField) && unitColumns.Contains("unit_id") && unitColumns.Contains("unit_name_ar"))
            {
                joins.Add($"LEFT JOIN [dbo].[Product_units] {alias} ON {alias}.[unit_id] = p.[{productField}]");
                extraProjection.Add($"{alias}.[unit_name_ar] AS [{output}]");
            }
            else extraProjection.Add($"CAST(NULL AS nvarchar(200)) AS [{output}]");
        }
    }

    private static async Task<IReadOnlyList<LegacyUnitSourceRow>> ReadUnitDefinitionsAsync(SqlConnection connection, IReadOnlySet<string> columns, CancellationToken cancellationToken)
    {
        var projection = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["unit_id"] = "unit_id", ["unit_name_ar"] = "name_ar", ["unit_name_en"] = "name_en", ["deleted"] = "deleted"
        };
        var sql = $"SELECT {BuildProjection(columns, projection)} FROM [dbo].[Product_units] ORDER BY [unit_id]";
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = 60 };
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var rows = new List<LegacyUnitSourceRow>();
        while (await reader.ReadAsync(cancellationToken))
        {
            var sourceId = Convert.ToString(Value(reader, "unit_id"), CultureInfo.InvariantCulture)?.Trim();
            if (string.IsNullOrWhiteSpace(sourceId)) continue;
            rows.Add(new LegacyUnitSourceRow(sourceId, Text(Value(reader, "name_ar")), Text(Value(reader, "name_en")), Text(Value(reader, "deleted"))));
        }
        return rows;
    }

    private async Task<IReadOnlyList<LegacyInventorySourceRow>> ReadInventoryAsync(SqlConnection connection, IReadOnlySet<string> columns, CancellationToken cancellationToken)
    {
        var projection = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["store_id"] = "store_id", ["product_id"] = "product_id", ["counter_id"] = "counter_id", ["vendor_id"] = "vendor_id",
            ["amount"] = "amount", ["buy_price"] = "buy_price", ["sell_price"] = "sell_price", ["tax_price"] = "tax_price",
            ["exp_date"] = "exp_date", ["insert_date"] = "insert_date", ["update_date"] = "update_date", ["pa_id"] = "pa_id"
        };
        var sql = $"SELECT {BuildProjection(columns, projection)} FROM [dbo].[Product_Amount] ORDER BY [store_id], [product_id], [counter_id]";
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = 180 };
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var rows = new List<LegacyInventorySourceRow>();
        while (await reader.ReadAsync(cancellationToken))
        {
            var store = Long(Value(reader, "store_id"));
            var product = Long(Value(reader, "product_id"));
            var counter = Long(Value(reader, "counter_id"));
            var paId = Long(Value(reader, "pa_id"));
            var keyValues = new Dictionary<string, object?> { ["store_id"] = store, ["product_id"] = product, ["counter_id"] = counter };
            var key = JsonSerializer.Serialize(keyValues);
            var payload = new Dictionary<string, object?>
            {
                ["key"] = keyValues, ["vendor_id"] = Long(Value(reader, "vendor_id")), ["amount"] = Value(reader, "amount"),
                ["buy_price"] = Value(reader, "buy_price"), ["sell_price"] = Value(reader, "sell_price"), ["tax_price"] = Value(reader, "tax_price"),
                ["exp_date"] = Value(reader, "exp_date"), ["insert_date"] = Value(reader, "insert_date"), ["update_date"] = Value(reader, "update_date"), ["pa_id"] = paId
            };
            var canonical = JsonSerializer.Serialize(payload);
            rows.Add(new LegacyInventorySourceRow(
                paId?.ToString(CultureInfo.InvariantCulture) ?? key, key, Hash(canonical), store, product, counter,
                Long(Value(reader, "vendor_id")), DecimalText(Value(reader, "amount")) ?? string.Empty,
                DecimalText(Value(reader, "buy_price")), DecimalText(Value(reader, "sell_price")), DecimalText(Value(reader, "tax_price")),
                Text(Value(reader, "exp_date")), Text(Value(reader, "insert_date")), Text(Value(reader, "update_date"))));
        }
        return rows;
    }

    private async Task<BackupHeader> ReadBackupHeaderAsync(SqlConnection connection, string backupPath, int? requestedPosition, CancellationToken cancellationToken)
    {
        await using var command = new SqlCommand("RESTORE HEADERONLY FROM DISK = @path", connection);
        command.Parameters.AddWithValue("path", backupPath);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var sets = new List<BackupHeader>();
        while (await reader.ReadAsync(cancellationToken))
        {
            var position = Int(Value(reader, "Position"));
            var backupType = Int(Value(reader, "BackupType"));
            var database = Text(Value(reader, "DatabaseName"));
            var started = Value(reader, "BackupStartDate") is DateTime timestamp ? new DateTimeOffset(DateTime.SpecifyKind(timestamp, DateTimeKind.Utc)) : (DateTimeOffset?)null;
            var finished = Value(reader, "BackupFinishDate") is DateTime finish ? new DateTimeOffset(DateTime.SpecifyKind(finish, DateTimeKind.Utc)) : started;
            if (position > 0 && backupType == 1 && !string.IsNullOrWhiteSpace(database)) sets.Add(new BackupHeader(position, database, started, finished));
        }
        if (sets.Count == 0) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["backupFileName"] = ["النسخة لا تحتوي على backup set كامل لقاعدة البيانات؛ differential/log-only غير مسموح."] });
        var identities = sets.Select(item => item.DatabaseName).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (identities.Count != 1) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["backupFileName"] = ["النسخة تحتوي على قواعد مصدر مختلفة؛ تم إيقافها بدل اختيار نسخة غير مؤكدة."] });
        if (sets.Any(item => item.BackupStartedAtUtc is null)) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["backupFileName"] = ["وقت إنشاء backup set غير موجود؛ لا يمكن اعتماد baseline يومي آمن."] });
        if (requestedPosition is not null)
            return sets.SingleOrDefault(item => item.Position == requestedPosition.Value)
                ?? throw new ApplicationValidationException(new Dictionary<string, string[]> { ["backupFileName"] = ["رقم backup set المطلوب غير موجود داخل النسخة."] });
        var latest = sets.OrderByDescending(item => item.BackupFinishedAtUtc).ThenByDescending(item => item.Position).ToList();
        if (latest.Count > 1 && latest[0].BackupFinishedAtUtc == latest[1].BackupFinishedAtUtc) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["backupFileName"] = ["فيه أكثر من backup set كامل بنفس التوقيت؛ اختار نسخة غير ملتبسة."] });
        return latest[0];
    }

    private async Task RestoreDatabaseAsync(SqlConnection master, string backupPath, string databaseName, BackupHeader header, CancellationToken cancellationToken)
    {
        var root = Path.GetFullPath(settings.AnalysisDirectory);
        Directory.CreateDirectory(root);
        await VerifyBackupAsync(master, backupPath, header.Position, cancellationToken);
        var files = await ReadFileListAsync(master, backupPath, header.Position, cancellationToken);
        if (files.Count == 0) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["backupFileName"] = ["تعذر قراءة ملفات قاعدة SQL Server من النسخة الاحتياطية."] });
        var moves = new List<string>();
        var dataNumber = 0;
        var logNumber = 0;
        foreach (var item in files)
        {
            var suffix = item.Type == "L" ? $"_log_{++logNumber}.ldf" : $"_{++dataNumber}.mdf";
            var target = Path.Combine(root, databaseName + suffix);
            moves.Add($"MOVE N'{SqlLiteral(item.LogicalName)}' TO N'{SqlLiteral(target)}'");
        }
        var sql = $"RESTORE DATABASE {QuoteIdentifier(databaseName)} FROM DISK = @path WITH FILE = {header.Position}, {string.Join(", ", moves)}, RECOVERY, STATS = 5";
        await using var command = new SqlCommand(sql, master) { CommandTimeout = 1800 };
        command.Parameters.AddWithValue("path", backupPath);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task VerifyBackupAsync(SqlConnection connection, string backupPath, int position, CancellationToken cancellationToken)
    {
        await using var command = new SqlCommand($"RESTORE VERIFYONLY FROM DISK = @path WITH FILE = {position}", connection) { CommandTimeout = 1800 };
        command.Parameters.AddWithValue("path", backupPath);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<BackupFile>> ReadFileListAsync(SqlConnection connection, string backupPath, int position, CancellationToken cancellationToken)
    {
        await using var command = new SqlCommand($"RESTORE FILELISTONLY FROM DISK = @path WITH FILE = {position}", connection);
        command.Parameters.AddWithValue("path", backupPath);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var files = new List<BackupFile>();
        while (await reader.ReadAsync(cancellationToken)) files.Add(new BackupFile(Text(Value(reader, "LogicalName")) ?? string.Empty, Text(Value(reader, "Type")) ?? string.Empty));
        return files;
    }

    private async Task<bool> DatabaseExistsAsync(SqlConnection connection, string databaseName, CancellationToken cancellationToken)
    {
        await using var command = new SqlCommand("SELECT CASE WHEN DB_ID(@database) IS NULL THEN 0 ELSE 1 END", connection);
        command.Parameters.AddWithValue("database", databaseName);
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture) == 1;
    }

    private static async Task VerifyReadOnlyAsync(SqlConnection connection, string databaseName, CancellationToken cancellationToken)
    {
        await using var command = new SqlCommand("SELECT CAST(DATABASEPROPERTYEX(@database, 'Status') AS nvarchar(30)), CAST(DATABASEPROPERTYEX(@database, 'Updateability') AS nvarchar(30))", connection);
        command.Parameters.AddWithValue("database", databaseName);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken) || !string.Equals(reader.GetString(0), "ONLINE", StringComparison.OrdinalIgnoreCase) || !string.Equals(reader.GetString(1), "READ_ONLY", StringComparison.OrdinalIgnoreCase))
            throw new ApplicationForbiddenException("قاعدة تحليل النسخة الاحتياطية ليست ONLINE وREAD_ONLY؛ تم إيقاف الفحص حفاظًا على بيانات الصيدلية.");
    }

    private static async Task MarkDatabaseReadOnlyAsync(SqlConnection connection, string databaseName, CancellationToken cancellationToken)
    {
        var sql = $"ALTER DATABASE {QuoteIdentifier(databaseName)} SET READ_ONLY WITH NO_WAIT";
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = 180 };
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<HashSet<string>> ReadColumnsAsync(SqlConnection connection, string tableName, CancellationToken cancellationToken)
    {
        await using var command = new SqlCommand("SELECT name FROM sys.columns WHERE object_id = OBJECT_ID(@table, 'U')", connection);
        command.Parameters.AddWithValue("table", $"dbo.{tableName}");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (await reader.ReadAsync(cancellationToken)) columns.Add(reader.GetString(0));
        return columns;
    }

    private static string BuildProjection(IReadOnlySet<string> columns, IReadOnlyDictionary<string, string> projection, string? tableAlias = null)
        => string.Join(", ", projection.Select(item => columns.Contains(item.Key) ? $"{(tableAlias is null ? string.Empty : QuoteIdentifier(tableAlias) + ".")}{QuoteIdentifier(item.Key)} AS {QuoteIdentifier(item.Value)}" : $"CAST(NULL AS nvarchar(max)) AS {QuoteIdentifier(item.Value)}"));

    private static void AddIdentifier(ICollection<LegacyIdentifierSourceValue> identifiers, string kind, string field, object? value, bool ignoreZero = false)
    {
        var raw = Text(value);
        if (string.IsNullOrWhiteSpace(raw) || ignoreZero && decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var numeric) && numeric == 0) return;
        identifiers.Add(new LegacyIdentifierSourceValue(kind, field, raw));
    }

    private static object? Value(SqlDataReader reader, string name)
    {
        var ordinal = reader.GetOrdinal(name);
        return reader.IsDBNull(ordinal) ? null : reader.GetValue(ordinal);
    }

    private static string? Text(object? value) => value is null ? null : Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim();
    private static string? DecimalText(object? value) => value is null ? null : Convert.ToString(value, CultureInfo.InvariantCulture);
    private static int Int(object? value) => value is null || !int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? 0 : parsed;
    private static long? Long(object? value) => value is null || !long.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? null : parsed;
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    private static string QuoteIdentifier(string value) => $"[{value.Replace("]", "]]", StringComparison.Ordinal)}]";
    private static string SqlLiteral(string value) => value.Replace("'", "''", StringComparison.Ordinal);
    private string BuildDatabaseName(string fingerprint, int backupSetPosition) => $"{Sanitize(settings.AnalysisDatabasePrefix)}_{fingerprint[..16]}_s{backupSetPosition}";
    private static string Sanitize(string value) => new(value.Where(ch => char.IsLetterOrDigit(ch) || ch == '_').ToArray());
    private static void EnsureRequiredColumn(IReadOnlySet<string> columns, string column, string table) { if (!columns.Contains(column)) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["backupFileName"] = [$"النسخة لا تحتوي على العمود المتوقع {table}.{column}."] }); }

    private void EnsureLocalSqlServer()
    {
        if (string.IsNullOrWhiteSpace(settings.SqlServerConnectionString)) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["backupFileName"] = ["اتصال SQL Server المحلي غير مضبوط في إعدادات LegacyImport."] });
        var builder = new SqlConnectionStringBuilder(settings.SqlServerConnectionString);
        var dataSource = builder.DataSource.Trim().ToLowerInvariant();
        var local = dataSource is "." or "localhost" or "127.0.0.1" or "::1" || dataSource.Contains("localdb", StringComparison.Ordinal);
        if (!local) throw new ApplicationForbiddenException("استيراد النسخ الاحتياطية مسموح فقط من SQL Server محلي/LocalDB معزول.");
    }

    private static async Task<string> ComputeFingerprintAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        return Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken)).ToLowerInvariant();
    }

    private sealed record BackupHeader(int Position, string DatabaseName, DateTimeOffset? BackupStartedAtUtc, DateTimeOffset? BackupFinishedAtUtc);
    private sealed record BackupFile(string LogicalName, string Type);
}
