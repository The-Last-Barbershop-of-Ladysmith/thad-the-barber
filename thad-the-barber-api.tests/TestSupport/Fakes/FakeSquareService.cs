using Square;
using ThadTheBarber.Api.Common.Extensions;
using ThadTheBarber.Api.Common.Models;
using ThadTheBarber.Api.Square.Exceptions;
using ThadTheBarber.Api.Square.Mappers;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Square.Services;
using ThadTheBarber.Api.Tests.TestSupport;

namespace ThadTheBarber.Api.Tests.TestSupport.Fakes;

/// <summary>
/// Stands in for Square in every test (see <see cref="ApiFactory"/>). Each <see cref="ISquareService"/> method returns
/// a settable value that defaults to fixture data, so a test configures only what it checks. Customers and bookings
/// behave like Square's: a created customer is found by phone, a booked time leaves <see cref="TimeSlots"/>, booking
/// again with the same idempotency key returns the first booking, and cancelling or rescheduling needs the booking's
/// current version, bumps it and frees the old time.
/// </summary>
public sealed class FakeSquareService : ISquareService
{
    private int _checks;
    private int _catalogSearches;
    private int _timeSlotSearches;

    public SquareConnection Connection { get; init; } = SquareConnection.Connected;

    public ShopDetails ShopDetails { get; init; } =
        SquareFixture.ReadAs<GetLocationResponse>("retrieve-location.json").Location!.ToShopDetails();

    public BookingProfile BookingProfile { get; init; } =
        SquareFixture.ReadAs<GetBusinessBookingProfileResponse>("business-booking-profile.json").BusinessBookingProfile!
            .ToBookingProfile(SquareFixture.ReadAs<ListLocationBookingProfilesResponse>("location-booking-profiles.json").LocationBookingProfiles!.Single());

    public List<BookableService> BookableServices { get; init; } =
        [.. SquareFixture.ReadAs<SearchCatalogItemsResponse>("search-catalog-items.json").Items!.SelectMany(item => item.ToBookableServices())];

    /// <summary>The fixture's service plus a second variation, which the one-service rule (BR-01) rejects unless one is pinned.</summary>
    public static List<BookableService> TwoBookableServices
    {
        get
        {
            BookableService fixtureService = new FakeSquareService().BookableServices.Single();
            return
            [
                fixtureService,
                fixtureService with
                {
                    VariationId = "OTHER-VARIATION",
                },
            ];
        }
    }

    public List<TimeSlot> TimeSlots { get; init; } =
        [.. SquareFixture.ReadAs<SearchAvailabilityResponse>("search-availability.json").Availabilities!.Select(availability => availability.ToTimeSlot())];

    public string? CustomerId { get; set; } =
        SquareFixture.ReadAs<SearchCustomersResponse>("search-customers-by-phone.json").Customers!.First().Id;

    /// <summary>Newer customers with the same phone as <see cref="CustomerId"/>, e.g. added in the Square Dashboard.</summary>
    public List<string> DuplicateCustomerIds { get; init; } = [];

    public string CreatedCustomerId { get; init; } =
        SquareFixture.ReadAs<CreateCustomerResponse>("create-customer.json").Customer!.Id!;

    public Appointment CreatedAppointment { get; init; } =
        SquareFixture.ReadAs<CreateBookingResponse>("create-booking.json").Booking!.ToAppointment();

    public List<FakeBooking> Bookings { get; } = [];

    /// <summary>
    /// The customers Square lists. While it has any, a phone search finds the ones with that number however it is written;
    /// while it is empty the search finds <see cref="CustomerId"/> for every phone.
    /// </summary>
    public List<SquareCustomer> Customers { get; } = [];

    public int CustomerListings { get; private set; }

    /// <summary>False makes a created customer unfindable by phone, like Square's search lagging behind a new customer.</summary>
    public bool IsNewCustomerSearchable { get; init; } = true;

    /// <summary>When set, the shop, booking profile and catalog reads throw it, as if Square were down.</summary>
    public Exception? ReadFailure { get; set; }

    public int Checks => _checks;

    public int CatalogSearches => _catalogSearches;

    public int CustomersCreated { get; private set; }

    public int AppointmentListings { get; private set; }

    public int TimeSlotSearches => _timeSlotSearches;

