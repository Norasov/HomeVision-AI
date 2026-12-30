using HomeVision.Application.Generation;
using HomeVision.Application.Mapping;
using HomeVision.Application.Services;
using HomeVision.Domain.Planning;
using HomeVision.Domain.Rules;
using Microsoft.Extensions.DependencyInjection;

namespace HomeVision.Application;

public static class DependencyInjection
{
    /// <summary>Регистрирует слой Application. Без ключа AutoMapper работает, но пишет предупреждение в журнал.</summary>
    public static IServiceCollection AddApplication(
        this IServiceCollection services, GenerationSettings generationSettings, string? autoMapperLicenseKey = null)
    {
        services.AddAutoMapper(c =>
        {
            c.LicenseKey = autoMapperLicenseKey;
            c.AddProfile<PlanProfile>();
            c.AddProfile<RoomTypeProfile>();
            c.AddProfile<GenerationProfile>();
            c.AddProfile<ProjectProfile>();
            c.AddProfile<ListingProfile>();
        });
        services.AddScoped<IDemoService, DemoService>();
        services.AddScoped<IRoomTypeService, RoomTypeService>();
        services.AddScoped<IRunService, RunService>();
        services.AddScoped<IProjectService, ProjectService>();
        services.AddScoped<IAssistantService, AssistantService>();
        services.AddScoped<IListingCatalogService, ListingCatalogService>();
        services.AddScoped<IListingService, ListingService>();
        services.AddScoped<IAccessRequestService, AccessRequestService>();

        services.AddSingleton<AppearanceCatalog>();

        // У генератора, стратегий и проверок нет состояния, поэтому один экземпляр на приложение
        services.AddSingleton(generationSettings);
        services.AddSingleton<IPlanGenerator, PlanGenerator>();

        // Запуск занимает Parallelism ядер. Ожидание вместе с пределом генератора (10 + 10 с) короче, чем ждёт сайт (22 с)
        services.AddSingleton(new GenerationQueue(
            Math.Max(1, Environment.ProcessorCount / generationSettings.Parallelism), maxWait: TimeSpan.FromSeconds(10)));
        services.AddSingleton<ILayoutStrategy, TemplateLayoutStrategy>();
        services.AddSingleton<ILayoutStrategy, SlicingLayoutStrategy>();
        services.AddSingleton<IPlanRule, BoundsRule>();
        services.AddSingleton<IPlanRule, RequiredRoomsRule>();
        services.AddSingleton<IPlanRule, RoomSizeRule>();
        services.AddSingleton<IPlanRule, AccessRule>();
        services.AddSingleton<IPlanRule, PrivacyRule>();
        services.AddSingleton<IPlanRule, WindowRule>();
        services.AddSingleton<IPlanRule, StairsRule>();
        services.AddSingleton<IPlanRule, SiteAccessRule>();
        services.AddSingleton<IPlanRule, HouseMarginRule>();
        return services;
    }
}
