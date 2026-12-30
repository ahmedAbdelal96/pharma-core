using Microsoft.AspNetCore.Mvc;
using Microsoft.VisualBasic.FileIO;
using System.Globalization;
using System.Text;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Inventory.DTOs;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Inventory.Interfaces;
using PharmaCore.Api.Modules.Identity.Interfaces;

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
        => Ok(await service.GetStockAsync(productId, null, cancellationToken));
}

[ApiController]
[Route("api/inventory")]
public sealed class InventoryShortagesController(IInventoryShortageService service) : ControllerBase
{
    [HttpGet("minimum-stock")]
    [RequirePermission("inventory.shortage.view")]
    public async Task<ActionResult<MinimumStockResponse?>> GetMinimumStock([FromQuery] Guid productId, [FromQuery] Guid storeId, CancellationToken cancellationToken)
        => Ok(await service.GetMinimumStockAsync(productId, storeId, cancellationToken));

    [HttpPut("minimum-stock")]
    [RequirePermission("inventory.minimum-stock.manage")]
    public async Task<ActionResult<MinimumStockResponse>> SetMinimumStock(SetMinimumStockRequest request, CancellationToken cancellationToken)
        => Ok(await service.SetMinimumStockAsync(request, cancellationToken));

    [HttpGet("shortages")]
    [RequirePermission("inventory.shortage.view")]
    public async Task<ActionResult<InventoryShortagesPage>> QueryShortages([FromQuery] QueryInventoryShortagesRequest request, CancellationToken cancellationToken)
        => Ok(await service.QueryShortagesAsync(request, cancellationToken));

    [HttpPost("shortages")]
    [RequirePermission("inventory.shortage.create")]
    public async Task<ActionResult<InventoryShortageMutationResponse>> CreateShortage(CreateInventoryShortageRequest request, CancellationToken cancellationToken)
        => StatusCode(StatusCodes.Status201Created, await service.CreateShortageAsync(request, cancellationToken));

    [HttpPost("shortages/pos")]
    [RequirePermission("inventory.shortage.create")]
    public async Task<ActionResult<InventoryShortageMutationResponse>> CreatePosShortage(CreateInventoryShortageRequest request, CancellationToken cancellationToken)
        => StatusCode(StatusCodes.Status201Created, await service.CreatePosShortageAsync(request, cancellationToken));

    [HttpPost("shortages/{shortageId:guid}/resolve")]
    [RequirePermission("inventory.shortage.manage")]
    public async Task<ActionResult<InventoryShortageItem>> ResolveShortage(Guid shortageId, ResolveInventoryShortageRequest request, CancellationToken cancellationToken)
        => Ok(await service.ResolveShortageAsync(shortageId, request.Reason, cancellationToken));

    [HttpPost("shortages/purchase-draft-links")]
    [RequirePermission("purchases.create")]
    public async Task<IActionResult> LinkPurchaseDraft([FromBody] IReadOnlyList<InventoryShortagePurchaseLinkRequest> request, CancellationToken cancellationToken)
    {
        await service.LinkPurchaseDraftAsync(request, cancellationToken);
        return NoContent();
    }
}

[ApiController]
[Route("api/inventory")]
public sealed class InventoryCoreController(IInventoryCoreService service, ICurrentUserContext currentUser) : ControllerBase
{
    [HttpGet("stores")]
    [RequirePermission("inventory.stores.view")]
    public async Task<ActionResult<PagedResult<StoreLocationResponse>>> QueryStores([FromQuery] QueryStoreLocationsRequest request, CancellationToken cancellationToken)
        => Ok(await service.QueryStoresAsync(request, cancellationToken));

    [HttpPost("stores")]
    [RequirePermission("inventory.stores.manage")]
    public async Task<ActionResult<StoreLocationResponse>> CreateStore(CreateStoreLocationDraftRequest request, CancellationToken cancellationToken)
        => StatusCode(StatusCodes.Status201Created, await service.CreateStoreDraftAsync(request, cancellationToken));

    [HttpPost("stores/{storeId:guid}/activate")]
    [RequirePermission("inventory.stores.manage")]
    public async Task<ActionResult<StoreLocationResponse>> ActivateStore(Guid storeId, ApproveInventoryWorkflowRequest request, CancellationToken cancellationToken)
        => Ok(await service.ActivateStoreAsync(storeId, request.ConcurrencyToken, cancellationToken));

