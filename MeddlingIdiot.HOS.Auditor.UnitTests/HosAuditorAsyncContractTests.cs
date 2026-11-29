using System.Reflection;
using MeddlingIdiot.HOS.Queries;
using MeddlingIdiot.HOS.Ruleset;
using MeddlingIdiot.HOS.TimelineNavigator;
using MeddlingIdiot.HOS.TimelineNavigator.Moments;

namespace MeddlingIdiot.HOS.Auditor.UnitTests;

public class HosAuditorAsyncContractTests
{
    private static TimelineNavigator.TimelineNavigator OverDrivenDay()
    {
        var navigator = new TimelineNavigator.TimelineNavigator(new());
        navigator.Add(new DutyStatusChangeMoment(DateTime.Parse("8/24/2023"), DutyStatus.OffDuty));
        navigator.Add(new DutyStatusChangeMoment(DateTime.Parse("8/25/2023 06:00:00"), DutyStatus.Driving));
        navigator.Add(new DutyStatusChangeMoment(DateTime.Parse("8/25/2023 18:30:00"), DutyStatus.OffDuty));
        return navigator;
    }

    private static AuditRangeQuery RangeQuery() =>
        new(DateTime.Parse("8/25/2023"), DateTime.Parse("8/26/2023"), OverDrivenDay());

    private static AuditPointQuery PointQuery() =>
        new(DateTime.Parse("8/25/2023 12:00:00"), OverDrivenDay());

    [Test]
    public async Task AuditRangeAsync_CompletesOnTheCallingThread()
    {
        IHosAuditor sut = new HosAuditor(new Us60HrRuleDefinition());

        var task = sut.AuditRangeAsync(RangeQuery());

        await Assert.That(task.IsCompletedSuccessfully).IsTrue();
        await Assert.That((await task).Violations.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task AuditRangeAsync_AlreadyCancelled_ReturnsACancelledTask()
    {
        IHosAuditor sut = new HosAuditor(new Us60HrRuleDefinition());

        var task = sut.AuditRangeAsync(RangeQuery(), new CancellationToken(canceled: true));

        await Assert.That(task.IsCanceled).IsTrue();
        await Assert.That(async () => await task).Throws<OperationCanceledException>();
    }

    [Test]
    public async Task AuditPointAsync_AlreadyCancelled_ReturnsACancelledTask()
    {
        IHosAuditor sut = new HosAuditor(new Us60HrRuleDefinition());

        var task = sut.AuditPointAsync(PointQuery(), new CancellationToken(canceled: true));

        await Assert.That(task.IsCanceled).IsTrue();
    }

    [Test]
    public async Task AuditRange_AlreadyCancelled_StillReturnsEmptyResults()
    {
        IHosAuditor sut = new HosAuditor(new Us60HrRuleDefinition());

        var results = sut.AuditRange(RangeQuery(), new CancellationToken(canceled: true));

        await Assert.That(results.Violations).IsEmpty();
    }

    [Test]
    public async Task AuditRangeAsync_Failure_FaultsTheTaskInsteadOfThrowing()
    {
        IHosAuditor sut = new HosAuditor(ThrowingRuleDefinition.Create());

        var task = sut.AuditRangeAsync(RangeQuery());

        await Assert.That(task.IsFaulted).IsTrue();
        await Assert.That(async () => await task).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task AuditPointAsync_Failure_FaultsTheTaskInsteadOfThrowing()
    {
        IHosAuditor sut = new HosAuditor(ThrowingRuleDefinition.Create());

        var task = sut.AuditPointAsync(PointQuery());

        await Assert.That(task.IsFaulted).IsTrue();
    }

    public class ThrowingRuleDefinition : DispatchProxy
    {
        public static IRuleDefinition Create() => Create<IRuleDefinition, ThrowingRuleDefinition>();

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            throw new InvalidOperationException($"{targetMethod?.Name} was read");
    }
}
