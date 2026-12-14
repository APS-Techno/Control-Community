using APS.Accounts.Audit;
using APS.Accounts.Domain;

namespace APS.Accounts.Services;

public sealed class QuotaEventArgs(TimeSpan remaining) : EventArgs
{
    public TimeSpan Remaining { get; } = remaining;
}

/// <summary>
/// Logout/switch are audited here; login is audited by <see cref="AuthenticationService"/>.
/// Metering pauses during a recipe run (see <see cref="PauseQuota"/>) so an operator is never
/// billed for — or logged out mid — a deposition.
/// </summary>
public sealed class SessionManager
{
    private readonly IClock _clock;
    private readonly IAccountAuditSink _auditSink;
    private readonly TimeSpan? _idleTimeout;
    private readonly IQuotaService? _quota;
    private readonly long _maxMeterStepSeconds;
    private readonly ILoginSessionStore? _sessionStore;
    private readonly IReservationGate? _reservationGate;

    private AuthenticatedPrincipal? _current;
    private DateTime _lastActivityUtc;
    private bool _idleFired;

    private bool _metered;
    private long _remainingSeconds;
    private long _warnThresholdSeconds;
    private DateTime _lastMeterUtc;
    private bool _quotaPaused;
    private bool _warnFired;
    private bool _exhaustFired;

    private bool _reservationTracked;
    private DateTime? _reservationEndUtc;
    private int _reservationWarnMinutes;
    private bool _reservationWarnFired;
    private bool _reservationExhaustFired;

    public SessionManager(IClock clock, IAccountAuditSink? auditSink = null, TimeSpan? idleTimeout = null,
        IQuotaService? quota = null, long maxMeterStepSeconds = 120, ILoginSessionStore? sessionStore = null,
        IReservationGate? reservationGate = null)
    {
        _clock = clock;
        _auditSink = auditSink ?? NullAccountAuditSink.Instance;
        _idleTimeout = idleTimeout;
        _quota = quota;
        _maxMeterStepSeconds = maxMeterStepSeconds;
        _sessionStore = sessionStore;
        _reservationGate = reservationGate;
    }

    public AuthenticatedPrincipal? Current => _current;

    public event EventHandler? CurrentChanged;
    public event EventHandler? IdleElapsed;
    public event EventHandler<QuotaEventArgs>? QuotaWarning;
    public event EventHandler<QuotaEventArgs>? QuotaExhausted;
    public event EventHandler<QuotaEventArgs>? ReservationWarning;
    public event EventHandler<QuotaEventArgs>? ReservationExhausted;

    /// <summary>Time remaining for the current user, or null if the session is unmetered
    /// (no quota service, no allowance, or a quota-exempt principal).</summary>
    public TimeSpan? QuotaRemaining =>
        _metered ? TimeSpan.FromSeconds(Math.Max(0, _remainingSeconds)) : null;

    public DateTime? ReservationEndUtc => _reservationTracked ? _reservationEndUtc : null;

    public TimeSpan? ReservationRemaining =>
        _reservationTracked && _reservationEndUtc is { } endUtc
            ? TimeSpan.FromTicks(Math.Max(0, (endUtc - _clock.UtcNow).Ticks))
            : null;

    public string? CannotStartRunReason()
    {
        if (_reservationTracked && _reservationEndUtc is { } endUtc && _clock.UtcNow >= endUtc)
            return "Your reservation has ended. A new run cannot be started.";
        if (_metered && _remainingSeconds <= 0)
            return "Your time quota is exhausted. A new run cannot be started.";
        return null;
    }

    public bool CanStartRun() => CannotStartRunReason() is null;

