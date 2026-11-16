using DispenseDesk.Data;
using DispenseDesk.Domain.Dispensing;
using Microsoft.Extensions.DependencyInjection;

namespace DispenseDesk.Core;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDispenseDeskCore(
        this IServiceCollection services,
        DatabaseOptions databaseOptions,
        PbsSettings pbsSettings)
    {
        services.AddDispenseDeskData(databaseOptions);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(pbsSettings);
        services.AddTransient<CatalogService>();
        services.AddTransient<SaleService>();
        services.AddTransient<DispenseService>();
        services.AddTransient<InventoryService>();
        services.AddTransient<ActivityService>();
        return services;
    }
}
