using ShopDemo.Inventory.Application.Domain;
using ShopDemo.Inventory.Application.Ports.In;
using ShopDemo.Messaging;

namespace ShopDemo.Inventory.Api;

public sealed record SetStockRequest(int OnHand);

public sealed record AdjustStockRequest(int Delta);

public sealed record ReserveItemRequest(Guid ProductId, int Quantity);

public sealed record ReserveRequest(Guid OrderId, IReadOnlyList<ReserveItemRequest> Items);

public static class InventoryEndpoints
{
    public static IEndpointRouteBuilder MapInventory(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/inventory").WithTags("Inventory");

        group.MapGet("/stock", async (IInventoryService svc, CancellationToken ct)
            => TypedResults.Ok(await svc.ListStockAsync(ct)));

        group.MapGet("/stock/{productId:guid}", async (Guid productId, IInventoryService svc, CancellationToken ct)
            => TypedResults.Ok(await svc.GetStockAsync(productId, ct)));

        group.MapPut("/stock/{productId:guid}", async (Guid productId, SetStockRequest body, IInventoryService svc, CancellationToken ct)
            => TypedResults.Ok(await svc.SetStockAsync(productId, body.OnHand, ct)));

        group.MapPost("/stock/{productId:guid}/adjust", async (Guid productId, AdjustStockRequest body, IInventoryService svc, CancellationToken ct)
            => TypedResults.Ok(await svc.AdjustStockAsync(productId, body.Delta, ct)));

        group.MapPost("/reservations", async (ReserveRequest body, IInventoryService svc, CancellationToken ct) =>
        {
            var lines = (body.Items ?? []).Select(i => new ReservationLine(i.ProductId, i.Quantity)).ToList();
            var reservation = await svc.ReserveAsync(body.OrderId, lines, ct);
            return TypedResults.Created($"/api/inventory/reservations/{reservation.OrderId}", reservation);
        });

        group.MapGet("/reservations/{orderId:guid}", async (Guid orderId, IInventoryService svc, CancellationToken ct)
            => TypedResults.Ok(await svc.GetReservationAsync(orderId, ct)));

        group.MapPost("/reservations/{orderId:guid}/release", async (Guid orderId, IInventoryService svc, CancellationToken ct) =>
        {
            await svc.ReleaseAsync(orderId, ct);
            return TypedResults.NoContent();
        });

        // Receptor HTTP para reenvío local de eventos (Docker Compose sin Azure Event Hubs).
        group.MapPost("/events", async (IntegrationEventEnvelope envelope, IEnumerable<IIntegrationEventHandler> handlers, CancellationToken ct) =>
        {
            foreach (var handler in handlers)
            {
                await handler.HandleAsync(envelope, ct);
            }

            return TypedResults.Accepted($"/api/inventory/events/{envelope.EventId}");
        });

        return app;
    }
}
