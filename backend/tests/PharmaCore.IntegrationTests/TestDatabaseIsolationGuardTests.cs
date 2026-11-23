namespace PharmaCore.IntegrationTests;

public sealed class TestDatabaseIsolationGuardTests
{
    [Theory]
    [InlineData("pharmacore_dev", "PharmaCoreIntegrationTests")]
    [InlineData("pharmacore_test_20261123", "OtherApplication")]
    [InlineData("legacy_restore_test", "PharmaCoreIntegrationTests")]
    public void Unsafe_database_identity_is_rejected_before_cleanup(string databaseName, string applicationName)
        => Assert.Throws<InvalidOperationException>(() => TestDatabaseIsolationGuard.ValidateIdentity(databaseName, applicationName, "postgres"));
}
