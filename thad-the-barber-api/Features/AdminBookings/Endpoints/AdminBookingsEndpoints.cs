using Microsoft.AspNetCore.Http.HttpResults;
using ThadTheBarber.Api.Features.Admin.Endpoints;
using ThadTheBarber.Api.Features.AdminBookings.Models;
using ThadTheBarber.Api.Features.AdminBookings.Services;
using ThadTheBarber.Api.Features.Booking.Endpoints;
using ThadTheBarber.Api.Features.Booking.Models;
using ThadTheBarber.Api.Features.Booking.Services;
using ThadTheBarber.Api.Infrastructure.Headers.Middleware;

namespace ThadTheBarber.Api.Features.AdminBookings.Endpoints;

public static class AdminBookingsEndpoints
{
    public const int MaxQueryLength = 100;

    public static IEndpointRouteBuilder MapAdminBookingsEndpoints(this IEndpointRouteBuilder api)
    {
        RouteGroupBuilder group = api.MapGroup("/admin")
            .RequireAuthorization(AdminEndpoints.AdminPolicy)
            .WithTags("Admin")
            .NoStore();
        group.MapGet("/bookings", ListBookingsAsync)
            .WithName("ListAdminBookings");
        group.MapPost("/bookings", CreateBookingAsync)
            .WithName("CreateAdminBooking");
        group.MapPost("/bookings/{id}/move", MoveBookingAsync)
            .WithName("MoveAdminBooking");
        group.MapPost("/bookings/{id}/cancel", CancelBookingAsync)
            .WithName("CancelAdminBooking");
        group.MapPost("/bookings/{id}/text", TextConfirmationAsync)
            .WithName("TextAdminBookingConfirmation");
        group.MapGet("/customers", SearchCustomersAsync)
            .WithName("SearchAdminCustomers");
        return api;
    }

    /// <summary>
    /// The bookings that hold a time from <c>?from=</c> through <c>?to=</c> (<c>YYYY-MM-DD</c>, both included, shop
    /// timezone), earliest first, each with its customer's name and phone (the BR-20 exception for the owner, BR-47); at
    /// most <see cref="AvailabilityService.MaxDayCount"/> days, the limit of one Square listing.
    /// </summary>
    internal static async Task<Results<Ok<List<AdminBooking>>, ValidationProblem>> ListBookingsAsync(
        string from,
        string to,
        AdminBookingsService bookings,
        CancellationToken cancellationToken)
    {
        Dictionary<string, string[]> errors = [];
        if (!BookingEndpoints.TryParseDay(from, out DateOnly firstDay))
        {
            errors[nameof(from)] = ["Use YYYY-MM-DD."];
        }

        if (!BookingEndpoints.TryParseDay(to, out DateOnly lastDay))
        {
            errors[nameof(to)] = ["Use YYYY-MM-DD."];
        }
        else if (errors.Count == 0 && (lastDay < firstDay || lastDay.DayNumber - firstDay.DayNumber >= AvailabilityService.MaxDayCount))
        {
            errors[nameof(to)] = [$"Use a day from {nameof(from)} to {AvailabilityService.MaxDayCount} days later."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        return TypedResults.Ok(await bookings.ListAsync(firstDay, lastDay, cancellationToken));
    }

    /// <summary>
    /// Customers whose phone (a query of 10 digits) or name (anything else) matches <c>?query=</c>, at most
    /// <see cref="CustomerMatcher.MaxResults"/>. The query is never logged (BR-23); a blank one finds nobody.
    /// </summary>
    internal static async Task<Results<Ok<List<AdminCustomer>>, ValidationProblem>> SearchCustomersAsync(
        string? query,
        AdminBookingsService bookings,
        CancellationToken cancellationToken)
    {
        if (query is { Length: > MaxQueryLength })
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(query)] = [$"Use at most {MaxQueryLength} characters."],
            });
        }

        return TypedResults.Ok(await bookings.SearchCustomersAsync(query, cancellationToken));
    }

    internal static async Task<Created<AdminBooking>> CreateBookingAsync(
        AdminBookingRequest request,
        AdminBookingsService bookings,
        CancellationToken cancellationToken) =>
        TypedResults.Created((string?)null, await bookings.BookAsync(request, cancellationToken));

    internal static async Task<Ok<AdminBooking>> MoveBookingAsync(
        string id,
        RescheduleRequest request,
        AdminBookingsService bookings,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await bookings.MoveAsync(id, request.StartAt, cancellationToken));

    /// <summary>204 once the confirmation text is sent, every time it is asked for.</summary>
    internal static async Task<NoContent> TextConfirmationAsync(
        string id,
        AdminBookingsService bookings,
        CancellationToken cancellationToken)
    {
        await bookings.TextConfirmationAsync(id, cancellationToken);
        return TypedResults.NoContent();
    }

    /// <summary>204 whether or not it already was cancelled, so a retry after a lost response is safe; 409 <c>booking_started</c> once its start has passed.</summary>
    internal static async Task<NoContent> CancelBookingAsync(
        string id,
        AdminBookingsService bookings,
        CancellationToken cancellationToken)
    {
        await bookings.CancelAsync(id, cancellationToken);
        return TypedResults.NoContent();
    }
}
