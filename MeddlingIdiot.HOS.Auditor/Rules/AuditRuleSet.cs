using MeddlingIdiot.HOS.Queries;
using MeddlingIdiot.HOS.Ruleset;
using MeddlingIdiot.HOS.TimelineNavigator;
using MeddlingIdiot.HOS.TimelineNavigator.Utilities;
using MeddlingIdiot.HOS.Violations;

namespace MeddlingIdiot.HOS.Rules
{
    /// <summary>
    /// The rules one audit runs for one rule definition: the shift rules driven by the
    /// sleeper-split loop, the daily (window) rules, and the source of day summaries.
    /// </summary>
    internal sealed class AuditRuleSet
    {
        public RuleList SleeperSplitRules { get; }
        public RuleList DailyRules { get; }

        /// <summary>Builds the day summary at each day boundary; null when the window rule is not audited.</summary>
        public Func<DaySummary?>? SnapshotFactory { get; }

        private AuditRuleSet(RuleList sleeperSplitRules, RuleList dailyRules, Func<DaySummary?>? snapshotFactory)
        {
            SleeperSplitRules = sleeperSplitRules;
            DailyRules = dailyRules;
            SnapshotFactory = snapshotFactory;
        }

        public static AuditRuleSet Build(IRuleDefinition ruleDefinition, ITimelineNavigator navigator, IReadOnlyList<AuditRule> rulesToAudit, ILogger logger)
        {
            var drivingDutyStatus = DutyStatuses.DrivingDutyStatus;
            var unbrokenDrivingRuleOptions = new UnbrokenRuleOptions(
                drivingDutyStatus,
                drivingDutyStatus,
                ruleDefinition.MaxUnbrokenDrivingLimit,
                ruleDefinition.AdverseConditionsLimitExtension,
                ruleDefinition.MinBreakSize,
                DutyStatuses.AllButDrivingDutyStatuses,
                $"Unbroken Driving {Violation.FormatHours(ruleDefinition.MaxUnbrokenDrivingLimit)} hour Limit", null, null,
                ThrowViolationsAt.DutyStatusChange);
            var drivingRuleOptions = new StandardRuleOptions(
                drivingDutyStatus,
                drivingDutyStatus,
                ruleDefinition.MinDrivingLimit,
                ruleDefinition.AdverseConditionsLimitExtension,
                $"Over {Violation.FormatHours(ruleDefinition.MinDrivingLimit)} hour Limit", null, null,
                ThrowViolationsAt.RestAccumulated);
            var shiftRuleOptions = new ShiftRuleOptions(
                DutyStatuses.AllNormalDutyStatuses,
                DutyStatuses.DrivingDutyStatus,
                DutyStatuses.WorkingDutyStatuses,
                ruleDefinition.MinShiftLimit,
                ruleDefinition.AdverseConditionsLimitExtension,
                ruleDefinition.ShiftExtensionSize,
                $"Over {Violation.FormatHours(ruleDefinition.MinShiftLimit)} hour Limit",
                () =>
                {
                    if (DutyStatuses.RestDutyStatuses.Contains(navigator.DutyStatus))
                        return !navigator.CurrentRestMoment.IsQualified;
                    return true;
                }, null,
                ThrowViolationsAt.RestAccumulated);
            var onDutyRuleOptions = new StandardRuleOptions(
                DutyStatuses.WorkingDutyStatuses,
                drivingDutyStatus,
                ruleDefinition.MinOnDutyLimit,
                ruleDefinition.AdverseConditionsLimitExtension,
                $"Over {Violation.FormatHours(ruleDefinition.MinOnDutyLimit)} hour Limit", null, null,
                ThrowViolationsAt.RestAccumulated);
            var windowRuleOptions = new WindowRuleOptions(
                    DutyStatuses.WorkingDutyStatuses,
                    DutyStatuses.DrivingDutyStatus,
                    ruleDefinition.NumberOfDaysInWindow,
                    ruleDefinition.MinWindowLimit,
                    TimeSpan.Zero,
                    $"Over {Violation.FormatHours(ruleDefinition.MinWindowLimit)} hour Limit", null, null,
                    //Auto-cycle rulesets keep the window rule for day summaries but report
                    //cycle violations through the CycleFeasibilityChecker instead.
                    ruleDefinition.WindowRuleThrowsViolations ? ThrowViolationsAt.EndOfDay : new List<ThrowViolations>());

            var unbrokenDrivingRule = new UnbrokenRule(navigator, unbrokenDrivingRuleOptions, logger);
            var drivingRule = new StandardRule(navigator, drivingRuleOptions, logger);
            var shiftRule = new ShiftRule(navigator, shiftRuleOptions, logger);
            var onDutyRule = new StandardRule(navigator, onDutyRuleOptions, logger);
            var windowRule = new WindowRule(navigator, new DailyRecap(navigator), windowRuleOptions, logger);
            var sleeperSplitRules = new RuleList();
            var dailyRules = new RuleList();
            if (rulesToAudit.Contains(AuditRule.UnbrokenDriving) && ruleDefinition.MaxUnbrokenDrivingLimit != TimeSpan.Zero)
                sleeperSplitRules.AddRule(unbrokenDrivingRule);
            if (rulesToAudit.Contains(AuditRule.Driving) && ruleDefinition.MinDrivingLimit != TimeSpan.Zero)
                sleeperSplitRules.AddRule(drivingRule);
            if (rulesToAudit.Contains(AuditRule.Shift) && ruleDefinition.MinShiftLimit != TimeSpan.Zero)
                sleeperSplitRules.AddRule(shiftRule);
            if (rulesToAudit.Contains(AuditRule.Shift) && ruleDefinition.MinOnDutyLimit != TimeSpan.Zero)
                sleeperSplitRules.AddRule(onDutyRule);
            if (rulesToAudit.Contains(AuditRule.Window))
                dailyRules.AddRule(windowRule);

            Func<DaySummary?>? snapshotFactory = rulesToAudit.Contains(AuditRule.Window)
                ? () => windowRule.CreateSnapshot()
                : null;

            return new AuditRuleSet(sleeperSplitRules, dailyRules, snapshotFactory);
        }
    }
}
