using Microsoft.Extensions.Configuration;
using PharmaCore.Api.Modules.Identity.Services;
using PharmaCore.Api.Modules.Platform.Services;
using PharmaCore.Api.Modules.ProductsCatalog.Services;

namespace PharmaCore.UnitTests;

public sealed class OwnerPriorities20261230UnitTests
{
    [Fact]
    public void Alternative_match_key_canonicalizes_grams_and_micrograms_to_mg()
    {
        Assert.Equal(
            AlternativeMatching.MatchKey("Paracetamol", 500m, "mg"),
            AlternativeMatching.MatchKey(" paracetamol ", 0.5m, "g"));
        Assert.Equal(
            AlternativeMatching.MatchKey("Levothyroxine", 0.05m, "mg"),
            AlternativeMatching.MatchKey("Levothyroxine", 50m, "mcg"));
        Assert.NotEqual(
            AlternativeMatching.MatchKey("Paracetamol", 500m, "mg"),
            AlternativeMatching.MatchKey("Paracetamol", 1000m, "mg"));
        Assert.EndsWith("|unknown-strength", AlternativeMatching.MatchKey("Paracetamol", null, null));
        Assert.False(AlternativeMatching.TryCanonicalStrength(1m, "tablet", out _, out _));
    }

    [Fact]
    public void Owner_only_priorities_are_not_granted_to_manager_or_employees()
    {
        Assert.Contains("platform.acceptance.manage", IdentityCatalog.Roles["OWNER"]);
        Assert.Contains("reports.owner-alerts.view", IdentityCatalog.Roles["OWNER"]);
        Assert.Contains("duplicates.merge", IdentityCatalog.Roles["OWNER"]);
        Assert.DoesNotContain("platform.acceptance.manage", IdentityCatalog.Roles["MANAGER"]);
        Assert.DoesNotContain("reports.owner-alerts.view", IdentityCatalog.Roles["MANAGER"]);
        Assert.DoesNotContain("duplicates.merge", IdentityCatalog.Roles["MANAGER"]);
        Assert.Contains("platform.acceptance.view", IdentityCatalog.Roles["MANAGER"]);
        Assert.Contains("duplicates.review", IdentityCatalog.Roles["MANAGER"]);
        foreach (var role in new[] { "PHARMACIST", "CASHIER", "PURCHASING", "INVENTORY_CTRL", "FINANCE", "AUDITOR" })
        {
            Assert.DoesNotContain("reports.owner-alerts.view", IdentityCatalog.Roles[role]);
            Assert.DoesNotContain("duplicates.merge", IdentityCatalog.Roles[role]);
        }
    }

    [Fact]
    public void Label_queue_permission_is_operational_without_price_editing()
    {
        foreach (var role in new[] { "PHARMACIST", "PURCHASING", "INVENTORY_CTRL" })
        {
            Assert.Contains("products.barcode.manage", IdentityCatalog.Roles[role]);
            Assert.DoesNotContain("products.prices.edit", IdentityCatalog.Roles[role]);
        }
    }

    [Fact]
    public void Backup_evidence_never_exposes_paths_or_hash_and_unknown_is_not_success()
    {
        var missing = new BackupStatusReader(new ConfigurationBuilder().Build()).Read();
        Assert.False(missing.IsConfigured);
        Assert.False(missing.IsReadable);
        Assert.Null(missing.State);

        var path = Path.Combine(Path.GetTempPath(), $"pharmacore-backup-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, """{"State":"Succeeded","StartedAtUtc":"2026-12-30T00:00:00Z","FinishedAtUtc":"2026-12-30T00:05:00Z","BackupPath":"E:\\secret\\backup.dump","Sha256":"abc","OffsitePath":"\\\\NAS\\secret","ErrorCode":null}""");
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Platform:BackupStatusPath"] = path
            }).Build();
            var evidence = new BackupStatusReader(config).Read();
            Assert.True(evidence.IsReadable);
            Assert.Equal("Succeeded", evidence.State);
            Assert.True(evidence.OffsiteConfigured);
            Assert.DoesNotContain("secret", evidence.MessageAr, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("abc", evidence.MessageAr, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
