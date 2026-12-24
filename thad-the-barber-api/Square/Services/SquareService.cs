using System.Globalization;
using Azure;
using Azure.Identity;
using Square;
using Square.Bookings;
using Square.Bookings.LocationProfiles;
using Square.Catalog;
using Square.Core;
using Square.Customers;
using Square.Locations;
using ThadTheBarber.Api.Common.Services;
using ThadTheBarber.Api.Common.Extensions;
using ThadTheBarber.Api.Common.Models;
using ThadTheBarber.Api.Square.Exceptions;
using ThadTheBarber.Api.Square.Mappers;
using ThadTheBarber.Api.Square.Models;

namespace ThadTheBarber.Api.Square.Services;

/// <summary>
/// The shop's details, booking profile and bookable services go through <see cref="StaleCache"/>; availability and
/// booking calls always reach Square.
/// </summary>
public sealed class SquareService : ISquareService
{
    private const string MainLocationId = "main";
    public const string ShopDetailsKey = "square:shop-details";
    public const string BookingProfileKeyPrefix = "square:booking-profile:";
    public const string BookableServicesKey = "square:bookable-services";
    private static readonly TimeSpan minimumAvailabilitySearchLength = TimeSpan.FromHours(24);
    private static readonly TimeSpan maximumBookingListLength = TimeSpan.FromDays(31);

    private readonly SquareClient squareClient;
    private readonly StaleCache staleCache;
    private string? timeOffCustomerId;

    public SquareService(SquareClient squareClient, StaleCache staleCache)
    {
        this.squareClient = squareClient;
        this.staleCache = staleCache;
    }

    public async Task<SquareConnection> CheckConnectionAsync(CancellationToken cancellationToken)
    {
        try
        {
            await squareClient.OAuth.RetrieveTokenStatusAsync(cancellationToken: cancellationToken);
            return SquareConnection.Connected;
        }
        catch (Exception exception) when (exception is SquareNotConnectedException or SquareApiException { StatusCode: StatusCodes.Status401Unauthorized })
        {
            return SquareConnection.NotConnected;
        }
        catch (Exception exception) when (exception is SquareException or HttpRequestException
            or RequestFailedException or AuthenticationFailedException
            || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return SquareConnection.Unreachable;
        }
    }

    public Task<ShopDetails> GetShopDetailsAsync(CancellationToken cancellationToken) =>
        staleCache.GetOrRefreshAsync(ShopDetailsKey, () => FetchShopDetailsAsync(cancellationToken), cancellationToken);

    public Task<BookingProfile> GetBookingProfileAsync(string locationId, CancellationToken cancellationToken) =>
        staleCache.GetOrRefreshAsync(
            BookingProfileKeyPrefix + locationId,
            () => FetchBookingProfileAsync(locationId, cancellationToken),
            cancellationToken);

    public Task<List<BookableService>> GetBookableServicesAsync(CancellationToken cancellationToken) =>
        staleCache.GetOrRefreshAsync(BookableServicesKey, () => FetchBookableServicesAsync(cancellationToken), cancellationToken);

    /// <summary>
    /// Square rejects ranges shorter than 24 hours, and a day with a DST jump has 23, so the search covers at least 24
    /// hours and drops what falls outside <paramref name="dateTimeRange"/>.
    /// </summary>
    public async Task<List<TimeSlot>> SearchAvailableTimeSlotsAsync(string locationId, BookableService bookableService, DateTimeRange dateTimeRange, CancellationToken cancellationToken)
    {
        DateTimeOffset searchEndAt = dateTimeRange.End;
        if (dateTimeRange.End - dateTimeRange.Start < minimumAvailabilitySearchLength)
        {
            searchEndAt = dateTimeRange.Start + minimumAvailabilitySearchLength;
        }

        SearchAvailabilityRequest availabilityRequest = new()
        {
            Query = new SearchAvailabilityQuery
            {
                Filter = new SearchAvailabilityFilter
                {
                    StartAtRange = new TimeRange
                    {
                        StartAt = ToSquareTime(dateTimeRange.Start),
                        EndAt = ToSquareTime(searchEndAt),
                    },
                    LocationId = locationId,
                    SegmentFilters = [new SegmentFilter { ServiceVariationId = bookableService.VariationId }],
                },
            },
        };

        SearchAvailabilityResponse availabilityResponse = await CallSquareAsync(async () =>
            await squareClient.Bookings.SearchAvailabilityAsync(availabilityRequest, cancellationToken: cancellationToken));

        return (availabilityResponse.Availabilities ?? [])
            .Select(availability => availability.ToTimeSlot())
            .Where(timeSlot => dateTimeRange.Contains(timeSlot.StartAt))
            .ToList();
    }

