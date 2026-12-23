using ShopDemo.Inventory.Application.Domain;

namespace ShopDemo.Inventory.Application.Ports.In;

public sealed record StockView(Guid ProductId, int OnHand, int Reserved, int Available);

public sealed record ReservationView(Guid OrderId, string Status, DateTimeOffset CreatedAt, IReadOnlyList<ReservationLine> Lines);

/// <summary>Puerto de entrada: casos de uso de Inventory.</summary>
public interface IInventoryService
{
    Task<StockView> SetStockAsync(Guid productId, int onHand, CancellationToken cancellationToken);

    Task<StockView> AdjustStockAsync(Guid productId, int delta, CancellationToken cancellationToken);

    Task<StockView> GetStockAsync(Guid productId, CancellationToken cancellationToken);

    Task<IReadOnlyList<StockView>> ListStockAsync(CancellationToken cancellationToken);

    /// <summary>Reserva todas las líneas o ninguna. Idempotente por <paramref name="orderId"/>.</summary>
    Task<ReservationView> ReserveAsync(Guid orderId, IReadOnlyCollection<ReservationLine> lines, CancellationToken cancellationToken);

    /// <summary>Libera la reserva y devuelve el stock. Idempotente.</summary>
    Task ReleaseAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>Crea stock inicial solo si el producto todavía no tiene registro (auto-stock por evento).</summary>
    Task<StockView> EnsureInitialStockAsync(Guid productId, int initialOnHand, CancellationToken cancellationToken);

    /// <summary>Consolida la reserva al confirmarse el pedido (descuenta OnHand y Reserved). Idempotente.</summary>
    Task CommitReservationAsync(Guid orderId, CancellationToken cancellationToken);

    Task<ReservationView> GetReservationAsync(Guid orderId, CancellationToken cancellationToken);
}
