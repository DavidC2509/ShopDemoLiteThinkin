using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ShopDemo.Inventory.Application;
using ShopDemo.Inventory.Application.Ports.In;
using ShopDemo.Inventory.Application.Ports.Out;
using ShopDemo.Inventory.Infrastructure.Persistence;

namespace ShopDemo.Inventory.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Cablea puertos -> adaptadores (composition root).</summary>
    public static IServiceCollection AddInventory(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<InventoryDbContext>(options =>
            options.UseSqlServer(connectionString, x => x.EnableRetryOnFailure()));

        services.AddScoped<EfInventoryStore>();
        services.AddScoped<IStockRepository>(sp => sp.GetRequiredService<EfInventoryStore>());
        services.AddScoped<IReservationRepository>(sp => sp.GetRequiredService<EfInventoryStore>());
        services.AddScoped<IInventoryUnitOfWork>(sp => sp.GetRequiredService<EfInventoryStore>());

        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IInventoryService, InventoryService>();
        return services;
    }

    /// <summary>Crea el esquema si no existe (reintenta mientras SQL Server arranca). Producción: usar migraciones.</summary>
    public static async Task InitializeInventoryDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<InventoryDbContext>>();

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
