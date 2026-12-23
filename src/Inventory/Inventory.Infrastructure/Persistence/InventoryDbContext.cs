using Microsoft.EntityFrameworkCore;
using ShopDemo.Inventory.Application.Domain;

namespace ShopDemo.Inventory.Infrastructure.Persistence;

public sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : DbContext(options)
{
    public DbSet<StockItem> StockItems => Set<StockItem>();

    public DbSet<Reservation> Reservations => Set<Reservation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<StockItem>(b =>
        {
            b.ToTable("StockItems");
            b.HasKey(x => x.ProductId);
            b.Property(x => x.ProductId).ValueGeneratedNever();
            b.Ignore(x => x.Available);
            // Concurrencia optimista sin contaminar el dominio.
            b.Property<byte[]>("RowVersion").IsRowVersion();
        });

        modelBuilder.Entity<Reservation>(b =>
        {
            b.ToTable("Reservations");
            b.HasKey(x => x.OrderId);
            b.Property(x => x.OrderId).ValueGeneratedNever();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            b.OwnsMany(x => x.Lines, l =>
            {
                l.ToTable("ReservationLines");
                l.WithOwner().HasForeignKey("OrderId");
                l.Property<int>("Id");
                l.HasKey("Id");
            });
            b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
        });
    }
}
