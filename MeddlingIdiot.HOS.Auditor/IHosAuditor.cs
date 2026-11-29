using MeddlingIdiot.HOS.Queries;
using MeddlingIdiot.HOS.Violations;

namespace MeddlingIdiot.HOS;

/// <summary>
/// Audits a driver's timeline for hours-of-service violations.
/// </summary>
/// <remarks>
/// An audit is CPU-bound and runs on the calling thread, including through the <c>Async</c>
/// methods, which complete before they return. From a UI thread, run it with <c>Task.Run</c>.
/// A cancelled audit returns empty violations from <see cref="AuditRange"/> and
/// <see cref="AuditPoint"/>, and a cancelled task from the <c>Async</c> methods.
/// </remarks>
public interface IHosAuditor
{
    Task<ViolationResults> AuditRangeAsync(AuditRangeQuery query, CancellationToken cancellationToken = default);
    Task<ViolationResults> AuditPointAsync(AuditPointQuery query, CancellationToken cancellationToken = default);
    ViolationResults AuditRange(AuditRangeQuery query, CancellationToken cancellationToken = default);
    ViolationResults AuditPoint(AuditPointQuery query, CancellationToken cancellationToken = default);
}