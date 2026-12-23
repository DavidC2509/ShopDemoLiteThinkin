using System.Text.Json;

namespace ShopDemo.Messaging;

public static class EventTypes
{
    public const string ProductCreated = "catalog.product.created";
    public const string OrderConfirmed = "orders.order.confirmed";
    public const string OrderCancelled = "orders.order.cancelled";
    public const string StockUpdated = "inventory.stock.updated";
}

/// <summary>Sobre estándar para eventos de integración en Event Hubs o transporte local.</summary>
public sealed record IntegrationEventEnvelope(
    Guid EventId,
    string EventType,
    string Source,
    DateTimeOffset OccurredAtUtc,
    string PayloadJson)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static IntegrationEventEnvelope Create<T>(string eventType, string source, T payload, TimeProvider? clock = null)
        => new(
            Guid.CreateVersion7(),
            eventType,
            source,
            (clock ?? TimeProvider.System).GetUtcNow(),
            JsonSerializer.Serialize(payload, JsonOptions));

    public T? DeserializePayload<T>()
        => JsonSerializer.Deserialize<T>(PayloadJson, JsonOptions);
}

public sealed record ProductCreatedIntegrationEvent(
    Guid ProductId,
    string Sku,
    string Name,
    decimal Price,
    string Category,
    int InitialStock = 10);

public sealed record OrderLineIntegrationEvent(Guid ProductId, int Quantity, decimal UnitPrice);

public sealed record OrderConfirmedIntegrationEvent(
    Guid OrderId,
    Guid CustomerId,
    decimal Total,
    IReadOnlyList<OrderLineIntegrationEvent> Items);

public sealed record OrderCancelledIntegrationEvent(Guid OrderId, Guid CustomerId);

public sealed record StockUpdatedIntegrationEvent(
    Guid ProductId,
    int OnHand,
    int Reserved,
    int Available,
    string Reason);
