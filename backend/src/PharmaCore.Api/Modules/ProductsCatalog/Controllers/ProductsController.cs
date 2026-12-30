using Microsoft.AspNetCore.Mvc;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;
using PharmaCore.Api.Modules.ProductsCatalog.Interfaces;

namespace PharmaCore.Api.Modules.ProductsCatalog.Controllers;

[ApiController]
[Route("api/products")]
public sealed class ProductsController(IProductsCatalogService service) : ControllerBase
{
    [HttpGet]
    [RequirePermission("products.catalog.view")]
    public async Task<ActionResult<PagedResult<ProductListResponse>>> Query([FromQuery] QueryProductsRequest request, CancellationToken cancellationToken) => Ok(await service.QueryAsync(request, cancellationToken));

    [HttpGet("resolve")]
    [RequirePermission("products.catalog.view")]
    public async Task<ActionResult<ProductIdentifierResolutionResponse>> Resolve([FromQuery] string? value, [FromQuery] string? kind, CancellationToken cancellationToken) => Ok(await service.ResolveIdentifierAsync(value, kind, cancellationToken));

    [HttpGet("duplicates")]
    [RequirePermission("products.catalog.view")]
    public async Task<ActionResult<IReadOnlyList<DuplicateProductCandidateResponse>>> Duplicates([FromQuery] string? nameAr, [FromQuery] string? nameEn, [FromQuery] Guid? excludeId, CancellationToken cancellationToken) => Ok(await service.FindDuplicateCandidatesAsync(nameAr, nameEn, excludeId, cancellationToken));

    [HttpGet("{productId:guid}")]
    [RequirePermission("products.catalog.view")]
    public async Task<ActionResult<ProductResponse>> Get(Guid productId, CancellationToken cancellationToken) => Ok(await service.GetAsync(productId, cancellationToken));

    [HttpGet("{productId:guid}/history")]
    [RequirePermission("products.catalog.view")]
    public async Task<ActionResult<ProductHistoryResponse>> History(Guid productId, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default) => Ok(await service.GetHistoryAsync(productId, page, pageSize, cancellationToken));

    [HttpGet("{productId:guid}/prices")]
    [RequirePermission("products.catalog.view")]
    public async Task<ActionResult<IReadOnlyList<ProductSalePriceResponse>>> Prices(Guid productId, CancellationToken cancellationToken) => Ok(await service.GetPricesAsync(productId, cancellationToken));

    [HttpPost("{productId:guid}/prices")]
    [RequirePermission("products.prices.edit")]
    public async Task<ActionResult<ProductSalePriceResponse>> CreatePrice(Guid productId, CreateProductSalePriceRequest request, CancellationToken cancellationToken) => Ok(await service.CreatePriceAsync(productId, request, cancellationToken));

    /// <summary>Quick-add from a purchase invoice; service accepts products.create or purchases.create.</summary>
    [HttpPost("quick")]
    public async Task<ActionResult<QuickCreateProductResponse>> QuickCreate(QuickCreateProductRequest request, CancellationToken cancellationToken)
        => StatusCode(StatusCodes.Status201Created, await service.QuickCreateAsync(request, cancellationToken));

    [HttpPost]
    [RequirePermission("products.create")]
    public async Task<ActionResult<ProductResponse>> Create(CreateProductRequest request, CancellationToken cancellationToken) { var product = await service.CreateAsync(request, cancellationToken); return CreatedAtAction(nameof(Get), new { productId = product.Id }, product); }

    [HttpPut("{productId:guid}")]
    [RequirePermission("products.edit")]
    public async Task<ActionResult<ProductResponse>> Update(Guid productId, UpdateProductRequest request, CancellationToken cancellationToken) => Ok(await service.UpdateAsync(productId, request, cancellationToken));

    [HttpPost("{productId:guid}/retire")]
    [RequirePermission("products.delete")]
    public async Task<ActionResult<ProductResponse>> Retire(Guid productId, ChangeProductLifecycleRequest request, CancellationToken cancellationToken) => Ok(await service.RetireAsync(productId, request, cancellationToken));

    [HttpPost("{productId:guid}/restore")]
    [RequirePermission("products.delete")]
    public async Task<ActionResult<ProductResponse>> Restore(Guid productId, ChangeProductLifecycleRequest request, CancellationToken cancellationToken) => Ok(await service.RestoreAsync(productId, request, cancellationToken));

    [HttpPost("{productId:guid}/activate")]
    [RequirePermission("products.edit")]
    public async Task<ActionResult<ProductResponse>> Activate(Guid productId, ChangeProductLifecycleRequest request, CancellationToken cancellationToken) => Ok(await service.ActivateAsync(productId, request, cancellationToken));
}