    public async Task<List<string>> FindCustomerIdsAsync(string phone, CancellationToken cancellationToken)
    {
        SearchCustomersRequest customerSearchRequest = new()
        {
            Query = new CustomerQuery
            {
                Filter = new CustomerFilter
                {
                    PhoneNumber = new CustomerTextFilter
                    {
                        Exact = phone,
                    },
                },
                Sort = new CustomerSort
                {
                    Field = CustomerSortField.CreatedAt,
                    Order = SortOrder.Asc,
                },
            },
        };

        SearchCustomersResponse customerSearchResponse = await CallSquareAsync(async () =>
            await squareClient.Customers.SearchAsync(customerSearchRequest, cancellationToken: cancellationToken));

        return [.. (customerSearchResponse.Customers ?? []).Select(customer => customer.Id!)];
    }

    /// <summary>
    /// The site asks for one name (BR-09); its first word becomes Square's given name and the rest the family name.
    /// Passing the booking attempt's idempotency key means a retried attempt doesn't create a second customer.
    /// </summary>
    public async Task<string> CreateCustomerAsync(string name, string phone, string idempotencyKey, CancellationToken cancellationToken)
    {
        string[] nameWords = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (nameWords.Length == 0)
        {
            throw new InvalidCustomerDetailsException("A customer needs a name.");
        }

        string? familyName = null;
        if (nameWords.Length > 1)
        {
            familyName = string.Join(' ', nameWords[1..]);
        }

        CreateCustomerRequest createCustomerRequest = new()
        {
            IdempotencyKey = idempotencyKey,
            GivenName = nameWords[0],
            FamilyName = familyName,
            PhoneNumber = phone,
        };

        CreateCustomerResponse createCustomerResponse;
        try
        {
            createCustomerResponse = await CallSquareAsync(async () =>
                await squareClient.Customers.CreateAsync(createCustomerRequest, cancellationToken: cancellationToken));
        }
        catch (SquareRequestFailedException exception) when (IsCustomerInputRejected(exception))
        {
            throw new InvalidCustomerDetailsException("Square rejected the customer's name or phone.", exception);
        }

        return createCustomerResponse.Customer?.Id ?? throw new InvalidOperationException("Square created a customer without an id.");
    }

    public async Task<string> GetTimeOffCustomerIdAsync(CancellationToken cancellationToken)
    {
        string? existingId = await FindTimeOffCustomerIdAsync(cancellationToken);
        if (existingId is not null)
        {
            return existingId;
        }

        CreateCustomerRequest createCustomerRequest = new()
        {
            IdempotencyKey = SquareCustomer.TimeOffReferenceId,
            GivenName = Appointment.TimeOffMarker,
            ReferenceId = SquareCustomer.TimeOffReferenceId,
        };
        CreateCustomerResponse createCustomerResponse = await CallSquareAsync(async () =>
            await squareClient.Customers.CreateAsync(createCustomerRequest, cancellationToken: cancellationToken));
        timeOffCustomerId = createCustomerResponse.Customer?.Id ?? throw new InvalidOperationException("Square created a customer without an id.");

        return timeOffCustomerId;
    }

    private async Task<string?> FindTimeOffCustomerIdAsync(CancellationToken cancellationToken)
    {
        if (timeOffCustomerId is not null)
        {
            return timeOffCustomerId;
        }

        SearchCustomersRequest customerSearchRequest = new()
        {
            Query = new CustomerQuery
            {
                Filter = new CustomerFilter
                {
                    ReferenceId = new CustomerTextFilter
                    {
                        Exact = SquareCustomer.TimeOffReferenceId,
                    },
                },
            },
        };
        SearchCustomersResponse customerSearchResponse = await CallSquareAsync(async () =>
            await squareClient.Customers.SearchAsync(customerSearchRequest, cancellationToken: cancellationToken));
        timeOffCustomerId = customerSearchResponse.Customers?.FirstOrDefault()?.Id;

        return timeOffCustomerId;
    }

