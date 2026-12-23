using Core.Cqrs.Domain.Repository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ShopDemo.Orders.Command.Clients;
using ShopDemo.Orders.Command.Database;
using ShopDemo.Orders.Domain.Ports;

namespace ShopDemo.Orders.Command;

public static class StartupSetup
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, string connectionString, Uri catalogBaseUrl, Uri inventoryBaseUrl)
    {
        services.AddDbContext<OrdersDbContext>(options =>
            options.UseSqlServer(connectionString, x => x.EnableRetryOnFailure()));

        services.AddScoped(typeof(IRepository<>), typeof(EfRepository<>));
        services.AddScoped(typeof(IReadRepository<>), typeof(EfRepository<>));

        services.AddHttpClient<ICatalogClient, CatalogClient>(c => c.BaseAddress = catalogBaseUrl);
        services.AddHttpClient<IInventoryClient, InventoryClient>(c => c.BaseAddress = inventoryBaseUrl);
        return services;
    }

    /// <summary>Crea el esquema si no existe (reintenta mientras SQL Server arranca). Producción: usar migraciones.</summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<OrdersDbContext>>();

        const int maxAttempts = 15;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                if (db.Database.IsRelational())
                {
                    await db.Database.MigrateAsync(cancellationToken);
                }
                else
                {
                    await db.Database.EnsureCreatedAsync(cancellationToken);
                }
                return;
            }
            catch (Exception ex) when (attempt < maxAttempts)
            {
                logger.LogWarning(ex, "Base de datos no disponible (intento {Attempt}/{Max}); reintentando.", attempt, maxAttempts);
                await Task.Delay(TimeSpan.FromSeconds(3), cancellationToken);
            }
        }
    }
}
