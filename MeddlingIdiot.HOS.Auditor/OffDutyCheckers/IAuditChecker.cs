using MeddlingIdiot.HOS.Ruleset;
using MeddlingIdiot.HOS.TimelineNavigator;
using MeddlingIdiot.HOS.TimelineNavigator.Moments;
using MeddlingIdiot.HOS.TimelineNavigator.Utilities;
using MeddlingIdiot.HOS.Violations;

namespace MeddlingIdiot.HOS.OffDutyCheckers
{
    /// <summary>
    /// A pass over the audit window that runs after the rule loops and reports its violations
    /// through the shared <see cref="IViolationGateway"/>.
    /// </summary>
    internal interface IAuditChecker
    {
        void MainLoop(Moment startOfAuditWindow, Moment endOfAuditWindow, CancellationToken cancellationToken = default);
    }

    internal static class AuditCheckers
    {
        /// <summary>
        /// The checkers a rule definition needs, in the order they must run. A checker is left out
        /// when the rule definition switches its rule off (its limits are zero).
        /// </summary>
        public static IEnumerable<IAuditChecker> Create(IRuleDefinition ruleDefinition, ITimelineNavigator navigator,
            IViolationGateway violationGateway, ILogger logger)
        {
            yield return new ShiftExtensionOveruseChecker.ShiftExtensionOveruseChecker(navigator, ruleDefinition, violationGateway, logger);

            if (ruleDefinition.MinDailyOffDuty > TimeSpan.Zero)
                yield return new DailyOffDutyChecker(navigator, ruleDefinition, violationGateway, logger);

            if (ruleDefinition.MinExtendedRest > TimeSpan.Zero)
                yield return new ExtendedRestChecker(navigator, ruleDefinition, violationGateway, logger);

            if (ruleDefinition.Cycle1WindowLimit > TimeSpan.Zero && ruleDefinition.Cycle2WindowLimit > TimeSpan.Zero)
                yield return new CycleFeasibilityChecker(navigator, ruleDefinition, violationGateway, logger);
        }
    }
}
