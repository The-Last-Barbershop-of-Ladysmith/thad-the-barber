using System.Text;

namespace ThadTheBarber.Api.Square.Models;

/// <summary>
/// The customer note Square keeps on a booking made on this site: <see cref="Appointment.SiteMarker"/> as the first line,
/// which the site writes itself so a customer can neither forge nor remove it, then the customer's own text under it.
/// A booking from before notes carries only the marker. Customers only ever see the text; the owner sees the whole note.
/// </summary>
public static class SiteNote
{
    public const int MaxLength = 300;

    public static bool IsSiteNote(string? squareNote) =>
        squareNote == Appointment.SiteMarker || squareNote?.StartsWith(Appointment.SiteMarker + "\n", StringComparison.Ordinal) is true;

    public static string ToSquareNote(string? customerText)
    {
        string? text = Clean(customerText);
        if (text is null)
        {
            return Appointment.SiteMarker;
        }

        return $"{Appointment.SiteMarker}\n{text}";
    }

    /// <summary>The customer's own words: what follows the marker, or the whole note on a booking made elsewhere. Null when blank.</summary>
    public static string? ToCustomerText(string? squareNote)
    {
        if (squareNote is null)
        {
            return null;
        }

        if (IsSiteNote(squareNote))
        {
            return Clean(squareNote[Appointment.SiteMarker.Length..]);
        }

        return Clean(squareNote);
    }

    /// <summary>Lines end in <c>\n</c>, other control characters are dropped, and the ends are trimmed. Null when nothing is left.</summary>
    public static string? Clean(string? text)
    {
        if (text is null)
        {
            return null;
        }

        StringBuilder cleaned = new();
        foreach (char character in text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n'))
        {
            if (character == '\n' || !char.IsControl(character))
            {
                cleaned.Append(character);
            }
        }

        string trimmed = cleaned.ToString().Trim();
        if (trimmed.Length == 0)
        {
            return null;
        }

        return trimmed;
    }
}
