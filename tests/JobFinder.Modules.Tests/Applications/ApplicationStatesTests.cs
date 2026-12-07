using JobFinder.Modules.Applications;
using JobFinder.Persistence.Applications;
using static JobFinder.Persistence.Applications.ApplicationStatus;

namespace JobFinder.Modules.Tests.Applications;

public sealed class ApplicationStatesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void APP_004_allowed_transitions()
    {
        ApplicationStates.Next(Applied).Should().Equal(InProcess, Offer, Accepted, Rejected, Withdrawn);
        ApplicationStates.Next(InProcess).Should().Equal(Offer, Accepted, Rejected, Withdrawn);
        ApplicationStates.Next(Offer).Should().Equal(Accepted, Rejected, Withdrawn);
        ApplicationStates.CanMove(Offer, InProcess).Should().BeFalse("solo se avanza");
        ApplicationStates.CanMove(Applied, Applied).Should().BeFalse();
        foreach (ApplicationStatus final in new[] { Accepted, Rejected, Withdrawn })
        {
            ApplicationStates.Next(final).Should().BeEmpty("un estado final solo cambia con Reabrir");
        }
    }

    [Fact]
    public void APP_004_reopen_returns_to_the_state_before_the_final_one()
    {
        ApplicationEvent[] history =
        [
            new() { Id = Guid.CreateVersion7(), At = Now.AddDays(-3), Kind = ApplicationEventKind.Status, FromStatus = Applied, ToStatus = InProcess },
            new() { Id = Guid.CreateVersion7(), At = Now.AddDays(-1), Kind = ApplicationEventKind.Status, FromStatus = InProcess, ToStatus = Rejected },
        ];

        ApplicationStates.ReopenTarget(Rejected, history).Should().Be(InProcess);
        ApplicationStates.ReopenTarget(InProcess, history).Should().BeNull("solo se reabre un estado final");
    }

    [Fact]
    public void APP_003_marks_stale_after_n_days_without_change()
    {
        ApplicationStates.IsStale(Applied, Now.AddDays(-15), Now, 14).Should().BeTrue();
        ApplicationStates.IsStale(InProcess, Now.AddDays(-14), Now, 14).Should().BeTrue("N días o más");
        ApplicationStates.IsStale(Applied, Now.AddDays(-13).AddHours(-23), Now, 14).Should().BeFalse();
        ApplicationStates.DaysSince(Now.AddDays(-15).AddHours(-3), Now).Should().Be(15);
    }

    [Fact]
    public void APP_003_final_states_are_never_stale()
    {
        ApplicationStates.IsStale(Offer, Now.AddDays(-100), Now, 14).Should().BeFalse("solo Postulada o En proceso");
        foreach (ApplicationStatus final in new[] { Accepted, Rejected, Withdrawn })
        {
            ApplicationStates.IsStale(final, Now.AddDays(-100), Now, 14).Should().BeFalse();
        }
    }
}