    public async Task<Appointment> CreateBookingAsync(string customerId, TimeSlot timeSlot, string idempotencyKey, CancellationToken cancellationToken, bool isTimeOff = false, string? customerNote = null)
    {
        string squareNote = SiteNote.ToSquareNote(customerNote);
        string? timeOffBookingCustomerId = null;
        if (isTimeOff)
        {
            squareNote = Appointment.TimeOffMarker;
            timeOffBookingCustomerId = customerId;
        }

        CreateBookingRequest createBookingRequest = new()
        {
            IdempotencyKey = idempotencyKey,
            Booking = new Booking
            {
                CustomerId = customerId,
                CustomerNote = squareNote,
                LocationId = timeSlot.LocationId,
                StartAt = ToSquareTime(timeSlot.StartAt),
                AppointmentSegments =
                [
                    new AppointmentSegment
                    {
                        TeamMemberId = timeSlot.TeamMemberId,
                        ServiceVariationId = timeSlot.ServiceVariationId,
                        ServiceVariationVersion = timeSlot.ServiceVariationVersion,
                    },
                ],
            },
        };

        CreateBookingResponse createBookingResponse;
        try
        {
            createBookingResponse = await CallSquareAsync(async () =>
                await squareClient.Bookings.CreateAsync(createBookingRequest, cancellationToken: cancellationToken));
        }
        catch (SquareRequestFailedException exception) when (IsSlotTaken(exception))
        {
            throw new SlotUnavailableException("Square says the time is no longer available.", exception);
        }

        Booking createdBooking = createBookingResponse.Booking ?? throw new InvalidOperationException("Square returned no booking.");

        return createdBooking.ToAppointment(timeOffBookingCustomerId);
    }

    public async Task<TimeSlot?> FindBookedTimeSlotAsync(string locationId, string customerId, DateTimeOffset startAt, CancellationToken cancellationToken)
    {
        ListBookingsRequest listBookingsRequest = new()
        {
            LocationId = locationId,
            CustomerId = customerId,
            StartAtMin = ToSquareTime(startAt),
            StartAtMax = ToSquareTime(startAt + TimeSpan.FromMinutes(1)),
        };

        Booking? heldBooking = await CallSquareAsync(async () =>
        {
            Pager<Booking> bookings = await squareClient.Bookings.ListAsync(listBookingsRequest, cancellationToken: cancellationToken);
            return await bookings.FirstOrDefaultAsync(booking => booking.ToAppointment().IsHeldAt(startAt), cancellationToken);
        });

        return heldBooking?.ToTimeSlot();
    }

    /// <summary>
    /// Square lists at most 31 days of bookings per request, so longer ranges are read in 31-day pieces at once. A
    /// booking right on the edge between two pieces can come back from both, so it's kept once.
    /// </summary>
    public async Task<List<Appointment>> ListCustomerAppointmentsAsync(string locationId, string customerId, DateTimeRange dateTimeRange, CancellationToken cancellationToken)
    {
        List<Appointment>[] pieces = await Task.WhenAll(dateTimeRange.Split(maximumBookingListLength).Select(piece =>
            CallSquareAsync(async () =>
            {
                ListBookingsRequest listBookingsRequest = new()
                {
                    LocationId = locationId,
                    CustomerId = customerId,
                    StartAtMin = ToSquareTime(piece.Start),
                    StartAtMax = ToSquareTime(piece.End),
                };
                Pager<Booking> bookings = await squareClient.Bookings.ListAsync(listBookingsRequest, cancellationToken: cancellationToken);
                return await bookings.Select(booking => booking.ToAppointment()).ToListAsync(cancellationToken);
            })));

        return [.. pieces.SelectMany(appointments => appointments).DistinctBy(appointment => appointment.Id)];
    }

