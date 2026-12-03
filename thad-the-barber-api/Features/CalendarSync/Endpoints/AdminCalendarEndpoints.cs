using Microsoft.AspNetCore.Http.HttpResults;
using ThadTheBarber.Api.Features.Admin.Endpoints;
using ThadTheBarber.Api.Features.CalendarSync.Models;
using ThadTheBarber.Api.Features.CalendarSync.Services;
using ThadTheBarber.Api.Infrastructure.Headers.Middleware;

namespace ThadTheBarber.Api.Features.CalendarSync.Endpoints;

public static class AdminCalendarEndpoints
{
    public static IEndpointRouteBuilder MapAdminCalendarEndpoints(this IEndpointRouteBuilder api)
    {
        RouteGroupBuilder group = api.MapGroup("/admin/calendar")
            .RequireAuthorization(AdminEndpoints.AdminPolicy)
            .WithTags("Admin")
            .NoStore();
        group.MapGet("", GetCalendar)
            .WithName("GetAdminCalendar");
        group.MapPost("/share", ShareCalendarAsync)
            .WithName("ShareAdminCalendar");
        return api;
    }

    /// <summary>The shop's Google account and calendar name; 503 <c>calendar_unavailable</c> until the calendar is set up.</summary>
    internal static Ok<AdminCalendar> GetCalendar(AdminCalendarService calendar) =>
        TypedResults.Ok(calendar.Get());

    /// <summary>Shares the calendar with the owner's Google account (204); 400 for a bad email, 503 <c>calendar_unavailable</c>.</summary>
    internal static async Task<NoContent> ShareCalendarAsync(
        CalendarShareRequest request,
        AdminCalendarService calendar,
        CancellationToken cancellationToken)
    {
        await calendar.ShareAsync(request.Email, cancellationToken);
        return TypedResults.NoContent();
    }
}
