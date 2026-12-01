using Microsoft.Extensions.Time.Testing;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Tests.TestSupport;
using ThadTheBarber.Api.Tests.TestSupport.Fakes;

namespace ThadTheBarber.Api.Tests.Features.TextMessages.Services;

public sealed class ReminderWorkerTests
{
    private const string Phone = "+15550100164";

    // The shop is on New York time: 14:30 UTC is 09:30, 90 minutes before the booking.
    private static readonly DateTimeOffset inTheMorning = new(2026, 11, 19, 14, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset atNight = new(2026, 11, 19, 3, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset atWindowStart = new(2026, 11, 19, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset aMinuteBeforeWindowStart = atWindowStart - TimeSpan.FromMinutes(1);
    private static readonly DateTimeOffset bookingStart = new(2026, 11, 19, 16, 0, 0, TimeSpan.Zero);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task InsideTheWindowItSendsWhatIsDue()
    {
        TextHarness texts = await HarnessWithJobAsync(inTheMorning);

        bool didRun = await texts.Worker.RunIfDueAsync(Cancellation);

        Assert.True(didRun);
        Assert.Single(texts.Twilio.Sent);
    }

    [Fact]
    public async Task ItRunsAtEveryCheckInsideTheWindowButSendsEachReminderOnce()
    {
        TextHarness texts = await HarnessWithJobAsync(inTheMorning);
        await texts.Worker.RunIfDueAsync(Cancellation);
        texts.Time.Advance(TimeSpan.FromMinutes(5));

        bool didRun = await texts.Worker.RunIfDueAsync(Cancellation);

        Assert.True(didRun);
        Assert.Single(texts.Twilio.Sent);
    }

    [Fact]
    public async Task OutsideTheWindowItTouchesNothing()
    {
        TextHarness texts = await HarnessWithJobAsync(atNight);
        int callsBefore = texts.Storage.Calls;

        bool didRun = await texts.Worker.RunIfDueAsync(Cancellation);

        Assert.False(didRun);
        Assert.Equal(callsBefore, texts.Storage.Calls);
        Assert.Empty(texts.Twilio.Sent);
    }

    [Fact]
    public async Task TheWindowOpensAtItsStartHour()
    {
        TextHarness texts = await HarnessWithJobAsync(atWindowStart);

        bool didRun = await texts.Worker.RunIfDueAsync(Cancellation);

        Assert.True(didRun);
    }

    [Fact]
    public async Task ARunTheMinuteBeforeTheWindowOpensTouchesNothing()
    {
        TextHarness texts = await HarnessWithJobAsync(aMinuteBeforeWindowStart);

        bool didRun = await texts.Worker.RunIfDueAsync(Cancellation);

        Assert.False(didRun);
    }

    [Theory]
    [InlineData(12, 0, true)]
    [InlineData(11, 59, false)]
    [InlineData(20, 59, true)]
    [InlineData(21, 0, false)]
    public async Task OnADayWithHoursTheWindowRunsFromTheLeadBeforeOpeningToTheMinimumNoticeBeforeClosing(int utcHour, int minute, bool isRun)
    {
        // Open 09:00 to 16:30 New York time (14:00 to 21:30 UTC), so the window is 07:00 to 16:00 (12:00 to 21:00 UTC).
        TextHarness texts = await HarnessWithJobAsync(
            new DateTimeOffset(2026, 11, 19, utcHour, minute, 0, TimeSpan.Zero),
            [new OpeningPeriod(DayOfWeek.Thursday, new TimeOnly(9, 0), new TimeOnly(16, 30))]
        );

        bool didRun = await texts.Worker.RunIfDueAsync(Cancellation);

        Assert.Equal(isRun, didRun);
    }

    [Fact]
    public async Task AShiftBreakInTheMiddleOfTheDayDoesNotCloseTheWindow()
    {
        TextHarness texts = await HarnessWithJobAsync(
            new DateTimeOffset(2026, 11, 19, 17, 30, 0, TimeSpan.Zero),
            [
                new OpeningPeriod(DayOfWeek.Thursday, new TimeOnly(9, 0), new TimeOnly(12, 0)),
                new OpeningPeriod(DayOfWeek.Thursday, new TimeOnly(13, 0), new TimeOnly(17, 0)),
            ]
        );

        bool didRun = await texts.Worker.RunIfDueAsync(Cancellation);

        Assert.True(didRun);
    }

    [Fact]
    public async Task ADayWithHoursIgnoresTheDefaultWindow()
    {
        // The default window would be open at 08:00, but this shop opens at noon, so the window starts at 10:00.
        TextHarness texts = await HarnessWithJobAsync(
            new DateTimeOffset(2026, 11, 19, 13, 0, 0, TimeSpan.Zero),
            [new OpeningPeriod(DayOfWeek.Thursday, new TimeOnly(12, 0), new TimeOnly(14, 0))]
        );

        bool didRun = await texts.Worker.RunIfDueAsync(Cancellation);

        Assert.False(didRun);
    }

    [Fact]
    public async Task AShopClosedForTheDayStillRunsInTheDefaultWindow()
    {
        TextHarness texts = await HarnessWithJobAsync(
            inTheMorning,
            [new OpeningPeriod(DayOfWeek.Friday, new TimeOnly(9, 0), new TimeOnly(17, 0))]
        );

        bool didRun = await texts.Worker.RunIfDueAsync(Cancellation);

        Assert.True(didRun);
    }

    [Fact]
    public async Task ACloseAtMidnightKeepsTheWindowOpenToTheEndOfTheDay()
    {
        TextHarness texts = await HarnessWithJobAsync(
            new DateTimeOffset(2026, 11, 20, 4, 0, 0, TimeSpan.Zero),
            [new OpeningPeriod(DayOfWeek.Thursday, new TimeOnly(18, 0), TimeOnly.MinValue)]
        );

        bool didRun = await texts.Worker.RunIfDueAsync(Cancellation);

        Assert.True(didRun);
    }

    [Fact]
    public async Task TheWindowEndsAtItsEndHour()
    {
        TextHarness texts = await HarnessWithJobAsync(new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.Zero));

        bool didRun = await texts.Worker.RunIfDueAsync(Cancellation);

        Assert.False(didRun);
    }

    [Fact]
    public async Task WhileTextsAreOffItDoesNothingAtAll()
    {
        TextHarness texts = TextHarness.Disabled(time: new FakeTimeProvider(inTheMorning));

        bool didRun = await texts.Worker.RunIfDueAsync(Cancellation);

        Assert.False(didRun);
        Assert.Equal(0, texts.Storage.Calls);
    }

    [Fact]
    public async Task AFailedRunIsSwallowedSoTheWorkerKeepsGoing()
    {
        TextHarness texts = await HarnessWithJobAsync(inTheMorning);
        texts.Storage.Failure = new InvalidOperationException("storage is down");

        bool didRun = await texts.Worker.RunIfDueAsync(Cancellation);

        Assert.False(didRun);
    }

    [Fact]
    public async Task AFailedRunIsTriedAgainAtTheNextCheck()
    {
        TextHarness texts = await HarnessWithJobAsync(inTheMorning);
        texts.Storage.Failure = new InvalidOperationException("storage is down");
        await texts.Worker.RunIfDueAsync(Cancellation);
        texts.Storage.Failure = null;

        bool didRun = await texts.Worker.RunIfDueAsync(Cancellation);

        Assert.True(didRun);
    }

    private static async Task<TextHarness> HarnessWithJobAsync(DateTimeOffset now, List<OpeningPeriod>? hours = null)
    {
        FakeSquareService square = new();
        if (hours is not null)
        {
            square = new FakeSquareService
            {
                ShopDetails = square.ShopDetails with { Hours = hours },
            };
        }

        TextHarness texts = TextHarness.Create(square, time: new FakeTimeProvider(now - TimeSpan.FromDays(3)));
        Appointment booking = new("BOOKING1", 1, AppointmentStatus.Accepted, bookingStart);
        texts.HasSquareBooking(booking);
        await texts.Reminders.ScheduleAsync(booking, Phone, Cancellation);
        texts.Time.SetUtcNow(now);
        return texts;
    }
}