    /// <summary>Like <see cref="ListCustomerAppointmentsAsync"/>, for every customer: the range is read in 31-day pieces.</summary>
    public async Task<List<Appointment>> ListAppointmentsAsync(string locationId, DateTimeRange dateTimeRange, CancellationToken cancellationToken)
    {
        List<Booking>[] pieces = await Task.WhenAll(dateTimeRange.Split(maximumBookingListLength).Select(piece =>
            CallSquareAsync(async () =>
            {
                ListBookingsRequest listBookingsRequest = new()
                {
                    LocationId = locationId,
                    StartAtMin = ToSquareTime(piece.Start),
                    StartAtMax = ToSquareTime(piece.End),
                };
                Pager<Booking> bookings = await squareClient.Bookings.ListAsync(listBookingsRequest, cancellationToken: cancellationToken);
                return await bookings.ToListAsync(cancellationToken);
            })));

        List<Booking> listed = [.. pieces.SelectMany(booking => booking)];
        string? timeOffId = null;
        if (listed.Exists(booking => booking.CustomerNote == Appointment.TimeOffMarker))
        {
            timeOffId = await FindTimeOffCustomerIdAsync(cancellationToken);
        }

        return [.. listed.Select(booking => booking.ToAppointment(timeOffId)).DistinctBy(appointment => appointment.Id)];
    }

    public async Task<List<SquareCustomer>> ListCustomersAsync(CancellationToken cancellationToken)
    {
        return await CallSquareAsync(async () =>
        {
            Pager<Customer> customers = await squareClient.Customers.ListAsync(new ListCustomersRequest(), cancellationToken: cancellationToken);
            return await customers.Select(customer => customer.ToSquareCustomer()).ToListAsync(cancellationToken);
        });
    }

    public async Task<Appointment?> GetBookingAsync(string bookingId, CancellationToken cancellationToken)
    {
        GetBookingsRequest getBookingRequest = new()
        {
            BookingId = bookingId,
        };

        try
        {
            GetBookingResponse getBookingResponse = await CallSquareAsync(async () =>
                await squareClient.Bookings.GetAsync(getBookingRequest, cancellationToken: cancellationToken));
            Booking? found = getBookingResponse.Booking;
            if (found is null)
            {
                return null;
            }

            string? timeOffId = null;
            if (found.CustomerNote == Appointment.TimeOffMarker)
            {
                timeOffId = await FindTimeOffCustomerIdAsync(cancellationToken);
            }

            return found.ToAppointment(timeOffId);
        }
        catch (SquareRequestFailedException exception) when (exception.StatusCode == StatusCodes.Status404NotFound)
        {
            return null;
        }
    }

    public async Task<Appointment> CancelBookingAsync(string bookingId, int bookingVersion, CancellationToken cancellationToken)
    {
        CancelBookingRequest cancelBookingRequest = new()
        {
            BookingId = bookingId,
            BookingVersion = bookingVersion,
            IdempotencyKey = Guid.NewGuid().ToString(),
        };

        CancelBookingResponse cancelBookingResponse = await CallSquareAsync(async () =>
            await squareClient.Bookings.CancelAsync(cancelBookingRequest, cancellationToken: cancellationToken));
        Booking cancelledBooking = cancelBookingResponse.Booking ?? throw new InvalidOperationException("Square returned no booking.");

        return cancelledBooking.ToAppointment();
    }

    /// <summary>Square moves the booking with only its version and new start (#21); the service and barber stay.</summary>
    public async Task<Appointment> RescheduleBookingAsync(string bookingId, int bookingVersion, DateTimeOffset newStartAt, CancellationToken cancellationToken)
    {
        UpdateBookingRequest updateBookingRequest = new()
        {
            BookingId = bookingId,
            IdempotencyKey = Guid.NewGuid().ToString(),
            Booking = new Booking
            {
                Version = bookingVersion,
                StartAt = ToSquareTime(newStartAt),
            },
        };

        UpdateBookingResponse updateBookingResponse;
        try
        {
            updateBookingResponse = await CallSquareAsync(async () =>
                await squareClient.Bookings.UpdateAsync(updateBookingRequest, cancellationToken: cancellationToken));
        }
        catch (SquareRequestFailedException exception) when (IsSlotTaken(exception))
        {
            throw new SlotUnavailableException("Square says the new time is no longer available.", exception);
        }

        Booking rescheduledBooking = updateBookingResponse.Booking ?? throw new InvalidOperationException("Square returned no booking.");

        return rescheduledBooking.ToAppointment();
    }