    public void BeginSession(AuthenticatedPrincipal principal)
    {
        _current = principal;
        ResetIdle();
        InitQuota(principal);
        InitReservation(principal);
        CurrentChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SwitchUser(AuthenticatedPrincipal newPrincipal)
    {
        var previous = _current;
        FinalizeQuota();
        if (previous is not null && !previous.IsOffline)
            _sessionStore?.RecordEnd(previous.SessionId, _clock.UtcNow, "switch-user");
        _current = newPrincipal;
        ResetIdle();
        InitQuota(newPrincipal);
        InitReservation(newPrincipal);
        if (previous is not null)
            _auditSink.SwitchedUser(previous, newPrincipal);
        CurrentChanged?.Invoke(this, EventArgs.Empty);
    }

    public void EndSession(string reason)
    {
        var ending = _current;
        if (ending is null) return;
        FinalizeQuota();
        if (!ending.IsOffline) _sessionStore?.RecordEnd(ending.SessionId, _clock.UtcNow, reason);
        _current = null;
        _metered = false;
        _reservationTracked = false;
        _reservationEndUtc = null;
        _auditSink.LoggedOut(ending, reason);
        CurrentChanged?.Invoke(this, EventArgs.Empty);
    }

    public void NotifyActivity() => ResetIdle();

    /// <summary>Stop metering (e.g. while a recipe runs). Bills time up to now first.</summary>
    public void PauseQuota()
    {
        if (_metered && !_quotaPaused)
        {
            MeterNow();
            _quotaPaused = true;
        }
    }

    /// <summary>Resume metering after a run; the paused interval is not billed.</summary>
    public void ResumeQuota()
    {
        if (_metered && _quotaPaused)
        {
            _quotaPaused = false;
            _lastMeterUtc = _clock.UtcNow;
        }
    }

    public void Tick()
    {
        TickIdle();
        if (_metered && !_quotaPaused) MeterNow();
        if (_reservationTracked) TickReservation();
    }

    private void TickIdle()
    {
        if (_current is null || _idleTimeout is null || _idleFired) return;
        if (_clock.UtcNow - _lastActivityUtc >= _idleTimeout.Value)
        {
            _idleFired = true;
            IdleElapsed?.Invoke(this, EventArgs.Empty);
        }
    }

    private void InitQuota(AuthenticatedPrincipal principal)
    {
        _metered = false;
        _quotaPaused = false;
        _warnFired = false;
        _exhaustFired = false;

        if (_quota is null || principal.Can(Permission.QuotaExempt)) return;

        var state = _quota.GetQuotaState(principal.UserId);
        if (!state.Metered) return;

        _metered = true;
        _remainingSeconds = state.RemainingSeconds;
        _warnThresholdSeconds = state.WarnThresholdSeconds;
        _lastMeterUtc = _clock.UtcNow;
    }

    private void MeterNow()
    {
        if (_current is null || _quota is null) return;

        var now = _clock.UtcNow;
        var from = _lastMeterUtc;
        var raw = (now - from).TotalSeconds;
        if (raw < 0) { _lastMeterUtc = now; return; }   // clock rolled back — don't bill, re-anchor

        var elapsed = (long)Math.Floor(raw);
        if (elapsed <= 0) return;   // <1s: keep the anchor so the sub-second remainder accumulates

        DateTime to;
        if (elapsed > _maxMeterStepSeconds)
        {
            // Pathological forward jump (clock glitch / long sleep): cap the bill and re-anchor,
            // deliberately discarding the excess so a clock leap cannot over-bill the operator.
            elapsed = _maxMeterStepSeconds;
            _lastMeterUtc = now;
            to = now;
        }
        else
        {
            // Advance by exactly what we billed so the sub-second remainder carries forward.
            to = from.AddSeconds(elapsed);
            _lastMeterUtc = to;
        }

        _quota.RecordUsage(_current.UserId, elapsed, from, to);
        _remainingSeconds -= elapsed;

        if (!_warnFired && _remainingSeconds <= _warnThresholdSeconds)
        {
            _warnFired = true;
            QuotaWarning?.Invoke(this, new QuotaEventArgs(TimeSpan.FromSeconds(Math.Max(0, _remainingSeconds))));
        }
        if (!_exhaustFired && _remainingSeconds <= 0)
        {
            _exhaustFired = true;
            QuotaExhausted?.Invoke(this, new QuotaEventArgs(TimeSpan.Zero));
        }
    }

    private void FinalizeQuota()
    {
        if (!_metered || _current is null || _quota is null) return;
        if (!_quotaPaused) MeterNow();
        _quota.Reconcile(_current.UserId);
    }

    /// <summary>Call periodically so concurrent stations converge instead of only flushing at
    /// logout.</summary>
    public void ReconcilePending()
    {
        if (_current is null) return;
        if (_metered && _quota is not null)
            _quota.Reconcile(_current.UserId);
        RefreshReservation();
    }

    private void InitReservation(AuthenticatedPrincipal principal)
    {
        _reservationTracked = false;
        _reservationEndUtc = null;
        _reservationWarnMinutes = 0;
        _reservationWarnFired = false;
        _reservationExhaustFired = false;

        if (_reservationGate is null || principal.IsOffline) return;

        ReservationCheckResult check;
        try
        {
            check = _reservationGate.CheckAccess(
                principal.UserId, principal.Roles, principal.Permissions, _clock.UtcNow);
        }
        catch
        {
            return;
        }

        if (check.IsExempt || check.IsUnavailable || !check.Allowed || check.SlotEndUtc is null)
            return;

        _reservationTracked = true;
        _reservationEndUtc = check.SlotEndUtc.Value;
        _reservationWarnMinutes = check.WarnBeforeEndMinutes;
    }

    private void TickReservation()
    {
        if (_reservationEndUtc is not { } endUtc) return;

        var remaining = endUtc - _clock.UtcNow;
        if (!_reservationWarnFired && _reservationWarnMinutes > 0 && remaining <= TimeSpan.FromMinutes(_reservationWarnMinutes))
        {
            _reservationWarnFired = true;
            ReservationWarning?.Invoke(this, new QuotaEventArgs(remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero));
        }

        if (!_reservationExhaustFired && remaining <= TimeSpan.Zero)
        {
            _reservationExhaustFired = true;
            ReservationExhausted?.Invoke(this, new QuotaEventArgs(TimeSpan.Zero));
        }
    }

    private void RefreshReservation()
    {
        if (!_reservationTracked || _reservationGate is null || _current is null || _current.IsOffline) return;

        ReservationCheckResult check;
        try
        {
            check = _reservationGate.CheckAccess(
                _current.UserId, _current.Roles, _current.Permissions, _clock.UtcNow);
        }
        catch
        {
            return;
        }

        if (check.IsUnavailable) return;

        if (check.IsExempt)
        {
            _reservationTracked = false;
            _reservationEndUtc = null;
            return;
        }

        if (!check.Allowed || check.SlotEndUtc is null)
        {
            _reservationEndUtc = _clock.UtcNow;
            TickReservation();
            return;
        }

        _reservationEndUtc = check.SlotEndUtc.Value;
        _reservationWarnMinutes = check.WarnBeforeEndMinutes;
        if (_reservationEndUtc.Value - _clock.UtcNow > TimeSpan.FromMinutes(_reservationWarnMinutes))
            _reservationWarnFired = false;
    }

    private void ResetIdle()
    {
        _lastActivityUtc = _clock.UtcNow;
        _idleFired = false;
    }
}
