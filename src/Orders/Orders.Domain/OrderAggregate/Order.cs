using Core.Cqrs.Domain;
using Core.Cqrs.Domain.Domain;

namespace ShopDemo.Orders.Domain.OrderAggregate;

public sealed class Order : DomainEventEntity, IAggregateRoot
{
    private readonly List<OrderItem> _items = [];

    // Requerido por EF Core.
    private Order()
    {
    }

    public Guid CustomerId { get; private set; }

    public OrderStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ConfirmedAt { get; private set; }

    public IReadOnlyCollection<OrderItem> Items => _items.AsReadOnly();

    public decimal Total => _items.Sum(i => i.Subtotal);

    public static Order Create(Guid customerId, IEnumerable<OrderItem> items, TimeProvider? clock = null)
    {
        if (customerId == Guid.Empty)
        {
            throw OrdersException.Invalid("customerId", "El cliente es obligatorio.");
        }

        var order = new Order
        {
            Id = Guid.CreateVersion7(),
            CustomerId = customerId,
            Status = OrderStatus.Pending,
            CreatedAt = (clock ?? TimeProvider.System).GetUtcNow()
        };

        foreach (var item in items)
        {
            order.AddItem(item);
        }

        if (order._items.Count == 0)
        {
            throw OrdersException.Invalid("items", "El pedido debe tener al menos un producto.");
        }

        return order;
    }

    /// <summary>Un pedido solo puede confirmarse mientras está pendiente.</summary>
    public void EnsureCanConfirm()
    {
        if (Status != OrderStatus.Pending)
        {
            throw OrdersException.Conflict($"El pedido está {Status} y no puede confirmarse.");
        }
    }

    public void Confirm(TimeProvider? clock = null)
    {
        EnsureCanConfirm();
        Status = OrderStatus.Confirmed;
        ConfirmedAt = (clock ?? TimeProvider.System).GetUtcNow();
        var items = _items.Select(i => new OrderConfirmedItem(i.ProductId, i.Quantity, i.UnitPrice)).ToList();
        AddPostSaveDomainEvent(new OrderConfirmedEvent(Id, CustomerId, Total, items));
    }

    public void Cancel()
    {
        if (Status == OrderStatus.Cancelled)
        {
            throw OrdersException.Conflict("El pedido ya está cancelado.");
        }

        Status = OrderStatus.Cancelled;
    }

    private void AddItem(OrderItem item)
    {
        var index = _items.FindIndex(i => i.ProductId == item.ProductId);
        if (index < 0)
        {
            _items.Add(item);
        }
        else
        {
            _items[index] = _items[index].WithAddedQuantity(item.Quantity);
        }
    }
}
