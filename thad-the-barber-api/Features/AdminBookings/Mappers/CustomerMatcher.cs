using ThadTheBarber.Api.Common.Extensions;
using ThadTheBarber.Api.Features.AdminBookings.Models;
using ThadTheBarber.Api.Square.Models;

namespace ThadTheBarber.Api.Features.AdminBookings.Mappers;

/// <summary>
/// Picks the customers an owner's search finds. A query with no letters and exactly 10 digits (a leading 1 allowed)
/// matches the phone as it is written in Square; anything else matches the name, where every word typed must appear
/// somewhere in it, ignoring case, accents and extra spaces. Customers who share a name or a phone are all kept.
/// </summary>
public static class CustomerMatcher
{
    public const int MaxResults = 10;

    public static List<AdminCustomer> Find(IEnumerable<SquareCustomer> customers, string? query)
    {
        string collapsed = CustomerNames.Collapse(query);
        if (collapsed.Length == 0)
        {
            return [];
        }

        string? phone = collapsed.Any(char.IsLetter) ? null : PhoneNumbers.ToTenDigits(collapsed);
        Func<SquareCustomer, bool> isMatch = phone is null
            ? ToNameMatch(CustomerNames.Fold(collapsed))
            : customer => PhoneNumbers.ToTenDigits(customer.Phone) == phone;

        return [.. customers
            .Where(isMatch)
            .OrderBy(customer => CustomerNames.Fold(customer.Name), StringComparer.Ordinal)
            .ThenBy(customer => PhoneNumbers.ToTenDigits(customer.Phone), StringComparer.Ordinal)
            .Take(MaxResults)
            .Select(customer => customer.ToAdminCustomer())];
    }

    private static Func<SquareCustomer, bool> ToNameMatch(string foldedQuery)
    {
        string[] words = foldedQuery.Split(' ');
        return customer =>
        {
            string name = CustomerNames.Fold(customer.Name);
            return words.All(word => name.Contains(word, StringComparison.Ordinal));
        };
    }

    public static AdminCustomer ToAdminCustomer(this SquareCustomer customer) =>
        new(
            customer.Id,
            CustomerNames.Collapse(customer.Name),
            PhoneNumbers.ToE164(customer.Phone)
        );
}
