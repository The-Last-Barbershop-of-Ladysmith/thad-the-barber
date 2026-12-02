using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ThadTheBarber.Api.Features.AdminBookings.Mappers;

public static partial class CustomerNames
{
    /// <summary>The name with every run of whitespace made one space and the ends trimmed.</summary>
    public static string Collapse(string? name) => Whitespace().Replace(name ?? string.Empty, " ").Trim();

    /// <summary>The collapsed name without accents or case, which is how names are compared in a search.</summary>
    public static string Fold(string? name)
    {
        string decomposed = Collapse(name).Normalize(NormalizationForm.FormD);
        StringBuilder folded = new(decomposed.Length);
        foreach (char character in decomposed.Where(character => CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark))
        {
            folded.Append(char.ToLowerInvariant(character));
        }

        return folded.ToString().Normalize(NormalizationForm.FormC);
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
