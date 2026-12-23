namespace ShopDemo.Orders.Domain.OrderAggregate;

/// <summary>Línea de pedido: snapshot del producto al momento de la compra.</summary>
public sealed class OrderItem
{
    private OrderItem()
    {
        Sku = string.Empty;
        ProductName = string.Empty;
    }

    public OrderItem(Guid productId, string sku, string productName, decimal unitPrice, int quantity)
    {
        if (quantity is < 1 or > 1000)
        {
            throw OrdersException.Invalid("quantity", "La cantidad debe estar entre 1 y 1000.");
        }

        if (unitPrice <= 0)
        {
            throw OrdersException.Invalid("unitPrice", "El precio unitario debe ser mayor que cero.");
        }

        ProductId = productId;
        Sku = sku;
        ProductName = productName;
        UnitPrice = unitPrice;
        Quantity = quantity;
    }

    public Guid ProductId { get; private set; }

    public string Sku { get; private set; }

    public string ProductName { get; private set; }

    public decimal UnitPrice { get; private set; }

    public int Quantity { get; private set; }

    public decimal Subtotal => UnitPrice * Quantity;

    internal OrderItem WithAddedQuantity(int extra)
        => new(ProductId, Sku, ProductName, UnitPrice, Quantity + extra);
}
