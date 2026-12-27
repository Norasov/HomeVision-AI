using HomeVision.Application.Mapping;
using HomeVision.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace HomeVision.Application;

public static class DependencyInjection
{
    /// <summary>Регистрирует слой Application. Без ключа AutoMapper работает, но пишет предупреждение в журнал.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services, string? autoMapperLicenseKey = null)
    {
        services.AddAutoMapper(c =>
        {
            c.LicenseKey = autoMapperLicenseKey;
            c.AddProfile<PlanProfile>();
            c.AddProfile<RoomTypeProfile>();
        });
        services.AddScoped<IDemoService, DemoService>();
        services.AddScoped<IRoomTypeService, RoomTypeService>();
        return services;
    }
}
