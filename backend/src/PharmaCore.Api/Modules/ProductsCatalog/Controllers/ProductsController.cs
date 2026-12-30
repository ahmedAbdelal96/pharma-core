using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.VisualBasic.FileIO;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;
using PharmaCore.Api.Modules.ProductsCatalog.Interfaces;

namespace PharmaCore.Api.Modules.ProductsCatalog.Controllers;

[ApiController]
[Route("api/products")]
public sealed class ProductsController(IProductsCatalogService service, IProductOperationsService operations) : ControllerBase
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


    [HttpPost("prices/bulk/preview")]
    [RequirePermission("products.prices.edit")]
    public Task<BulkPricePreviewResponse> PreviewBulkPrices(BulkPricePreviewRequest request, CancellationToken cancellationToken)
        => operations.PreviewBulkPricesAsync(request, cancellationToken);

    [HttpPost("prices/bulk/preview-csv")]
    [RequirePermission("products.prices.edit")]
    [RequirePermission("products.import")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(2_097_152)]
    public async Task<ActionResult<BulkPricePreviewResponse>> PreviewBulkPricesCsv([FromForm] IFormFile file, CancellationToken cancellationToken)
    {
        if (file.Length is < 1 or > 2_097_152 || !string.Equals(Path.GetExtension(file.FileName), ".csv", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "ارفع ملف CSV صالحًا بحجم لا يتجاوز 2 ميجابايت." });
        var rows = new List<BulkPriceRowRequest>();
        await using var stream = file.OpenReadStream();
        using var parser = new TextFieldParser(stream, Encoding.UTF8, detectEncoding: true) { HasFieldsEnclosedInQuotes = true, TrimWhiteSpace = false };
        parser.SetDelimiters(",");
        if (parser.EndOfData) return BadRequest(new { message = "ملف CSV فارغ." });
        string[] header;
        try { header = parser.ReadFields()?.Select(value => value.Trim().TrimStart('\ufeff')).ToArray() ?? []; }
        catch (MalformedLineException) { return BadRequest(new { message = "صيغة ترويسة CSV غير صحيحة." }); }
        var expected = new[] { "barcode", "publicPrice" };
        if (!header.SequenceEqual(expected, StringComparer.OrdinalIgnoreCase))
            return BadRequest(new { message = "أعمدة الملف لازم تكون barcode,publicPrice بالترتيب ده." });
        try
        {
            var rowNumber = 1;
            while (!parser.EndOfData)
            {
                var fields = parser.ReadFields() ?? [];
                rowNumber++;
                if (fields.Length == 1 && string.IsNullOrWhiteSpace(fields[0])) continue;
                rows.Add(fields.Length == 2
                    ? new BulkPriceRowRequest { RowNumber = rowNumber, Barcode = fields[0].Trim(), NewPublicPriceText = fields[1].Trim() }
                    : new BulkPriceRowRequest { RowNumber = rowNumber, Barcode = string.Empty, NewPublicPriceText = string.Empty });
                if (rows.Count > 1000) return BadRequest(new { message = "الحد الأقصى 1000 صنف في الملف الواحد." });
            }
        }
        catch (MalformedLineException) { return BadRequest(new { message = "صيغة CSV غير مكتملة أو بها علامات اقتباس غير صحيحة." }); }
        return Ok(await operations.PreviewBulkPricesAsync(new BulkPricePreviewRequest { Rows = rows }, cancellationToken));
    }

    [HttpPost("prices/bulk/apply")]
    [RequirePermission("products.prices.edit")]
    public Task<BulkPriceApplyResponse> ApplyBulkPrices(BulkPriceApplyRequest request, CancellationToken cancellationToken)
        => operations.ApplyBulkPricesAsync(request, cancellationToken);

    [HttpGet("label-queue")]
    [RequirePermission("products.barcode.manage")]
    public Task<PagedResult<ProductLabelQueueItemResponse>> LabelQueue([FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default)
        => operations.QueryLabelQueueAsync(status, page, pageSize, cancellationToken);

    [HttpPost("label-queue")]
    [RequirePermission("products.barcode.manage")]
    public Task<ProductLabelQueueItemResponse> EnqueueLabel(EnqueueLabelRequest request, CancellationToken cancellationToken)
        => operations.EnqueueLabelAsync(request, cancellationToken);

    [HttpPost("label-queue/batch")]
    [RequirePermission("products.barcode.manage")]
    public Task<IReadOnlyList<ProductLabelQueueItemResponse>> EnqueueLabels(List<EnqueueLabelRequest> request, CancellationToken cancellationToken)
        => operations.EnqueueLabelsAsync(request, cancellationToken);

    [HttpPost("label-queue/mark-printed")]
    [RequirePermission("products.barcode.manage")]
    public async Task<ActionResult<object>> MarkLabelsPrinted(LabelQueueActionRequest request, CancellationToken cancellationToken)
        => Ok(new { changedCount = await operations.MarkLabelsPrintedAsync(request, cancellationToken) });

    [HttpPost("label-queue/cancel")]
    [RequirePermission("products.barcode.manage")]
    public async Task<ActionResult<object>> CancelLabels(LabelQueueActionRequest request, CancellationToken cancellationToken)
        => Ok(new { changedCount = await operations.CancelLabelsAsync(request, cancellationToken) });

    [HttpGet("{productId:guid}/alternative-data")]
    [RequirePermission("products.catalog.view")]
    public Task<ProductAlternativeDataResponse> AlternativeData(Guid productId, CancellationToken cancellationToken)
        => operations.GetAlternativeDataAsync(productId, cancellationToken);

    [HttpPut("{productId:guid}/alternative-data")]
    [RequirePermission("products.edit")]
    public Task<ProductAlternativeDataResponse> UpdateAlternativeData(Guid productId, UpdateAlternativeDataRequest request, CancellationToken cancellationToken)
        => operations.UpdateAlternativeDataAsync(productId, request, cancellationToken);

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
