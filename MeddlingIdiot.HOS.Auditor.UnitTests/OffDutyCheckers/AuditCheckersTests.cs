using MeddlingIdiot.HOS.OffDutyCheckers;
using MeddlingIdiot.HOS.Ruleset;
using MeddlingIdiot.HOS.TimelineNavigator.Utilities;
using MeddlingIdiot.HOS.Violations;

namespace MeddlingIdiot.HOS.Auditor.UnitTests.OffDutyCheckers;

public class AuditCheckersTests
{
    private static List<Type> CheckerTypes(IRuleDefinition ruleDefinition)
    {
        var logger = new NullLogger();
        return AuditCheckers
            .Create(ruleDefinition, new TimelineNavigator.TimelineNavigator(new()), new ViolationGateway(logger), logger)
            .Select(c => c.GetType())
            .ToList();
    }

    [Test]
    public async Task Us60Hr_RunsOnlyTheShiftExtensionChecker()
    {
        await Assert.That(CheckerTypes(new Us60HrRuleDefinition())).IsEquivalentTo(new[]
        {
            typeof(HOS.ShiftExtensionOveruseChecker.ShiftExtensionOveruseChecker),
        });
    }

    [Test]
    public async Task CanadaCycle1_AddsTheDailyOffDutyAndExtendedRestCheckers()
    {
        await Assert.That(CheckerTypes(new CanadaCycle1RuleDefinition())).IsEquivalentTo(new[]
        {
            typeof(HOS.ShiftExtensionOveruseChecker.ShiftExtensionOveruseChecker),
            typeof(DailyOffDutyChecker),
            typeof(ExtendedRestChecker),
        });
    }

    [Test]
    public async Task CanadaAutoCycle_RunsAllFourInOrder()
    {
        var types = CheckerTypes(new CanadaAutoCycleRuleDefinition());

        await Assert.That(types.SequenceEqual(new[]
        {
            typeof(HOS.ShiftExtensionOveruseChecker.ShiftExtensionOveruseChecker),
            typeof(DailyOffDutyChecker),
            typeof(ExtendedRestChecker),
            typeof(CycleFeasibilityChecker),
        })).IsTrue();
    }
}
