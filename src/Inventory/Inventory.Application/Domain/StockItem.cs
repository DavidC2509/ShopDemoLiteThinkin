namespace ShopDemo.Inventory.Application.Domain;

/// <summary>Stock de un producto: existencias físicas y cantidad reservada.</summary>
public sealed class StockItem
{
    private StockItem()
    {
    }

    public StockItem(Guid productId, int onHand)
    {
        if (productId == Guid.Empty)
        {
            throw InventoryException.Invalid("productId es obligatorio.");
        }

        ProductId = productId;
        SetOnHand(onHand);
    }

    public Guid ProductId { get; private set; }

    public int OnHand { get; private set; }

    public int Reserved { get; private set; }

    public int Available => OnHand - Reserved;

    public void SetOnHand(int onHand)
    {
        if (onHand < 0)
        {
            throw InventoryException.Invalid("El stock no puede ser negativo.");
        }

        if (onHand < Reserved)
        {
            throw InventoryException.Conflict(
                $"No se puede fijar el stock en {onHand}: hay {Reserved} unidades reservadas.");
        }

        OnHand = onHand;
    }

    public void Adjust(int delta) => SetOnHand(checked(OnHand + delta));

    public void Reserve(int quantity)
    {
        EnsurePositive(quantity);
        if (quantity > Available)
        {
            throw InventoryException.Conflict(
                $"Stock insuficiente para el producto {ProductId}: disponible {Available}, solicitado {quantity}.");
        }

        Reserved += quantity;
    }

    public void ReleaseReserved(int quantity)
    {
        EnsurePositive(quantity);
        Reserved = Math.Max(0, Reserved - quantity);
    }

    /// <summary>Confirma la salida física del stock previamente reservado.</summary>
    public void CommitReserved(int quantity)
    {
        EnsurePositive(quantity);
        var toDeduct = Math.Min(quantity, Reserved);
        Reserved -= toDeduct;
        OnHand = Math.Max(0, OnHand - toDeduct);
    }

    private static void EnsurePositive(int quantity)
    {
        if (quantity <= 0)
        {
            throw InventoryException.Invalid("La cantidad debe ser mayor que cero.");
        }
    }
}
