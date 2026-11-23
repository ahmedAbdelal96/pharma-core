using Microsoft.AspNetCore.Mvc;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.SuppliersPurchases.DTOs;
using PharmaCore.Api.Modules.SuppliersPurchases.Interfaces;

namespace PharmaCore.Api.Modules.SuppliersPurchases.Controllers;

[ApiController]
[Route("api/suppliers")]
public sealed class SuppliersController(ISuppliersPurchasesService service) : ControllerBase
{
    [HttpGet]
    [RequirePermission("suppliers.view")]
    public async Task<ActionResult<PagedResult<SupplierResponse>>> Query([FromQuery] QuerySuppliersRequest request, CancellationToken cancellationToken) => Ok(await service.QuerySuppliersAsync(request, cancellationToken));

    [HttpPost]
    [RequirePermission("suppliers.create")]
    public async Task<ActionResult<SupplierResponse>> Create(CreateSupplierRequest request, CancellationToken cancellationToken) => StatusCode(StatusCodes.Status201Created, await service.CreateSupplierAsync(request, cancellationToken));

    [HttpPut("{supplierId:guid}")]
    [RequirePermission("suppliers.edit")]
    public async Task<ActionResult<SupplierResponse>> Update(Guid supplierId, UpdateSupplierRequest request, CancellationToken cancellationToken) => Ok(await service.UpdateSupplierAsync(supplierId, request, cancellationToken));

    [HttpPost("{supplierId:guid}/products")]
    [RequirePermission("suppliers.associations.edit")]
    public async Task<ActionResult<SupplierAssociationResponse>> AddAssociation(Guid supplierId, CreateSupplierAssociationRequest request, CancellationToken cancellationToken) => StatusCode(StatusCodes.Status201Created, await service.AddAssociationAsync(supplierId, request, cancellationToken));
}

[ApiController]
[Route("api/purchases")]
public sealed class PurchasesController(ISuppliersPurchasesService service) : ControllerBase
{
    [HttpGet]
    [RequirePermission("purchases.view")]
    public async Task<ActionResult<PagedResult<PurchaseResponse>>> Query([FromQuery] QueryPurchasesRequest request, CancellationToken cancellationToken) => Ok(await service.QueryPurchasesAsync(request, cancellationToken));

    [HttpPost]
    [RequirePermission("purchases.create")]
    public async Task<ActionResult<PurchaseResponse>> Create(CreatePurchaseRequest request, CancellationToken cancellationToken) => StatusCode(StatusCodes.Status201Created, await service.CreatePurchaseAsync(request, cancellationToken));

    [HttpPost("{purchaseId:guid}/submit")]
    [RequirePermission("purchases.review")]
    public async Task<ActionResult<PurchaseResponse>> Submit(Guid purchaseId, CancellationToken cancellationToken) => Ok(await service.SubmitPurchaseAsync(purchaseId, cancellationToken));

    [HttpPost("{purchaseId:guid}/approve")]
    [RequirePermission("purchases.approve")]
    public async Task<ActionResult<PurchaseResponse>> Approve(Guid purchaseId, CancellationToken cancellationToken) => Ok(await service.ApprovePurchaseAsync(purchaseId, cancellationToken));

    [HttpPost("{purchaseId:guid}/receipts")]
    [RequirePermission("purchases.receive")]
    public async Task<ActionResult<ReceiptResponse>> Receive(Guid purchaseId, CreateReceiptRequest request, CancellationToken cancellationToken) => Ok(await service.ReceiveAsync(purchaseId, request, cancellationToken));

    [HttpPost("{purchaseId:guid}/returns")]
    [RequirePermission("purchases.return")]
    public async Task<ActionResult<PurchaseReturnResponse>> Return(Guid purchaseId, CreateReturnRequest request, CancellationToken cancellationToken) => Ok(await service.ReturnAsync(purchaseId, request, cancellationToken));
}
