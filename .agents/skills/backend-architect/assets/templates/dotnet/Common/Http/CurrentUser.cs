using System.Security.Claims;

namespace __RootNamespace__.Common.Http;

/// <summary>The authenticated caller, read from the validated token. Inject this instead of touching HttpContext.</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }
    Guid? Id { get; }
    string? TenantId { get; }
    IReadOnlyCollection<string> Permissions { get; }
    /// <summary>Id of the caller, or UnauthorizedException when anonymous. Use in handlers that require a user.</summary>
    Guid RequireId();
}

public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public Guid? Id => Guid.TryParse(Principal?.FindFirstValue("sub"), out var id) ? id : null;

    public string? TenantId => Principal?.FindFirstValue("tid");

    public IReadOnlyCollection<string> Permissions =>
        Principal?.FindAll("permission").Select(c => c.Value).ToArray() ?? [];

    public Guid RequireId() => Id ?? throw new Errors.UnauthorizedException();
}
