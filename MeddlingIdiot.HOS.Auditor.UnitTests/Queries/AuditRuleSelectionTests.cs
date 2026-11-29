using MeddlingIdiot.HOS.Queries;
using MeddlingIdiot.HOS.Ruleset;
using MeddlingIdiot.HOS.TimelineNavigator;
using MeddlingIdiot.HOS.TimelineNavigator.Moments;

namespace MeddlingIdiot.HOS.Auditor.UnitTests.Queries;

public class AuditRuleSelectionTests
{
    //12.5h of unbroken driving after a full rest: breaks both the 8h unbroken-driving
    //limit and the 11h driving limit under Us60Hr.
    private static TimelineNavigator.TimelineNavigator OverDrivenDay()
    {
        var navigator = new TimelineNavigator.TimelineNavigator(new());
        navigator.Add(new DutyStatusChangeMoment(DateTime.Parse("8/24/2023"), DutyStatus.OffDuty));
        navigator.Add(new DutyStatusChangeMoment(DateTime.Parse("8/25/2023 06:00:00"), DutyStatus.Driving));
        navigator.Add(new DutyStatusChangeMoment(DateTime.Parse("8/25/2023 18:30:00"), DutyStatus.OffDuty));
        return navigator;
    }

    [Test]
    public async Task AuditPoint_AllRules_FindsBothDrivingViolations()
    {
        var sut = new HosAuditor(new Us60HrRuleDefinition());

        var results = sut.AuditPoint(new AuditPointQuery(DateTime.Parse("8/25/2023 12:00:00"), OverDrivenDay()));

        await Assert.That(results.Violations.Any(v => v.Limit == TimeSpan.FromHours(8))).IsTrue();
        await Assert.That(results.Violations.Any(v => v.Limit == TimeSpan.FromHours(11))).IsTrue();
    }

    [Test]
    public async Task AuditPoint_OnlyChecksTheRulesAskedFor()
    {
        var sut = new HosAuditor(new Us60HrRuleDefinition());

        var results = sut.AuditPoint(new AuditPointQuery(
            DateTime.Parse("8/25/2023 12:00:00"), OverDrivenDay(), AuditRules.DrivingRules));

        await Assert.That(results.Violations.Any(v => v.Limit == TimeSpan.FromHours(11))).IsTrue();
        await Assert.That(results.Violations.Any(v => v.Limit == TimeSpan.FromHours(8))).IsFalse();
    }

    [Test]
    public async Task AuditRules_PresetsCannotBeChanged()
    {
        var presets = new[]
        {
            AuditRules.AllRules, AuditRules.UnbrokenDrivingRules, AuditRules.DrivingRules,
            AuditRules.ShiftRules, AuditRules.WindowRules
        };

        foreach (var preset in presets)
        {
            await Assert.That(() => ((ICollection<AuditRule>)preset).Add(AuditRule.Window)).Throws<NotSupportedException>();
            await Assert.That(() => ((IList<AuditRule>)preset)[0] = AuditRule.Window).Throws<NotSupportedException>();
        }
    }

    [Test]
    public async Task AuditRangeQuery_KeepsItsOwnCopyOfTheRules()
    {
        var rules = new List<AuditRule> { AuditRule.Driving };
        var query = new AuditRangeQuery(DateTime.Parse("8/25/2023"), DateTime.Parse("8/26/2023"), OverDrivenDay(), rules);

        rules.Add(AuditRule.Window);

        await Assert.That(query.Rules).IsEquivalentTo(new[] { AuditRule.Driving });
    }

    [Test]
    public async Task AuditPointQuery_KeepsItsOwnCopyOfTheRules()
    {
        var rules = new List<AuditRule> { AuditRule.Driving };
        var query = new AuditPointQuery(DateTime.Parse("8/25/2023"), OverDrivenDay(), rules);

        rules.Add(AuditRule.Window);

        await Assert.That(query.Rules).IsEquivalentTo(new[] { AuditRule.Driving });
    }
}
