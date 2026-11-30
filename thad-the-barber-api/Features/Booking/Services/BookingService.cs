using Microsoft.Extensions.Options;
using ThadTheBarber.Api.Common.Extensions;
using ThadTheBarber.Api.Common.Models;
using ThadTheBarber.Api.Features.Booking.Configuration;
using ThadTheBarber.Api.Features.Booking.Exceptions;
using ThadTheBarber.Api.Features.Booking.Mappers;
using ThadTheBarber.Api.Features.Booking.Models;
using ThadTheBarber.Api.Features.MarketingTexts.Models;
using ThadTheBarber.Api.Features.MarketingTexts.Services;
using ThadTheBarber.Api.Features.TextMessages.Services;
using ThadTheBarber.Api.Square.Exceptions;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Square.Services;
using ThadTheBarber.Api.Twilio.Services;

namespace ThadTheBarber.Api.Features.Booking.Services;

/// <summary>
/// Books the shop's one service for a customer matched silently by phone (BR-21). The request's idempotency key goes
/// to both <c>CreateCustomer</c> and <c>CreateBooking</c>, so a retried attempt never creates a second of either.
/// </summary>
public sealed class BookingService(
    ISquareService square,
    AvailabilityService availability,
    ManageTokenSigner manageTokens,
    LookupTokenSigner lookupTokens,
    ITwilioVerifyService twilioVerify,
    MarketingOptInService marketingOptIns,
    BookingTextService bookingTexts,
    IOptions<BookingSettings> settings,
    TimeProvider time)
{
    public async Task SendLookupCodeAsync(string phone, CancellationToken cancellationToken)
    {
        await twilioVerify.StartAsync(phone, cancellationToken);
    }

    /// <summary>
    /// The phone's upcoming bookings plus a lookup token, once Twilio confirms the code (BR-20). Square isn't asked
    /// about the phone before that, and nothing is stored.
    /// </summary>
    public async Task<VerifiedList> GetVerifiedListAsync(VerifiedListRequest request, CancellationToken cancellationToken)
    {
        bool isCodeValid = await twilioVerify.CheckAsync(request.Phone, request.Code, cancellationToken);
        if (!isCodeValid)
        {
            throw new CodeInvalidException("Twilio did not approve the code.");
        }

        DateTimeOffset expiresAt = time.GetUtcNow() + settings.Value.LookupSessionLifetime;
        return new VerifiedList(
            await FindUpcomingBookingsAsync(request.Phone, cancellationToken),
            lookupTokens.Sign(request.Phone, expiresAt),
            expiresAt
        );
    }

    public async Task<List<FoundBooking>> GetVerifiedListForTokenAsync(string? lookupToken, CancellationToken cancellationToken)
    {
        string phone = lookupTokens.ReadPhone(lookupToken)
            ?? throw new LookupExpiredException("The lookup token is missing, wrong or expired.");
        return await FindUpcomingBookingsAsync(phone, cancellationToken);
    }

    /// <summary>
    /// The upcoming bookings of every Square customer with the phone, soonest first. Listing reads up to the booking
    /// window's end, which <see cref="ISquareService"/> splits into Square's 31-day pieces.
    /// </summary>
    private async Task<List<FoundBooking>> FindUpcomingBookingsAsync(string phone, CancellationToken cancellationToken)
    {
        List<string> customerIds = await square.FindCustomerIdsAsync(phone, cancellationToken);
        if (customerIds.Count == 0)
        {
            return [];
        }

        ShopDetails shopDetails = await square.GetShopDetailsAsync(cancellationToken);
        BookingProfile bookingProfile = await square.GetBookingProfileAsync(shopDetails.LocationId, cancellationToken);
        DateTimeOffset now = time.GetUtcNow();
        DateTimeRange bookingWindow = new(
            now,
            now + bookingProfile.MaximumAdvance
        );
        List<Appointment>[] appointmentsByCustomer = await Task.WhenAll(customerIds.Select(customerId =>
            square.ListCustomerAppointmentsAsync(shopDetails.LocationId, customerId, bookingWindow, cancellationToken)));

        return [.. appointmentsByCustomer
            .SelectMany(appointments => appointments)
            .Where(appointment => appointment.IsUpcomingAt(now))
            .DistinctBy(appointment => appointment.Id)
            .OrderBy(appointment => appointment.StartAt)
            .Select(appointment => appointment.ToFoundBookingDto(manageTokens.Sign(appointment.Id)))];
    }

    public async Task<BookingConfirmation> BookAsync(BookingRequest request, CancellationToken cancellationToken)
    {
        string idempotencyKey = request.IdempotencyKey.ToString();
        TimeSlot? openTimeSlot = await availability.FindTimeSlotAsync(request.StartAt, cancellationToken);
        if (openTimeSlot is null)
        {
            return await ReplayBookingAsync(request, idempotencyKey, cancellationToken);
        }

        List<string> customerIds = await square.FindCustomerIdsAsync(request.Phone, cancellationToken);
        if (customerIds.Count > 0)
        {
            await EnsureBelowLimitAsync(customerIds, request.StartAt, cancellationToken);
        }

        string customerId = customerIds.FirstOrDefault()
            ?? await square.CreateCustomerAsync(request.Name, request.Phone, idempotencyKey, cancellationToken);
        Appointment appointment = await square.CreateBookingAsync(customerId, openTimeSlot, idempotencyKey, cancellationToken);
        await RecordTextChoicesAsync(appointment, request, cancellationToken);

        return appointment.ToBookingConfirmationDto(manageTokens.Sign(appointment.Id));
    }

    /// <summary>
    /// Records the news texts choice (BR-35), and texts the confirmation and sets the reminder only for a customer who
    /// ticked the box for them (BR-25). A retried booking comes through here again, so a choice lost with the first
    /// attempt is still recorded.
    /// </summary>
    private async Task RecordTextChoicesAsync(Appointment appointment, BookingRequest request, CancellationToken cancellationToken)
    {
        if (request.HasMarketingConsent)
        {
            await marketingOptIns.AddAsync(request.Phone, MarketingOptInSource.Booking, cancellationToken);
        }

        if (request.HasTextConsent)
        {
            await bookingTexts.AfterBookedAsync(appointment, request.Phone, cancellationToken);
        }
    }

    /// <summary>
    /// BR-13: no <see cref="BookingSettings.CapWindow"/>-long stretch may hold more than the cap of the phone's upcoming
    /// bookings, counting every Square customer with the phone and bookings made anywhere. Only stretches containing
    /// <paramref name="startAt"/> can change, so only bookings within one window either side of it are read. A booking
    /// the phone already holds at <paramref name="startAt"/> lifts the cap: it's this attempt's own booking while
    /// Square's availability still lists the time, and <c>CreateBooking</c> answers with it for the same key and refuses
    /// the time for any other. Two attempts racing at one below the cap can both pass; for one barber's calendar that's
    /// not worth a lock.
    /// </summary>
    private async Task EnsureBelowLimitAsync(List<string> customerIds, DateTimeOffset startAt, CancellationToken cancellationToken)
    {
        ShopDetails shopDetails = await square.GetShopDetailsAsync(cancellationToken);
        DateTimeOffset now = time.GetUtcNow();
        TimeSpan window = settings.Value.CapWindow;
        DateTimeOffset readFrom = startAt - window;
        if (readFrom < now)
        {
            readFrom = now;
        }

        DateTimeRange nearby = new(
            readFrom,
            startAt + window
        );
        List<Appointment>[] appointmentsByCustomer = await Task.WhenAll(customerIds.Select(customerId =>
            square.ListCustomerAppointmentsAsync(shopDetails.LocationId, customerId, nearby, cancellationToken)));
        List<DateTimeOffset> bookedStarts = [.. appointmentsByCustomer
            .SelectMany(appointments => appointments)
            .Where(appointment => appointment.IsUpcomingAt(now))
            .Select(appointment => appointment.StartAt)];
        if (bookedStarts.Contains(startAt))
        {
            return;
        }

        int busiestWindow = BusiestWindowAround(startAt, bookedStarts, window);
        if (busiestWindow >= settings.Value.MaxUpcomingPerPhone)
        {
            throw new BookingLimitReachedException($"The phone holds {busiestWindow} appointments within {window} of the requested time.");
        }
    }

    /// <summary>
    /// The most bookings in any window that also covers <paramref name="startAt"/>. The fullest such window can always be
    /// moved right until it starts at a booking or at <paramref name="startAt"/> without losing one, so those are the only
    /// starts to try.
    /// </summary>
    private static int BusiestWindowAround(DateTimeOffset startAt, List<DateTimeOffset> bookedStarts, TimeSpan window)
    {
        List<DateTimeOffset> windowStarts = [
            startAt,
            .. bookedStarts.Where(bookedStart => bookedStart > startAt - window && bookedStart < startAt),
        ];
        return windowStarts.Max(windowStart =>
        {
            DateTimeRange stretch = new(
                windowStart,
                windowStart + window
            );
            return bookedStarts.Count(stretch.Contains);
        });
    }

    /// <summary>
    /// The time is also gone when this attempt already booked it and only the response was lost. Sending the same
    /// <c>CreateBooking</c> again lets Square answer with that booking when the key matches; any other key is a new
    /// booking Square refuses as taken. Returning the found booking directly would hand it to anyone who knows the
    /// customer's phone and time. Square's customer search can lag a few seconds behind a new customer, so the customer
    /// is found or created again with the same key, which Square answers with the first attempt's customer. The cap
    /// isn't checked here: the booking being confirmed already counts toward it.
    /// </summary>
    private async Task<BookingConfirmation> ReplayBookingAsync(BookingRequest request, string idempotencyKey, CancellationToken cancellationToken)
    {
        List<string> customerIds = await square.FindCustomerIdsAsync(request.Phone, cancellationToken);
        string customerId = customerIds.FirstOrDefault()
            ?? await square.CreateCustomerAsync(request.Name, request.Phone, idempotencyKey, cancellationToken);
        ShopDetails shopDetails = await square.GetShopDetailsAsync(cancellationToken);
        TimeSlot bookedTimeSlot = await square.FindBookedTimeSlotAsync(shopDetails.LocationId, customerId, request.StartAt, cancellationToken)
            ?? throw new SlotUnavailableException("The time is taken or outside the booking window.");
        Appointment appointment = await square.CreateBookingAsync(customerId, bookedTimeSlot, idempotencyKey, cancellationToken);
        await RecordTextChoicesAsync(appointment, request, cancellationToken);

        return appointment.ToBookingConfirmationDto(manageTokens.Sign(appointment.Id));
    }
}