    public Task<SquareConnection> CheckConnectionAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _checks);
        return Task.FromResult(Connection);
    }

    public Task<ShopDetails> GetShopDetailsAsync(CancellationToken cancellationToken) => FailOr(ShopDetails);

    public Task<BookingProfile> GetBookingProfileAsync(string locationId, CancellationToken cancellationToken) => FailOr(BookingProfile);

    public Task<List<BookableService>> GetBookableServicesAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _catalogSearches);
        return FailOr(BookableServices);
    }

    public Task<List<TimeSlot>> SearchAvailableTimeSlotsAsync(string locationId, BookableService bookableService, DateTimeRange dateTimeRange, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _timeSlotSearches);
        return FailOr(TimeSlots.Where(timeSlot => dateTimeRange.Contains(timeSlot.StartAt)).ToList());
    }

    public Task<List<string>> FindCustomerIdsAsync(string phone, CancellationToken cancellationToken)
    {
        if (Customers.Count > 0)
        {
            string? digits = PhoneNumbers.ToTenDigits(phone);
            return Task.FromResult(Customers.Where(customer => PhoneNumbers.ToTenDigits(customer.Phone) == digits).Select(customer => customer.Id).ToList());
        }

        if (CustomerId is null)
        {
            return Task.FromResult<List<string>>([]);
        }

        return Task.FromResult<List<string>>([CustomerId, .. DuplicateCustomerIds]);
    }

    public Task<string> CreateCustomerAsync(string name, string phone, string idempotencyKey, CancellationToken cancellationToken)
    {
        CustomersCreated++;
        if (IsNewCustomerSearchable)
        {
            CustomerId = CreatedCustomerId;
            Customers.Add(new SquareCustomer(
                CreatedCustomerId,
                name,
                phone
            ));
        }

        return Task.FromResult(CreatedCustomerId);
    }

    public string TimeOffCustomerId { get; init; } = "C-TIME-OFF";

    public int TimeOffCustomerLookups { get; private set; }

    public Task<string> GetTimeOffCustomerIdAsync(CancellationToken cancellationToken)
    {
        TimeOffCustomerLookups++;
        return Task.FromResult(TimeOffCustomerId);
    }

    public Task<Appointment> CreateBookingAsync(string customerId, TimeSlot timeSlot, string idempotencyKey, CancellationToken cancellationToken, bool isTimeOff = false, string? customerNote = null)
    {
        FakeBooking? replayed = Bookings.Find(booking => booking.IdempotencyKey == idempotencyKey);
        if (replayed is not null)
        {
            if (replayed.CustomerId != customerId || replayed.TimeSlot != timeSlot)
            {
                return Task.FromException<Appointment>(new InvalidOperationException("Square refuses a reused idempotency key with a different request."));
            }

            return Task.FromResult(replayed.Appointment);
        }

        if (!TimeSlots.Remove(timeSlot))
        {
            return Task.FromException<Appointment>(new SlotUnavailableException("The fake's time is taken."));
        }

        Appointment appointment = CreatedAppointment with
        {
            Id = $"bk_test-{Bookings.Count + 1:D4}fk",
            StartAt = timeSlot.StartAt,
            CustomerId = customerId,
            IsTimeOff = isTimeOff,
            IsMadeOnThisSite = !isTimeOff,
            CustomerNote = SiteNote.Clean(customerNote),
        };
        Bookings.Add(new FakeBooking(
            customerId,
            timeSlot,
            idempotencyKey,
            appointment
        ));
        return Task.FromResult(appointment);
    }

    public Task<TimeSlot?> FindBookedTimeSlotAsync(string locationId, string customerId, DateTimeOffset startAt, CancellationToken cancellationToken) =>
        Task.FromResult(Bookings.Find(booking => booking.CustomerId == customerId && booking.TimeSlot.StartAt == startAt)?.TimeSlot);

    /// <summary>
    /// Gives the customer (<see cref="CustomerId"/> unless another is named) bookings a day apart from
    /// <paramref name="firstStartAt"/>, as if made in Square.
    /// </summary>
    public void Hold(int count, AppointmentStatus status, DateTimeOffset firstStartAt, string? customerId = null)
    {
        for (int day = 0; day < count; day++)
        {
            DateTimeOffset startAt = firstStartAt.AddDays(day);
            Bookings.Add(new FakeBooking(
                customerId ?? CustomerId!,
                TimeSlots[0] with
                {
                    StartAt = startAt,
                },
                Guid.NewGuid().ToString(),
                CreatedAppointment with
                {
                    Id = $"bk_test-held{Bookings.Count:D4}",
                    Status = status,
                    StartAt = startAt,
                    CustomerId = customerId ?? CustomerId,
                }
            ));
        }
    }

    public Task<List<Appointment>> ListCustomerAppointmentsAsync(string locationId, string customerId, DateTimeRange dateTimeRange, CancellationToken cancellationToken)
    {
        AppointmentListings++;
        return Task.FromResult(Bookings
            .Where(booking => booking.CustomerId == customerId)
            .Select(booking => booking.Appointment)
            .Where(appointment => dateTimeRange.Contains(appointment.StartAt))
            .ToList());
    }

    public Task<List<Appointment>> ListAppointmentsAsync(string locationId, DateTimeRange dateTimeRange, CancellationToken cancellationToken)
    {
        AppointmentListings++;
        return FailOr(Bookings
            .Select(booking => booking.Appointment)
            .Where(appointment => dateTimeRange.Contains(appointment.StartAt))
            .ToList());
    }

    public Task<List<SquareCustomer>> ListCustomersAsync(CancellationToken cancellationToken)
    {
        CustomerListings++;
        return FailOr(Customers.ToList());
    }

    public Task<Appointment?> GetBookingAsync(string bookingId, CancellationToken cancellationToken) =>
        Task.FromResult(Bookings.Find(booking => booking.Appointment.Id == bookingId)?.Appointment);

    public Task<Appointment> CancelBookingAsync(string bookingId, int bookingVersion, CancellationToken cancellationToken)
    {
        FakeBooking booking = Bookings[FindBookingIndex(bookingId, bookingVersion)];
        TimeSlots.Add(booking.TimeSlot);
        return Task.FromResult(SaveBooking(booking, booking.TimeSlot, AppointmentStatus.CancelledByCustomer));
    }

    public Task<Appointment> RescheduleBookingAsync(string bookingId, int bookingVersion, DateTimeOffset newStartAt, CancellationToken cancellationToken)
    {
        FakeBooking booking = Bookings[FindBookingIndex(bookingId, bookingVersion)];
        TimeSlot newTimeSlot = TimeSlots.Single(timeSlot => timeSlot.StartAt == newStartAt);
        TimeSlots.Remove(newTimeSlot);
        TimeSlots.Add(booking.TimeSlot);
        return Task.FromResult(SaveBooking(booking, newTimeSlot, booking.Appointment.Status));
    }

    public Task<Appointment> UpdateBookingNoteAsync(string bookingId, int bookingVersion, string? customerNote, CancellationToken cancellationToken)
    {
        FakeBooking booking = Bookings[FindBookingIndex(bookingId, bookingVersion)];
        Appointment appointment = booking.Appointment with
        {
            CustomerNote = SiteNote.Clean(customerNote),
            Version = booking.Appointment.Version + 1,
        };
        Bookings[Bookings.IndexOf(booking)] = booking with
        {
            Appointment = appointment,
        };
        return Task.FromResult(appointment);
    }

    private int FindBookingIndex(string bookingId, int bookingVersion)
    {
        int index = Bookings.FindIndex(booking => booking.Appointment.Id == bookingId);
        if (index < 0 || Bookings[index].Appointment.Version != bookingVersion)
        {
            throw new InvalidOperationException("Square refuses an unknown booking or a stale version.");
        }

        return index;
    }

    private Appointment SaveBooking(FakeBooking booking, TimeSlot timeSlot, AppointmentStatus status)
    {
        Appointment appointment = booking.Appointment with
        {
            Status = status,
            StartAt = timeSlot.StartAt,
            Version = booking.Appointment.Version + 1,
        };
        Bookings[Bookings.IndexOf(booking)] = booking with
        {
            TimeSlot = timeSlot,
            Appointment = appointment,
        };
        return appointment;
    }

    private Task<T> FailOr<T>(T value)
    {
        if (ReadFailure is not null)
        {
            return Task.FromException<T>(ReadFailure);
        }

        return Task.FromResult(value);
    }
}
