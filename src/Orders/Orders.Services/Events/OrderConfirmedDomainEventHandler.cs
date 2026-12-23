using Core.Cqrs.Domain.Events;
using MediatR;
using ShopDemo.Messaging;
using ShopDemo.Orders.Domain.OrderAggregate;

namespace ShopDemo.Orders.Services.Events;

/// <summary>Publica el evento de integración tras persistir la confirmación del pedido.</summary>
public sealed class OrderConfirmedDomainEventHandler(IEventPublisher publisher)
    : INotificationHandler<PostSaveEventDomain<OrderConfirmedEvent>>
{
    public Task Handle(PostSaveEventDomain<OrderConfirmedEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.EventData;
        var payload = new OrderConfirmedIntegrationEvent(
            e.OrderId,
            e.CustomerId,
            e.Total,
            e.Items.Select(i => new OrderLineIntegrationEvent(i.ProductId, i.Quantity, i.UnitPrice)).ToList());

        return publisher.PublishAsync(EventTypes.OrderConfirmed, "orders", payload, cancellationToken);
    }
}
