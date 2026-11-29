using MeddlingIdiot.HOS.TimelineNavigator.Moments;
using MeddlingIdiot.HOS.TimelineNavigator.Timelines;
using MeddlingIdiot.HOS.TimelineNavigator.Utilities;

namespace MeddlingIdiot.HOS.TimelineNavigator.UnitTests;

public class TimelineNavigatorLoggerTests
{
    private static void AddTwoDutyChanges(TimelineNavigator navigator)
    {
        navigator.Add(new DutyStatusChangeMoment(DateTime.Parse("01/27/2023 01:00:00"), DutyStatus.Driving));
        navigator.Add(new DutyStatusChangeMoment(DateTime.Parse("01/27/2023 08:00:00"), DutyStatus.OffDuty));
    }

    [Test]
    public async Task Enumerating_WritesToTheGivenLogger()
    {
        var logger = new InMemoryLogger();
        var sut = new TimelineNavigator(new StartOfDayTimelineOptions(stopAtStartOfDay: false), logger);
        AddTwoDutyChanges(sut);

        var moments = sut.ToList();

        await Assert.That(moments.Count).IsGreaterThan(0);
        await Assert.That(logger.GetResults()).Contains("GetEnumerator: ");
    }

    [Test]
    public async Task Enumerating_WithTheDefaultLogger_StillVisitsEveryMoment()
    {
        var withDefault = new TimelineNavigator(new StartOfDayTimelineOptions(stopAtStartOfDay: false));
        var withLogger = new TimelineNavigator(new StartOfDayTimelineOptions(stopAtStartOfDay: false), new InMemoryLogger());
        AddTwoDutyChanges(withDefault);
        AddTwoDutyChanges(withLogger);

        await Assert.That(withDefault.Count()).IsEqualTo(withLogger.Count());
    }

    [Test]
    public async Task Constructor_NullLogger_Throws()
    {
        await Assert.That(() => new TimelineNavigator(new StartOfDayTimelineOptions(), null!)).Throws<ArgumentNullException>();
    }
}
