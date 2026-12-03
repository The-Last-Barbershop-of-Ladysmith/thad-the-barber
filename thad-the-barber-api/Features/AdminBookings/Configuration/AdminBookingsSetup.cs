using ThadTheBarber.Api.Features.AdminBookings.Services;

namespace ThadTheBarber.Api.Features.AdminBookings.Configuration;

public static class AdminBookingsSetup
{
    public static IServiceCollection AddAdminBookings(this IServiceCollection services)
    {
        services.AddSingleton<CustomerDirectory>();
        services.AddSingleton<AdminBookingsService>();
        return services;
    }
}
