using PharmaCore.Api.Modules.CashFinancial.DTOs;

namespace PharmaCore.Api.Modules.CashFinancial.Interfaces;

public interface ICashierShiftService
{
    Task<IReadOnlyList<CashierShiftResponse>> QueryShiftsAsync(Guid? accountId, bool openOnly, CancellationToken ct = default);
    Task<IReadOnlyList<ShiftCashierOption>> QueryEligibleCashiersAsync(Guid accountId, CancellationToken ct = default);
    Task<CashierShiftResponse> OpenAsync(OpenCashierShiftRequest request, CancellationToken ct = default);
    Task<CashierShiftResponse> CloseAsync(Guid id, CloseCashierShiftRequest request, CancellationToken ct = default);
    Task<CashierShiftResponse> ReviewAsync(Guid id, ReviewCashierShiftRequest request, CancellationToken ct = default);
    Task<CashierShiftResponse> HandoverAsync(Guid id, Guid newCashierUserId, CloseCashierShiftRequest request, CancellationToken ct = default);
}
