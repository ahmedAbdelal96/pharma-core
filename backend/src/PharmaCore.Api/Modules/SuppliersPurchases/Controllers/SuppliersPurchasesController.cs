using Microsoft.AspNetCore.Mvc;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Inventory.DTOs;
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

    [HttpGet("{supplierId:guid}")]
    [RequirePermission("suppliers.view")]
    public async Task<ActionResult<SupplierResponse>> Get(Guid supplierId, CancellationToken cancellationToken) => Ok(await service.GetSupplierAsync(supplierId, cancellationToken));

    [HttpPost]
    [RequirePermission("suppliers.create")]
    public async Task<ActionResult<SupplierResponse>> Create(CreateSupplierRequest request, CancellationToken cancellationToken) => StatusCode(StatusCodes.Status201Created, await service.CreateSupplierAsync(request, cancellationToken));

    [HttpPut("{supplierId:guid}")]
    [RequirePermission("suppliers.edit")]
    public async Task<ActionResult<SupplierResponse>> Update(Guid supplierId, UpdateSupplierRequest request, CancellationToken cancellationToken) => Ok(await service.UpdateSupplierAsync(supplierId, request, cancellationToken));
    [HttpPost("bulk-lifecycle"), RequirePermission("suppliers.edit")]
    public Task<BulkSupplierLifecycleResponse> BulkLifecycle(BulkSupplierLifecycleRequest request, CancellationToken cancellationToken) => service.BulkSetSupplierLifecycleAsync(request, cancellationToken);

    [HttpPost("{supplierId:guid}/products")]
    [RequirePermission("suppliers.associations.edit")]
    public async Task<ActionResult<SupplierAssociationResponse>> AddAssociation(Guid supplierId, CreateSupplierAssociationRequest request, CancellationToken cancellationToken) => StatusCode(StatusCodes.Status201Created, await service.AddAssociationAsync(supplierId, request, cancellationToken));

    [HttpGet("{supplierId:guid}/products")]
    [RequirePermission("suppliers.associations.view")]
    public async Task<ActionResult<PagedResult<SupplierAssociationResponse>>> QueryAssociations(Guid supplierId, [FromQuery] QuerySupplierAssociationsRequest request, CancellationToken cancellationToken) => Ok(await service.QueryAssociationsAsync(supplierId, request, cancellationToken));

    [HttpPut("{supplierId:guid}/products/{associationId:guid}")]
    [RequirePermission("suppliers.associations.edit")]
    public async Task<ActionResult<SupplierAssociationResponse>> UpdateAssociation(Guid supplierId, Guid associationId, UpdateSupplierAssociationRequest request, CancellationToken cancellationToken) => Ok(await service.UpdateAssociationAsync(supplierId, associationId, request, cancellationToken));
}

[ApiController]
[Route("api/purchases")]
public sealed class PurchasesController(ISuppliersPurchasesService service) : ControllerBase
{
    [HttpGet("legacy")]
    [RequirePermission("purchases.view")]
    public async Task<ActionResult<PagedResult<LegacyPurchaseEvidenceResponse>>> QueryLegacy([FromQuery] QueryLegacyPurchaseEvidenceRequest request, CancellationToken cancellationToken) => Ok(await service.QueryLegacyPurchaseEvidenceAsync(request, cancellationToken));

    [HttpGet("legacy/{id:guid}")]
    [RequirePermission("purchases.view")]
    public async Task<ActionResult<LegacyPurchaseEvidenceResponse>> GetLegacy(Guid id, CancellationToken cancellationToken) => Ok(await service.GetLegacyPurchaseEvidenceAsync(id, cancellationToken));

    [HttpGet]
    [RequirePermission("purchases.view")]
    public async Task<ActionResult<PagedResult<PurchaseResponse>>> Query([FromQuery] QueryPurchasesRequest request, CancellationToken cancellationToken) => Ok(await service.QueryPurchasesAsync(request, cancellationToken));

    [HttpGet("supplier-product-lookup")]
    [RequireAnyPermission("purchases.view", "purchases.create", "purchases.edit")]
    public async Task<ActionResult<SupplierProductLookupResponse>> SupplierProductLookup([FromQuery] Guid supplierId, [FromQuery] string? search, [FromQuery] int take = 20, CancellationToken cancellationToken = default)
        => Ok(await service.SupplierProductLookupAsync(supplierId, search, take, cancellationToken));

    /// <summary>«حفظ»: posts stock + supplier account in one operation.</summary>
    [HttpPost("save")] // service: purchases.create or purchases.edit, plus receive
    public async Task<ActionResult<PurchaseResponse>> Save(SavePurchaseRequest request, CancellationToken cancellationToken)
        => Ok(await service.SavePurchaseAsync(request, cancellationToken));

