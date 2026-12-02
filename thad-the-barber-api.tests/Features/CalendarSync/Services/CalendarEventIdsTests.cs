using ThadTheBarber.Api.Features.CalendarSync.Services;

namespace ThadTheBarber.Api.Tests.Features.CalendarSync.Services;

public sealed class CalendarEventIdsTests
{
    [Fact]
    public void ABookingAlwaysGetsTheSameIdWithinGoogleAllowedCharacters()
    {
        string id = CalendarEventIds.ForBooking("bk_test-0001ab");

        Assert.Equal(id, CalendarEventIds.ForBooking("bk_test-0001ab"));
        Assert.Matches("^[0-9a-v]{5,1024}$", id);
    }

    [Fact]
    public void DifferentBookingsGetDifferentIds() =>
        Assert.NotEqual(CalendarEventIds.ForBooking("bk_test-0001ab"), CalendarEventIds.ForBooking("bk_test-0002ab"));
}