    [HttpPost("stores/{storeId:guid}/set-primary")]
    [RequirePermission("inventory.stores.manage")]
    public async Task<ActionResult<StoreLocationResponse>> SetPrimaryStore(Guid storeId, ApproveInventoryWorkflowRequest request, CancellationToken cancellationToken)
        => Ok(await service.SetPrimaryStoreAsync(storeId, request.ConcurrencyToken, request.Reason, cancellationToken));

    [HttpGet("stock-identities")]
    [RequirePermission("inventory.stock.view")]
    public async Task<ActionResult<PagedResult<StockIdentityResponse>>> QueryStockIdentities([FromQuery] QueryStockIdentitiesRequest request, CancellationToken cancellationToken)
        => Ok(await service.QueryStockIdentitiesAsync(request, cancellationToken));

    [HttpPost("stock-identities")]
    [RequirePermission("inventory.reconcile")]
    public async Task<ActionResult<StockIdentityResponse>> CreateStockIdentity(CreateStockIdentityRequest request, CancellationToken cancellationToken)
        => StatusCode(StatusCodes.Status201Created, await service.CreateStockIdentityAsync(request, cancellationToken));

    [HttpGet("opening-balances")]
    [RequirePermission("inventory.reconcile")]
    public async Task<ActionResult<PagedResult<OpeningBaselineResponse>>> QueryOpeningBaselines([FromQuery] QueryOpeningBaselinesRequest request, CancellationToken cancellationToken)
        => Ok(await service.QueryOpeningBaselinesAsync(request, cancellationToken));

    [HttpGet("cost-review/opening")]
    [RequirePermission("inventory.stock.view")]
    [RequirePermission("inventory.cost.review")]
    public async Task<ActionResult<InventoryCostReviewPage>> QueryOpeningCostReview([FromQuery] QueryInventoryCostReviewRequest request, CancellationToken cancellationToken)
        => Ok(await service.QueryOpeningCostReviewAsync(request, cancellationToken));

    [HttpGet("cost-review/opening/history")]
    [RequirePermission("inventory.stock.view")]
    [RequirePermission("inventory.cost.review")]
    public async Task<ActionResult<InventoryCostApprovalHistoryPage>> QueryOpeningCostApprovalHistory([FromQuery] QueryInventoryCostReviewRequest request, CancellationToken cancellationToken)
        => Ok(await service.QueryOpeningCostApprovalHistoryAsync(request, cancellationToken));

    [HttpPost("cost-review/opening/{costLayerId:guid}/approve")]
    [RequirePermission("inventory.cost.review")]
    public async Task<ActionResult<InventoryCostReviewResult>> ApproveOpeningCost(Guid costLayerId, ApproveOpeningCostRequest request, CancellationToken cancellationToken)
        => Ok(await service.ApproveOpeningCostAsync(costLayerId, request, cancellationToken));

    [HttpPost("cost-review/opening/approve-bulk")]
    [RequirePermission("inventory.cost.review")]
    public async Task<ActionResult<BulkInventoryCostReviewResult>> ApproveOpeningCosts(BulkApproveOpeningCostRequest request, CancellationToken cancellationToken)
        => Ok(await service.ApproveOpeningCostsAsync(request, cancellationToken));

