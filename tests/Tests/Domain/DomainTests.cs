using ShopDemo.Catalog.Domain;
using ShopDemo.Catalog.Domain.ProductAggregate;
using ShopDemo.Orders.Domain;
using ShopDemo.Orders.Domain.OrderAggregate;

namespace ShopDemo.Tests.Domain;

public sealed class ProductTests
{
    [Fact]
    public void Constructor_normalizes_sku_and_trims_name()
    {
        var p = new Product(" ab-1 ", "  Teclado ", null, 10.555m, "Perifericos");

        Assert.Equal("AB-1", p.Sku);
        Assert.Equal("Teclado", p.Name);
        Assert.Equal(10.56m, p.Price);
        Assert.True(p.IsActive);
        Assert.NotEqual(Guid.Empty, p.Id);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Constructor_rejects_non_positive_price(decimal price)
    {
        var ex = Assert.Throws<CatalogException>(() => new Product("S1", "N", null, price, "C"));
        Assert.Equal(400, ex.HttpStatusCode);
    }

    [Fact]
    public void Constructor_rejects_blank_name()
        => Assert.Throws<CatalogException>(() => new Product("S1", "  ", null, 1m, "C"));

    [Fact]
    public void Deactivate_marks_product_inactive()
    {
        var p = new Product("S1", "N", null, 1m, "C");
        p.Deactivate();
        Assert.False(p.IsActive);
    }
}

public sealed class OrderTests
{
    private static OrderItem Item(Guid productId, int qty = 1, decimal price = 10m)
        => new(productId, "SKU", "Producto", price, qty);

    [Fact]
    public void Create_merges_duplicate_products_and_computes_total()
    {
        var pid = Guid.NewGuid();
        var order = Order.Create(Guid.NewGuid(), [Item(pid, 2), Item(pid, 3), Item(Guid.NewGuid(), 1, 5m)]);

        Assert.Equal(2, order.Items.Count);
        Assert.Equal(5 * 10m + 5m, order.Total);
        Assert.Equal(OrderStatus.Pending, order.Status);
    }

    [Fact]
    public void Create_requires_items()
    {
        var ex = Assert.Throws<OrdersException>(() => Order.Create(Guid.NewGuid(), []));
        Assert.Equal(400, ex.HttpStatusCode);
    }

    [Fact]
    public void Confirm_raises_post_save_event_and_cannot_repeat()
    {
        var order = Order.Create(Guid.NewGuid(), [Item(Guid.NewGuid())]);

        order.Confirm();

        Assert.Equal(OrderStatus.Confirmed, order.Status);
        Assert.NotNull(order.ConfirmedAt);
        Assert.Single(order.DomainEventsPost);
        var ex = Assert.Throws<OrdersException>(() => order.Confirm());
        Assert.Equal(409, ex.HttpStatusCode);
    }

    [Fact]
    public void Item_rejects_invalid_quantity()
        => Assert.Throws<OrdersException>(() => Item(Guid.NewGuid(), qty: 0));
}
