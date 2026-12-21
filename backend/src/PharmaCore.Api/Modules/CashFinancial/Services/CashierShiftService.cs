using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.DTOs;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.CashFinancial.Interfaces;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.Api.Modules.CashFinancial.Services;

public sealed class CashierShiftService(PharmaCoreDbContext db, ICurrentUserContext user, IPermissionService permissions, IAuditService audit, IClock clock, IPharmacyCalendar calendar) : ICashierShiftService
{
    public async Task<IReadOnlyList<CashierShiftResponse>> QueryShiftsAsync(Guid? accountId, bool openOnly, CancellationToken ct = default)
    {
        Require("cash.balances.view");
        var query = from shift in db.CashierShifts.AsNoTracking()
                    join account in db.FinancialAccounts.AsNoTracking() on shift.AccountId equals account.Id
                    join cashier in db.UserAccounts.AsNoTracking() on shift.CashierUserId equals cashier.Id
                    select new { shift, account.Name, cashier.DisplayName };
        if (accountId.HasValue) query = query.Where(x => x.shift.AccountId == accountId.Value);
        if (openOnly) query = query.Where(x => x.shift.Status == CashierShiftStatus.Open);
        var rows = await query.OrderByDescending(x => x.shift.OpenedAtUtc).Take(200).ToListAsync(ct);
        return rows.Select(x => Map(x.shift, x.Name, x.DisplayName)).ToList();
    }

