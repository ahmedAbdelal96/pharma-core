using System.Text.Json.Serialization;

namespace PharmaCore.Api.Modules.Inventory.Entities;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StoreLocationLifecycle
{
    Draft,
    Active,
    Inactive,
    Unknown
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum BatchIdentityStatus
{
    Verified,
    Absent,
    Unknown,
    NotSupplied,
    ExpiryOnly
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum InventoryStockStatus
{
    NotEstablished,
    EstablishedZero,
    Available,
    UnresolvedUnit,
    UnresolvedStore,
    BlockedPendingApproval
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StockMovementState
{
    Intent,
    Validated,
    Posted,
    Rejected,
    Conflict,
    Reversed
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StockMovementType
{
    Opening,
    Receipt,
    Sale,
    PurchaseReturn,
    SalesReturn,
    Adjustment,
    TransferOut,
    TransferIn
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ReturnStockDisposition
{
    Available,
    Quarantine,
    Rejected
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum InventoryLossReason
{
    ExpiryWriteOff,
    DamageWriteOff,
    DestructionWriteOff,
    ShortageWriteOff,
    OtherAuthorizedLoss,
    CountCorrection
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum OpeningBaselineStatus
{
    Draft,
    Validated,
    Approved,
    Activated,
    Rejected,
    Blocked
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum OpeningSourceType
{
    ManualModern,
    LegacySnapshot,
    ReconstructedHistory
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ReconciliationStatus
{
    NotReviewed,
    Pending,
    Matched,
    Discrepant,
    Rejected,
    PreservedOnly
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StockCountKind
{
    Random,
    Full
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StockCountItemStatus
{
    Posted,
    Superseded
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StockCountSessionStatus
{
    Draft,
    InProgress,
    Review,
    Approved,
    Posted,
    Cancelled,
    Blocked
}
