using MeddlingIdiot.HOS.Jurisdictions;
using MeddlingIdiot.HOS.Ruleset;
using MeddlingIdiot.HOS.TimelineNavigator.Moments;
using MeddlingIdiot.HOS.TimelineNavigator.Utilities;
using MeddlingIdiot.HOS.Violations;

namespace MeddlingIdiot.HOS.Auditor.UnitTests.Jurisdictions;

public class JurisdictionRangesTests
{
    private static readonly DateTime WindowStart = DateTime.Parse("8/1/2023");
    private static readonly DateTime WindowEnd = DateTime.Parse("8/10/2023");

    private static List<JurisdictionRange> Build(params JurisdictionMoment[] moments)
    {
        var navigator = new TimelineNavigator.TimelineNavigator(new());
        foreach (var moment in moments)
            navigator.Add(moment);
        return JurisdictionRanges.Build(navigator, WindowStart, WindowEnd, JurisdictionRuleDefinitionProvider.Default, new NullLogger());
    }

    private static Violation ViolationBetween(string start, string end, string overLimitStart) =>
        new(null, null,
            DateTime.Parse(overLimitStart), DateTime.Parse(end) - DateTime.Parse(overLimitStart),
            DateTime.Parse(start), DateTime.Parse(end) - DateTime.Parse(start),
            TimeSpan.FromHours(11), DateTime.Parse(end) - DateTime.Parse(start), "test");

    [Test]
    public async Task Build_NoJurisdictionMoments_IsOneDefaultRange()
    {
        var ranges = Build();

        await Assert.That(ranges).IsEquivalentTo(new[] { new JurisdictionRange(null, WindowStart, WindowEnd) });
    }

    [Test]
    public async Task Build_ChangeBeforeTheWindow_SetsTheStartingJurisdiction()
    {
        var ranges = Build(new JurisdictionMoment(DateTime.Parse("7/20/2023"), "CanadaCycle1"));

        await Assert.That(ranges).IsEquivalentTo(new[] { new JurisdictionRange("CanadaCycle1", WindowStart, WindowEnd) });
    }

    [Test]
    public async Task Build_ChangeInsideTheWindow_SplitsIt()
    {
        var change = DateTime.Parse("8/4/2023 12:00:00");
        var ranges = Build(new JurisdictionMoment(change, "CanadaCycle1"));

        await Assert.That(ranges).IsEquivalentTo(new[]
        {
            new JurisdictionRange(null, WindowStart, change),
            new JurisdictionRange("CanadaCycle1", change, WindowEnd),
        });
    }

    [Test]
    public async Task Build_UnknownName_StaysInTheDefaultRange()
    {
        var ranges = Build(new JurisdictionMoment(DateTime.Parse("8/4/2023"), "Narnia"));

        await Assert.That(ranges).IsEquivalentTo(new[] { new JurisdictionRange(null, WindowStart, WindowEnd) });
    }

    [Test]
    public async Task ClipViolations_InsideARange_KeepsTheSameViolation()
    {
        var violation = ViolationBetween("8/2/2023 10:00", "8/2/2023 12:00", "8/2/2023 11:00");

        var clipped = JurisdictionRanges.ClipViolations([violation], [new JurisdictionRange(null, WindowStart, WindowEnd)]);

        await Assert.That(clipped.Count).IsEqualTo(1);
        await Assert.That(clipped[0]).IsSameReferenceAs(violation);
    }

    [Test]
    public async Task ClipViolations_OutsideEveryRange_DropsIt()
    {
        var violation = ViolationBetween("8/12/2023 10:00", "8/12/2023 12:00", "8/12/2023 11:00");

        var clipped = JurisdictionRanges.ClipViolations([violation], [new JurisdictionRange(null, WindowStart, WindowEnd)]);

        await Assert.That(clipped).IsEmpty();
    }

    [Test]
    public async Task ClipViolations_AcrossABoundary_TrimsTheViolationAndItsOverLimitPart()
    {
        var boundary = DateTime.Parse("8/2/2023 11:30");
        var violation = ViolationBetween("8/2/2023 10:00", "8/2/2023 12:00", "8/2/2023 11:00");

        var clipped = JurisdictionRanges.ClipViolations([violation], [new JurisdictionRange(null, boundary, WindowEnd)]);

        await Assert.That(clipped.Count).IsEqualTo(1);
        await Assert.That(clipped[0].StartTimestamp).IsEqualTo(boundary);
        await Assert.That(clipped[0].EndTimestamp).IsEqualTo(DateTime.Parse("8/2/2023 12:00"));
        await Assert.That(clipped[0].OverLimitStartTime).IsEqualTo(boundary);
        await Assert.That(clipped[0].OverLimitTotalSize).IsEqualTo(TimeSpan.FromMinutes(30));
        await Assert.That(clipped[0].Limit).IsEqualTo(TimeSpan.FromHours(11));
    }
}
