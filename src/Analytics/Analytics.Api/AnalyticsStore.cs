using System.Collections.Concurrent;
using ShopDemo.Messaging;

namespace ShopDemo.Analytics.Api;

public sealed record AnalyticsEventRecord(
    Guid EventId,
    string EventType,
    string Source,
    DateTimeOffset OccurredAtUtc,
    DateTimeOffset RecordedAtUtc,
    string PayloadJson);

public sealed record AnalyticsSummary(
    int TotalEvents,
    IReadOnlyDictionary<string, int> ByEventType,
    IReadOnlyDictionary<string, int> BySource);

/// <summary>Almacén en memoria acotado e idempotente por EventId para eventos de analítica (Hito 6).</summary>
public sealed class AnalyticsEventStore(TimeProvider clock)
{
    private const int MaxEvents = 1000;
    private readonly ConcurrentDictionary<Guid, AnalyticsEventRecord> _byId = new();
    private readonly ConcurrentQueue<Guid> _order = new();

    public bool Record(IntegrationEventEnvelope envelope)
    {
        var record = new AnalyticsEventRecord(
            envelope.EventId,
            envelope.EventType,
            envelope.Source,
            envelope.OccurredAtUtc,
            clock.GetUtcNow(),
            envelope.PayloadJson);

        if (!_byId.TryAdd(envelope.EventId, record))
        {
            return false;
        }

        _order.Enqueue(envelope.EventId);
        while (_order.Count > MaxEvents && _order.TryDequeue(out var oldest))
        {
            _byId.TryRemove(oldest, out _);
        }

        return true;
    }

    public IReadOnlyList<AnalyticsEventRecord> Query(string? eventType = null, string? source = null, int limit = 100)
    {
        var capped = Math.Clamp(limit, 1, MaxEvents);
        return _byId.Values
            .Where(e => string.IsNullOrWhiteSpace(eventType) || e.EventType.Equals(eventType, StringComparison.OrdinalIgnoreCase))
            .Where(e => string.IsNullOrWhiteSpace(source) || e.Source.Equals(source, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(e => e.OccurredAtUtc)
            .Take(capped)
            .ToList();
    }

    public AnalyticsSummary GetSummary()
    {
        var all = _byId.Values.ToList();
        return new AnalyticsSummary(
            all.Count,
            all.GroupBy(e => e.EventType).ToDictionary(g => g.Key, g => g.Count()),
            all.GroupBy(e => e.Source).ToDictionary(g => g.Key, g => g.Count()));
    }
}

public sealed class AnalyticsIntegrationEventHandler(AnalyticsEventStore store) : IIntegrationEventHandler
{
    public Task HandleAsync(IntegrationEventEnvelope envelope, CancellationToken cancellationToken)
    {
        store.Record(envelope);
        return Task.CompletedTask;
    }
}