    public async Task<Appointment> UpdateBookingNoteAsync(string bookingId, int bookingVersion, string? customerNote, CancellationToken cancellationToken)
    {
        UpdateBookingRequest updateBookingRequest = new()
        {
            BookingId = bookingId,
            IdempotencyKey = Guid.NewGuid().ToString(),
            Booking = new Booking
            {
                Version = bookingVersion,
                CustomerNote = SiteNote.ToSquareNote(customerNote),
            },
        };

        UpdateBookingResponse updateBookingResponse = await CallSquareAsync(async () =>
            await squareClient.Bookings.UpdateAsync(updateBookingRequest, cancellationToken: cancellationToken));
        Booking updatedBooking = updateBookingResponse.Booking ?? throw new InvalidOperationException("Square returned no booking.");

        return updatedBooking.ToAppointment();
    }

    private async Task<ShopDetails> FetchShopDetailsAsync(CancellationToken cancellationToken)
    {
        GetLocationsRequest locationRequest = new()
        {
            LocationId = MainLocationId,
        };

        GetLocationResponse locationResponse = await CallSquareAsync(async () =>
            await squareClient.Locations.GetAsync(locationRequest, cancellationToken: cancellationToken));
        Location location = locationResponse.Location ?? throw new InvalidOperationException("Square returned no location.");

        return location.ToShopDetails();
    }

    private async Task<BookingProfile> FetchBookingProfileAsync(string locationId, CancellationToken cancellationToken)
    {
        Task<GetBusinessBookingProfileResponse> businessProfileTask = CallSquareAsync(async () =>
            await squareClient.Bookings.GetBusinessProfileAsync(cancellationToken: cancellationToken));
        Task<LocationBookingProfile?> locationProfileTask = FindLocationProfileAsync(locationId, cancellationToken);
        await Task.WhenAll(businessProfileTask, locationProfileTask);

        BusinessBookingProfile businessProfile = businessProfileTask.Result.BusinessBookingProfile
            ?? throw new InvalidOperationException("Square returned no business booking profile.");

        return businessProfile.ToBookingProfile(locationProfileTask.Result);
    }

    private async Task<List<BookableService>> FetchBookableServicesAsync(CancellationToken cancellationToken)
    {
        SearchCatalogItemsRequest catalogRequest = new()
        {
            ProductTypes = [CatalogItemProductType.AppointmentsService]
        };

        SearchCatalogItemsResponse catalogResponse = await CallSquareAsync(async () =>
            await squareClient.Catalog.SearchItemsAsync(catalogRequest, cancellationToken: cancellationToken));

        return (catalogResponse.Items ?? []).SelectMany(catalogItem => catalogItem.ToBookableServices()).ToList();
    }

    private Task<LocationBookingProfile?> FindLocationProfileAsync(string locationId, CancellationToken cancellationToken) =>
        CallSquareAsync(async () =>
        {
            Pager<LocationBookingProfile> locationProfiles = await squareClient.Bookings.LocationProfiles.ListAsync(
                new ListLocationProfilesRequest(),
                cancellationToken: cancellationToken);
            return await locationProfiles.FirstOrDefaultAsync(locationProfile => locationProfile.LocationId == locationId, cancellationToken);
        });

    /// <summary>
    /// Runs a Square call, turning the SDK's exception, whose message carries the whole response body, into
    /// <see cref="SquareRequestFailedException"/>, so the body never leaves <c>Square/</c> (BR-23).
    /// </summary>
    private static async Task<T> CallSquareAsync<T>(Func<Task<T>> call)
    {
        try
        {
            return await call();
        }
        catch (SquareApiException exception)
        {
            throw exception.ToRequestFailedException();
        }
    }

    /// <summary>
    /// Square answers a taken time with a plain 400 on <c>start_at</c> (#21), not a 409. We format <c>start_at</c>
    /// ourselves, so a 400 on it means the time, not the request.
    /// </summary>
    private static bool IsSlotTaken(SquareRequestFailedException exception) =>
        exception.StatusCode == StatusCodes.Status400BadRequest
        && exception.Errors.Any(error => error.Field is "start_at" or "booking.start_at");


    private static bool IsCustomerInputRejected(SquareRequestFailedException exception) =>
        exception.StatusCode == StatusCodes.Status400BadRequest
        && exception.Errors.Any(error => error.Field is "given_name" or "family_name" or "phone_number");

    private static string ToSquareTime(DateTimeOffset instant) =>
        instant.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
}