    /// <summary>«تعليق الفاتورة»: stored with no stock or supplier-account effect.</summary>
    [HttpPost("hold")] // service: purchases.create or purchases.edit
    public async Task<ActionResult<PurchaseResponse>> Hold(SavePurchaseRequest request, CancellationToken cancellationToken)
        => Ok(await service.HoldPurchaseAsync(request, cancellationToken));

    [HttpPut("{purchaseId:guid}/held")] // service: purchases.create or purchases.edit
    public async Task<ActionResult<PurchaseResponse>> UpdateHeld(Guid purchaseId, SavePurchaseRequest request, CancellationToken cancellationToken)
        => Ok(await service.UpdateHeldPurchaseAsync(purchaseId, request, cancellationToken));

    [HttpDelete("{purchaseId:guid}/held")] // service: purchases.create or purchases.edit
    public async Task<IActionResult> DeleteHeld(Guid purchaseId, CancellationToken cancellationToken)
    {
        await service.DeleteHeldPurchaseAsync(purchaseId, cancellationToken);
        return NoContent();
    }

    /// <summary>Direct edit of a posted purchase with compensating adjustments + audit.</summary>
    [HttpPut("{purchaseId:guid}/posted")]
    [RequirePermission("purchases.edit")]
    public async Task<ActionResult<PurchaseResponse>> UpdatePosted(Guid purchaseId, UpdatePostedPurchaseRequest request, CancellationToken cancellationToken)
        => Ok(await service.UpdatePostedPurchaseAsync(purchaseId, request, cancellationToken));

    [HttpGet("{purchaseId:guid}")]
    // Service narrows create/edit-only users to held invoices; posted invoices still need purchases.view.
    [RequireAnyPermission("purchases.view", "purchases.create", "purchases.edit")]
    public async Task<ActionResult<PurchaseResponse>> Get(Guid purchaseId, CancellationToken cancellationToken) => Ok(await service.GetPurchaseAsync(purchaseId, cancellationToken));

    [HttpPost]
    [RequirePermission("purchases.create")]
    public async Task<ActionResult<PurchaseResponse>> Create(CreatePurchaseRequest request, CancellationToken cancellationToken) => StatusCode(StatusCodes.Status201Created, await service.CreatePurchaseAsync(request, cancellationToken));

    [HttpPut("{purchaseId:guid}")]
    [RequirePermission("purchases.edit")]
    public async Task<ActionResult<PurchaseResponse>> Update(Guid purchaseId, UpdatePurchaseRequest request, CancellationToken cancellationToken) => Ok(await service.UpdateDraftAsync(purchaseId, request, cancellationToken));

    [HttpPost("{purchaseId:guid}/cancel")]
    [RequirePermission("purchases.cancel")]
    public async Task<ActionResult<PurchaseResponse>> Cancel(Guid purchaseId, CancelPurchaseRequest request, CancellationToken cancellationToken) => Ok(await service.CancelAsync(purchaseId, request, cancellationToken));

    [HttpPost("{purchaseId:guid}/submit")]
    [RequirePermission("purchases.review")]
    public async Task<ActionResult<PurchaseResponse>> Submit(Guid purchaseId, CancellationToken cancellationToken) => Ok(await service.SubmitPurchaseAsync(purchaseId, cancellationToken));

    [HttpPost("{purchaseId:guid}/approve")]
    [RequirePermission("purchases.approve")]
    public async Task<ActionResult<PurchaseResponse>> Approve(Guid purchaseId, CancellationToken cancellationToken) => Ok(await service.ApprovePurchaseAsync(purchaseId, cancellationToken));

    [HttpPost("{purchaseId:guid}/receipts")]
    [RequirePermission("purchases.receive")]
    public async Task<ActionResult<ReceiptResponse>> Receive(Guid purchaseId, CreateReceiptRequest request, CancellationToken cancellationToken) => Ok(await service.ReceiveAsync(purchaseId, request, cancellationToken));

    [HttpGet("{purchaseId:guid}/receipts")]
    [RequirePermission("purchases.view")]
    public async Task<ActionResult<PagedResult<ReceiptResponse>>> QueryReceipts(Guid purchaseId, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default) => Ok(await service.QueryReceiptsAsync(purchaseId, page, pageSize, cancellationToken));

    [HttpGet("{purchaseId:guid}/receipts/{receiptId:guid}")]
    [RequirePermission("purchases.view")]
    public async Task<ActionResult<ReceiptResponse>> GetReceipt(Guid purchaseId, Guid receiptId, CancellationToken cancellationToken) => Ok(await service.GetReceiptAsync(purchaseId, receiptId, cancellationToken));

    [HttpPost("{purchaseId:guid}/receipts/{receiptId:guid}/recover")]
    [RequirePermission("purchases.recovery")]
    public async Task<ActionResult<ReceiptResponse>> RecoverReceipt(Guid purchaseId, Guid receiptId, CancellationToken cancellationToken) => Ok(await service.RecoverReceiptAsync(purchaseId, receiptId, cancellationToken));

