using MeddlingIdiot.Dispatcher;
using MeddlingIdiot.HOS.DependencyInjection;
using MeddlingIdiot.HOS.Queries;
using MeddlingIdiot.HOS.Ruleset;
using MeddlingIdiot.HOS.TimelineNavigator;
using MeddlingIdiot.HOS.TimelineNavigator.DependencyInjection;
using MeddlingIdiot.HOS.TimelineNavigator.Moments;
using MeddlingIdiot.HOS.TimelineNavigator.Timelines;
using MeddlingIdiot.HOS.TimelineNavigator.Utilities;
using Microsoft.Extensions.DependencyInjection;

namespace MeddlingIdiot.HOS.Auditor.UnitTests.DependencyInjection;

public class AuditorDependencyInjectionTests
{
    private static readonly ServiceProviderOptions Strict = new() { ValidateOnBuild = true, ValidateScopes = true };

    //12.5h of driving after a full rest: over the 11h driving limit under every US ruleset.
    private static TimelineNavigator.TimelineNavigator OverDrivenDay()
    {
        var navigator = new TimelineNavigator.TimelineNavigator(new());
        navigator.Add(new DutyStatusChangeMoment(DateTime.Parse("8/24/2023"), DutyStatus.OffDuty));
        navigator.Add(new DutyStatusChangeMoment(DateTime.Parse("8/25/2023 06:00:00"), DutyStatus.Driving));
        navigator.Add(new DutyStatusChangeMoment(DateTime.Parse("8/25/2023 18:30:00"), DutyStatus.OffDuty));
        return navigator;
    }

    [Test]
    public async Task Dispatcher_SendsAuditRangeQueryToTheAuditor()
    {
        using var provider = new ServiceCollection().AddAuditor().BuildServiceProvider(Strict);
        using var scope = provider.CreateScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IDispatcher>();

        var results = await dispatcher.Send(new AuditRangeQuery(
            DateTime.Parse("8/25/2023"), DateTime.Parse("8/26/2023"), OverDrivenDay()));

        await Assert.That(results.Violations.Any(v => v.Limit == TimeSpan.FromHours(11))).IsTrue();
    }

    [Test]
    public async Task Dispatcher_SendsAuditPointQueryToTheAuditor()
    {
        using var provider = new ServiceCollection().AddAuditor().BuildServiceProvider(Strict);
        using var scope = provider.CreateScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IDispatcher>();

        var results = await dispatcher.Send(new AuditPointQuery(DateTime.Parse("8/25/2023 12:00:00"), OverDrivenDay()));

        await Assert.That(results.Violations.Any(v => v.Limit == TimeSpan.FromHours(11))).IsTrue();
    }

    [Test]
    public async Task AddAuditor_DefaultsToUs60Hr()
    {
        using var provider = new ServiceCollection().AddAuditor().BuildServiceProvider(Strict);

        await Assert.That(provider.GetRequiredService<IRuleDefinition>()).IsTypeOf<Us60HrRuleDefinition>();
    }

    [Test]
    public async Task AddAuditor_KeepsARuleDefinitionRegisteredBeforeIt()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IRuleDefinition, Us70HrRuleDefinition>();
        using var provider = services.AddAuditor().BuildServiceProvider(Strict);

