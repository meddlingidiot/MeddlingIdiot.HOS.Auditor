using MeddlingIdiot.HOS.Jurisdictions;
using MeddlingIdiot.HOS.OffDutyCheckers;
using MeddlingIdiot.HOS.Queries;
using MeddlingIdiot.HOS.RestTimelineBuilders;
using MeddlingIdiot.HOS.RuleLoop;
using MeddlingIdiot.HOS.Rules;
using MeddlingIdiot.HOS.Ruleset;
using MeddlingIdiot.HOS.TimelineNavigator;
using MeddlingIdiot.HOS.TimelineNavigator.Explorers;
using MeddlingIdiot.HOS.TimelineNavigator.Moments;
using MeddlingIdiot.HOS.TimelineNavigator.Utilities;
using MeddlingIdiot.HOS.Violations;

namespace MeddlingIdiot.HOS
{
    public class HosAuditor : IHosAuditor
    {
        private readonly IRuleDefinition _ruleDefinition;
        private readonly IJurisdictionRuleDefinitionProvider _jurisdictions;

        public HosAuditor(IRuleDefinition ruleDefinition)
            : this(ruleDefinition, JurisdictionRuleDefinitionProvider.Default)
        {
        }

        public HosAuditor(IRuleDefinition ruleDefinition, IJurisdictionRuleDefinitionProvider jurisdictions)
        {
            _ruleDefinition = ruleDefinition ?? throw new ArgumentNullException(nameof(ruleDefinition));
            _jurisdictions = jurisdictions ?? throw new ArgumentNullException(nameof(jurisdictions));
        }

        public Task<ViolationResults> AuditRangeAsync(AuditRangeQuery query, CancellationToken cancellationToken = default)
        {
            return RunAsTask(() => AuditRange(query, cancellationToken), cancellationToken);
        }

        public Task<ViolationResults> AuditPointAsync(AuditPointQuery query, CancellationToken cancellationToken = default)
        {
            return RunAsTask(() => AuditPoint(query, cancellationToken), cancellationToken);
        }

        //The audit is CPU-bound and runs on the calling thread; offloading it is the caller's choice.
        //This only gives it the Task contract: failures fault the task rather than throwing from the
        //call, and cancellation cancels it rather than returning the partial results.
        private static Task<ViolationResults> RunAsTask(Func<ViolationResults> audit, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled<ViolationResults>(cancellationToken);

            try
            {
                var results = audit();
                return cancellationToken.IsCancellationRequested
                    ? Task.FromCanceled<ViolationResults>(cancellationToken)
                    : Task.FromResult(results);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled<ViolationResults>(cancellationToken);
            }
            catch (Exception ex)
            {
                return Task.FromException<ViolationResults>(ex);
            }
        }

        public ViolationResults AuditRange(AuditRangeQuery query, CancellationToken cancellationToken = default)
        {
            //Calculate start and end of audit window
            query.Navigator.JumpTo(query.FinishTimestamp);
            var endOfAuditWindow = query.Navigator.FindRest(
                               _ruleDefinition.GlobalReset,
                                              TimelineDirection.Forward,
                                              PreferredEndOfRest.Ending,
                                              MoveTo.None);
            query.Navigator.JumpTo(query.StartTimestamp);
            var startOfAuditWindow = query.Navigator.FindRest(
                               _ruleDefinition.GlobalReset,
                                              TimelineDirection.Backward,
                                              PreferredEndOfRest.Beginning,
                                              MoveTo.NewLocation);

            return AuditNoLookBack(startOfAuditWindow, endOfAuditWindow, query.Navigator, query.Rules, query.IncludeDebugInfo, cancellationToken);
        }

        public ViolationResults AuditPoint(AuditPointQuery query, CancellationToken cancellationToken = default)
        {
            //Calculate start and end of audit window
            query.Navigator.JumpTo(query.Timestamp);
            var endOfAuditWindow = query.Navigator.FindRest(
                _ruleDefinition.GlobalReset,
                TimelineDirection.Forward,
                PreferredEndOfRest.Ending,
                MoveTo.None);
            var startOfAuditWindow = query.Navigator.FindRest(
                _ruleDefinition.GlobalReset,
                TimelineDirection.Backward,
                PreferredEndOfRest.Beginning,
                MoveTo.NewLocation);

            return AuditNoLookBack(startOfAuditWindow, endOfAuditWindow, query.Navigator, query.Rules, query.IncludeDebugInfo, cancellationToken);

        }

