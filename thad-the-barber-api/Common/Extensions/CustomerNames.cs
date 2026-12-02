using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ThadTheBarber.Api.Common.Extensions;

public static partial class CustomerNames
{
    public static string Collapse(string? name) => Whitespace().Replace(name ?? string.Empty, " ").Trim();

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
