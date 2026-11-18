namespace PharmaCore.Api.Modules.Identity.Interfaces;

public sealed record BootstrapRequest(string Username, string DisplayName, string Password);

public sealed record BootstrapResult(Guid UserId, string Username, DateTimeOffset CompletedAtUtc);

public interface IBootstrapService
{
    Task<BootstrapResult> BootstrapAsync(BootstrapRequest request, CancellationToken cancellationToken = default);
}