        await Assert.That(provider.GetRequiredService<IRuleDefinition>()).IsTypeOf<Us70HrRuleDefinition>();
    }

    [Test]
    public async Task AddAuditorGeneric_ReplacesTheDefaultEvenWhenCalledAfterAddAuditor()
    {
        using var provider = new ServiceCollection()
            .AddAuditor()
            .AddAuditor<UsBus70HrRuleDefinition>()
            .BuildServiceProvider(Strict);

        await Assert.That(provider.GetRequiredService<IRuleDefinition>()).IsTypeOf<UsBus70HrRuleDefinition>();
        await Assert.That(provider.GetServices<IRuleDefinition>().Count()).IsEqualTo(1);
    }

    [Test]
    public async Task AddAuditorInstance_UsesThatInstance()
    {
        var ruleDefinition = new TexasIntrastate70HrRuleDefinition();
        using var provider = new ServiceCollection().AddAuditor(ruleDefinition).BuildServiceProvider(Strict);

        await Assert.That(provider.GetRequiredService<IRuleDefinition>()).IsSameReferenceAs(ruleDefinition);
    }

    [Test]
    public async Task AddAuditorByName_ResolvesTheJurisdiction()
    {
        using var provider = new ServiceCollection().AddAuditor("canadacycle1").BuildServiceProvider(Strict);

        await Assert.That(provider.GetRequiredService<IRuleDefinition>()).IsTypeOf<CanadaCycle1RuleDefinition>();
    }

    [Test]
    public async Task AddAuditorByName_ThrowsForAnUnknownJurisdiction()
    {
        await Assert.That(() => new ServiceCollection().AddAuditor("Narnia")).Throws<ArgumentException>();
    }

    [Test]
    public async Task AddAuditor_TwiceRegistersEachServiceOnce()
    {
        var services = new ServiceCollection().AddAuditor().AddAuditor();

        await Assert.That(services.Count(d => d.ServiceType == typeof(IDispatcher))).IsEqualTo(1);
        await Assert.That(services.Count(d => d.ServiceType == typeof(IHosAuditor))).IsEqualTo(1);
        await Assert.That(services.Count(d => d.ServiceType == typeof(ITimelineNavigator))).IsEqualTo(1);
        await Assert.That(services.Count(d =>
            d.ServiceType == typeof(IRequestHandler<AuditRangeQuery, Violations.ViolationResults>))).IsEqualTo(1);
    }

    [Test]
    public async Task AddAuditor_DoesNotRegisterASecondDispatcher()
    {
        var services = new ServiceCollection();
        services.AddDispatcher(typeof(AuditorDependencyInjectionTests).Assembly);
        services.AddAuditor();

        await Assert.That(services.Count(d => d.ServiceType == typeof(IDispatcher))).IsEqualTo(1);
    }

    [Test]
    public async Task AddAuditor_RegistersAFreshNavigatorPerResolve()
    {
        using var provider = new ServiceCollection().AddAuditor().BuildServiceProvider(Strict);

        var first = provider.GetRequiredService<ITimelineNavigator>();
        var second = provider.GetRequiredService<ITimelineNavigator>();

        await Assert.That(first).IsNotSameReferenceAs(second);
    }

    [Test]
    public async Task AddAuditor_GpsConverterUsesTheNullLoggerByDefault()
    {
        using var provider = new ServiceCollection().AddAuditor().BuildServiceProvider(Strict);

        await Assert.That(provider.GetRequiredService<ILogger>()).IsTypeOf<NullLogger>();
        await Assert.That(provider.GetRequiredService<IGpsStreamToDutyStatusTimeline>()).IsTypeOf<GpsStreamToDutyStatusTimeline>();
    }

    [Test]
    public async Task AddAuditor_NavigatorWritesToTheRegisteredLogger()
    {
        var logger = new InMemoryLogger();
        var services = new ServiceCollection();
        services.AddSingleton<ILogger>(logger);
        using var provider = services.AddAuditor().BuildServiceProvider(Strict);
        var navigator = provider.GetRequiredService<ITimelineNavigator>();
        navigator.Add(new DutyStatusChangeMoment(DateTime.Parse("8/25/2023 06:00:00"), DutyStatus.Driving));

        _ = navigator.ToList();

        await Assert.That(logger.GetResults()).Contains("GetEnumerator: ");
    }

    [Test]
    public async Task AddTimelineNavigator_UsesTheGivenStartOfDayOptions()
    {
        var options = new StartOfDayTimelineOptions(DateTime.Parse("1/1/0001 04:00:00"), daysToLoadBeforeEarliestTimestamp: 20);
        using var provider = new ServiceCollection()
            .AddTimelineNavigator(options)
            .AddAuditor()
            .BuildServiceProvider(Strict);

        await Assert.That(provider.GetRequiredService<StartOfDayTimelineOptions>()).IsSameReferenceAs(options);
    }

    [Test]
    public async Task HosAuditor_AsksTheRegisteredJurisdictionProvider()
    {
        var jurisdictions = new RecordingJurisdictionProvider();
        var services = new ServiceCollection();
        services.AddSingleton<IJurisdictionRuleDefinitionProvider>(jurisdictions);
        using var provider = services.AddAuditor().BuildServiceProvider(Strict);
        var navigator = OverDrivenDay();
        navigator.Add(new JurisdictionMoment(DateTime.Parse("8/25/2023 12:00:00"), "Narnia"));

        provider.GetRequiredService<IHosAuditor>().AuditRange(new AuditRangeQuery(
            DateTime.Parse("8/25/2023"), DateTime.Parse("8/26/2023"), navigator));

        await Assert.That(jurisdictions.Asked).Contains("Narnia");
    }

    private sealed class RecordingJurisdictionProvider : IJurisdictionRuleDefinitionProvider
    {
        public List<string?> Asked { get; } = new();

        public IRuleDefinition? Create(string? jurisdictionName)
        {
            Asked.Add(jurisdictionName);
            return null;
        }
    }
}
