using Microsoft.AspNetCore.Mvc;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;
using PharmaCore.Api.Modules.ProductsCatalog.Interfaces;

namespace PharmaCore.Api.Modules.ProductsCatalog.Controllers;

[ApiController]
[Route("api/products")]
public sealed class ProductPackagingController(IProductPackagingService service) : ControllerBase
{
    [HttpGet("units")]
    [RequirePermission("products.packaging.view")]
    public async Task<ActionResult<PagedResult<UnitDefinitionResponse>>> QueryUnits([FromQuery] QueryUnitDefinitionsRequest request, CancellationToken cancellationToken)
        => Ok(await service.QueryUnitsAsync(request, cancellationToken));

    [HttpPost("units")]
    [RequirePermission("products.packaging.edit")]
    public async Task<ActionResult<UnitDefinitionResponse>> CreateUnit(CreateUnitDefinitionRequest request, CancellationToken cancellationToken)
        => StatusCode(StatusCodes.Status201Created, await service.CreateUnitAsync(request, cancellationToken));

    [HttpPut("units/{unitId:guid}")]
    [RequirePermission("products.packaging.edit")]
    public async Task<ActionResult<UnitDefinitionResponse>> UpdateUnit(Guid unitId, UpdateUnitDefinitionRequest request, CancellationToken cancellationToken)
        => Ok(await service.UpdateUnitAsync(unitId, request, cancellationToken));

    [HttpDelete("units/{unitId:guid}")]
    [RequirePermission("products.packaging.edit")]
    public async Task<ActionResult<UnitDefinitionResponse>> DeactivateUnit(Guid unitId, [FromQuery] uint concurrencyToken, CancellationToken cancellationToken)
        => Ok(await service.DeactivateUnitAsync(unitId, concurrencyToken, cancellationToken));

    [HttpGet("{productId:guid}/packaging")]
    [RequirePermission("products.packaging.view")]
    public async Task<ActionResult<ProductPackagingDefinitionResponse>> Get(Guid productId, [FromQuery] Guid? definitionId, CancellationToken cancellationToken)
        => Ok(await service.GetAsync(productId, definitionId, cancellationToken));

    [HttpGet("{productId:guid}/packaging/history")]
    [RequirePermission("products.packaging.history.view")]
    public async Task<ActionResult<PagedResult<ProductPackagingHistoryItemResponse>>> History(Guid productId, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default)
        => Ok(await service.QueryHistoryAsync(productId, page, pageSize, cancellationToken));

    [HttpPost("{productId:guid}/packaging")]
    [RequirePermission("products.packaging.edit")]
    public async Task<ActionResult<ProductPackagingDefinitionResponse>> CreateDraft(Guid productId, CreatePackagingDefinitionRequest request, CancellationToken cancellationToken)
        => StatusCode(StatusCodes.Status201Created, await service.CreateDraftAsync(productId, request, cancellationToken));

    [HttpPost("{productId:guid}/packaging/{definitionId:guid}/approve")]
    [RequirePermission("products.packaging.approve")]
    public async Task<ActionResult<ProductPackagingDefinitionResponse>> Approve(Guid productId, Guid definitionId, ApprovePackagingDefinitionRequest request, CancellationToken cancellationToken)
        => Ok(await service.ApproveAsync(productId, definitionId, request, cancellationToken));

    [HttpPost("{productId:guid}/packaging/preview")]
    [RequirePermission("products.packaging.view")]
    public async Task<ActionResult<PackagingConversionResponse>> Preview(Guid productId, PackagingConversionRequest request, CancellationToken cancellationToken)
        => Ok(await service.PreviewAsync(productId, request, cancellationToken));
}
