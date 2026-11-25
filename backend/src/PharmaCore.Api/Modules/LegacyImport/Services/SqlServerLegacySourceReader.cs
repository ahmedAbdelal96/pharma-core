using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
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
    public long MaxUploadBytes { get; set; } = 5L * 1024 * 1024 * 1024;
}

public sealed class SqlServerLegacySourceReader(IOptions<LegacyImportOptions> options) : ILegacySourceReader
{
    private readonly LegacyImportOptions settings = options.Value;

    public async Task<LegacySourceSnapshotData> ReadBackupAsync(string backupFilePath, CancellationToken cancellationToken = default)
    {
        var file = new FileInfo(backupFilePath);
        if (!file.Exists || !string.Equals(file.Extension, ".bak", StringComparison.OrdinalIgnoreCase))
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["backupFileName"] = ["ملف النسخة الاحتياطية غير موجود أو ليس ملف SQL Server بصيغة .bak."] });

        EnsureLocalSqlServer();
        var fingerprint = await ComputeFingerprintAsync(file.FullName, cancellationToken);
        var databaseName = BuildDatabaseName(fingerprint);
        var masterBuilder = new SqlConnectionStringBuilder(settings.SqlServerConnectionString) { InitialCatalog = "master" };
        await using var master = new SqlConnection(masterBuilder.ConnectionString);
        await master.OpenAsync(cancellationToken);

        var header = await ReadBackupHeaderAsync(master, file.FullName, cancellationToken);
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

        var products = await ReadProductsAsync(source, productColumns, cancellationToken);
        var inventory = await ReadInventoryAsync(source, inventoryColumns, cancellationToken);
        var schemaFingerprint = ComputeSchemaFingerprint(productColumns, inventoryColumns);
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
            inventory);
    }

    private async Task<IReadOnlyList<LegacyProductSourceRow>> ReadProductsAsync(SqlConnection connection, IReadOnlySet<string> columns, CancellationToken cancellationToken)
    {
        var projection = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["product_id"] = "product_id", ["product_name_ar"] = "name_ar", ["product_name_en"] = "name_en",
            ["product_scientific_name"] = "scientific_name", ["product_code"] = "product_code", ["product_fast_code"] = "fast_code",
            ["product_int_code"] = "internal_code", ["product_print_barcode"] = "barcode", ["company_id"] = "company_id",
            ["group_id"] = "group_id", ["pd_id"] = "description_id", ["site_id"] = "site_id", ["product_unit1"] = "unit1",
            ["product_unit2"] = "unit2", ["product_unit3"] = "unit3", ["product_unit1_2"] = "unit1_part2", ["product_unit1_3"] = "unit1_part3",
            ["product_sale_unit"] = "sale_unit", ["sell_price"] = "sell_price", ["buy_price"] = "buy_price", ["tax_price"] = "tax_price",
            ["active"] = "active", ["deleted"] = "deleted", ["product_has_expire"] = "has_expiry"
        };
        var sql = $"SELECT {BuildProjection(columns, projection)} FROM [dbo].[Products] ORDER BY [product_id]";
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = 180 };
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var rows = new List<LegacyProductSourceRow>();
        while (await reader.ReadAsync(cancellationToken))
        {
            var values = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["product_id"] = Value(reader, "product_id"), ["name_ar"] = Value(reader, "name_ar"), ["name_en"] = Value(reader, "name_en"),
                ["scientific_name"] = Value(reader, "scientific_name"), ["product_code"] = Value(reader, "product_code"), ["fast_code"] = Value(reader, "fast_code"),
                ["internal_code"] = Value(reader, "internal_code"), ["barcode"] = Value(reader, "barcode"), ["company_id"] = Value(reader, "company_id"),
                ["group_id"] = Value(reader, "group_id"), ["description_id"] = Value(reader, "description_id"), ["site_id"] = Value(reader, "site_id"),
                ["unit1"] = Value(reader, "unit1"), ["unit2"] = Value(reader, "unit2"), ["unit3"] = Value(reader, "unit3"),
                ["unit1_part2"] = Value(reader, "unit1_part2"), ["unit1_part3"] = Value(reader, "unit1_part3"), ["sale_unit"] = Value(reader, "sale_unit"),
                ["sell_price"] = Value(reader, "sell_price"), ["buy_price"] = Value(reader, "buy_price"), ["tax_price"] = Value(reader, "tax_price"),
                ["active"] = Value(reader, "active"), ["deleted"] = Value(reader, "deleted"), ["has_expiry"] = Value(reader, "has_expiry")
            };
            var key = Convert.ToString(values["product_id"], CultureInfo.InvariantCulture) ?? string.Empty;
            var canonicalKey = JsonSerializer.Serialize(new Dictionary<string, object?> { ["product_id"] = key });
            var canonical = JsonSerializer.Serialize(values, new JsonSerializerOptions { WriteIndented = false });
            rows.Add(new LegacyProductSourceRow(
                key, canonicalKey, Hash(canonical), Text(values["name_ar"]), Text(values["name_en"]), Text(values["scientific_name"]),
                Text(values["product_code"]), Text(values["fast_code"]), Text(values["internal_code"]), Text(values["barcode"]),
                Long(values["company_id"]), Long(values["group_id"]), Long(values["description_id"]), Long(values["site_id"]),
                Text(values["unit1"]), Text(values["unit2"]), Text(values["unit3"]), Text(values["unit1_part2"]), Text(values["unit1_part3"]),
                Text(values["sale_unit"]), DecimalText(values["sell_price"]), DecimalText(values["buy_price"]), DecimalText(values["tax_price"]),
                Text(values["active"]), Text(values["deleted"]), Text(values["has_expiry"])));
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

    private async Task<BackupHeader> ReadBackupHeaderAsync(SqlConnection connection, string backupPath, CancellationToken cancellationToken)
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

    private static string BuildProjection(IReadOnlySet<string> columns, IReadOnlyDictionary<string, string> projection)
        => string.Join(", ", projection.Select(item => columns.Contains(item.Key) ? $"{QuoteIdentifier(item.Key)} AS {QuoteIdentifier(item.Value)}" : $"CAST(NULL AS nvarchar(max)) AS {QuoteIdentifier(item.Value)}"));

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
    private static string ComputeSchemaFingerprint(params IReadOnlySet<string>[] sets) => Hash(string.Join("|", sets.SelectMany(item => item).OrderBy(item => item, StringComparer.OrdinalIgnoreCase)));
    private static string QuoteIdentifier(string value) => $"[{value.Replace("]", "]]", StringComparison.Ordinal)}]";
    private static string SqlLiteral(string value) => value.Replace("'", "''", StringComparison.Ordinal);
    private string BuildDatabaseName(string fingerprint) => $"{Sanitize(settings.AnalysisDatabasePrefix)}_{fingerprint[..16]}";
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
