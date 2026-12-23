using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Azure.Messaging.EventHubs;
using Azure.Messaging.EventHubs.Consumer;
using Azure.Messaging.EventHubs.Producer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ShopDemo.Messaging;

/// <summary>Bus en memoria para pruebas y modo desarrollo sin credenciales de Azure.</summary>
public sealed class InMemoryEventBus
{
    private readonly Channel<IntegrationEventEnvelope> _channel = Channel.CreateUnbounded<IntegrationEventEnvelope>();

    public ValueTask WriteAsync(IntegrationEventEnvelope envelope, CancellationToken cancellationToken)
        => _channel.Writer.WriteAsync(envelope, cancellationToken);

    public IAsyncEnumerable<IntegrationEventEnvelope> ReadAllAsync(CancellationToken cancellationToken)
        => _channel.Reader.ReadAllAsync(cancellationToken);
}

/// <summary>
/// Publicador dual: si <see cref="MessagingOptions.EventHubsConnectionString"/> está configurada,
/// envía a Azure Event Hubs; en caso contrario publica en el bus local y reenvía a <see cref="MessagingOptions.LocalForwardUrls"/>.
/// </summary>
public sealed class ShopDemoEventPublisher(
    IOptions<MessagingOptions> options,
    InMemoryEventBus localBus,
    IHttpClientFactory httpClientFactory,
    ILogger<ShopDemoEventPublisher> logger,
    TimeProvider? clock = null) : IEventPublisher, IAsyncDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private EventHubProducerClient? _producer;
    private readonly SemaphoreSlim _initLock = new(1, 1);

    public async Task PublishAsync<T>(string eventType, string source, T payload, CancellationToken cancellationToken = default)
    {
        var envelope = IntegrationEventEnvelope.Create(eventType, source, payload, clock);
        var opts = options.Value;

        if (!string.IsNullOrWhiteSpace(opts.EventHubsConnectionString))
        {
            await PublishToEventHubsAsync(envelope, opts, cancellationToken).ConfigureAwait(false);
            return;
        }

        await localBus.WriteAsync(envelope, cancellationToken).ConfigureAwait(false);

        if (opts.LocalForwardUrls.Count > 0)
        {
            var client = httpClientFactory.CreateClient("ShopDemoEventForwarder");
            foreach (var url in opts.LocalForwardUrls)
            {
                try
                {
                    using var response = await client.PostAsJsonAsync(url, envelope, cancellationToken).ConfigureAwait(false);
                    if (!response.IsSuccessStatusCode)
                    {
                        logger.LogWarning("Reenvío local de {EventType} a {Url} devolvió {Status}.",
                            eventType, url, (int)response.StatusCode);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning(ex, "No se pudo reenviar {EventType} a {Url}.", eventType, url);
                }
            }
        }
    }

    private async Task PublishToEventHubsAsync(
        IntegrationEventEnvelope envelope, MessagingOptions opts, CancellationToken cancellationToken)
    {
        var producer = await GetOrCreateProducerAsync(opts, cancellationToken).ConfigureAwait(false);
        using var batch = await producer.CreateBatchAsync(cancellationToken).ConfigureAwait(false);

        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(envelope, JsonOptions));
        var data = new EventData(bytes);
        data.Properties["EventType"] = envelope.EventType;
        data.Properties["Source"] = envelope.Source;
        data.Properties["EventId"] = envelope.EventId.ToString();

        if (!batch.TryAdd(data))
        {
            throw new InvalidOperationException($"El evento {envelope.EventType} supera el tamaño máximo del lote de Event Hubs.");
        }

        await producer.SendAsync(batch, cancellationToken).ConfigureAwait(false);
        logger.LogInformation("Evento {EventType} ({EventId}) publicado en Event Hub {Hub}.",
            envelope.EventType, envelope.EventId, opts.EventHubName);
    }

    private async Task<EventHubProducerClient> GetOrCreateProducerAsync(MessagingOptions opts, CancellationToken cancellationToken)
    {
        if (_producer is not null)
        {
            return _producer;
        }

        await _initLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _producer ??= new EventHubProducerClient(opts.EventHubsConnectionString, opts.EventHubName);
            return _producer;
        }
        finally
        {
            _initLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_producer is not null)
        {
            await _producer.DisposeAsync().ConfigureAwait(false);
        }

        _initLock.Dispose();
    }
}

