using JobFinder.Modules.Jobs;

namespace JobFinder.Modules.Tests.Jobs;

public sealed class ResultOrderTests
{
    private static RunResultItem Item(Guid group, int score, DateTimeOffset firstSeen) =>
        new(group, score, [], true, true, firstSeen, []);

    [Fact]
    public void JOB_009_equal_scores_order_by_group()
    {
        DateTimeOffset seen = JobTestData.Now;
        Guid[] groups = [.. Enumerable.Range(1, 5).Select(i => new Guid($"00000000-0000-7000-8000-00000000000{i}"))];
        RunResultItem[] items = [.. groups.Reverse().Select(g => Item(g, 50, seen)), Item(Guid.Empty, 80, seen.AddDays(-1))];

        List<RunResultItem> ordered = ResultOrder.Sort(items);

        ordered[0].Score.Should().Be(80, "primero el puntaje");
        ordered.Skip(1).Select(i => i.GroupId).Should().Equal(groups, "con el mismo puntaje y la misma fecha desempata el grupo");
    }

    [Fact]
    public void JOB_009_equal_scores_newer_first_seen_goes_first()
    {
        DateTimeOffset seen = JobTestData.Now;
        Guid a = Guid.CreateVersion7(), b = Guid.CreateVersion7();

        ResultOrder.Sort([Item(a, 50, seen.AddDays(-2)), Item(b, 50, seen)]).Select(i => i.GroupId).Should().Equal(b, a);
    }
}
