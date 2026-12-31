using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.Reports.DTOs;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>R14 cashier shifts: opening found, expected closing (opening +
/// shift movements, as saved at close), counted/left, variance, forgotten
/// close, and the handover chain (previous left vs next opening found).
/// Counts and variances are observations for the owner; review never posts
/// a balance adjustment, so this report has no accounting effect.</summary>
public sealed partial class ReportsService
{
    private static string ShiftStatusLabelAr(CashierShiftStatus status) => status switch
    {
        CashierShiftStatus.Open => "مفتوحة",
        CashierShiftStatus.Closed => "مقفولة بعدّ",
        CashierShiftStatus.NeedsReview => "محتاجة مراجعة",
        CashierShiftStatus.Reviewed => "اترجعت",
        CashierShiftStatus.ClosedWithoutCount => "اتقفلت من غير عدّ",
        _ => status.ToString(),
    };

    public async Task<ShiftsReportResponse> ShiftsReportAsync(
        ShiftsReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R14Page(request.Page, request.PageSize);
        var (from, to) = R9Period(request.From, request.To);
        var businessDate = pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        var includeEmployee = CanEmployee(permissions);
        if (request.EmployeeUserId.HasValue && !includeEmployee)
            throw new PharmaCore.Api.Common.Exceptions.ApplicationBlockedException(
                "فلتر الموظف يحتاج صلاحية عرض الموظفين.", ["REPORT_PERMISSION_REQUIRED"]);
        CashierShiftStatus? status = null;
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            if (!Enum.TryParse<CashierShiftStatus>(request.Status, true, out var parsed))
                throw InvalidField("status", "حالة الوردية غير معروفة.");
            status = parsed;
        }
        var accounts = await LoadR14AccountsAsync(request.StoreId, request.AccountId,
            null, null, null, null, ct);
        var accountById = accounts.ToDictionary(x => x.Account.Id);

        // All shifts of these accounts (chain needs neighbours outside the
        // period); period/filter scope is applied after chain computation.
        var shifts = await db.CashierShifts.AsNoTracking()
            .Where(x => accountById.Keys.Contains(x.AccountId))
            .OrderBy(x => x.AccountId).ThenBy(x => x.OpenedAtUtc).ThenBy(x => x.Id)
            .ToListAsync(ct);
        if (shifts.Count > 50_000)
            throw ExportLimit("الورديات أكبر من الحد الآمن للتقرير (50,000). اختار درجًا أو مخزنًا محددًا.");
        var shiftIds = shifts.Select(x => x.Id).ToArray();
        var movementTotals = shiftIds.Length == 0
            ? new Dictionary<Guid, (decimal Net, int Count)>()
            : (await db.AccountMovements.AsNoTracking()
                .Where(x => x.CashierShiftId.HasValue && shiftIds.Contains(x.CashierShiftId.Value))
                .GroupBy(x => x.CashierShiftId!.Value)
                .Select(g => new { ShiftId = g.Key, Net = g.Sum(x => x.Amount), Count = g.Count() })
                .ToListAsync(ct))
                .ToDictionary(x => x.ShiftId, x => (x.Net, x.Count));
        var userIds = shifts.SelectMany(x => new[] { x.CashierUserId, x.HandedOverToUserId ?? Guid.Empty })
            .Where(x => x != Guid.Empty).Distinct().ToArray();
        var userNames = includeEmployee && userIds.Length > 0
            ? await db.UserAccounts.AsNoTracking().Where(x => userIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.DisplayName, ct)
            : new Dictionary<Guid, string>();

        var chainByShift = new Dictionary<Guid, (CashierShift? Previous, CashierShift? Next)>();
        foreach (var group in shifts.GroupBy(x => x.AccountId))
        {
            var orderedShifts = group.ToList();
            for (var i = 0; i < orderedShifts.Count; i++)
                chainByShift[orderedShifts[i].Id] = (
                    i > 0 ? orderedShifts[i - 1] : null,
                    i + 1 < orderedShifts.Count ? orderedShifts[i + 1] : null);
        }

        var needle = NormalizeSearch(request.Search);
        bool Matches(CashierShift shift)
        {
            if (shift.BusinessDate < from || shift.BusinessDate > to) return false;
            if (status.HasValue && shift.Status != status.Value) return false;
            if (request.EmployeeUserId.HasValue
                && shift.CashierUserId != request.EmployeeUserId.Value) return false;
            if (request.DiscrepanciesOnly
                && !(shift.Variance is { } variance && variance != 0m)
                && !shift.ClosedWithoutCount) return false;
            if (needle is null) return true;
            return accountById[shift.AccountId].Account.Name
                    .Contains(needle, StringComparison.OrdinalIgnoreCase)
                || (shift.CloseReason?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                || (shift.ReviewNote?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                || (includeEmployee && userNames.TryGetValue(shift.CashierUserId, out var name)
                    && name.Contains(needle, StringComparison.OrdinalIgnoreCase));
        }
        var filtered = shifts.Where(Matches).ToList();

        ShiftReportRowDto Map(CashierShift shift)
        {
            var entry = accountById[shift.AccountId];
            var (previous, next) = chainByShift[shift.Id];
            var (movementNet, movementCount) = movementTotals.GetValueOrDefault(shift.Id);
            var forgotten = shift.Status == CashierShiftStatus.Open
                && shift.BusinessDate < businessDate;
            var handoverDifference = shift.CountedClosing.HasValue && next is not null
                ? next.OpeningCount - shift.CountedClosing.Value : (decimal?)null;
            var openingDifference = previous?.CountedClosing is { } previousLeft
                ? shift.OpeningCount - previousLeft : (decimal?)null;
            return new ShiftReportRowDto(
                shift.Id, shift.BusinessDate, shift.AccountId, entry.Account.Name,
                entry.Account.StoreLocationId, entry.StoreNameAr, entry.Account.Currency,
                shift.CashierUserId,
                includeEmployee && userNames.TryGetValue(shift.CashierUserId, out var cashier)
                    ? cashier : null,
                shift.Status.ToString(), ShiftStatusLabelAr(shift.Status),
                Fmt(shift.OpeningCount),
                shift.ExpectedClosing.HasValue ? Fmt(shift.ExpectedClosing.Value) : null,
                shift.CountedClosing.HasValue ? Fmt(shift.CountedClosing.Value) : null,
                shift.Variance.HasValue ? Fmt(shift.Variance.Value) : null,
                shift.Variance is null ? "unknown"
                    : shift.Variance.Value < 0m ? "shortage"
                    : shift.Variance.Value > 0m ? "surplus" : "exact",
                shift.Variance is null ? "الفرق غير محسوم (مفيش عدّ تقفيل)"
                    : shift.Variance.Value < 0m ? "عجز"
                    : shift.Variance.Value > 0m ? "زيادة" : "مظبوط",
                Fmt(movementNet), movementCount,
                shift.ClosedWithoutCount, forgotten,
                shift.Status == CashierShiftStatus.Open
                    ? Math.Max(0, businessDate.DayNumber - shift.BusinessDate.DayNumber) : 0,
                includeEmployee ? shift.HandedOverToUserId : null,
                includeEmployee && shift.HandedOverToUserId is Guid handedTo
                    && userNames.TryGetValue(handedTo, out var handedName) ? handedName : null,
                next?.Id,
                next is null ? null : Fmt(next.OpeningCount),
                handoverDifference.HasValue ? Fmt(handoverDifference.Value) : null,
                handoverDifference is { } hd && hd != 0m,
                previous?.CountedClosing is { } left ? Fmt(left) : null,
                openingDifference.HasValue ? Fmt(openingDifference.Value) : null,
                openingDifference is { } od && od != 0m,
                shift.CloseReason, shift.ReviewNote,
                shift.Status == CashierShiftStatus.Reviewed,
                shift.OpenedAtUtc, shift.ClosedAtUtc,
                [new R14ActionDto("statement", "حركات الدرج",
                    $"/reports/account-statement?accountId={shift.AccountId}&from={shift.BusinessDate:yyyy-MM-dd}&to={shift.BusinessDate:yyyy-MM-dd}")]);
        }

        var descending = R14Descending(request.SortDirection);
        var sortBy = string.IsNullOrWhiteSpace(request.SortBy) ? "opened" : request.SortBy.Trim();
        var ordered = sortBy switch
        {
            "opened" => descending
                ? filtered.OrderByDescending(x => x.BusinessDate).ThenByDescending(x => x.OpenedAtUtc).ThenBy(x => x.Id)
                : filtered.OrderBy(x => x.BusinessDate).ThenBy(x => x.OpenedAtUtc).ThenBy(x => x.Id),
            "variance" => descending
                ? filtered.OrderByDescending(x => x.Variance ?? decimal.MinValue).ThenByDescending(x => x.OpenedAtUtc).ThenBy(x => x.Id)
                : filtered.OrderBy(x => x.Variance ?? decimal.MaxValue).ThenBy(x => x.OpenedAtUtc).ThenBy(x => x.Id),
            "opening" => descending
                ? filtered.OrderByDescending(x => x.OpeningCount).ThenByDescending(x => x.OpenedAtUtc).ThenBy(x => x.Id)
                : filtered.OrderBy(x => x.OpeningCount).ThenBy(x => x.OpenedAtUtc).ThenBy(x => x.Id),
            "counted" => descending
                ? filtered.OrderByDescending(x => x.CountedClosing ?? decimal.MinValue).ThenByDescending(x => x.OpenedAtUtc).ThenBy(x => x.Id)
                : filtered.OrderBy(x => x.CountedClosing ?? decimal.MaxValue).ThenBy(x => x.OpenedAtUtc).ThenBy(x => x.Id),
            "account" => descending
                ? filtered.OrderByDescending(x => accountById[x.AccountId].Account.Name, StringComparer.Ordinal)
                    .ThenByDescending(x => x.OpenedAtUtc).ThenBy(x => x.Id)
                : filtered.OrderBy(x => accountById[x.AccountId].Account.Name, StringComparer.Ordinal)
                    .ThenBy(x => x.OpenedAtUtc).ThenBy(x => x.Id),
            _ => throw InvalidField("sortBy", "ترتيب الورديات غير معروف."),
        };
        var sorted = ordered.ToList();
        var rows = sorted.Select(Map).ToList();

        var totals = new ShiftsReportTotalsDto(
            filtered.Count,
            filtered.Count(x => x.Status == CashierShiftStatus.Open),
            filtered.Count(x => x.Status != CashierShiftStatus.Open),
            filtered.Count(x => x.Status == CashierShiftStatus.Reviewed),
            filtered.Count(x => x.ClosedWithoutCount),
            rows.Count(x => x.ForgottenClose),
            filtered.Count(x => x.Variance < 0m),
            Fmt(filtered.Where(x => x.Variance < 0m).Sum(x => -x.Variance!.Value)),
            filtered.Count(x => x.Variance > 0m),
            Fmt(filtered.Where(x => x.Variance > 0m).Sum(x => x.Variance!.Value)),
            Fmt(filtered.Sum(x => x.Variance ?? 0m)),
            Fmt(filtered.Sum(x => x.ExpectedClosing ?? 0m)),
            Fmt(filtered.Sum(x => x.CountedClosing ?? 0m)),
            rows.Count(x => x.HandoverChainBreak),
            Fmt(filtered.Sum(x => movementTotals.GetValueOrDefault(x.Id).Net)));

        var byEmployee = filtered.GroupBy(x => x.CashierUserId)
            .Select(g =>
            {
                var employeeRows = rows.Where(x => x.CashierUserId == g.Key).ToList();
                var variances = g.Where(x => x.Variance.HasValue).Select(x => x.Variance!.Value).ToList();
                return new ShiftEmployeePatternDto(
                    g.Key,
                    includeEmployee && userNames.TryGetValue(g.Key, out var name) ? name : null,
                    g.Count(), g.Count(x => x.Status != CashierShiftStatus.Open),
                    g.Count(x => x.Variance < 0m),
                    Fmt(g.Where(x => x.Variance < 0m).Sum(x => -x.Variance!.Value)),
                    g.Count(x => x.Variance > 0m),
                    Fmt(g.Where(x => x.Variance > 0m).Sum(x => x.Variance!.Value)),
                    Fmt(variances.Sum()),
                    g.Count(x => x.ClosedWithoutCount),
                    employeeRows.Count(x => x.ForgottenClose),
                    employeeRows.Count(x => x.HandoverChainBreak),
                    variances.Count == 0 ? null : Fmt(variances.Sum() / variances.Count));
            })
            .OrderByDescending(x => x.ShortageCount)
            .ThenBy(x => x.CashierName ?? "", StringComparer.Ordinal).ToArray();

        return new ShiftsReportResponse(from, to, pharmacyCalendar.TimeZoneId, businessDate,
            rows.Skip((request.Page - 1) * request.PageSize).Take(request.PageSize).ToArray(),
            request.Page, request.PageSize, rows.Count, totals, byEmployee,
            includeEmployee, clock.UtcNow);
    }
}
