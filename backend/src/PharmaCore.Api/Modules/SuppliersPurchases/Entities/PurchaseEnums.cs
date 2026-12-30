using System.Text.Json.Serialization;

namespace PharmaCore.Api.Modules.SuppliersPurchases.Entities;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SupplierLifecycle { Active, Inactive, Blocked }
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PurchaseDocumentStatus { Draft, Review, Approved, Receiving, Posted, PostingFailed, Rejected, Cancelled, Held }
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum GoodsReceiptStatus { Draft, Posting, Posted, PostingFailed, FinancialPostingPending, Rejected }
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PurchaseReturnStatus { Draft, Posting, Posted, PostingFailed, FinancialPostingPending, Rejected, Cancelled }
