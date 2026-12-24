using ThadTheBarber.Api.Common.Extensions;
using ThadTheBarber.Api.Features.Booking.Models;
using ThadTheBarber.Api.Square.Models;

namespace ThadTheBarber.Api.Features.Booking.Mappers;

public static class BookingDtoMapper
{
    public static BookingConfirmation ToBookingConfirmationDto(this Appointment appointment, string manageToken) => new(
        appointment.Id,
        appointment.StartAt,
        manageToken
    );

    public static FoundBooking ToFoundBookingDto(this Appointment appointment, string manageToken) => new(
        appointment.Id,
        appointment.StartAt,
        manageToken
    );

    public static ManagedBooking ToManagedBookingDto(this Appointment appointment, bool canChange, SquareCustomer? customer) => new(
        appointment.Id,
        appointment.StartAt,
        appointment.IsCancelled,
        canChange,
        customer?.Name,
        PhoneNumbers.ToE164(customer?.Phone) ?? customer?.Phone,
        appointment.CustomerNote,
        canChange && appointment.IsMadeOnThisSite
    );
}
