using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ShopDemo.Inventory.Infrastructure.Persistence;

/// <summary>Permite generar migraciones con <c>dotnet ef</c> sin levantar la API ni SQL Server.</summary>
public sealed class InventoryDbContextFactory : IDesignTimeDbContextFactory<InventoryDbContext>
{
    public InventoryDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<InventoryDbContext>()
            .UseSqlServer("Server=localhost,14333;Database=ShopDemoInventory;User Id=sa;Password=DesignTime_Only!;TrustServerCertificate=True")
            .Options;

        return new InventoryDbContext(options);
    }
}
