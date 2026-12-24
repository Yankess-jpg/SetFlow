using Repbase.Core.Services;

namespace Repbase.Tests;

public class RestTimerServiceTests
{
    private sealed class TestTimeProvider(DateTimeOffset startUtc) : TimeProvider
    {
        private DateTimeOffset _now = startUtc;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan delta) => _now += delta;
    }

    private sealed class StubVibrationService : IVibrationService
    {
        public bool IsSupported { get; set; } = true;
        public int VibrateCount { get; private set; }
        public void Vibrate(TimeSpan duration) => VibrateCount++;
    }

    private sealed class InMemoryStateStore : IRestTimerStateStore
    {
        private RestTimerStateSnapshot _snapshot = new(RestTimerState.Idle, null, TimeSpan.Zero);
        public RestTimerStateSnapshot Load() => _snapshot;
        public void Save(RestTimerStateSnapshot snapshot) => _snapshot = snapshot;
        public void Clear() => _snapshot = new(RestTimerState.Idle, null, TimeSpan.Zero);
    }

    [Fact]
    public void Start_ZeroSeconds_DoesNotStartTimer()
    {
        var clock = new TestTimeProvider(new DateTimeOffset(2026, 12, 23, 20, 0, 0, TimeSpan.Zero));
        var vib = new StubVibrationService();
        var sut = new RestTimerService(clock, vib, new InMemoryStateStore());

        sut.Start(0);

        Assert.Equal(RestTimerState.Idle, sut.State);
        Assert.Null(sut.TargetEndTimeUtc);
        Assert.Equal(0, vib.VibrateCount);
    }

    [Fact]
    public void PauseAndResume_PreservesRemainingTime()
    {
        var clock = new TestTimeProvider(new DateTimeOffset(2026, 12, 23, 20, 0, 0, TimeSpan.Zero));
        var sut = new RestTimerService(clock, new StubVibrationService(), new InMemoryStateStore());

        sut.Start(90);
        clock.Advance(TimeSpan.FromSeconds(30));
        sut.Pause();

        Assert.Equal(RestTimerState.Paused, sut.State);
        Assert.Equal(TimeSpan.FromSeconds(60), sut.Remaining);

        clock.Advance(TimeSpan.FromMinutes(10));
        sut.Resume();

        Assert.Equal(RestTimerState.Running, sut.State);
        Assert.Equal(clock.GetUtcNow() + TimeSpan.FromSeconds(60), sut.TargetEndTimeUtc);
    }

    [Fact]
    public void Adjust_Minus15BelowZero_FinishesWithoutVibration()
    {
        var clock = new TestTimeProvider(new DateTimeOffset(2026, 12, 23, 20, 0, 0, TimeSpan.Zero));
        var vib = new StubVibrationService();
        var sut = new RestTimerService(clock, vib, new InMemoryStateStore());

        sut.Start(10);
        sut.Adjust(-15);

        Assert.Equal(RestTimerState.Finished, sut.State);
        Assert.Equal(TimeSpan.Zero, sut.Remaining);
        Assert.Equal(0, vib.VibrateCount);
    }

    [Fact]
    public void Adjust_Plus30WhilePausedAndFinished_WorksAsSpecified()
    {
        var clock = new TestTimeProvider(new DateTimeOffset(2026, 12, 23, 20, 0, 0, TimeSpan.Zero));
        var sut = new RestTimerService(clock, new StubVibrationService(), new InMemoryStateStore());

        sut.Start(60);
        sut.Pause();
        sut.Adjust(30);

        Assert.Equal(RestTimerState.Paused, sut.State);
        Assert.Equal(TimeSpan.FromSeconds(90), sut.Remaining);

        sut.Resume();
        sut.Adjust(-120);
        Assert.Equal(RestTimerState.Finished, sut.State);

        sut.Adjust(30);
        Assert.Equal(RestTimerState.Running, sut.State);
        Assert.Equal(TimeSpan.FromSeconds(30), sut.Remaining);
    }

    [Fact]
    public void OnResumed_BeforeEnd_UpdatesRemainingWithoutVibration()
    {
        var clock = new TestTimeProvider(new DateTimeOffset(2026, 12, 23, 20, 0, 0, TimeSpan.Zero));
        var vib = new StubVibrationService();
        var sut = new RestTimerService(clock, vib, new InMemoryStateStore());

        sut.Start(60);
        clock.Advance(TimeSpan.FromSeconds(25));
        sut.OnResumed();

        Assert.Equal(RestTimerState.Running, sut.State);
        Assert.Equal(TimeSpan.FromSeconds(35), sut.Remaining);
        Assert.Equal(0, vib.VibrateCount);
    }

    [Fact]
    public void OnResumed_OverdueWithin5Seconds_VibratesOnce()
    {
        var clock = new TestTimeProvider(new DateTimeOffset(2026, 12, 23, 20, 0, 0, TimeSpan.Zero));
        var vib = new StubVibrationService();
        var sut = new RestTimerService(clock, vib, new InMemoryStateStore());

        sut.Start(60);
        clock.Advance(TimeSpan.FromSeconds(63));
        sut.OnResumed();

        Assert.Equal(RestTimerState.Finished, sut.State);
        Assert.Equal(1, vib.VibrateCount);
    }

    [Fact]
    public void OnResumed_OverdueMoreThan5Seconds_SkipsLateVibration()
    {
        var clock = new TestTimeProvider(new DateTimeOffset(2026, 12, 23, 20, 0, 0, TimeSpan.Zero));
        var vib = new StubVibrationService();
        var sut = new RestTimerService(clock, vib, new InMemoryStateStore());

        sut.Start(60);
        clock.Advance(TimeSpan.FromSeconds(75));
        sut.OnResumed();

        Assert.Equal(RestTimerState.Finished, sut.State);
        Assert.Equal(0, vib.VibrateCount);
    }

    [Fact]
    public void RestoreState_SurvivesProcessRestart()
    {
        var clock = new TestTimeProvider(new DateTimeOffset(2026, 12, 23, 20, 0, 0, TimeSpan.Zero));
        var store = new InMemoryStateStore();

        var first = new RestTimerService(clock, new StubVibrationService(), store);
        first.Start(90);

        clock.Advance(TimeSpan.FromSeconds(40));
        var restarted = new RestTimerService(clock, new StubVibrationService(), store);

        Assert.Equal(RestTimerState.Running, restarted.State);
        Assert.Equal(TimeSpan.FromSeconds(50), restarted.Remaining);
    }
}
