using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Modules.Inventory.Entities;

namespace PharmaCore.Api.Modules.Inventory.Services;

/// <summary>
/// Pure FEFO (first-expiry-first-out) allocation over exact rational
/// quantities expressed in the product reference unit. The owning service
/// locks stock identities/balances in deterministic order before calling
/// this, so allocation can never oversell a concurrent sale.
/// </summary>
public static class InventoryFefoAllocator
{
    public sealed record Candidate(
        Guid StockIdentityId,
        DateOnly? ExpiryDate,
        BatchIdentityStatus BatchIdentityStatus,
        string? BatchReference,
        ExactRational AvailableReferenceQuantity);

    public sealed record Slice(Candidate Candidate, ExactRational ReferenceQuantity);

    public sealed record Result(
        bool IsSufficient,
        ExactRational AvailableReferenceQuantity,
        IReadOnlyList<Slice> Slices);

    /// <summary>
    /// A position may be sold only when its batch/expiry identity is proven:
    /// Verified (batch, plus expiry when the product is expiry-tracked),
    /// ExpiryOnly (proven expiry, no batch), or Absent (explicitly no
    /// batch/expiry, only for products that are not expiry-tracked).
    /// Expired positions and Unknown/NotSupplied identities are excluded.
    /// </summary>
    public static bool IsSellable(Candidate candidate, bool isExpiryTracked, DateOnly businessDate)
    {
        if (candidate.AvailableReferenceQuantity.IsZero || candidate.AvailableReferenceQuantity.IsNegative)
            return false;
        if (candidate.ExpiryDate.HasValue && candidate.ExpiryDate.Value < businessDate)
            return false;
        return candidate.BatchIdentityStatus switch
        {
            BatchIdentityStatus.Verified =>
                !string.IsNullOrWhiteSpace(candidate.BatchReference)
                && (!isExpiryTracked || candidate.ExpiryDate.HasValue),
            BatchIdentityStatus.ExpiryOnly =>
                candidate.ExpiryDate.HasValue && string.IsNullOrWhiteSpace(candidate.BatchReference),
            BatchIdentityStatus.Absent =>
                !isExpiryTracked && !candidate.ExpiryDate.HasValue && string.IsNullOrWhiteSpace(candidate.BatchReference),
            _ => false
        };
    }

    public static Result Allocate(
        IEnumerable<Candidate> candidates,
        ExactRational requestedReferenceQuantity,
        bool isExpiryTracked,
        DateOnly businessDate,
        Guid? preferredStockIdentityId = null)
    {
        if (requestedReferenceQuantity.IsZero || requestedReferenceQuantity.IsNegative)
            throw new ArgumentOutOfRangeException(nameof(requestedReferenceQuantity), "FEFO quantity must be positive.");

        var eligible = candidates
            .Where(candidate => IsSellable(candidate, isExpiryTracked, businessDate))
            // Earliest expiry first; positions without expiry (only possible
            // for non-expiry-tracked products) go last. The preferred
            // identity only breaks ties inside the same expiry date.
            .OrderBy(candidate => candidate.ExpiryDate.HasValue ? 0 : 1)
            .ThenBy(candidate => candidate.ExpiryDate)
            .ThenBy(candidate => preferredStockIdentityId.HasValue && candidate.StockIdentityId == preferredStockIdentityId.Value ? 0 : 1)
            // Among undated positions a proven batch is consumed before an
            // Absent (no batch/expiry) position, which always goes last.
            .ThenBy(candidate => candidate.BatchIdentityStatus == BatchIdentityStatus.Absent ? 1 : 0)
            .ThenBy(candidate => candidate.BatchReference ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.StockIdentityId)
            .ToList();

        var available = eligible.Aggregate(ExactRational.Zero, (sum, candidate) => sum.Add(candidate.AvailableReferenceQuantity));
        if (Compare(available, requestedReferenceQuantity) < 0)
            return new Result(false, available, []);

        var slices = new List<Slice>();
        var remaining = requestedReferenceQuantity;
        foreach (var candidate in eligible)
        {
            if (remaining.IsZero) break;
            var take = Compare(candidate.AvailableReferenceQuantity, remaining) <= 0
                ? candidate.AvailableReferenceQuantity
                : remaining;
            if (take.IsZero) continue;
            slices.Add(new Slice(candidate, take));
            remaining = remaining.Subtract(take);
        }

        return new Result(remaining.IsZero, available, slices);
    }

    private static int Compare(ExactRational left, ExactRational right)
        => (left.Numerator * right.Denominator).CompareTo(right.Numerator * left.Denominator);
}

/// <summary>
/// Single classification rule for a newly received / counted stock position.
/// Batch reference present =&gt; Verified; expiry without batch =&gt;
/// ExpiryOnly; neither =&gt; Absent, which is only legitimate when the
/// product is not expiry-tracked. An expiry-tracked product without an
/// expiry date is unproven and must be rejected by the caller, never
/// silently classified Absent.
/// </summary>
public static class InventoryStockIdentityClassifier
{
    public static bool TryClassify(
        bool isExpiryTracked,
        DateOnly? expiryDate,
        string? batchReference,
        out BatchIdentityStatus status)
    {
        if (!string.IsNullOrWhiteSpace(batchReference))
        {
            if (isExpiryTracked && !expiryDate.HasValue)
            {
                status = BatchIdentityStatus.NotSupplied;
                return false;
            }
            status = BatchIdentityStatus.Verified;
            return true;
        }
        if (expiryDate.HasValue)
        {
            status = BatchIdentityStatus.ExpiryOnly;
            return true;
        }
        if (!isExpiryTracked)
        {
            status = BatchIdentityStatus.Absent;
            return true;
        }
        status = BatchIdentityStatus.NotSupplied;
        return false;
    }
}