    [HttpPost("cost-review/opening/import/preview")]
    [RequirePermission("inventory.cost.review")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(2_097_152)]
    public async Task<ActionResult<OpeningCostImportPreview>> PreviewOpeningCostImport([FromForm] IFormFile file, CancellationToken cancellationToken)
    {
        if (file.Length is < 1 or > 2_097_152 || !string.Equals(Path.GetExtension(file.FileName), ".csv", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "ارفع ملف CSV صالحًا بحجم لا يتجاوز 2 ميجابايت." });

        var rows = new List<OpeningCostImportInput>();
        await using var stream = file.OpenReadStream();
        using var parser = new TextFieldParser(stream, Encoding.UTF8, detectEncoding: true) { HasFieldsEnclosedInQuotes = true, TrimWhiteSpace = false };
        parser.SetDelimiters(",");
        if (parser.EndOfData) return BadRequest(new { message = "ملف CSV فارغ." });
        string[] header;
        try { header = parser.ReadFields()?.Select(value => value.Trim()).ToArray() ?? []; }
        catch (MalformedLineException) { return BadRequest(new { message = "صيغة ترويسة CSV غير صحيحة." }); }
        var expected = new[] { "costLayerId", "acquisitionAmount", "reason", "evidenceReference", "idempotencyKey", "concurrencyToken" };
        if (!header.SequenceEqual(expected, StringComparer.OrdinalIgnoreCase))
            return BadRequest(new { message = "ترتيب أعمدة الملف لازم يكون costLayerId, acquisitionAmount, reason, evidenceReference, idempotencyKey, concurrencyToken." });
        try
        {
            var rowNumber = 1;
            while (!parser.EndOfData)
            {
                var fields = parser.ReadFields() ?? [];
                rowNumber++;
                if (fields.Length != expected.Length)
                    rows.Add(new OpeningCostImportInput(rowNumber, "", "", "", "", "", ""));
                else
                    rows.Add(new OpeningCostImportInput(rowNumber, fields[0], fields[1], fields[2], fields[3], fields[4], fields[5]));
                if (rows.Count > 1000) return BadRequest(new { message = "الحد الأقصى 1000 رصيد في الملف الواحد." });
            }
        }
        catch (MalformedLineException)
        {
            return BadRequest(new { message = "صيغة CSV غير مكتملة أو بها علامات اقتباس غير صحيحة." });
        }
        return Ok(await service.PreviewOpeningCostImportAsync(rows, cancellationToken));
    }

    [HttpPost("cost-review/historical/{saleCostMovementId:guid}/correct")]
    [RequirePermission("inventory.cost.review")]
    public async Task<ActionResult<HistoricalCostCorrectionResponse>> CorrectHistoricalCost(Guid saleCostMovementId, CorrectHistoricalCostRequest request, CancellationToken cancellationToken)
        => Ok(await service.CorrectHistoricalCostAsync(saleCostMovementId, request, cancellationToken));

    [HttpPost("opening-balances")]
    [RequirePermission("inventory.opening.prepare")]
    public async Task<ActionResult<OpeningBaselineResponse>> CreateOpeningBaseline(CreateOpeningBaselineRequest request, CancellationToken cancellationToken)
        => StatusCode(StatusCodes.Status201Created, await service.CreateOpeningBaselineAsync(request, cancellationToken));

    [HttpPost("opening-balances/{baselineId:guid}/approve")]
    [RequirePermission("inventory.opening.approve")]
    public async Task<ActionResult<OpeningBaselineResponse>> ApproveOpeningBaseline(Guid baselineId, ApproveInventoryWorkflowRequest request, CancellationToken cancellationToken)
        => Ok(await service.ApproveOpeningBaselineAsync(baselineId, request.ConcurrencyToken, request.Reason, cancellationToken));

    [HttpPost("opening-balances/{baselineId:guid}/activate")]
    [RequirePermission("inventory.opening.approve")]
    public async Task<ActionResult<OpeningBaselineResponse>> ActivateOpeningBaseline(Guid baselineId, ApproveInventoryWorkflowRequest request, CancellationToken cancellationToken)
        => Ok(await service.ActivateOpeningBaselineAsync(baselineId, request.ConcurrencyToken, request.Reason, cancellationToken));

    [HttpGet("movements")]
    [RequirePermission("inventory.history.view")]
    public async Task<ActionResult<PagedResult<StockMovementResponse>>> QueryMovements([FromQuery] QueryStockMovementsRequest request, CancellationToken cancellationToken)
    {
        var result = await service.QueryMovementsAsync(request, cancellationToken);
        return Ok(CanViewCost() ? result : result with { Items = result.Items.Select(RedactCost).ToArray() });
    }

    [HttpPost("movements")]
    [RequirePermission("inventory.stock.adjust")]
    public async Task<ActionResult<StockMovementResponse>> PostMovement(PostStockMovementRequest request, CancellationToken cancellationToken)
        => Ok(RedactIfNeeded(await service.PostMovementAsync(request, cancellationToken)));

    [HttpPost("movements/{movementId:guid}/reverse")]
    [RequirePermission("inventory.stock.adjust")]
    public async Task<ActionResult<StockMovementResponse>> ReverseMovement(Guid movementId, ReverseStockMovementRequest request, CancellationToken cancellationToken)
        => Ok(RedactIfNeeded(await service.ReverseMovementAsync(movementId, request, cancellationToken)));

