using System.Security.Cryptography;
using System.Text;

namespace ThadTheBarber.Api.Features.CalendarSync.Services;

public static class CalendarEventIds
{
    /// <summary>
    /// Google lets the caller choose an event's id (5 to 1024 characters of 0-9 and a-v), so the id is made from the
    /// booking's, and creating, moving and deleting need no stored map: the same booking is always the same event.
    /// </summary>
    public static string ForBooking(string squareBookingId) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(squareBookingId))).ToLowerInvariant()[..32];
}
