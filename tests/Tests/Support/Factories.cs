using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShopDemo.Catalog.Api.Controllers;
using ShopDemo.Catalog.Command.Database;
using ShopDemo.Inventory.Api;
using ShopDemo.Inventory.Infrastructure.Persistence;
using ShopDemo.Orders.Api.Controllers;
using ShopDemo.Orders.Command.Clients;
using ShopDemo.Orders.Command.Database;
using ShopDemo.Orders.Domain.Ports;

namespace ShopDemo.Tests.Support;

internal static class TestDb
{
    /// <summary>Reemplaza SQL Server por EF InMemory en el contenedor de pruebas.</summary>
    public static void UseInMemory<TContext>(IServiceCollection services, string name) where TContext : DbContext
    {
        var toRemove = services.Where(d =>
                d.ServiceType == typeof(DbContextOptions<TContext>)
                || d.ServiceType == typeof(DbContextOptions)
                || (d.ServiceType.IsGenericType
                    && d.ServiceType.GetGenericTypeDefinition().Name.StartsWith("IDbContextOptionsConfiguration", StringComparison.Ordinal)
                    && d.ServiceType.GenericTypeArguments[0] == typeof(TContext)))
            .ToList();

        foreach (var descriptor in toRemove)
        {
            services.Remove(descriptor);
        }

        services.AddDbContext<TContext>(o => o.UseInMemoryDatabase(name));
    }

}

public sealed class CatalogFactory : WebApplicationFactory<ProductsController>
{
    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        => builder.ConfigureServices(s => TestDb.UseInMemory<CatalogDbContext>(s, $"catalog-{Guid.NewGuid()}"));

    public HttpClient CreateApiClient()
    {
        var client = CreateClient();
        using var scope = Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.EnsureCreated();
        return client;
    }
}

public sealed class InventoryFactory : WebApplicationFactory<InventoryExceptionHandler>
{
    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        => builder.ConfigureServices(s => TestDb.UseInMemory<InventoryDbContext>(s, $"inventory-{Guid.NewGuid()}"));

    public HttpClient CreateApiClient()
    {
        var client = CreateClient();
        using var scope = Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<InventoryDbContext>().Database.EnsureCreated();
        return client;
    }
}

/// <summary>Orders cuyos puertos HTTP apuntan a las instancias de prueba de Catalog e Inventory.</summary>
public sealed class OrdersFactory(CatalogFactory catalog, InventoryFactory inventory) : WebApplicationFactory<OrdersController>
{
    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        => builder.ConfigureServices(s =>
        {
            TestDb.UseInMemory<OrdersDbContext>(s, $"orders-{Guid.NewGuid()}");
            s.RemoveAll<ICatalogClient>();
            s.RemoveAll<IInventoryClient>();
            s.AddSingleton<ICatalogClient>(_ => new CatalogClient(catalog.CreateApiClient()));
            s.AddSingleton<IInventoryClient>(_ => new InventoryClient(inventory.CreateApiClient()));
        });

    public HttpClient CreateApiClient()
    {
        var client = CreateClient();
        using var scope = Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<OrdersDbContext>().Database.EnsureCreated();
        return client;
    }
}