    [HttpPost("transfers")]
    [RequirePermission("inventory.transfer.create")]
    public async Task<ActionResult<StockMovementResponse>> PostTransfer(PostInventoryTransferRequest request, CancellationToken cancellationToken)
        => Ok(RedactIfNeeded(await service.PostTransferAsync(request, cancellationToken)));

    [HttpGet("count-sessions")]
    [RequirePermission("inventory.count.view")]
    public async Task<ActionResult<PagedResult<StockCountSessionResponse>>> QueryCountSessions([FromQuery] QueryStockCountSessionsRequest request, CancellationToken cancellationToken)
        => Ok(await service.QueryCountSessionsAsync(request, cancellationToken));

    [HttpGet("count-sessions/{sessionId:guid}")]
    [RequirePermission("inventory.count.view")]
    public async Task<ActionResult<StockCountSessionResponse>> GetCountSession(Guid sessionId, [FromQuery] QueryStockCountLinesRequest request, CancellationToken cancellationToken)
        => Ok(await service.GetCountSessionAsync(sessionId, request, cancellationToken));

    [HttpPost("count-sessions")]
    [RequirePermission("inventory.count.perform")]
    public async Task<ActionResult<StockCountSessionResponse>> CreateCountSession(CreateStockCountSessionRequest request, CancellationToken cancellationToken)
        => StatusCode(StatusCodes.Status201Created, await service.CreateCountSessionAsync(request, cancellationToken));

    [HttpPost("count-sessions/{sessionId:guid}/lines")]
    [RequirePermission("inventory.count.perform")]
    public async Task<ActionResult<StockCountSessionResponse>> AddCountLine(Guid sessionId, AddStockCountLineRequest request, CancellationToken cancellationToken)
        => Ok(await service.AddCountLineAsync(sessionId, request, cancellationToken));

    [HttpPost("count-sessions/{sessionId:guid}/approve")]
    [RequirePermission("inventory.reconcile")]
    public async Task<ActionResult<StockCountSessionResponse>> ApproveCountSession(Guid sessionId, ApproveInventoryWorkflowRequest request, CancellationToken cancellationToken)
        => Ok(await service.ApproveCountSessionAsync(sessionId, request.ConcurrencyToken, request.Reason, cancellationToken));

    // Service enforces inventory.count.view OR inventory.count.perform so a
    // counter with only the perform permission can still read the product.
    [HttpGet("count-sessions/{sessionId:guid}/products/{productId:guid}")]
    public async Task<ActionResult<StockCountProductResponse>> GetCountProduct(Guid sessionId, Guid productId, CancellationToken cancellationToken)
        => Ok(await service.GetCountProductAsync(sessionId, productId, cancellationToken));

    [HttpPost("count-sessions/{sessionId:guid}/products/{productId:guid}/post")]
    [RequirePermission("inventory.count.perform")]
    public async Task<ActionResult<StockCountProductPostResponse>> PostCountProduct(Guid sessionId, Guid productId, PostStockCountProductRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await service.PostCountProductAsync(sessionId, productId, request, cancellationToken));
        }
        catch (StockCountConflictException exception)
        {
            // Stock moved while counting (sales keep running): answer 409
            // with the refreshed snapshot so the operator recounts this one
            // product; the session stays open.
            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Conflict",
                Detail = exception.Message
            };
            problem.Extensions["currentProduct"] = exception.CurrentProduct;
            return Conflict(problem);
        }
    }

    [HttpPost("count-sessions/{sessionId:guid}/complete")]
    [RequirePermission("inventory.count.perform")]
    public async Task<ActionResult<StockCountSessionResponse>> CompleteCountSession(Guid sessionId, CompleteStockCountSessionRequest request, CancellationToken cancellationToken)
        => Ok(await service.CompleteCountSessionAsync(sessionId, request, cancellationToken));

    [HttpGet("reconciliation")]
    [RequirePermission("inventory.reconcile")]
    public async Task<ActionResult<InventoryReconciliationResponse>> GetReconciliation(CancellationToken cancellationToken)
        => Ok(await service.GetReconciliationAsync(cancellationToken));

    private bool CanViewCost() => currentUser.HasPermission("reports.cost.view");
    private StockMovementResponse RedactIfNeeded(StockMovementResponse movement) => CanViewCost() ? movement : RedactCost(movement);
    private static StockMovementResponse RedactCost(StockMovementResponse movement) => movement with { CostStatus = InventoryCostStatus.Unknown, CostAmountText = null };
}
