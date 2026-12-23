using ShopDemo.Inventory.Application.Domain;

namespace ShopDemo.Inventory.Application.Ports.Out;

/// <summary>Puerto de salida: persistencia de stock.</summary>
public interface IStockRepository
{
    Task<StockItem?> GetAsync(Guid productId, CancellationToken cancellationToken);

    Task<IReadOnlyList<StockItem>> GetManyAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<StockItem>> ListAsync(CancellationToken cancellationToken);

    void Add(StockItem item);
}

/// <summary>Puerto de salida: persistencia de reservas.</summary>
public interface IReservationRepository
{
    Task<Reservation?> GetByOrderAsync(Guid orderId, CancellationToken cancellationToken);

    void Add(Reservation reservation);
}

/// <summary>Puerto de salida: confirma atómicamente los cambios. Lanza <see cref="Domain.ConcurrencyConflictException"/>.</summary>
public interface IInventoryUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
