using Square;
using ThadTheBarber.Api.Square.Models;

namespace ThadTheBarber.Api.Square.Mappers;

public static class CustomerMapper
{
    public static SquareCustomer ToSquareCustomer(this Customer customer) =>
        new(
            customer.Id ?? throw new InvalidOperationException("A Square customer has no id."),
            string.Join(' ', new[] { customer.GivenName, customer.FamilyName }.Where(part => !string.IsNullOrWhiteSpace(part))),
            customer.PhoneNumber,
            customer.ReferenceId == SquareCustomer.TimeOffReferenceId
        );
}
