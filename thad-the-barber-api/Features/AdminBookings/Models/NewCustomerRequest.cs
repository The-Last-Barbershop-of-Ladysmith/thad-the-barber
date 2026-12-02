namespace ThadTheBarber.Api.Features.AdminBookings.Models;

public sealed record NewCustomerRequest(
    string Name,
    string Phone
);