    [HttpPost("{purchaseId:guid}/stock-identities")]
    [RequirePermission("purchases.receive")]
    public async Task<ActionResult<StockIdentityResponse>> CreateStockIdentity(Guid purchaseId, CreatePurchaseStockIdentityRequest request, CancellationToken cancellationToken)
        => StatusCode(StatusCodes.Status201Created, await service.CreatePurchaseStockIdentityAsync(purchaseId, request, cancellationToken));

    [HttpGet("{purchaseId:guid}/eligible-stock-identities")]
    [RequirePermission("purchases.receive")]
    public async Task<ActionResult<IReadOnlyList<StockIdentityResponse>>> GetEligibleStockIdentities(Guid purchaseId, CancellationToken cancellationToken)
        => Ok(await service.GetEligibleStockIdentitiesAsync(purchaseId, cancellationToken));

    [HttpPost("{purchaseId:guid}/returns")]
    [RequirePermission("purchases.return")]
    public async Task<ActionResult<PurchaseReturnResponse>> Return(Guid purchaseId, CreateReturnRequest request, CancellationToken cancellationToken) => Ok(await service.ReturnAsync(purchaseId, request, cancellationToken));

    [HttpGet("{purchaseId:guid}/returns")]
    [RequirePermission("purchases.view")]
    public async Task<ActionResult<PagedResult<PurchaseReturnResponse>>> QueryReturns(Guid purchaseId, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default) => Ok(await service.QueryReturnsAsync(purchaseId, page, pageSize, cancellationToken));

    [HttpGet("{purchaseId:guid}/returns/{returnId:guid}")]
    [RequirePermission("purchases.view")]
    public async Task<ActionResult<PurchaseReturnResponse>> GetReturn(Guid purchaseId, Guid returnId, CancellationToken cancellationToken) => Ok(await service.GetReturnAsync(purchaseId, returnId, cancellationToken));
}

[ApiController]
[Route("api/purchase-orders")]
public sealed class PurchaseOrdersController(IPurchaseOrderService service) : ControllerBase
{
    [HttpGet("suggestions")]
    [RequirePermission("inventory.shortage.view")]
    [RequirePermission("purchases.create")]
    public Task<PurchaseOrderSuggestionsResponse> Suggestions([FromQuery] Guid? storeId, CancellationToken cancellationToken)
        => service.SuggestionsAsync(storeId, cancellationToken);

    [HttpPost]
    [RequirePermission("purchases.create")]
    public async Task<ActionResult<IReadOnlyList<PurchaseOrderResponse>>> Create(CreatePurchaseOrdersRequest request, CancellationToken cancellationToken)
        => StatusCode(StatusCodes.Status201Created, await service.CreateAsync(request, cancellationToken));

    [HttpGet]
    public Task<PharmaCore.Api.Common.Pagination.PagedResult<PurchaseOrderResponse>> Query(
        [FromQuery] string? status, [FromQuery] Guid? supplierId, [FromQuery] int page = 1, [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
        => service.QueryAsync(status, supplierId, page, pageSize, cancellationToken);

    [HttpGet("{orderId:guid}")]
    public Task<PurchaseOrderResponse> Get(Guid orderId, CancellationToken cancellationToken)
        => service.GetAsync(orderId, cancellationToken);

    [HttpPut("{orderId:guid}")]
    [RequirePermission("purchases.edit")]
    public Task<PurchaseOrderResponse> Update(Guid orderId, UpdatePurchaseOrderRequest request, CancellationToken cancellationToken)
        => service.UpdateAsync(orderId, request, cancellationToken);

    [HttpPost("{orderId:guid}/send")]
    public Task<PurchaseOrderResponse> Send(Guid orderId, CancellationToken cancellationToken)
        => service.SendAsync(orderId, cancellationToken);

    [HttpPost("{orderId:guid}/cancel")]
    [RequirePermission("purchases.cancel")]
    public Task<PurchaseOrderResponse> Cancel(Guid orderId, PurchaseOrderReasonRequest request, CancellationToken cancellationToken)
        => service.CancelAsync(orderId, request, cancellationToken);

    [HttpPost("{orderId:guid}/close-short")]
    [RequirePermission("purchases.edit")]
    public Task<PurchaseOrderResponse> CloseShort(Guid orderId, PurchaseOrderReasonRequest request, CancellationToken cancellationToken)
        => service.CloseShortAsync(orderId, request, cancellationToken);

    [HttpPost("{orderId:guid}/receive")]
    public Task<ReceivePurchaseOrderResponse> Receive(Guid orderId, ReceivePurchaseOrderRequest request, CancellationToken cancellationToken)
        => service.ReceiveAsync(orderId, request, cancellationToken);
}
