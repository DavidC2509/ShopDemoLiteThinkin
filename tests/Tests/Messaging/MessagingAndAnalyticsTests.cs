using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using ShopDemo.Analytics.Api;
using ShopDemo.Inventory.Application.Ports.In;
using ShopDemo.Messaging;
using ShopDemo.Tests.Support;

namespace ShopDemo.Tests.Messaging;

public sealed class AnalyticsFactory : WebApplicationFactory<AnalyticsEventStore>;

/// <summary>Hitos 5 y 6: auto-stock por eventos, consolidación de reserva y Analytics API.</summary>
public sealed class MessagingAndAnalyticsTests : IClassFixture<InventoryFactory>, IClassFixture<AnalyticsFactory>
{
    private readonly HttpClient _inventory;
    private readonly HttpClient _analytics;

    public MessagingAndAnalyticsTests(InventoryFactory inventoryFactory, AnalyticsFactory analyticsFactory)
    {
        _inventory = inventoryFactory.CreateApiClient();
        _analytics = analyticsFactory.CreateClient();
    }

    [Fact]
    public async Task ProductCreated_event_initializes_auto_stock_idempotently()
    {
        var productId = Guid.NewGuid();
        var envelope = IntegrationEventEnvelope.Create(
            EventTypes.ProductCreated,
            "catalog",
            new ProductCreatedIntegrationEvent(productId, "AUTO-1", "Mouse", 19.99m, "Perifericos", InitialStock: 15));

        var first = await _inventory.PostAsJsonAsync("/api/inventory/events", envelope);
        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);

        var stock = await _inventory.GetFromJsonAsync<StockView>($"/api/inventory/stock/{productId}");
        Assert.Equal(15, stock!.OnHand);
        Assert.Equal(15, stock.Available);

        // Si ya existe stock, un nuevo evento no sobrescribe el valor existente.
        await _inventory.PutAsJsonAsync($"/api/inventory/stock/{productId}", new { onHand = 42 });
        await _inventory.PostAsJsonAsync("/api/inventory/events", envelope);

        var after = await _inventory.GetFromJsonAsync<StockView>($"/api/inventory/stock/{productId}");
        Assert.Equal(42, after!.OnHand);
    }

    [Fact]
    public async Task OrderConfirmed_event_commits_reservation_and_deducts_on_hand()
    {
        var productId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        await _inventory.PutAsJsonAsync($"/api/inventory/stock/{productId}", new { onHand = 10 });
        await _inventory.PostAsJsonAsync("/api/inventory/reservations",
            new { orderId, items = new[] { new { productId, quantity = 3 } } });

        var envelope = IntegrationEventEnvelope.Create(
            EventTypes.OrderConfirmed,
            "orders",
            new OrderConfirmedIntegrationEvent(orderId, Guid.NewGuid(), 60m, [new OrderLineIntegrationEvent(productId, 3, 20m)]));

        var resp = await _inventory.PostAsJsonAsync("/api/inventory/events", envelope);
        Assert.Equal(HttpStatusCode.Accepted, resp.StatusCode);

        var stock = await _inventory.GetFromJsonAsync<StockView>($"/api/inventory/stock/{productId}");
        Assert.Equal(7, stock!.OnHand);
        Assert.Equal(0, stock.Reserved);
        Assert.Equal(7, stock.Available);

        // Idempotente si llega el evento repetido.
        await _inventory.PostAsJsonAsync("/api/inventory/events", envelope);
        var stockAgain = await _inventory.GetFromJsonAsync<StockView>($"/api/inventory/stock/{productId}");
        Assert.Equal(7, stockAgain!.OnHand);
    }

    [Fact]
    public async Task Analytics_records_and_filters_events_and_returns_summary()
    {
        var e1 = IntegrationEventEnvelope.Create(
            EventTypes.ProductCreated, "catalog",
            new ProductCreatedIntegrationEvent(Guid.NewGuid(), "AN-1", "Monitor", 200m, "Pantallas"));
        var e2 = IntegrationEventEnvelope.Create(
            EventTypes.OrderConfirmed, "orders",
            new OrderConfirmedIntegrationEvent(Guid.NewGuid(), Guid.NewGuid(), 200m, []));

        Assert.Equal(HttpStatusCode.Accepted, (await _analytics.PostAsJsonAsync("/api/analytics/events", e1)).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await _analytics.PostAsJsonAsync("/api/analytics/events", e2)).StatusCode);
        // Duplicado por EventId es ignorado (idempotente).
        Assert.Equal(HttpStatusCode.Accepted, (await _analytics.PostAsJsonAsync("/api/analytics/events", e1)).StatusCode);

        var onlyOrders = await _analytics.GetFromJsonAsync<List<AnalyticsEventRecord>>(
            $"/api/analytics/events?eventType={EventTypes.OrderConfirmed}");
        Assert.Contains(onlyOrders!, r => r.EventId == e2.EventId);
        Assert.DoesNotContain(onlyOrders!, r => r.EventId == e1.EventId);

        var summary = await _analytics.GetFromJsonAsync<AnalyticsSummary>("/api/analytics/summary");
        Assert.NotNull(summary);
        Assert.True(summary!.TotalEvents >= 2);
        Assert.True(summary.BySource["catalog"] >= 1);
        Assert.True(summary.BySource["orders"] >= 1);

        Assert.Equal(HttpStatusCode.OK, (await _analytics.GetAsync("/health")).StatusCode);
    }
}
