using Microsoft.AspNetCore.Mvc;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Inventory.DTOs;
using PharmaCore.Api.Modules.Inventory.Interfaces;

namespace PharmaCore.Api.Modules.Inventory.Controllers;

[ApiController]
[Route("api/inventory")]
public sealed class InventoryController(IInventoryReadService service) : ControllerBase
{
    [HttpGet("stock")]
    [RequirePermission("inventory.stock.view")]
    public async Task<ActionResult<PagedResult<InventoryStockItemResponse>>> QueryStock([FromQuery] QueryInventoryStockRequest request, CancellationToken cancellationToken)
        => Ok(await service.QueryStockAsync(request, cancellationToken));

    [HttpGet("stock/{productId:guid}")]
    [RequirePermission("inventory.stock.view")]
    public async Task<ActionResult<InventoryStockDetailResponse>> GetStock(Guid productId, CancellationToken cancellationToken)
        => Ok(await service.GetStockAsync(productId, cancellationToken));
}
