namespace ThadTheBarber.Api.Features.AdminBookings.Models;

/// <summary>A customer to create when the booking is made (BR-09): a name of at least 2 characters and a 10-digit US phone in E.164.</summary>
public sealed record NewCustomerRequest(
    string Name,
    string Phone
);
