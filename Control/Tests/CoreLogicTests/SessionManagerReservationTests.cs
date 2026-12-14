using APS.Accounts.Domain;
using APS.Accounts.Services;
using Xunit;

namespace CoreLogicTests;

public sealed class SessionManagerReservationTests
{
    private sealed class FakeClock(DateTime utcNow) : IClock
    {
        public DateTime UtcNow { get; set; } = utcNow;
    }

    private sealed class FakeGate(Func<DateTime, ReservationCheckResult> handler) : IReservationGate
    {
        public ReservationCheckResult CheckAccess(
            Guid userId,
            IReadOnlyCollection<string> roles,
            IReadOnlyCollection<Permission> permissions,
            DateTime utcNow) => handler(utcNow);
    }

    private sealed class FakeQuota(long remainingSeconds) : IQuotaService
    {
        public QuotaState GetQuotaState(Guid userId) => new(true, remainingSeconds, 300);
        public Guid RecordUsage(Guid userId, long deltaSeconds, DateTime fromUtc, DateTime toUtc) => Guid.NewGuid();
        public ReconcileResult Reconcile(Guid userId) => new(true, remainingSeconds);
    }

    private static AuthenticatedPrincipal MakeUser(params string[] roles) => new(
        Guid.NewGuid(),
        "student1",
        "Student 1",
        roles,
        new[] { Permission.RunRecipe },
        isOffline: false,
        sessionId: Guid.NewGuid());

    [Fact]
    public void NullGate_PreservesExistingBehavior()
    {
        var clock = new FakeClock(new DateTime(2026, 12, 14, 15, 50, 0, DateTimeKind.Utc));
        var sessions = new SessionManager(clock);
        sessions.BeginSession(MakeUser("Operator"));

        Assert.Null(sessions.ReservationRemaining);
        Assert.Null(sessions.CannotStartRunReason());
        Assert.True(sessions.CanStartRun());
    }

    [Fact]
    public void ExemptPrincipal_IsNotReservationTracked()
    {
        var clock = new FakeClock(new DateTime(2026, 12, 14, 15, 50, 0, DateTimeKind.Utc));
        var gate = new FakeGate(_ => ReservationCheckResult.Exempt());
        var sessions = new SessionManager(clock, reservationGate: gate);

        sessions.BeginSession(MakeUser("Engineer"));

        Assert.Null(sessions.ReservationEndUtc);
        Assert.Null(sessions.ReservationRemaining);
        Assert.True(sessions.CanStartRun());
    }

    [Fact]
    public void WallClockReservation_AdvancesDuringPauseQuota_AndDefersUntilExhausted()
    {
        var startUtc = new DateTime(2026, 12, 14, 15, 50, 0, DateTimeKind.Utc);
        var slotEndUtc = new DateTime(2026, 12, 14, 16, 20, 0, DateTimeKind.Utc);
        var clock = new FakeClock(startUtc);
        var gate = new FakeGate(_ => ReservationCheckResult.Allow(slotEndUtc, 15, Guid.NewGuid()));
        var quota = new FakeQuota(7200);
        var sessions = new SessionManager(clock, quota: quota, reservationGate: gate);

        int warns = 0;
        int exhausted = 0;
        sessions.ReservationWarning += (_, _) => warns++;
        sessions.ReservationExhausted += (_, _) => exhausted++;

        sessions.BeginSession(MakeUser("Operator"));
        sessions.PauseQuota();

        clock.UtcNow = slotEndUtc.AddMinutes(-10);
        sessions.Tick();
        Assert.Equal(1, warns);
        Assert.Equal(0, exhausted);
        Assert.True(sessions.CanStartRun());

        clock.UtcNow = slotEndUtc;
        sessions.Tick();
        Assert.Equal(1, exhausted);
        Assert.False(sessions.CanStartRun());
        Assert.Contains("reservation has ended", sessions.CannotStartRunReason());
    }

    [Fact]
    public void ReconcilePending_ExtendsContiguousSlots_FailsOpenOnOutage_AndTruncatesOnCancel()
    {
        var t0 = new DateTime(2026, 12, 14, 16, 0, 0, DateTimeKind.Utc);
        var end1 = t0.AddHours(2);
        var end2 = t0.AddHours(4);
        var clock = new FakeClock(t0);

        var mode = 0;
        var gate = new FakeGate(_ => mode switch
        {
            0 => ReservationCheckResult.Allow(end1, 15, Guid.NewGuid()),
            1 => ReservationCheckResult.Allow(end2, 15, Guid.NewGuid()),
            2 => ReservationCheckResult.Unavailable("DB unreachable"),
            3 => throw new InvalidOperationException("Transient error"),
            _ => ReservationCheckResult.Deny("Cancelled"),
        });

        var sessions = new SessionManager(clock, reservationGate: gate);
        sessions.BeginSession(MakeUser("Operator"));
        Assert.Equal(end1, sessions.ReservationEndUtc);

        mode = 1;
        sessions.ReconcilePending();
        Assert.Equal(end2, sessions.ReservationEndUtc);

        mode = 2;
        sessions.ReconcilePending();
        Assert.Equal(end2, sessions.ReservationEndUtc);

        mode = 3;
        sessions.ReconcilePending();
        Assert.Equal(end2, sessions.ReservationEndUtc);

        mode = 4;
        clock.UtcNow = t0.AddMinutes(30);
        sessions.ReconcilePending();
        Assert.Equal(clock.UtcNow, sessions.ReservationEndUtc);
        Assert.False(sessions.CanStartRun());
    }
}
