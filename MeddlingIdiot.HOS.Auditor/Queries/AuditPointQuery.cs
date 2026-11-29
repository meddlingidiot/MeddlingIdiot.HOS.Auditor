using MeddlingIdiot.Dispatcher;
using MeddlingIdiot.HOS.TimelineNavigator;
using MeddlingIdiot.HOS.Violations;

namespace MeddlingIdiot.HOS.Queries
{
    public class AuditPointQuery : IRequest<ViolationResults>
    {
    public DateTime Timestamp { get; private set; }
    public ITimelineNavigator Navigator { get; private set; }
    public IReadOnlyList<AuditRule> Rules { get; private set; }
    public bool IncludeDebugInfo { get; private set; }
 
    public AuditPointQuery(DateTime timestamp,
        ITimelineNavigator navigator, IEnumerable<AuditRule>? rulesToAudit = null, bool includeDebugInfo = false)
    {
        if (navigator == null)
        {
            throw new ArgumentNullException(nameof(navigator));
        }

        Timestamp = timestamp;
        Navigator = navigator;
        Rules = AuditRules.Snapshot(rulesToAudit);
        IncludeDebugInfo = includeDebugInfo;
    }
    }}
