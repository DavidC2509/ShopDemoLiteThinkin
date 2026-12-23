using Microsoft.Extensions.Logging;
using ShopDemo.Inventory.Application.Ports.In;
using ShopDemo.Messaging;

namespace ShopDemo.Inventory.Infrastructure.Messaging;

/// <summary>
/// Adaptador de entrada por mensajería (Hito 5):
/// - <c>catalog.product.created</c>: crea stock inicial automático (auto-stock).
/// - <c>orders.order.confirmed</c>: consolida la reserva descontando stock físico.
/// </summary>
public sealed class InventoryIntegrationEventHandler(
    IInventoryService inventory,
    IEventPublisher publisher,
    ILogger<InventoryIntegrationEventHandler> logger) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEventEnvelope envelope, CancellationToken cancellationToken)
    {
        switch (envelope.EventType)
        {
            case EventTypes.ProductCreated:
                var created = envelope.DeserializePayload<ProductCreatedIntegrationEvent>();
                if (created is null)
                {
                    return;
                }

                var stock = await inventory.EnsureInitialStockAsync(created.ProductId, created.InitialStock, cancellationToken);
                logger.LogInformation("Auto-stock aplicado a producto {ProductId}: OnHand={OnHand}.",
                    created.ProductId, stock.OnHand);

                await publisher.PublishAsync(
                    EventTypes.StockUpdated,
                    "inventory",
                    new StockUpdatedIntegrationEvent(stock.ProductId, stock.OnHand, stock.Reserved, stock.Available, "auto-stock"),
                    cancellationToken);
                break;

            case EventTypes.OrderConfirmed:
                var confirmed = envelope.DeserializePayload<OrderConfirmedIntegrationEvent>();
                if (confirmed is null)
                {
                    return;
                }

                await inventory.CommitReservationAsync(confirmed.OrderId, cancellationToken);
                logger.LogInformation("Reserva consolidada para pedido confirmado {OrderId}.", confirmed.OrderId);
                break;
        }
    }
}
