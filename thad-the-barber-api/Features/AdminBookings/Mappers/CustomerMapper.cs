using ThadTheBarber.Api.Common.Extensions;
using ThadTheBarber.Api.Features.AdminBookings.Models;
using ThadTheBarber.Api.Square.Models;

namespace ThadTheBarber.Api.Features.AdminBookings.Mappers;

public static class CustomerMapper
{
    public static AdminCustomer ToAdminCustomer(this SquareCustomer customer) =>
        new(
            customer.Id,
            CustomerNames.Collapse(customer.Name),
            PhoneNumbers.ToE164(customer.Phone)
        );
}
