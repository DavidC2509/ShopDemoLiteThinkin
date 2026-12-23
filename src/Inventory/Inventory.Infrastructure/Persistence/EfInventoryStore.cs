using Microsoft.EntityFrameworkCore;
using ShopDemo.Inventory.Application.Domain;
using ShopDemo.Inventory.Application.Ports.Out;

namespace ShopDemo.Inventory.Infrastructure.Persistence;

/// <summary>Adaptador de salida: implementa los puertos con EF Core.</summary>
public sealed class EfInventoryStore(InventoryDbContext db) : IStockRepository, IReservationRepository, IInventoryUnitOfWork
{
    public Task<StockItem?> GetAsync(Guid productId, CancellationToken cancellationToken)
        => db.StockItems.FirstOrDefaultAsync(x => x.ProductId == productId, cancellationToken);

    public async Task<IReadOnlyList<StockItem>> GetManyAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken)
        => await db.StockItems.Where(x => productIds.Contains(x.ProductId)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<StockItem>> ListAsync(CancellationToken cancellationToken)
        => await db.StockItems.AsNoTracking().OrderBy(x => x.ProductId).ToListAsync(cancellationToken);

    public void Add(StockItem item) => db.StockItems.Add(item);

    public Task<Reservation?> GetByOrderAsync(Guid orderId, CancellationToken cancellationToken)
        => db.Reservations.FirstOrDefaultAsync(x => x.OrderId == orderId, cancellationToken);

    public void Add(Reservation reservation) => db.Reservations.Add(reservation);

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyConflictException("El stock cambió simultáneamente; reintente la operación.", ex);
        }
    }
}
