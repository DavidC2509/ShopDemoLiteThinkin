using MediatR;

namespace ShopDemo.Orders.Domain.OrderAggregate;

public sealed record OrderConfirmedItem(Guid ProductId, int Quantity, decimal UnitPrice);

/// <summary>Evento de dominio publicado tras persistir la confirmación (Hito 5: mensajería).</summary>
public sealed record OrderConfirmedEvent(
    Guid OrderId,
    Guid CustomerId,
    decimal Total,
    IReadOnlyList<OrderConfirmedItem> Items) : INotification;
