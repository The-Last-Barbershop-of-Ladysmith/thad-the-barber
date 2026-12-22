using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using ThadTheBarber.Api.Features.TextMessages.Services;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Tests.TestSupport;
using ThadTheBarber.Api.Tests.TestSupport.Fakes;

namespace ThadTheBarber.Api.Tests.Features.TextMessages.Services;

public sealed class BookingTextServiceTests
{
    private const string Phone = "+15550100163";

    private static readonly DateTimeOffset now = new(2026, 11, 18, 15, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset squareTextsFrom = new(2026, 11, 17, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset bookingStart = new(2026, 11, 20, 20, 0, 0, TimeSpan.Zero);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ABookingTextsItsConfirmationWithTheUniqueManageLinkNotSquaresUrl()
    {
        TextHarness texts = Harness();

        await texts.Bookings.AfterBookedAsync(Booking(bookingStart), Phone, Cancellation);

        FakeTwilioMessageService.SentText text = Assert.Single(texts.Twilio.Sent);
        Assert.Equal(Phone, text.Phone);
        Assert.StartsWith("O'Neil & Søn Barbershop: you're booked for Fri, Nov 20 at 3:00 PM.", text.Body, StringComparison.Ordinal);
        Assert.Contains($"{TextHarness.SiteUrl}/book/manage/BOOKING1#t={ManageTokens.Signer.Sign("BOOKING1")}", text.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("square", text.Body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ABookingFarEnoughAheadAlsoGetsItsReminderJob()
    {
        TextHarness texts = Harness();

        await texts.Bookings.AfterBookedAsync(Booking(bookingStart), Phone, Cancellation);

        Assert.Contains("reminders/2026-11-20/BOOKING1.json", texts.Storage.ContentFiles.Keys);
    }

    [Fact]
    public async Task ABookingMadeWithinTheLeadOfItsStartGetsTheConfirmationAndNoReminder()
    {
        TextHarness texts = Harness();

        await texts.Bookings.AfterBookedAsync(Booking(now + TimeSpan.FromHours(1)), Phone, Cancellation);

        Assert.Single(texts.Twilio.Sent);
        Assert.Equal("skipped", JsonDocument.Parse(texts.Storage.ContentFiles["reminders/2026-11-18/BOOKING1.json"]).RootElement.GetProperty("state").GetString());
    }

    [Fact]
    public async Task TheSameBookingConfirmedAgainIsNotTextedTwice()
    {
        TextHarness texts = Harness();

        await texts.Bookings.AfterBookedAsync(Booking(bookingStart), Phone, Cancellation);
        await texts.Bookings.AfterBookedAsync(Booking(bookingStart), Phone, Cancellation);

        Assert.Single(texts.Twilio.Sent);
    }

    [Fact]
    public async Task WhileTextsAreOffABookingChangesNothing()
    {
        TextHarness texts = TextHarness.Disabled(time: new FakeTimeProvider(now));

        await texts.Bookings.AfterBookedAsync(Booking(bookingStart), Phone, Cancellation);

        Assert.Empty(texts.Twilio.Sent);
        Assert.Empty(texts.Storage.ContentFiles);
        Assert.Equal(0, texts.Storage.Calls);
    }

    [Fact]
    public async Task AFailureNeverEscapesBecauseTheBookingIsAlreadyMade()
    {
        TextHarness texts = Harness();
        texts.Storage.Failure = new InvalidOperationException("storage is down");

        await texts.Bookings.AfterBookedAsync(Booking(bookingStart), Phone, Cancellation);
        await texts.Bookings.AfterCancelledAsync(Booking(bookingStart), Cancellation);
        await texts.Bookings.AfterRescheduledAsync(Booking(bookingStart), Booking(bookingStart.AddDays(1)), Cancellation);

        Assert.Empty(texts.Twilio.Sent);
    }

    [Fact]
    public async Task CancellingTheBookingRemovesItsReminder()
    {
        TextHarness texts = Harness();
        await texts.Bookings.AfterBookedAsync(Booking(bookingStart), Phone, Cancellation);

        await texts.Bookings.AfterCancelledAsync(Booking(bookingStart), Cancellation);

        Assert.DoesNotContain(texts.Storage.ContentFiles.Keys, name => name.StartsWith("reminders/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ReschedulingMovesTheReminderToTheNewDayWithTheSamePhone()
    {
        TextHarness texts = Harness();
        await texts.Bookings.AfterBookedAsync(Booking(bookingStart), Phone, Cancellation);

        await texts.Bookings.AfterRescheduledAsync(Booking(bookingStart), Booking(bookingStart.AddDays(2)), Cancellation);

        Assert.DoesNotContain("reminders/2026-11-20/BOOKING1.json", texts.Storage.ContentFiles.Keys);
        Assert.Contains(Phone, texts.Storage.ContentFiles["reminders/2026-11-22/BOOKING1.json"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReschedulingABookingMadeWithinTheLeadOfItsStartGivesItAReminderForTheNewTime()
    {
        TextHarness texts = Harness();
        await texts.Bookings.AfterBookedAsync(Booking(now + TimeSpan.FromHours(1)), Phone, Cancellation);

        await texts.Bookings.AfterRescheduledAsync(Booking(now + TimeSpan.FromHours(1)), Booking(bookingStart), Cancellation);

        Assert.DoesNotContain("reminders/2026-11-18/BOOKING1.json", texts.Storage.ContentFiles.Keys);
        Assert.Equal("pending", JsonDocument.Parse(texts.Storage.ContentFiles["reminders/2026-11-20/BOOKING1.json"]).RootElement.GetProperty("state").GetString());
    }

    [Fact]
    public async Task ReschedulingABookingWhoseCustomerDidNotAskForTextsStaysWithoutAnyJob()
    {
        TextHarness texts = Harness();

        await texts.Bookings.AfterRescheduledAsync(Booking(now + TimeSpan.FromHours(1)), Booking(bookingStart), Cancellation);

        Assert.DoesNotContain(texts.Storage.ContentFiles.Keys, name => name.StartsWith("reminders/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ABookingMadeOnSquareAfterTheCutoffGetsTheConfirmationWithOurManageLinkAndAReminderJob()
    {
        TextHarness texts = SquareSiteHarness(SquareBooking());

        await texts.Bookings.AfterSquareNotificationAsync("BOOKING1", Cancellation);

        FakeTwilioMessageService.SentText text = Assert.Single(texts.Twilio.Sent);
        Assert.Equal(Phone, text.Phone);
        Assert.Contains($"{TextHarness.SiteUrl}/book/manage/BOOKING1#t={ManageTokens.Signer.Sign("BOOKING1")}", text.Body, StringComparison.Ordinal);
        Assert.Contains("reminders/2026-11-20/BOOKING1.json", texts.Storage.ContentFiles.Keys);
    }

    [Fact]
    public async Task ATimeOffIsNeverTexted()
    {
        TextHarness texts = SquareSiteHarness(SquareBooking() with { IsTimeOff = true });

        await texts.Bookings.AfterSquareNotificationAsync("BOOKING1", Cancellation);

        Assert.Empty(texts.Twilio.Sent);
        Assert.Empty(texts.Storage.ContentFiles);
    }

    [Fact]
    public async Task ABookingMadeOnThisSiteIsLeftToTheBookingEndpoint()
    {
        TextHarness texts = SquareSiteHarness(SquareBooking() with { IsMadeOnThisSite = true });

        await texts.Bookings.AfterSquareNotificationAsync("BOOKING1", Cancellation);

        Assert.Empty(texts.Twilio.Sent);
        Assert.Empty(texts.Storage.ContentFiles);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    public async Task OnlyABookingMadeAtOrAfterTheCutoffIsTexted(int minutesFromCutoff, int expectedTexts)
    {
        TextHarness texts = SquareSiteHarness(SquareBooking() with { CreatedAt = squareTextsFrom.AddMinutes(minutesFromCutoff) });

        await texts.Bookings.AfterSquareNotificationAsync("BOOKING1", Cancellation);

        Assert.Equal(expectedTexts, texts.Twilio.Sent.Count);
    }

    [Theory]
    [InlineData(AppointmentStatus.Declined)]
    [InlineData(AppointmentStatus.NoShow)]
    [InlineData(AppointmentStatus.CancelledBySeller)]
    public async Task ASquareBookingThatNoLongerHoldsItsTimeIsNotTexted(AppointmentStatus status)
    {
        TextHarness texts = SquareSiteHarness(SquareBooking() with { Status = status });

        await texts.Bookings.AfterSquareNotificationAsync("BOOKING1", Cancellation);

        Assert.Empty(texts.Twilio.Sent);
    }

    [Fact]
    public async Task APendingSquareBookingIsTexted()
    {
        TextHarness texts = SquareSiteHarness(SquareBooking() with { Status = AppointmentStatus.Pending });

        await texts.Bookings.AfterSquareNotificationAsync("BOOKING1", Cancellation);

        Assert.Single(texts.Twilio.Sent);
    }

    [Fact]
    public async Task APhoneThatIsNotAUsNumberIsNotTexted()
    {
        TextHarness texts = SquareSiteHarness(SquareBooking(), customerPhone: "12345");

        await texts.Bookings.AfterSquareNotificationAsync("BOOKING1", Cancellation);

        Assert.Empty(texts.Twilio.Sent);
    }

    [Fact]
    public async Task WhileTextsAreOffASquareBookingIsNotTexted()
    {
        TextHarness texts = TextHarness.Disabled(time: new FakeTimeProvider(now));
        texts.Settings.SquareSiteTextsFrom = squareTextsFrom;
        texts.Square.Customers.Add(new SquareCustomer("CUSTOMER1", "Kit Hollander", Phone));
        texts.HasSquareBooking(SquareBooking());

        await texts.Bookings.AfterSquareNotificationAsync("BOOKING1", Cancellation);

        Assert.Empty(texts.Twilio.Sent);
        Assert.Empty(texts.Storage.ContentFiles);
    }

    [Fact]
    public async Task ABookingWithoutACreationTimeIsNotTexted()
    {
        TextHarness texts = SquareSiteHarness(SquareBooking() with { CreatedAt = null });

        await texts.Bookings.AfterSquareNotificationAsync("BOOKING1", Cancellation);

        Assert.Empty(texts.Twilio.Sent);
    }

    [Fact]
    public async Task WithNoCutoffSetNoSquareBookingIsTexted()
    {
        TextHarness texts = SquareSiteHarness(SquareBooking());
        texts.Settings.SquareSiteTextsFrom = null;

        await texts.Bookings.AfterSquareNotificationAsync("BOOKING1", Cancellation);

        Assert.Empty(texts.Twilio.Sent);
        Assert.Equal(0, texts.Square.CustomerListings);
    }

    [Fact]
    public async Task ASquareBookingWhoseCustomerHasNoPhoneIsNotTexted()
    {
        TextHarness texts = SquareSiteHarness(SquareBooking(), customerPhone: null);

        await texts.Bookings.AfterSquareNotificationAsync("BOOKING1", Cancellation);

        Assert.Empty(texts.Twilio.Sent);
        Assert.Empty(texts.Storage.ContentFiles);
    }

    [Fact]
    public async Task ACancelledSquareBookingIsNotTexted()
    {
        TextHarness texts = SquareSiteHarness(SquareBooking() with { Status = AppointmentStatus.CancelledByCustomer });

        await texts.Bookings.AfterSquareNotificationAsync("BOOKING1", Cancellation);

        Assert.Empty(texts.Twilio.Sent);
    }

    [Fact]
    public async Task ASquareBookingNamedAgainByAnUpdateIsNotTextedTwice()
    {
        TextHarness texts = SquareSiteHarness(SquareBooking());

        await texts.Bookings.AfterSquareNotificationAsync("BOOKING1", Cancellation);
        await texts.Bookings.AfterSquareNotificationAsync("BOOKING1", Cancellation);

        Assert.Single(texts.Twilio.Sent);
    }

    [Fact]
    public async Task ASquareBookingMovedInSquareGetsItsReminderOnTheNewDayWithoutAnotherConfirmation()
    {
        TextHarness texts = SquareSiteHarness(SquareBooking());
        await texts.Bookings.AfterSquareNotificationAsync("BOOKING1", Cancellation);
        texts.Square.Bookings.Clear();
        texts.HasSquareBooking(SquareBooking() with { StartAt = bookingStart.AddDays(2) });

        await texts.Bookings.AfterSquareNotificationAsync("BOOKING1", Cancellation);

        Assert.Single(texts.Twilio.Sent);
        Assert.Contains("reminders/2026-11-22/BOOKING1.json", texts.Storage.ContentFiles.Keys);
    }

    [Fact]
    public async Task ASquareBookingMovedLaterTheSameDayGetsItsReminderForTheNewTime()
    {
        TextHarness texts = SquareSiteHarness(SquareBooking());
        await texts.Bookings.AfterSquareNotificationAsync("BOOKING1", Cancellation);
        texts.Square.Bookings.Clear();
        texts.HasSquareBooking(SquareBooking() with { StartAt = bookingStart.AddHours(1) });

        await texts.Bookings.AfterSquareNotificationAsync("BOOKING1", Cancellation);

        JsonElement job = JsonDocument.Parse(texts.Storage.ContentFiles["reminders/2026-11-20/BOOKING1.json"]).RootElement;
        Assert.Equal(bookingStart.AddHours(1), job.GetProperty("startAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task AFailureReadingTheCustomerNeverEscapes()
    {
        TextHarness texts = SquareSiteHarness(SquareBooking());
        texts.Square.ReadFailure = new InvalidOperationException("Square is down");

        await texts.Bookings.AfterSquareNotificationAsync("BOOKING1", Cancellation);

        Assert.Empty(texts.Twilio.Sent);
    }

    private static TextHarness Harness() => TextHarness.Create(time: new FakeTimeProvider(now));

    private static TextHarness SquareSiteHarness(Appointment appointment, string? customerPhone = Phone)
    {
        TextHarness texts = Harness();
        texts.Settings.SquareSiteTextsFrom = squareTextsFrom;
        texts.Square.Customers.Add(new SquareCustomer("CUSTOMER1", "Kit Hollander", customerPhone));
        texts.HasSquareBooking(appointment);
        return texts;
    }

    private static Appointment SquareBooking() => new(
        "BOOKING1",
        1,
        AppointmentStatus.Accepted,
        bookingStart,
        "CUSTOMER1",
        30,
        squareTextsFrom
    );

    private static Appointment Booking(DateTimeOffset startAt) => new(
        "BOOKING1",
        1,
        AppointmentStatus.Accepted,
        startAt
    );
}
