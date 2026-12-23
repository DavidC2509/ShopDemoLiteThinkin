using Core.Cqrs.Domain.Repository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ShopDemo.Catalog.Command.Database;

namespace ShopDemo.Catalog.Command;

public static class StartupSetup
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<CatalogDbContext>(options =>
            options.UseSqlServer(connectionString, x => x.EnableRetryOnFailure()));

        services.AddScoped(typeof(IRepository<>), typeof(EfRepository<>));
        services.AddScoped(typeof(IReadRepository<>), typeof(EfRepository<>));
        return services;
    }

    /// <summary>
    /// Crea el esquema si no existe (reintenta mientras SQL Server arranca).
    /// Para producción reemplazar por migraciones EF Core.
    /// </summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<CatalogDbContext>>();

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
