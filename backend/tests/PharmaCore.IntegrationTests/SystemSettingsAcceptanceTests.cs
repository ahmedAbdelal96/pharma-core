using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.SystemSettings.DTOs;
using PharmaCore.Api.Modules.SystemSettings.Services;

namespace PharmaCore.IntegrationTests;

public sealed class SystemSettingsAcceptanceTests
{
    [Fact]
    public async Task Profile_receipt_and_barcode_settings_round_trip_and_are_audited()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);

        var profile = await client.PutAsJsonAsync("/api/system-settings/profile", new UpdatePharmacyProfileRequest("صيدلية النور", "Al Nour Pharmacy", "أحمد", "د. منى", "01012345678", "شارع التحرير", null));
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        var profilePayload = await profile.Content.ReadFromJsonAsync<PharmacyProfileResponse>();
        Assert.NotNull(profilePayload);
        Assert.Equal("صيدلية النور", profilePayload.NameAr);

        var receipt = await client.PutAsJsonAsync("/api/system-settings/receipt-print", new UpdateReceiptPrintConfigRequest("صيدلية النور", "01012345678", "أهلاً بكم", "شكراً لزيارتكم", 2, null));
        Assert.Equal(HttpStatusCode.OK, receipt.StatusCode);
        var receiptPayload = await receipt.Content.ReadFromJsonAsync<ReceiptPrintConfigResponse>();
        Assert.NotNull(receiptPayload);
        Assert.Equal(2, receiptPayload.CopiesPerTransaction);

        var barcode = await client.PutAsJsonAsync("/api/system-settings/barcode-label", new UpdateBarcodeLabelConfigRequest("النور", "01012345678", null));
        Assert.Equal(HttpStatusCode.OK, barcode.StatusCode);
        var barcodePayload = await barcode.Content.ReadFromJsonAsync<BarcodeLabelConfigResponse>();
        Assert.NotNull(barcodePayload);
        Assert.Equal(58, barcodePayload.Layout!.WidthMm);
        Assert.Equal("Arabic", barcodePayload.Layout.MedicineNameLanguage);

        var layout = BarcodeLabelLayoutDefaults.Default with
        {
            WidthMm = 50, HeightMm = 30, MedicineNameLanguage = "Both",
            Fields = BarcodeLabelLayoutDefaults.Default.Fields
                .Select(x => x.Key == "batch" ? x with { Visible = true } : x).ToList()
        };
        var layoutUpdate = await client.PutAsJsonAsync("/api/system-settings/barcode-label",
            new UpdateBarcodeLabelConfigRequest("النور", "01012345678", barcodePayload.ConcurrencyToken, layout));
        Assert.Equal(HttpStatusCode.OK, layoutUpdate.StatusCode);
        var layoutPayload = await layoutUpdate.Content.ReadFromJsonAsync<BarcodeLabelConfigResponse>();
        Assert.Equal(50, layoutPayload!.Layout!.WidthMm);
        Assert.Equal("Both", layoutPayload.Layout.MedicineNameLanguage);
        Assert.True(layoutPayload.Layout.Fields.Single(x => x.Key == "batch").Visible);

        // Older client sends no layout: stored «تسطيرة» is preserved, not reset.
        var legacyUpdate = await client.PutAsJsonAsync("/api/system-settings/barcode-label",
            new UpdateBarcodeLabelConfigRequest("النور الجديد", "01012345678", layoutPayload.ConcurrencyToken));
        Assert.Equal(HttpStatusCode.OK, legacyUpdate.StatusCode);
        var legacyPayload = await legacyUpdate.Content.ReadFromJsonAsync<BarcodeLabelConfigResponse>();
        Assert.Equal(50, legacyPayload!.Layout!.WidthMm);

        var invalid = await client.PutAsJsonAsync("/api/system-settings/barcode-label",
            new UpdateBarcodeLabelConfigRequest("النور", "01012345678", legacyPayload.ConcurrencyToken,
                layout with { WidthMm = 80 }));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var reloaded = await client.GetFromJsonAsync<PharmacyProfileResponse>("/api/system-settings/profile");
        Assert.Equal("د. منى", reloaded!.ManagerName);
        var summary = await client.GetFromJsonAsync<SystemSettingsSummaryResponse>("/api/system-settings/summary");
        Assert.Equal("أهلاً بكم", summary!.ReceiptHeader);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.True(await db.SecurityAuditLogs.AnyAsync(item => item.Module == "system-settings" && item.Action == "profile_edit"));
        Assert.True(await db.SecurityAuditLogs.AnyAsync(item => item.Module == "system-settings" && item.Action == "receipt_print_edit"));
        Assert.True(await db.SecurityAuditLogs.AnyAsync(item => item.Module == "system-settings" && item.Action == "barcode_label_edit"));
    }

    [Fact]
    public async Task Stale_profile_update_returns_conflict_without_overwriting_newer_values()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);
        var created = await client.PutAsJsonAsync("/api/system-settings/profile", new UpdatePharmacyProfileRequest("صيدلية البداية", null, null, null, null, null, null));
        var first = await created.Content.ReadFromJsonAsync<PharmacyProfileResponse>();

        var update = await client.PutAsJsonAsync("/api/system-settings/profile", new UpdatePharmacyProfileRequest("صيدلية جديدة", null, null, null, null, null, first!.ConcurrencyToken));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var stale = await client.PutAsJsonAsync("/api/system-settings/profile", new UpdatePharmacyProfileRequest("تعديل قديم", null, null, null, null, null, first.ConcurrencyToken));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        var current = await client.GetFromJsonAsync<PharmacyProfileResponse>("/api/system-settings/profile");
        Assert.Equal("صيدلية جديدة", current!.NameAr);
    }

    [Fact]
    public async Task Settings_are_not_available_to_anonymous_requests_and_xmin_is_not_created_as_a_physical_column()
    {
        await using var factory = new PharmaCoreWebApplicationFactory();
        try
        {
            var anonymous = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/system-settings/profile")).StatusCode);

            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            await db.Database.MigrateAsync();
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM information_schema.columns WHERE table_name IN ('pharmacy_profiles', 'receipt_print_configs', 'barcode_label_configs') AND column_name = 'xmin'";
            await db.Database.OpenConnectionAsync();
            Assert.Equal(0L, (long)(await command.ExecuteScalarAsync())!);
        }
        finally
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
            await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE receipt_print_configs, barcode_label_configs, pharmacy_profiles");
        }
    }

    [Fact]
    public async Task Invalid_values_are_rejected_without_a_success_audit()
    {
        await using var factory = await CreateFactoryWithOwnerAsync();
        using var client = CreateClient(factory);
        await LoginAndChangePasswordAsync(client);

        var response = await client.PutAsJsonAsync("/api/system-settings/receipt-print", new UpdateReceiptPrintConfigRequest(null, null, null, null, 0, null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.False(await db.SecurityAuditLogs.AnyAsync(item => item.Module == "system-settings" && item.Action == "receipt_print_edit" && item.Result == "SUCCESS"));
    }

    private static async Task<PharmaCoreWebApplicationFactory> CreateFactoryWithOwnerAsync()
    {
        var factory = new PharmaCoreWebApplicationFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await db.Database.MigrateAsync();
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE receipt_print_configs, barcode_label_configs, pharmacy_profiles");
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE security_audit_log, user_permission_overrides, user_roles, role_permissions, user_sessions, user_credentials, user_accounts CASCADE");
        await scope.ServiceProvider.GetRequiredService<IBootstrapService>().BootstrapAsync(new BootstrapRequest("owner", "مالك الاختبار", "Owner1234!"));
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
}
