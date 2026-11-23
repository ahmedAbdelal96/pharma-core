using System.Data;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Infrastructure.Database;

namespace PharmaCore.IntegrationTests;

public static class TestDatabaseIsolationGuard
{
    public const string RequiredApplicationName = "PharmaCoreIntegrationTests";

    public static void ValidateIdentity(string databaseName, string applicationName, string userName)
    {
        var safeName = databaseName.Equals("pharmacore_test", StringComparison.OrdinalIgnoreCase)
            || databaseName.StartsWith("pharmacore_test_", StringComparison.OrdinalIgnoreCase);
        var forbiddenName = databaseName.Contains("dev", StringComparison.OrdinalIgnoreCase)
            || databaseName.Contains("prod", StringComparison.OrdinalIgnoreCase)
            || databaseName.Contains("staging", StringComparison.OrdinalIgnoreCase)
            || databaseName.Contains("legacy", StringComparison.OrdinalIgnoreCase);
        if (!safeName || forbiddenName || !string.Equals(applicationName, RequiredApplicationName, StringComparison.Ordinal))
            throw new InvalidOperationException("Destructive integration-test cleanup requires an explicitly disposable pharmacore_test database and the PharmaCoreIntegrationTests application marker.");
        if (string.IsNullOrWhiteSpace(userName)) throw new InvalidOperationException("The PostgreSQL test identity is incomplete.");
    }

    public static async Task AssertDisposableAsync(PharmaCoreDbContext dbContext, CancellationToken cancellationToken = default)
    {
        var connection = dbContext.Database.GetDbConnection();
        var openedHere = connection.State != ConnectionState.Open;
        if (openedHere) await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT current_database(), current_setting('application_name'), current_user";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken)) throw new InvalidOperationException("PostgreSQL identity query returned no row.");
        ValidateIdentity(reader.GetString(0), reader.GetString(1), reader.GetString(2));
        if (openedHere) await connection.CloseAsync();
    }
}
