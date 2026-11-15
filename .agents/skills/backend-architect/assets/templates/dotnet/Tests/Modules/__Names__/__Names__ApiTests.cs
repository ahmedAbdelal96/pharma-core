using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using __RootNamespace__.Modules.__Names__;
using __RootNamespace__.Tests.TestSupport;

namespace __RootNamespace__.Tests.Modules.__Names__;

public class __Names__ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Base = "/api/v1/__names-kebab__";
    private static readonly string[] All =
        [__Name__Permissions.Read, __Name__Permissions.Create, __Name__Permissions.Update, __Name__Permissions.Delete];

    private HttpClient Client(params string[] permissions) => factory.CreateClientFor(Guid.NewGuid(), permissions.Length > 0 ? permissions : All);

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        (await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync())).RootElement.Clone();

    [Fact]
    public async Task Anonymous_calls_get_a_401_problem_with_a_trace_id()
    {
        var response = await factory.CreateClient().GetAsync(Base);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await Json(response);
        Assert.Equal("UNAUTHENTICATED", body.GetProperty("code").GetString());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task A_caller_without_the_permission_gets_403()
    {
        var response = await factory.CreateClientFor(Guid.NewGuid(), "something:else").GetAsync(Base);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("FORBIDDEN", (await Json(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Full_lifecycle_with_optimistic_concurrency()
    {
        var client = Client();
        var created = await client.PostAsJsonAsync(Base, new { name = "Alpha", code = "ALPHA-1" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await Json(created)).GetProperty("data").GetProperty("id").GetString();

        var updated = await client.PatchAsJsonAsync($"{Base}/{id}", new { name = "Alpha 2", version = 1 });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal(2, (await Json(updated)).GetProperty("data").GetProperty("version").GetInt32());

        var stale = await client.PatchAsJsonAsync($"{Base}/{id}", new { name = "Late", version = 1 });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("VERSION_CONFLICT", (await Json(stale)).GetProperty("code").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{Base}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Base}/{id}")).StatusCode);
    }

    [Fact]
    public async Task Validation_errors_list_the_offending_fields()
    {
        var response = await Client().PostAsJsonAsync(Base, new { name = "", code = "bad code" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await Json(response);
        Assert.Equal("VALIDATION_FAILED", body.GetProperty("code").GetString());
        var fields = body.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("field").GetString()).Order().ToArray();
        Assert.Equal(new[] { "code", "name" }, fields);
    }

    [Fact]
    public async Task Unknown_properties_are_rejected_instead_of_ignored()
    {
        var response = await Client().PostAsJsonAsync(Base, new { name = "X", code = "XX-1", isAdmin = true });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_duplicate_business_key_returns_409_with_the_module_code()
    {
        var client = Client();
        await client.PostAsJsonAsync(Base, new { name = "One", code = "DUP-1" });
        var response = await client.PostAsJsonAsync(Base, new { name = "Two", code = "DUP-1" });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.EndsWith("_CODE_TAKEN", (await Json(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Lists_use_the_standard_envelope_cap_the_page_size_and_whitelist_sorting()
    {
        var client = Client();
        var page = await client.GetAsync($"{Base}?page=1&pageSize=2&sortBy=name&sortOrder=asc");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var body = await Json(page);
        Assert.Equal(JsonValueKind.Array, body.GetProperty("data").ValueKind);
        Assert.Equal(2, body.GetProperty("meta").GetProperty("pageSize").GetInt32());

        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"{Base}?pageSize=1000")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"{Base}?sortBy=id;DROP TABLE users")).StatusCode);
    }

    [Fact]
    public async Task Create_is_audited_with_the_acting_user()
    {
        var actor = Guid.NewGuid();
        var client = factory.CreateClientFor(actor, All);
        await client.PostAsJsonAsync(Base, new { name = "Audited", code = "AUD-1" });
        Assert.Contains(factory.Audit.Entries, e => e.Action.EndsWith(".create", StringComparison.Ordinal) && e.ActorId == actor);
    }

    [Fact]
    public async Task Health_endpoints_are_public_and_outside_the_api_prefix()
    {
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateClient().GetAsync("/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateClient().GetAsync("/health/ready")).StatusCode);
    }
}
