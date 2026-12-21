using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Modules.LegacyImport.Interfaces;
using PharmaCore.Api.Modules.LegacyImport.Services;

namespace PharmaCore.IntegrationTests;

public sealed class LegacyBackupSourceReaderTests
{
    [LegacyReadOnlyBackupFact]
    public async Task Latest_real_backup_set_is_read_only_and_reconciles_exact_source_counts()
    {
        var backupPath = Environment.GetEnvironmentVariable("PHARMACORE_LEGACY_BACKUP_PATH");
        Assert.False(string.IsNullOrWhiteSpace(backupPath));
        Assert.True(File.Exists(backupPath));

        var fingerprintBefore = await FingerprintAsync(backupPath!);
        var analysisDirectory = Path.Combine(Path.GetTempPath(), "PharmaCoreLegacySourceReaderR2");
        var options = Options.Create(new LegacyImportOptions
        {
            BackupDirectory = Path.GetDirectoryName(backupPath!)!,
            AnalysisDirectory = analysisDirectory,
            SqlServerConnectionString = "Server=(localdb)\\MSSQLLocalDB;Integrated Security=true;Initial Catalog=master;Connect Timeout=15",
            SourceLineageId = "r2-readonly-source-verification",
            AnalysisDatabasePrefix = "PharmaCoreR2SourceReaderTest",
            AnalysisRetentionDays = 14
        });

        var snapshot = await new SqlServerLegacySourceReader(options).ReadBackupAsync(backupPath!);

        Assert.True(snapshot.IsReadOnlyVerified);
        Assert.Equal("stock", snapshot.SourceDatabaseName, ignoreCase: true);
        Assert.Equal(fingerprintBefore, snapshot.BackupFingerprint);
        Assert.Equal(2, snapshot.BackupSetPosition);
        Assert.Equal(33_551, snapshot.Products.Count);
        Assert.Equal(9_692, snapshot.Inventory.Count);
        Assert.Equal(2, snapshot.Stores.Count);
        Assert.Equal(25_866, Count(snapshot, "Gedo_Financial"));
        Assert.Equal(78, Count(snapshot, "Gedo_customers"));
        Assert.Equal(833, Count(snapshot, "Gedo_Vendors"));
        Assert.Equal(811, Count(snapshot, "Purchase_header"));
        Assert.Equal(13_555, Count(snapshot, "Purchase_details"));
        Assert.Equal(24_656, Count(snapshot, "Sales_header"));
        Assert.Equal(39_747, Count(snapshot, "Sales_details"));
        Assert.Equal(1_183, Count(snapshot, "Back_sales_header"));
        Assert.Equal(1_388, Count(snapshot, "Back_Sales_details"));
        Assert.Equal(fingerprintBefore, await FingerprintAsync(backupPath!));
    }

    private static int Count(LegacySourceSnapshotData snapshot, string table) =>
        snapshot.BusinessRows.Count(row => string.Equals(row.SourceTable, table, StringComparison.OrdinalIgnoreCase));

    private static async Task<string> FingerprintAsync(string path)
    {
        await using var stream = File.OpenRead(path);
        return Convert.ToHexString(await SHA256.HashDataAsync(stream)).ToLowerInvariant();
    }
}

public sealed class LegacyReadOnlyBackupFactAttribute : Xunit.FactAttribute
{
    public LegacyReadOnlyBackupFactAttribute()
    {
        var path = Environment.GetEnvironmentVariable("PHARMACORE_LEGACY_BACKUP_PATH");
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            Skip = "Set PHARMACORE_LEGACY_BACKUP_PATH to a verified local backup for read-only LocalDB source-reader verification.";
    }
}
