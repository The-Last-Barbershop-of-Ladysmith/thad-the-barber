using Microsoft.AspNetCore.Http.HttpResults;
using ThadTheBarber.Api.Features.Admin.Endpoints;
using ThadTheBarber.Api.Features.AdminBookings.Models;
using ThadTheBarber.Api.Features.AdminTimeOff.Models;
using ThadTheBarber.Api.Features.AdminTimeOff.Services;
using ThadTheBarber.Api.Infrastructure.Headers.Middleware;
using ThadTheBarber.Api.Infrastructure.Problems.Configuration;

namespace ThadTheBarber.Api.Features.AdminTimeOff.Endpoints;

public static class AdminTimeOffEndpoints
{
    public const string ConflictCode = "time_off_conflict";

    public static IEndpointRouteBuilder MapAdminTimeOffEndpoints(this IEndpointRouteBuilder api)
    {
        RouteGroupBuilder group = api.MapGroup("/admin/time-off")
            .RequireAuthorization(AdminEndpoints.AdminPolicy)
            .WithTags("Admin")
            .NoStore();
        group.MapPost("", BlockAsync)
            .WithName("BlockAdminTimeOff");
        group.MapPost("/cancel", UnblockAsync)
            .WithName("UnblockAdminTimeOff");
        return api;
    }

    /// <summary>
    /// 201 with the bookings that now hold the time (none when it was all taken or closed already). When customers'
    /// bookings are in the way it is 409 <c>time_off_conflict</c> with those bookings under <c>bookings</c>, and
    /// nothing is blocked.
    /// </summary>
    internal static async Task<Results<Created<List<AdminBooking>>, ProblemHttpResult>> BlockAsync(
        TimeOffRequest request,
        AdminTimeOffService timeOff,
        CancellationToken cancellationToken)
    {
        TimeOffOutcome outcome = await timeOff.BlockAsync(request, cancellationToken);
        if (outcome.Conflicts.Count > 0)
        {
            return TypedResults.Problem(
                title: "Bookings are in the way.",
                statusCode: StatusCodes.Status409Conflict,
                extensions: new Dictionary<string, object?>
                {
                    [ProblemsSetup.CodeKey] = ConflictCode,
                    ["bookings"] = outcome.Conflicts,
                });
        }

        return TypedResults.Created((string?)null, outcome.Blocked);
    }

    /// <summary>204 whether or not they were already open, so a retry after a lost response is safe.</summary>
    internal static async Task<NoContent> UnblockAsync(
        TimeOffCancelRequest request,
        AdminTimeOffService timeOff,
        CancellationToken cancellationToken)
    {
        await timeOff.UnblockAsync(request.BookingIds, cancellationToken);
        return TypedResults.NoContent();
    }
}
