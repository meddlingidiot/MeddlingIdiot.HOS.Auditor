using MeddlingIdiot.HOS.Ruleset;
using MeddlingIdiot.HOS.TimelineNavigator;
using MeddlingIdiot.HOS.TimelineNavigator.Utilities;
using MeddlingIdiot.HOS.Violations;

namespace MeddlingIdiot.HOS.Jurisdictions
{
    /// <summary>
    /// A stretch of the audit window governed by one jurisdiction. A null name is the
    /// auditor's default jurisdiction.
    /// </summary>
    internal sealed record JurisdictionRange(string? JurisdictionName, DateTime Start, DateTime End);

    /// <summary>
    /// Splits an audit window into jurisdiction ranges from the navigator's jurisdiction moments,
    /// and clips a jurisdiction's violations to the ranges it owns: start and end are hard limits.
    /// </summary>
    internal static class JurisdictionRanges
    {
        public static List<JurisdictionRange> Build(ITimelineNavigator navigator, DateTime windowStart, DateTime windowEnd, IJurisdictionRuleDefinitionProvider jurisdictions, ILogger logger)
        {
            var moments = navigator.GetJurisdictionMoments()
                .OrderBy(m => m.Timestamp)
                .ToList();

            var ranges = new List<JurisdictionRange>();
            string? currentName = null; //default jurisdiction until the first moment
            var currentStart = windowStart;

            foreach (var moment in moments)
            {
                if (moment.Timestamp >= windowEnd)
                    break;

                var effectiveName = ResolveJurisdictionName(moment.JurisdictionName, jurisdictions, logger);
                if (moment.Timestamp <= windowStart)
                {
                    //A change before the window only decides which jurisdiction is active at the start.
                    currentName = effectiveName;
                    continue;
                }

                if (!string.Equals(currentName, effectiveName, StringComparison.OrdinalIgnoreCase))
                {
                    if (moment.Timestamp > currentStart)
                        ranges.Add(new JurisdictionRange(currentName, currentStart, moment.Timestamp));
                    currentName = effectiveName;
                    currentStart = moment.Timestamp;
                }
            }

            if (windowEnd > currentStart)
                ranges.Add(new JurisdictionRange(currentName, currentStart, windowEnd));

            return ranges;
        }

        private static string? ResolveJurisdictionName(string? jurisdictionName, IJurisdictionRuleDefinitionProvider jurisdictions, ILogger logger)
        {
            if (jurisdictionName == null)
                return null;
            if (jurisdictions.Create(jurisdictionName) != null)
                return jurisdictionName;

            logger.Debug(LoggerCategories.Rule, $"Unknown jurisdiction '{jurisdictionName}' - falling back to the default jurisdiction");
            return null;
        }

        public static List<Violation> ClipViolations(List<Violation> violations, IEnumerable<JurisdictionRange> ranges)
        {
            var clipped = new List<Violation>();
            foreach (var violation in violations)
            {
                foreach (var range in ranges)
                {
                    var start = violation.StartTimestamp > range.Start ? violation.StartTimestamp : range.Start;
                    var end = violation.EndTimestamp < range.End ? violation.EndTimestamp : range.End;
                    if (end <= start)
                        continue;

                    if (start == violation.StartTimestamp && end == violation.EndTimestamp)
                    {
                        clipped.Add(violation);
                        continue;
                    }

                    var overLimitStart = violation.OverLimitStartTime > start ? violation.OverLimitStartTime : start;
                    var overLimitEnd = violation.OverLimitStartTime.Add(violation.OverLimitTotalSize);
                    if (overLimitEnd > end)
                        overLimitEnd = end;
                    var overLimitSize = overLimitEnd > overLimitStart ? overLimitEnd - overLimitStart : TimeSpan.Zero;

                    var size = end - start;
                    clipped.Add(new Violation(violation.DriverIdNumber, violation.TruckNumber,
                        overLimitStart, overLimitSize,
                        start, size,
                        violation.Limit, size, violation.Comment));
                }
            }

            return clipped;
        }
    }
}
