using ThadTheBarber.Api.Features.AdminTimeOff.Services;

namespace ThadTheBarber.Api.Features.AdminTimeOff.Configuration;

public static class AdminTimeOffSetup
{
    public static IServiceCollection AddAdminTimeOff(this IServiceCollection services)
    {
        services.AddSingleton<AdminTimeOffService>();
        return services;
    }
}
