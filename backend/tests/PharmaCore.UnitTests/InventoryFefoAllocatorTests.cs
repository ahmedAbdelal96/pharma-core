using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Inventory.Services;

namespace PharmaCore.UnitTests;

public sealed class InventoryFefoAllocatorTests
{
    private static readonly DateOnly Today = new(2026, 12, 30);

    private static InventoryFefoAllocator.Candidate Candidate(
        DateOnly? expiry, BatchIdentityStatus status, string quantity, string? batch = null, Guid? id = null)
        => new(id ?? Guid.NewGuid(), expiry, status, batch, ExactRational.ParseDecimal(quantity));

    [Fact]
    public void Allocate_takes_earliest_expiry_first_and_splits_exactly_across_batches()
    {
        var later = Candidate(new DateOnly(2028, 5, 1), BatchIdentityStatus.ExpiryOnly, "2");
        var earlier = Candidate(new DateOnly(2027, 5, 1), BatchIdentityStatus.ExpiryOnly, "2");
        var latest = Candidate(new DateOnly(2028, 12, 1), BatchIdentityStatus.Verified, "2", "B-9");

        var result = InventoryFefoAllocator.Allocate(
            [later, latest, earlier], ExactRational.ParseDecimal("3.5"), isExpiryTracked: true, Today);

        Assert.True(result.IsSufficient);
        Assert.Equal(2, result.Slices.Count);
        Assert.Equal(earlier.StockIdentityId, result.Slices[0].Candidate.StockIdentityId);
        Assert.Equal("2", result.Slices[0].ReferenceQuantity.ToString().Replace("/1", ""));
        Assert.Equal(later.StockIdentityId, result.Slices[1].Candidate.StockIdentityId);
        Assert.Equal(ExactRational.ParseDecimal("1.5"), result.Slices[1].ReferenceQuantity);
    }

    [Fact]
    public void Allocate_excludes_expired_and_unproven_positions()
    {
        var expired = Candidate(Today.AddDays(-1), BatchIdentityStatus.ExpiryOnly, "10");
        var unknown = Candidate(new DateOnly(2027, 1, 1), BatchIdentityStatus.Unknown, "10");
        var notSupplied = Candidate(null, BatchIdentityStatus.NotSupplied, "10");
        var absentButTracked = Candidate(null, BatchIdentityStatus.Absent, "10");
        var verifiedWithoutExpiryButTracked = Candidate(null, BatchIdentityStatus.Verified, "10", "B-1");
        var sellable = Candidate(new DateOnly(2027, 6, 1), BatchIdentityStatus.ExpiryOnly, "1");

        var result = InventoryFefoAllocator.Allocate(
            [expired, unknown, notSupplied, absentButTracked, verifiedWithoutExpiryButTracked, sellable],
            ExactRational.ParseDecimal("2"), isExpiryTracked: true, Today);

        Assert.False(result.IsSufficient);
        Assert.Equal(ExactRational.ParseDecimal("1"), result.AvailableReferenceQuantity);
        Assert.Empty(result.Slices);
    }

    [Fact]
    public void Allocate_non_tracked_product_uses_absent_last_after_dated_positions()
    {
        var absent = Candidate(null, BatchIdentityStatus.Absent, "5");
        var dated = Candidate(new DateOnly(2027, 3, 1), BatchIdentityStatus.ExpiryOnly, "1");
        var verifiedNoExpiry = Candidate(null, BatchIdentityStatus.Verified, "5", "B-2");

        var result = InventoryFefoAllocator.Allocate(
            [absent, verifiedNoExpiry, dated], ExactRational.ParseDecimal("2"), isExpiryTracked: false, Today);

        Assert.True(result.IsSufficient);
        Assert.Equal(dated.StockIdentityId, result.Slices[0].Candidate.StockIdentityId);
        Assert.Equal(ExactRational.ParseDecimal("1"), result.Slices[0].ReferenceQuantity);
        // Both remaining positions have no expiry; deterministic batch order.
        Assert.Equal(verifiedNoExpiry.StockIdentityId, result.Slices[1].Candidate.StockIdentityId);
    }

    [Fact]
    public void Allocate_preserves_repeating_rational_slices_without_rounding()
    {
        // One strip of a 3-strip box is exactly 1/3 reference unit.
        var third = ExactRational.TryCreate(1, 3, out var value) ? value : throw new InvalidOperationException();
        var candidate = new InventoryFefoAllocator.Candidate(
            Guid.NewGuid(), new DateOnly(2027, 1, 1), BatchIdentityStatus.ExpiryOnly, null, third);
        var other = Candidate(new DateOnly(2027, 2, 1), BatchIdentityStatus.ExpiryOnly, "1");

        var result = InventoryFefoAllocator.Allocate([other, candidate], ExactRational.ParseDecimal("1"), true, Today);

        Assert.True(result.IsSufficient);
        Assert.Equal(third, result.Slices[0].ReferenceQuantity);
        Assert.Equal(ExactRational.TryCreate(2, 3, out var rest) ? rest : default, result.Slices[1].ReferenceQuantity);
    }

    [Theory]
    [InlineData(true, true, "B-1", true, BatchIdentityStatus.Verified)]
    [InlineData(true, true, null, true, BatchIdentityStatus.ExpiryOnly)]
    [InlineData(false, false, null, true, BatchIdentityStatus.Absent)]
    [InlineData(false, true, null, true, BatchIdentityStatus.ExpiryOnly)]
    [InlineData(false, false, "B-1", true, BatchIdentityStatus.Verified)]
    [InlineData(true, false, null, false, BatchIdentityStatus.NotSupplied)]
    [InlineData(true, false, "B-1", false, BatchIdentityStatus.NotSupplied)]
    public void Classify_matches_owner_expiry_rules(
        bool tracked, bool hasExpiry, string? batch, bool expectedOk, BatchIdentityStatus expectedStatus)
    {
        var ok = InventoryStockIdentityClassifier.TryClassify(
            tracked, hasExpiry ? new DateOnly(2028, 5, 1) : null, batch, out var status);
        Assert.Equal(expectedOk, ok);
        Assert.Equal(expectedStatus, status);
    }
}
