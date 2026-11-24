using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.Identity.Authentication;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Identity.Services;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;

namespace PharmaCore.IntegrationTests;

[Collection("SalesPosAcceptance")]
public sealed class SalesPosAcceptanceTests
{
    [Fact]
    public async Task Checkout_is_idempotent_and_last_stock_is_serialized_in_real_postgresql()
    {
        await using var fixture = await CreateFixtureAsync();
        using var client = fixture.Client;

        using var firstResponse = await CheckoutAsync(client, fixture, fixture.StockForReturn, "checkout-return");
        using var duplicateResponse = await CheckoutAsync(client, fixture, fixture.StockForReturn, "checkout-return");
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, duplicateResponse.StatusCode);
        var first = await firstResponse.Content.ReadFromJsonAsync<JsonElement>();
        var duplicate = await duplicateResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(first.GetProperty("id").GetGuid(), duplicate.GetProperty("id").GetGuid());
        Assert.NotEqual(Guid.Empty, duplicate.GetProperty("lines")[0].GetProperty("inventoryMovementId").GetGuid());

        using var changed = await client.PostAsJsonAsync("/api/sales/checkout", new
        {
            storeLocationId = fixture.StoreId,
            lines = new[] { new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId = fixture.StockForReturn, quantityText = "0.5" } },
            idempotencyKey = "checkout-return"
        });
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);

        var requests = Enumerable.Range(0, 2).Select(index => CheckoutAsync(client, fixture, fixture.StockForRace, $"checkout-race-{index}"));
        var results = await Task.WhenAll(requests);
        Assert.Single(results, item => item.StatusCode == HttpStatusCode.OK);
        Assert.Single(results, item => item.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.BadRequest);

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var balance = await db.StockBalances.SingleAsync(item => item.StockIdentityId == fixture.StockForRace);
        Assert.Equal("0", balance.ExactQuantityNumerator);
        Assert.Equal("1", balance.ExactQuantityDenominator);
        Assert.Equal(1, await db.StockMovements.CountAsync(item => item.StockIdentityId == fixture.StockForRace && item.MovementType == StockMovementType.Sale && item.State == StockMovementState.Posted));
    }

    [Fact]
    public async Task Concurrent_returns_are_capped_and_quarantine_does_not_increase_available_stock()
    {
        await using var fixture = await CreateFixtureAsync();
        using var client = fixture.Client;

        var sale = await CheckoutAsync(client, fixture, fixture.StockForReturn, "return-sale");
        Assert.Equal(HttpStatusCode.OK, sale.StatusCode);
        var salePayload = await sale.Content.ReadFromJsonAsync<JsonElement>();
        var saleId = salePayload.GetProperty("id").GetGuid();
        var lineId = salePayload.GetProperty("lines")[0].GetProperty("id").GetGuid();

        var returns = Enumerable.Range(0, 2).Select(index => client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = saleId,
            reason = "اختبار تزامن المرتجع",
            idempotencyKey = $"return-race-{index}",
            refundMethod = "CashDrawer",
            lines = new[] { new { originalSaleLineId = lineId, quantityText = "1", disposition = "Available", refundAmountText = "10" } }
        }));
        var responses = await Task.WhenAll(returns);
        if (!responses.Any(response => response.StatusCode == HttpStatusCode.OK))
        {
            var bodies = await Task.WhenAll(responses.Select(async response => $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}"));
            Assert.Fail(string.Join(Environment.NewLine, bodies));
        }
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);

        var balanceAfterAvailableReturn = await ReadBalanceAsync(fixture, fixture.StockForReturn);
        Assert.Equal("1", balanceAfterAvailableReturn.Numerator);
        Assert.Equal("1", balanceAfterAvailableReturn.Denominator);

        var saleAgain = await CheckoutAsync(client, fixture, fixture.StockForReturn, "quarantine-sale");
        Assert.Equal(HttpStatusCode.OK, saleAgain.StatusCode);
        var saleAgainPayload = await saleAgain.Content.ReadFromJsonAsync<JsonElement>();
        var quarantineReturn = await client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = saleAgainPayload.GetProperty("id").GetGuid(),
            reason = "اختبار الحجر",
            idempotencyKey = "quarantine-return",
            refundMethod = "CashDrawer",
            lines = new[] { new { originalSaleLineId = saleAgainPayload.GetProperty("lines")[0].GetProperty("id").GetGuid(), quantityText = "1", disposition = "Quarantine", refundAmountText = "10" } }
        });
        Assert.Equal(HttpStatusCode.OK, quarantineReturn.StatusCode);
        var quarantinePayload = await quarantineReturn.Content.ReadFromJsonAsync<JsonElement>();
        using var duplicateQuarantine = await client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = saleAgainPayload.GetProperty("id").GetGuid(),
            reason = "اختبار الحجر",
            idempotencyKey = "quarantine-return",
            refundMethod = "CashDrawer",
            lines = new[] { new { originalSaleLineId = saleAgainPayload.GetProperty("lines")[0].GetProperty("id").GetGuid(), quantityText = "1", disposition = "Quarantine", refundAmountText = "10" } }
        });
        Assert.Equal(HttpStatusCode.OK, duplicateQuarantine.StatusCode);
        Assert.Equal(quarantinePayload.GetProperty("id").GetGuid(), (await duplicateQuarantine.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());
        using var changedQuarantine = await client.PostAsJsonAsync("/api/sales/returns", new
        {
            originalSaleId = saleAgainPayload.GetProperty("id").GetGuid(),
            reason = "اختبار الحجر",
            idempotencyKey = "quarantine-return",
            refundMethod = "CashDrawer",
            lines = new[] { new { originalSaleLineId = saleAgainPayload.GetProperty("lines")[0].GetProperty("id").GetGuid(), quantityText = "0.5", disposition = "Quarantine", refundAmountText = "5" } }
        });
        Assert.Equal(HttpStatusCode.Conflict, changedQuarantine.StatusCode);
        var balanceAfterQuarantine = await ReadBalanceAsync(fixture, fixture.StockForReturn);
        Assert.Equal("0", balanceAfterQuarantine.Numerator);
        Assert.Equal("1", balanceAfterQuarantine.Denominator);

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        Assert.Equal(2, await db.SaleReturns.CountAsync());
        Assert.Equal(2, await db.StockMovements.CountAsync(item => item.MovementType == StockMovementType.SalesReturn && item.State == StockMovementState.Posted));
        Assert.Equal(2, await db.AccountMovements.CountAsync(item => item.MovementType == FinancialMovementType.SaleRefund));
    }

    private static async Task<HttpResponseMessage> CheckoutAsync(HttpClient client, Fixture fixture, Guid stockIdentityId, string idempotencyKey)
        => await client.PostAsJsonAsync("/api/sales/checkout", new
        {
            storeLocationId = fixture.StoreId,
            lines = new[] { new { productId = fixture.ProductId, unitDefinitionId = fixture.UnitId, stockIdentityId, quantityText = "1" } },
            idempotencyKey
        });

    private static async Task<(string Numerator, string Denominator)> ReadBalanceAsync(Fixture fixture, Guid stockIdentityId)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var balance = await db.StockBalances.SingleAsync(item => item.StockIdentityId == stockIdentityId);
        return (balance.ExactQuantityNumerator!, balance.ExactQuantityDenominator!);
    }

    private static async Task<Fixture> CreateFixtureAsync()
    {
        var factory = new PharmaCoreWebApplicationFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await db.Database.MigrateAsync();
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE sale_print_attempts, sale_return_lines, sale_returns, sale_payment_allocations, sale_lines, sale_documents, account_movements, customer_receivable_adjustments, customer_receivables, financial_accounts, stock_movements, stock_balances, stock_identities, store_locations, product_sale_prices, product_packaging_levels, product_packaging_definitions, product_identifiers, catalog_products, unit_definitions, customers, security_audit_log, user_permission_overrides, user_roles, role_permissions, user_sessions, user_credentials, user_accounts CASCADE");
        await scope.ServiceProvider.GetRequiredService<IdentityCatalogSeeder>().SeedAsync();
        await scope.ServiceProvider.GetRequiredService<IBootstrapService>().BootstrapAsync(new BootstrapRequest("sales-owner", "مالك اختبار المبيعات", "Sales1234!"));
        var owner = await db.UserAccounts.SingleAsync(item => item.Username == "sales-owner");
        var credential = await db.UserCredentials.SingleAsync(item => item.UserAccountId == owner.Id);
        credential.MustChangeOnNextLogin = false;

        var now = DateTimeOffset.UtcNow;
        var store = new StoreLocation { Id = Guid.NewGuid(), Code = "SALES-TEST", NameAr = "مخزن اختبار المبيعات", Lifecycle = StoreLocationLifecycle.Active, CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        var unit = new UnitDefinition { Id = Guid.NewGuid(), NameAr = "قطعة اختبار البيع", Code = "PCS-SALES", CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        var product = new CatalogProduct { Id = Guid.NewGuid(), NameAr = "صنف اختبار نقطة البيع", Lifecycle = ProductLifecycle.Active, UnitEvidenceStatus = UnitEvidenceStatus.Approved, CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        var packaging = new ProductPackagingDefinition { Id = Guid.NewGuid(), CatalogProductId = product.Id, VersionNumber = 1, Status = PackagingDefinitionStatus.Approved, ValidationStatus = PackagingValidationStatus.Valid, Provenance = "MODERN", EffectiveFromUtc = now, CreatedByUserId = owner.Id, ApprovedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        packaging.Levels.Add(new ProductPackagingLevel { Id = Guid.NewGuid(), ProductPackagingDefinitionId = packaging.Id, UnitDefinitionId = unit.Id, LevelOrder = 1, UnitsPerReferenceUnit = 1m, Sellable = true, Purchasable = true });
        var price = new ProductSalePrice { Id = Guid.NewGuid(), CatalogProductId = product.Id, UnitDefinitionId = unit.Id, Price = 10m, Currency = "EGP", Status = SalePriceStatus.Active, EffectiveFromUtc = now, CreatedByUserId = owner.Id, CreatedAtUtc = now };
        var stockA = NewStock(store, product, unit, "sales-stock-a", owner.Id, now);
        var stockB = NewStock(store, product, unit, "sales-stock-b", owner.Id, now);
        var account = new FinancialAccount { Id = Guid.NewGuid(), StoreLocationId = store.Id, Type = FinancialAccountType.CashDrawer, Name = "درج نقدية اختبار المبيعات", IsDefault = true, IsActive = true, Currency = "EGP", CreatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        db.AddRange(store, unit, product, packaging, price, stockA.Identity, stockA.Balance, stockB.Identity, stockB.Balance, account);
        await db.SaveChangesAsync();

        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        db.UserSessions.Add(new UserSession { Id = Guid.NewGuid(), UserAccountId = owner.Id, SessionTokenHash = SessionAuthenticationHandler.HashToken(token), CreatedAtUtc = now, LastSeenAtUtc = now, ExpiresAtUtc = now.AddHours(12) });
        await db.SaveChangesAsync();
        var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = true });
        client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
        client.DefaultRequestHeaders.Add("Cookie", $"pharmacore_session={token}");
        return new Fixture(factory, client, store.Id, product.Id, unit.Id, stockA.Identity.Id, stockB.Identity.Id);
    }

    private static (StockIdentity Identity, StockBalance Balance) NewStock(StoreLocation store, CatalogProduct product, UnitDefinition unit, string key, Guid ownerId, DateTimeOffset now)
    {
        var identity = new StockIdentity { Id = Guid.NewGuid(), CatalogProductId = product.Id, StoreLocationId = store.Id, UnitDefinitionId = unit.Id, StockIdentityKey = key, Provenance = "MODERN", BatchIdentityStatus = BatchIdentityStatus.Absent, CreatedByUserId = ownerId, UpdatedByUserId = ownerId, CreatedAtUtc = now, UpdatedAtUtc = now };
        return (identity, new StockBalance { Id = Guid.NewGuid(), StockIdentityId = identity.Id, Quantity = 1m, ExactQuantityNumerator = "1", ExactQuantityDenominator = "1", Status = InventoryStockStatus.Available, EvidenceSource = "TEST_APPROVED_OPENING", AsOfUtc = now, UpdatedAtUtc = now });
    }

    private sealed record Fixture(PharmaCoreWebApplicationFactory Factory, HttpClient Client, Guid StoreId, Guid ProductId, Guid UnitId, Guid StockForReturn, Guid StockForRace) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await Factory.DisposeAsync();
        }
    }
}

[CollectionDefinition("SalesPosAcceptance", DisableParallelization = true)]
public sealed class SalesPosAcceptanceCollection : ICollectionFixture<object>
{
}
