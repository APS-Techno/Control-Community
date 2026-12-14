using APS.Accounts.Domain;

namespace APS.Accounts.Services;

public sealed record ReservationCheckResult(
    bool Allowed,
    bool IsExempt,
    bool IsUnavailable,
    DateTime? SlotEndUtc,
    int WarnBeforeEndMinutes,
    Guid? ReservationId,
    string? DenialMessage,
    DateTime? NextApprovedStartUtc)
{
    public static ReservationCheckResult Exempt() =>
        new(true, true, false, null, 0, null, null, null);

    public static ReservationCheckResult Allow(DateTime slotEndUtc, int warnBeforeEndMinutes, Guid reservationId) =>
        new(true, false, false, slotEndUtc, Math.Max(0, warnBeforeEndMinutes), reservationId, null, null);

    public static ReservationCheckResult Deny(string message, DateTime? nextApprovedStartUtc = null) =>
        new(false, false, false, null, 0, null, message, nextApprovedStartUtc);

    public static ReservationCheckResult Unavailable(string message) =>
        new(false, false, true, null, 0, null, message, null);
}

public interface IReservationGate
{
    ReservationCheckResult CheckAccess(
        Guid userId,
        IReadOnlyCollection<string> roles,
        IReadOnlyCollection<Permission> permissions,
        DateTime utcNow);
}