        private ViolationResults AuditNoLookBack(Moment startOfAuditWindow, Moment endOfAuditWindow, ITimelineNavigator navigator, IReadOnlyList<AuditRule> rulesToAudit, bool includeDebugInfo, CancellationToken cancellationToken = default)
        {
            ILogger logger = new NullLogger();
            if (includeDebugInfo)
            {
                logger = new InMemoryLogger();
            }

            //The jurisdiction timeline splits the audit window into ranges. Each distinct
            //jurisdiction audits the full window with its own rule definition (so hours
            //accumulate correctly across boundaries), but may only throw violations inside
            //the ranges where it was active - jurisdiction start/end are hard limits.
            var jurisdictionRanges = JurisdictionRanges.Build(navigator, startOfAuditWindow.Timestamp, endOfAuditWindow.Timestamp, _jurisdictions, logger);
            var foreignJurisdictionNames = jurisdictionRanges
                .Where(r => r.JurisdictionName != null)
                .Select(r => r.JurisdictionName!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var allViolations = new List<Violation>();
            var ranForeignAudit = false;
            foreach (var jurisdictionName in foreignJurisdictionNames)
            {
                var ruleDefinition = _jurisdictions.Create(jurisdictionName)!;
                navigator.ClearRestTimeline();
                var foreignViolations = RunAudit(ruleDefinition, startOfAuditWindow, endOfAuditWindow, navigator, rulesToAudit, logger, new List<DaySummary>(), cancellationToken);
                var ownedRanges = jurisdictionRanges
                    .Where(r => string.Equals(r.JurisdictionName, jurisdictionName, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                allViolations.AddRange(JurisdictionRanges.ClipViolations(foreignViolations, ownedRanges));
                ranForeignAudit = true;
            }

            //The default jurisdiction runs last so the navigator's rest timeline and the
            //day summaries in the results come from the default rule definition.
            if (ranForeignAudit)
                navigator.ClearRestTimeline();
            var daySummaries = new List<DaySummary>();
            var defaultViolations = RunAudit(_ruleDefinition, startOfAuditWindow, endOfAuditWindow, navigator, rulesToAudit, logger, daySummaries, cancellationToken);
            if (ranForeignAudit)
            {
                var defaultRanges = jurisdictionRanges.Where(r => r.JurisdictionName == null).ToList();
                allViolations.AddRange(JurisdictionRanges.ClipViolations(defaultViolations, defaultRanges));
            }
            else
            {
                allViolations.AddRange(defaultViolations);
            }

            allViolations.Sort((a, b) => a.StartTimestamp.CompareTo(b.StartTimestamp));

            startOfAuditWindow = DontAllowClearViolationsToStartAtBeginningOfTime(navigator, startOfAuditWindow);
            endOfAuditWindow = DontAllowClearViolationsToEndAtEndOfTime(navigator, endOfAuditWindow);
            var clearViolationRange =
                new ClearViolationRange(startOfAuditWindow.Timestamp, endOfAuditWindow.Timestamp);

            if (cancellationToken.IsCancellationRequested)
                return new ViolationResults([], clearViolationRange, logger.GetResults());

            return new ViolationResults(allViolations, clearViolationRange, logger.GetResults(), daySummaries, navigator.GetRestTimelineMoments());
        }


        private List<Violation> RunAudit(IRuleDefinition ruleDefinition, Moment startOfAuditWindow, Moment endOfAuditWindow, ITimelineNavigator navigator, IReadOnlyList<AuditRule> rulesToAudit, ILogger logger, List<DaySummary> daySummaries, CancellationToken cancellationToken = default)
        {
            var ruleSet = AuditRuleSet.Build(ruleDefinition, navigator, rulesToAudit, logger);

            var (restTimelineBuilder, restTimelinePairer) = CreateRestTimeline(ruleDefinition, navigator, logger);
            restTimelineBuilder.BuildTimeline(cancellationToken);
            restTimelinePairer.PairSleeperSplits(cancellationToken);

            var violationGateway = new ViolationGateway(logger);
            var sleeperSplitRuleLoop = new SleeperSplitRuleLoop(navigator, ruleSet.SleeperSplitRules, violationGateway, logger);
            sleeperSplitRuleLoop.MainLoop(startOfAuditWindow, endOfAuditWindow, cancellationToken);

            var dailyRuleLoop = new DailyRuleLoop(navigator, ruleSet.DailyRules, violationGateway, logger, daySummaries, ruleSet.SnapshotFactory);
            dailyRuleLoop.MainLoop(startOfAuditWindow, endOfAuditWindow, cancellationToken);

            //Order matters: the checkers share the navigator and the violation gateway.
            foreach (var checker in AuditCheckers.Create(ruleDefinition, navigator, violationGateway, logger))
                checker.MainLoop(startOfAuditWindow, endOfAuditWindow, cancellationToken);

            AddProjectedRestMomentsForFinalRestSegment(navigator, endOfAuditWindow, ruleDefinition);

            return violationGateway.GetViolations();
        }

        private static (IRestTimelineBuilder Builder, IRestTimelinePairer Pairer) CreateRestTimeline(IRuleDefinition ruleDefinition, ITimelineNavigator navigator, ILogger logger)
        {
            return ruleDefinition.UsesPrimarySplit
                ? (new RestTimelineBuilderUsaPrimary(logger, ruleDefinition, navigator), new RestTimelinePairerUsaPrimary(logger, ruleDefinition, navigator))
                : (new RestTimelineBuilderUsaBus(logger, ruleDefinition, navigator), new RestTimelinePairerUsaBus(logger, ruleDefinition, navigator));
        }

        private void AddProjectedRestMomentsForFinalRestSegment(ITimelineNavigator navigator, Moment endOfAuditWindow, IRuleDefinition ruleDefinition)
        {
            navigator.JumpTo(endOfAuditWindow.Timestamp);
            if (navigator.IsEndOfTime())
                navigator.Prior();
            if (navigator.IsBeginningOfTime() || !DutyStatuses.AllRestDutyStatuses.Contains(navigator.DutyStatus))
                return;

            var restStart = navigator.StartTimestamp;
            var driverIdNumber = navigator.DriverIdNumber;
            var truckNumber = navigator.TruckNumber;

            while (!navigator.IsBeginningOfTime())
            {
                navigator.Prior();
                if (!DutyStatuses.AllRestDutyStatuses.Contains(navigator.DutyStatus))
                    break;
                restStart = navigator.StartTimestamp;
                driverIdNumber = navigator.DriverIdNumber;
                truckNumber = navigator.TruckNumber;
            }

            var splitReachedAt = restStart.Add(ruleDefinition.MinSplitRest);
            navigator.Upsert(new RestMoment(splitReachedAt, splitReachedAt, TimeSpan.Zero, false, false, true, false, false, driverIdNumber, truckNumber));

            var primaryReachedAt = restStart.Add(ruleDefinition.MinPrimarySplitRest);
            navigator.Upsert(new RestMoment(primaryReachedAt, primaryReachedAt, TimeSpan.Zero, false, false, true, true, false, driverIdNumber, truckNumber));

            var fullRestReachedAt = restStart.Add(ruleDefinition.MinFullRest);
            navigator.Upsert(new RestMoment(fullRestReachedAt, fullRestReachedAt, TimeSpan.Zero, false, true, false, false, false, driverIdNumber, truckNumber));

            var globalResetReachedAt = restStart.Add(ruleDefinition.GlobalReset);
            navigator.Upsert(new RestMoment(globalResetReachedAt, globalResetReachedAt, TimeSpan.Zero, true, true, false, false, false, driverIdNumber, truckNumber));
        }

        private Moment DontAllowClearViolationsToEndAtEndOfTime(ITimelineNavigator navigator, Moment endOfAuditWindow)
        {
            if (endOfAuditWindow.Timestamp == DateTime.MaxValue)
            {
                navigator.JumpTo(DateTime.MaxValue);
                navigator.Prior();
                return navigator.IsBeginningOfTime() ? endOfAuditWindow : navigator.Start;
            }
            return endOfAuditWindow;
        }

        private Moment DontAllowClearViolationsToStartAtBeginningOfTime(ITimelineNavigator navigator, Moment startOfAuditWindow)
        {
            if (startOfAuditWindow.Timestamp == DateTime.MinValue)
            {
                navigator.JumpTo(DateTime.MinValue);
                navigator.Next();
                
                return navigator.IsEndOfTime() ? startOfAuditWindow : navigator.Start;
            }
            return startOfAuditWindow;
        }
    }
}
