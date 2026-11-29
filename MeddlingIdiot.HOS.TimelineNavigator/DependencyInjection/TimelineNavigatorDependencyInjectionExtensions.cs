using System.Diagnostics.CodeAnalysis;
using MeddlingIdiot.HOS.TimelineNavigator.Timelines;
using MeddlingIdiot.HOS.TimelineNavigator.Utilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace MeddlingIdiot.HOS.TimelineNavigator.DependencyInjection
{
    [ExcludeFromCodeCoverage]
    public static class TimelineNavigatorDependencyInjectionExtensions
    {
        /// <summary>
        /// Registers <see cref="ITimelineNavigator"/> as transient (each navigator holds one driver's
        /// timeline, so it is never shared) and a <see cref="NullLogger"/> as the default
        /// <see cref="ILogger"/>. Safe to call more than once: existing registrations are kept.
        /// </summary>
        public static IServiceCollection AddTimelineNavigator(
            this IServiceCollection services)
        {
            services.TryAddSingleton(new StartOfDayTimelineOptions());
            services.TryAddTransient<ILogger, NullLogger>();
            services.TryAddTransient<ITimelineNavigator>(sp =>
                new TimelineNavigator(sp.GetRequiredService<StartOfDayTimelineOptions>(), sp.GetRequiredService<ILogger>()));

            return services;
        }

        /// <summary>
        /// Registers the navigator with the given start-of-day options, replacing any options
        /// registered before.
        /// </summary>
        public static IServiceCollection AddTimelineNavigator(
            this IServiceCollection services,
            StartOfDayTimelineOptions startOfDayTimelineOptions)
        {
            ArgumentNullException.ThrowIfNull(startOfDayTimelineOptions);

            services.Replace(ServiceDescriptor.Singleton(startOfDayTimelineOptions));
            return services.AddTimelineNavigator();
        }
    }
}
