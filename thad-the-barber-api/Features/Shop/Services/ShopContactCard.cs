using System.Reflection;
using System.Text;
using ThadTheBarber.Api.Square.Models;

namespace ThadTheBarber.Api.Features.Shop.Services;

/// <summary>
/// The shop as a contact card (vCard 3.0), so a customer who saves it sees the shop's name and icon on their phone
/// instead of a bare number. Name, phone and address come from Square; the icon is the site's.
/// </summary>
public static class ShopContactCard
{
    private const string Path = "/api/shop/contact.vcf";

    private const int MaxLineLength = 75;
    private const string LineBreak = "\r\n";

    private static readonly Lazy<string> PhotoBase64 = new(() =>
    {
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("contact-photo.png")
            ?? throw new InvalidOperationException("The contact photo isn't embedded.");
        using MemoryStream bytes = new();
        stream.CopyTo(bytes);
        return Convert.ToBase64String(bytes.ToArray());
    });

    /// <summary>The address people open to save the card, or null when the API's public address isn't set.</summary>
    public static string? Link(string apiBaseUrl) =>
        apiBaseUrl.Length > 0 ? apiBaseUrl.TrimEnd('/') + Path : null;

    public static string Build(ShopDetails shop, string siteUrl)
    {
        List<string> lines =
        [
            "BEGIN:VCARD",
            "VERSION:3.0",
            $"FN:{Escape(shop.Name)}",
            $"ORG:{Escape(shop.Name)}",
            $"TEL;TYPE=WORK,VOICE:{shop.Phone}",
            $"ADR;TYPE=WORK:;;{Escape(shop.Address.Street)};{Escape(shop.Address.City)};{Escape(shop.Address.State)};{Escape(shop.Address.PostalCode)};USA",
        ];
        if (siteUrl.Length > 0)
        {
            lines.Add($"URL:{siteUrl}");
        }

        lines.Add($"PHOTO;ENCODING=b;TYPE=PNG:{PhotoBase64.Value}");
        lines.Add("END:VCARD");
        return string.Concat(lines.Select(line => Fold(line) + LineBreak));
    }

    /// <summary>Commas, semicolons, backslashes and line breaks mean something in a vCard value.</summary>
    private static string Escape(string value) => value
        .Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace(";", "\\;", StringComparison.Ordinal)
        .Replace(",", "\\,", StringComparison.Ordinal)
        .Replace("\r\n", "\\n", StringComparison.Ordinal)
        .Replace("\n", "\\n", StringComparison.Ordinal);

    /// <summary>A line longer than 75 characters continues on the next line after one space.</summary>
    private static string Fold(string line)
    {
        if (line.Length <= MaxLineLength)
        {
            return line;
        }

        StringBuilder folded = new(line[..MaxLineLength]);
        for (int start = MaxLineLength; start < line.Length; start += MaxLineLength - 1)
        {
            folded.Append(LineBreak).Append(' ').Append(line, start, Math.Min(MaxLineLength - 1, line.Length - start));
        }

        return folded.ToString();
    }
}
