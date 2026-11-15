using __RootNamespace__.Common.Audit;
using __RootNamespace__.Common.Http;
using __RootNamespace__.Common.Security;
using __RootNamespace__.Modules.__Names__.Dtos;
using __RootNamespace__.Modules.__Names__.Services;
using Microsoft.AspNetCore.Mvc;

namespace __RootNamespace__.Modules.__Names__.Controllers;

/// <summary>
/// HTTP only: bind and validate input (DTOs), declare the access policy, call ONE service method, map to a response
/// DTO. No business rules and no data access. Every action declares its policy explicitly.
/// </summary>
[ApiController]
[Route("api/v1/__names-kebab__")]
[Produces("application/json")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
public sealed class __Names__Controller(__Names__Service service, ICurrentUser user) : ControllerBase
{
    /// <summary>List __names__ (paginated, filterable by status, sortable by whitelisted keys).</summary>
    [HttpGet]
    [HasPermission(__Name__Permissions.Read)]
    [ProducesResponseType(typeof(PagedEnvelope<__Name__Response>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] Query__Names__Request query, CancellationToken cancellationToken) =>
        Ok((await service.FindAllAsync(query, cancellationToken)).Map(__Name__Response.From));

    /// <summary>Get one __name__ by id.</summary>
    [HttpGet("{id:guid}")]
    [HasPermission(__Name__Permissions.Read)]
    [ProducesResponseType(typeof(DataEnvelope<__Name__Response>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(__Name__Response.From(await service.GetAsync(id, cancellationToken)));

    /// <summary>Create a __name__.</summary>
    [HttpPost]
    [HasPermission(__Name__Permissions.Create)]
    [Audit("__name-kebab__.create", "__name-kebab__")]
    [ProducesResponseType(typeof(DataEnvelope<__Name__Response>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create([FromBody] Create__Name__Request request, CancellationToken cancellationToken)
    {
        var created = __Name__Response.From(await service.CreateAsync(request, user.RequireId(), cancellationToken));
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    /// <summary>Update a __name__ (send the current <c>version</c>). Audited inside the service with before/after changes.</summary>
    [HttpPatch("{id:guid}")]
    [HasPermission(__Name__Permissions.Update)]
    [ProducesResponseType(typeof(DataEnvelope<__Name__Response>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Update(Guid id, [FromBody] Update__Name__Request request, CancellationToken cancellationToken) =>
        Ok(__Name__Response.From(await service.UpdateAsync(id, request, user.RequireId(), cancellationToken)));

    /// <summary>Delete a __name__ (soft delete).</summary>
    [HttpDelete("{id:guid}")]
    [HasPermission(__Name__Permissions.Delete)]
    [Audit("__name-kebab__.delete", "__name-kebab__", OnFailure = true)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(id, user.RequireId(), cancellationToken);
        return NoContent();
    }
}