    public async Task<IReadOnlyList<ShiftCashierOption>> QueryEligibleCashiersAsync(Guid accountId, CancellationToken ct = default)
    {
        Require("cash.shift.review");
        var account = await db.FinancialAccounts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == accountId && x.Type == FinancialAccountType.CashDrawer && x.IsActive, ct)
            ?? throw new ApplicationNotFoundException("درج النقدية غير موجود أو غير نشط.");
        var users = await db.UserAccounts.AsNoTracking().Where(x => x.Status == AccountStatus.Active && (!account.AssignedUserId.HasValue || x.Id == account.AssignedUserId.Value))
            .OrderBy(x => x.DisplayName).ThenBy(x => x.Username).Take(200).Select(x => new { x.Id, x.DisplayName }).ToListAsync(ct);
        var result = new List<ShiftCashierOption>();
        foreach (var candidate in users)
        {
            var effective = await permissions.ResolveEffectivePermissionsAsync(candidate.Id, cancellationToken: ct);
            if (effective.Contains("cash.shift.open") && effective.Contains("cash.shift.close"))
                result.Add(new(candidate.Id, candidate.DisplayName));
        }
        return result;
    }

    public async Task<CashierShiftResponse> OpenAsync(OpenCashierShiftRequest request, CancellationToken ct = default)
    {
        Require("cash.shift.open");
        var actorId = user.UserId ?? throw new ApplicationForbiddenException();
        var opening = Parse(request.OpeningCountText, "openingCountText");
        // The advisory lock serializes opens for this drawer. READ COMMITTED is
        // intentional here so a waiter sees the committed active shift after
        // acquiring that lock instead of carrying a stale serializable snapshot.
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
        await LockDrawerAsync(request.AccountId, ct);
        var account = await db.FinancialAccounts.SingleOrDefaultAsync(x => x.Id == request.AccountId && x.Type == FinancialAccountType.CashDrawer && x.IsActive && (x.AssignedUserId == null || x.AssignedUserId == actorId), ct)
            ?? throw new ApplicationNotFoundException("درج النقدية غير موجود أو غير متاح للمستخدم.");
        if (await db.CashierShifts.AnyAsync(x => x.AccountId == account.Id && x.Status == CashierShiftStatus.Open, ct))
            throw new ApplicationConflictException("هناك وردية مفتوحة بالفعل على الدرج.");
        var now = clock.UtcNow;
        var row = new CashierShift { Id = Guid.NewGuid(), AccountId = account.Id, CashierUserId = actorId, BusinessDate = calendar.GetBusinessDate(now), OpeningCount = opening, OpeningCountText = Format(opening), OpenedAtUtc = now };
        db.CashierShifts.Add(row);
        audit.Record(new AuditEventData("CASHIER_SHIFT_OPENED", "cash-financial", "shift_open", "SUCCESS", ResourceType: "cashier_shift", ResourceId: row.Id.ToString(), After: AuditEvidence.Fields(("accountId", account.Id), ("openingCountText", row.OpeningCountText), ("businessDate", row.BusinessDate))));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Map(row, account.Name, user.DisplayName ?? "كاشير");
    }

    public Task<CashierShiftResponse> CloseAsync(Guid id, CloseCashierShiftRequest request, CancellationToken ct = default) => CloseCoreAsync(id, request, null, ct);

    public async Task<CashierShiftResponse> ReviewAsync(Guid id, ReviewCashierShiftRequest request, CancellationToken ct = default)
    {
        Require("cash.shift.review");
        var note = Clean(request.ReviewNote) ?? throw Validation("reviewNote", "اكتب نتيجة مراجعة فرق الوردية.");
        var row = await db.CashierShifts.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new ApplicationNotFoundException("الوردية غير موجودة.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM cashier_shifts WHERE id = {id} FOR UPDATE", ct);
        row = await db.CashierShifts.SingleAsync(x => x.Id == id, ct);
        if (row.Status != CashierShiftStatus.NeedsReview) throw new ApplicationConflictException("الوردية لا تحتاج مراجعة فرق.");
        row.Status = CashierShiftStatus.Reviewed;
        row.ReviewNote = note;
        row.ReviewedByUserId = user.UserId;
        row.ReviewedAtUtc = clock.UtcNow;
        audit.Record(new AuditEventData("CASHIER_SHIFT_DISCREPANCY_REVIEWED", "cash-financial", "shift_review", "SUCCESS", ResourceType: "cashier_shift", ResourceId: row.Id.ToString(), Reason: note, After: AuditEvidence.Fields(("varianceText", row.VarianceText), ("status", row.Status.ToString()))));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await MapAsync(row, ct);
    }

    public async Task<CashierShiftResponse> HandoverAsync(Guid id, Guid newCashierUserId, CloseCashierShiftRequest request, CancellationToken ct = default)
    {
        Require("cash.shift.close");
        if (!user.HasPermission("cash.shift.review")) throw new ApplicationForbiddenException();
        var counted = Parse(request.CountedClosingText, "countedClosingText");
        var recipient = await db.UserAccounts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == newCashierUserId && x.Status == AccountStatus.Active, ct) ?? throw new ApplicationNotFoundException("حساب الكاشير المستلم غير نشط.");
        var old = await db.CashierShifts.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new ApplicationNotFoundException("الوردية غير موجودة.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        await LockDrawerAsync(old.AccountId, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM cashier_shifts WHERE id = {id} FOR UPDATE", ct);
        old = await db.CashierShifts.SingleAsync(x => x.Id == id, ct);
        if (old.Status != CashierShiftStatus.Open) throw new ApplicationConflictException("الوردية لم تعد مفتوحة.");
        if (old.CashierUserId != user.UserId && !user.HasPermission("cash.shift.review")) throw new ApplicationForbiddenException();
        var account = await db.FinancialAccounts.SingleAsync(x => x.Id == old.AccountId, ct);
        if (account.AssignedUserId.HasValue && account.AssignedUserId.Value != recipient.Id) throw new ApplicationConflictException("الدرج مخصص لكاشير آخر؛ غيّر التخصيص قبل التسليم.");
        var recipientPermissions = await permissions.ResolveEffectivePermissionsAsync(recipient.Id, cancellationToken: ct);
        if (!recipientPermissions.Contains("cash.shift.open") || !recipientPermissions.Contains("cash.shift.close")) throw new ApplicationConflictException("الكاشير المستلم يحتاج صلاحية فتح وتقفيل الورديات.");
        await CloseLockedAsync(old, request.CountedClosingText, counted, request.Reason, ct);
        old.HandedOverToUserId = recipient.Id;
        var now = clock.UtcNow;
        var next = new CashierShift { Id = Guid.NewGuid(), AccountId = old.AccountId, CashierUserId = recipient.Id, BusinessDate = calendar.GetBusinessDate(now), OpeningCount = counted, OpeningCountText = Format(counted), OpenedAtUtc = now };
        db.CashierShifts.Add(next);
        audit.Record(new AuditEventData("CASHIER_SHIFT_HANDED_OVER", "cash-financial", "shift_handover", "SUCCESS", ResourceType: "cashier_shift", ResourceId: old.Id.ToString(), After: AuditEvidence.Fields(("toUserId", recipient.Id), ("newShiftId", next.Id), ("countedClosingText", Format(counted)))));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Map(next, account.Name, recipient.DisplayName);
    }

    private async Task<CashierShiftResponse> CloseCoreAsync(Guid id, CloseCashierShiftRequest request, Guid? handoverTo, CancellationToken ct)
    {
        Require("cash.shift.close");
        var counted = Parse(request.CountedClosingText, "countedClosingText");
        var row = await db.CashierShifts.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new ApplicationNotFoundException("الوردية غير موجودة.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        await LockDrawerAsync(row.AccountId, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM cashier_shifts WHERE id = {id} FOR UPDATE", ct);
        row = await db.CashierShifts.SingleAsync(x => x.Id == id, ct);
        if (row.Status != CashierShiftStatus.Open) throw new ApplicationConflictException("الوردية أُغلقت بالفعل.");
        if (row.CashierUserId != user.UserId && !user.HasPermission("cash.shift.review")) throw new ApplicationForbiddenException();
        await CloseLockedAsync(row, request.CountedClosingText, counted, request.Reason, ct);
        var accountName = await db.FinancialAccounts.Where(x => x.Id == row.AccountId).Select(x => x.Name).SingleAsync(ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Map(row, accountName, await db.UserAccounts.Where(x => x.Id == row.CashierUserId).Select(x => x.DisplayName).SingleAsync(ct));
    }

    private async Task CloseLockedAsync(CashierShift row, string countText, decimal counted, string? reason, CancellationToken ct)
    {
        var movementTotal = await db.AccountMovements.Where(x => x.CashierShiftId == row.Id).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        var expected = row.OpeningCount + movementTotal;
        var variance = counted - expected;
        var now = clock.UtcNow;
        row.ExpectedClosing = expected; row.ExpectedClosingText = Format(expected);
        row.CountedClosing = counted; row.CountedClosingText = Format(counted);
        row.Variance = variance; row.VarianceText = Format(variance);
        row.Status = variance == 0m ? CashierShiftStatus.Closed : CashierShiftStatus.NeedsReview;
        row.CloseReason = Clean(reason); row.ClosedByUserId = user.UserId; row.ClosedAtUtc = now;
        audit.Record(new AuditEventData("CASHIER_SHIFT_CLOSED", "cash-financial", "shift_close", "SUCCESS", ResourceType: "cashier_shift", ResourceId: row.Id.ToString(), Reason: row.CloseReason, After: AuditEvidence.Fields(("expectedClosingText", row.ExpectedClosingText), ("countedClosingText", countText), ("varianceText", row.VarianceText), ("status", row.Status.ToString()))));
        await Task.CompletedTask;
    }

    private async Task<CashierShiftResponse> MapAsync(CashierShift row, CancellationToken ct)
    {
        var accountName = await db.FinancialAccounts.Where(x => x.Id == row.AccountId).Select(x => x.Name).SingleAsync(ct);
        var cashierName = await db.UserAccounts.Where(x => x.Id == row.CashierUserId).Select(x => x.DisplayName).SingleAsync(ct);
        return Map(row, accountName, cashierName);
    }

    private static CashierShiftResponse Map(CashierShift x, string account, string cashier) => new(x.Id, x.AccountId, account, x.CashierUserId, cashier, x.BusinessDate, Format(x.OpeningCount), x.ExpectedClosingText, x.CountedClosingText, x.VarianceText, x.Status.ToString(), x.CloseReason, x.ReviewNote, x.HandedOverToUserId, x.OpenedAtUtc, x.ClosedAtUtc);
    private async Task LockDrawerAsync(Guid accountId, CancellationToken ct) => _ = await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({accountId.ToString("N")}, 0))", ct);
    private void Require(string permission) { if (!user.HasPermission(permission)) throw new ApplicationForbiddenException(); }
    private static decimal Parse(string text, string field) => decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) && value >= 0m && decimal.GetBits(value)[3] >> 16 <= 4 ? value : throw new PharmaCore.Api.Common.Exceptions.ApplicationValidationException(new Dictionary<string, string[]> { [field] = ["أدخل مبلغًا غير سالب حتى 4 منازل عشرية."] });
    private static string Format(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static PharmaCore.Api.Common.Exceptions.ApplicationValidationException Validation(string field, string message) => new(new Dictionary<string, string[]> { [field] = [message] });
}
