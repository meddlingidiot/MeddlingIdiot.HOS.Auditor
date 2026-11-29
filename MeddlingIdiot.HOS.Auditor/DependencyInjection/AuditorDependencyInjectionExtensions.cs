using System.Diagnostics.CodeAnalysis;
using MeddlingIdiot.Dispatcher;
using MeddlingIdiot.HOS.Handlers;
using MeddlingIdiot.HOS.Queries;
using MeddlingIdiot.HOS.Ruleset;
using MeddlingIdiot.HOS.TimelineNavigator.DependencyInjection;
using MeddlingIdiot.HOS.TimelineNavigator.Utilities;
using MeddlingIdiot.HOS.Violations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace MeddlingIdiot.HOS.DependencyInjection
{
    [ExcludeFromCodeCoverage]
    public static class AuditorDependencyInjectionExtensions
    {
        /// <summary>
        /// Registers the auditor, the GPS-to-duty-status converter, the timeline navigator and the
        /// dispatcher handlers. The default jurisdiction is US 60-hour / 7-day unless an
        /// <see cref="IRuleDefinition"/> is already registered. Safe to call more than once.
        /// </summary>
        public static IServiceCollection AddAuditor(this IServiceCollection services)
        {
            ArgumentNullException.ThrowIfNull(services);

            services.TryAddSingleton<IRuleDefinition, Us60HrRuleDefinition>();
            services.TryAddSingleton<IJurisdictionRuleDefinitionProvider>(JurisdictionRuleDefinitionProvider.Default);
            services.TryAddSingleton<IHosAuditor, HosAuditor>();
            services.TryAddSingleton<IGpsStreamToDutyStatusTimeline>(sp =>
                new GpsStreamToDutyStatusTimeline(sp.GetRequiredService<ILogger>()));

            services.AddTimelineNavigator();

            if (services.All(d => d.ServiceType != typeof(IDispatcher)))
                services.AddDispatcher(typeof(AuditRangeQuery).Assembly);

            // The handlers are internal, and AddDispatcher's assembly scan only picks up public
            // classes, so they are registered by hand.
            services.TryAddTransient<IRequestHandler<AuditRangeQuery, ViolationResults>, AuditRangeHandler>();
            services.TryAddTransient<IRequestHandler<AuditPointQuery, ViolationResults>, AuditPointHandler>();

            return services;
        }

        /// <summary>Registers the auditor with <typeparamref name="TRuleDefinition"/> as the default jurisdiction.</summary>
        public static IServiceCollection AddAuditor<TRuleDefinition>(this IServiceCollection services)
            where TRuleDefinition : class, IRuleDefinition
        {
            ArgumentNullException.ThrowIfNull(services);

            services.Replace(ServiceDescriptor.Singleton<IRuleDefinition, TRuleDefinition>());
            return services.AddAuditor();
        }

        /// <summary>Registers the auditor with <paramref name="ruleDefinition"/> as the default jurisdiction.</summary>
        public static IServiceCollection AddAuditor(this IServiceCollection services, IRuleDefinition ruleDefinition)
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentNullException.ThrowIfNull(ruleDefinition);

            services.Replace(ServiceDescriptor.Singleton(ruleDefinition));
            return services.AddAuditor();
        }

        /// <summary>
        /// Registers the auditor with the named jurisdiction as the default, using the same names as
        /// <c>JurisdictionMoment.JurisdictionName</c> (for example "Us70Hr" or "CanadaCycle1").
        /// </summary>
        /// <exception cref="ArgumentException">The name is not a built-in jurisdiction.</exception>
        public static IServiceCollection AddAuditor(this IServiceCollection services, string jurisdictionName)
        {
            var ruleDefinition = JurisdictionRuleDefinitionFactory.Create(jurisdictionName)
                ?? throw new ArgumentException($"Unknown jurisdiction '{jurisdictionName}'.", nameof(jurisdictionName));

            return services.AddAuditor(ruleDefinition);
        }
    }
}