/// <summary>Consumidor en segundo plano: lee de Azure Event Hubs si está configurado o del bus local en memoria.</summary>
public sealed class EventConsumerBackgroundService(
    IOptions<MessagingOptions> options,
    InMemoryEventBus localBus,
    IServiceScopeFactory scopeFactory,
    ILogger<EventConsumerBackgroundService> logger) : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var opts = options.Value;
        if (!string.IsNullOrWhiteSpace(opts.EventHubsConnectionString))
        {
            await ConsumeEventHubsAsync(opts, stoppingToken).ConfigureAwait(false);
        }
        else
        {
            await ConsumeInMemoryAsync(stoppingToken).ConfigureAwait(false);
        }
    }

    private async Task ConsumeInMemoryAsync(CancellationToken stoppingToken)
    {
        await foreach (var envelope in localBus.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            await DispatchAsync(envelope, stoppingToken).ConfigureAwait(false);
        }
    }

    private async Task ConsumeEventHubsAsync(MessagingOptions opts, CancellationToken stoppingToken)
    {
        await using var consumer = new EventHubConsumerClient(
            opts.ConsumerGroup, opts.EventHubsConnectionString, opts.EventHubName);

        logger.LogInformation("Consumidor conectado a Event Hub {Hub} (grupo {Group}).", opts.EventHubName, opts.ConsumerGroup);

        await foreach (var partitionEvent in consumer.ReadEventsAsync(startReadingAtEarliestEvent: false, cancellationToken: stoppingToken).ConfigureAwait(false))
        {
            try
            {
                var json = Encoding.UTF8.GetString(partitionEvent.Data.EventBody.ToMemory().Span);
                var envelope = JsonSerializer.Deserialize<IntegrationEventEnvelope>(json, JsonOptions);
                if (envelope is not null)
                {
                    await DispatchAsync(envelope, stoppingToken).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Error procesando evento de partición {Partition}.", partitionEvent.Partition.PartitionId);
            }
        }
    }

    private async Task DispatchAsync(IntegrationEventEnvelope envelope, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var handlers = scope.ServiceProvider.GetServices<IIntegrationEventHandler>();
        foreach (var handler in handlers)
        {
            try
            {
                await handler.HandleAsync(envelope, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Handler {Handler} falló al procesar {EventType} ({EventId}).",
                    handler.GetType().Name, envelope.EventType, envelope.EventId);
            }
        }
    }
}

public static class MessagingServiceCollectionExtensions
{
    /// <summary>Registra publicación de eventos (Azure Event Hubs o bus local/HTTP).</summary>
    public static IServiceCollection AddShopDemoMessaging(
        this IServiceCollection services, Microsoft.Extensions.Configuration.IConfiguration configuration)
    {
        services.Configure<MessagingOptions>(configuration.GetSection(MessagingOptions.SectionName));
        services.AddSingleton<InMemoryEventBus>();
        services.AddHttpClient("ShopDemoEventForwarder", c => c.Timeout = TimeSpan.FromSeconds(5));
        services.AddSingleton<IEventPublisher, ShopDemoEventPublisher>();
        return services;
    }

    /// <summary>Activa el consumidor en segundo plano y registra un handler de eventos.</summary>
    public static IServiceCollection AddIntegrationEventHandler<THandler>(this IServiceCollection services)
        where THandler : class, IIntegrationEventHandler
    {
        services.AddScoped<IIntegrationEventHandler, THandler>();
        if (!services.Any(d => d.ImplementationType == typeof(EventConsumerBackgroundService)))
        {
            services.AddHostedService<EventConsumerBackgroundService>();
        }

        return services;
    }
}
