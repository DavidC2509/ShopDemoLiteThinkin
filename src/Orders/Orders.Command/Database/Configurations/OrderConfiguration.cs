using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShopDemo.Orders.Domain.OrderAggregate;

namespace ShopDemo.Orders.Command.Database.Configurations;

public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.CustomerId).IsRequired();
        builder.HasIndex(x => x.CustomerId);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();

        // Infraestructura de eventos de dominio: no se persiste.
        builder.Ignore(x => x.DomainEventsPre);
        builder.Ignore(x => x.DomainEventsPost);
        builder.Ignore(x => x.Total);

        builder.OwnsMany(x => x.Items, items =>
        {
            items.ToTable("OrderItems");
            items.WithOwner().HasForeignKey("OrderId");
            items.Property<int>("Id");
            items.HasKey("Id");
            items.Property(i => i.Sku).HasMaxLength(50).IsRequired();
            items.Property(i => i.ProductName).HasMaxLength(200).IsRequired();
            items.Property(i => i.UnitPrice).HasPrecision(18, 2);
            items.Ignore(i => i.Subtotal);
        });
        builder.Navigation(x => x.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
