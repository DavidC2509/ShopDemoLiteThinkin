namespace ShopDemo.Messaging;

/// <summary>Publica eventos de integración hacia Azure Event Hubs o transporte local.</summary>
public interface IEventPublisher
{
    Task PublishAsync<T>(string eventType, string source, T payload, CancellationToken cancellationToken = default);
}

/// <summary>Procesa un evento de integración recibido.</summary>
public interface IIntegrationEventHandler
{
    Task HandleAsync(IntegrationEventEnvelope envelope, CancellationToken cancellationToken);
}

public sealed class MessagingOptions
{
    public const string SectionName = "Messaging";

    /// <summary>Cadena de conexión de Azure Event Hubs. Si está vacía, usa transporte local/HTTP.</summary>
    public string? EventHubsConnectionString { get; set; }

    public string EventHubName { get; set; } = "shopdemo-events";

    public string ConsumerGroup { get; set; } = "$Default";

    /// <summary>
    /// URLs HTTP opcionales a las que reenviar eventos en modo local/Docker sin Azure Event Hubs
    /// (ej. http://inventory:8080/api/inventory/events, http://analytics:8080/api/analytics/events).
    /// </summary>
    public List<string> LocalForwardUrls { get; set; } = [];
}
