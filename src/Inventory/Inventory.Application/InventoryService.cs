using ShopDemo.Inventory.Application.Domain;
using ShopDemo.Inventory.Application.Ports.In;
using ShopDemo.Inventory.Application.Ports.Out;

namespace ShopDemo.Inventory.Application;

public sealed class InventoryService(
    IStockRepository stock,
    IReservationRepository reservations,
    IInventoryUnitOfWork unitOfWork,
    TimeProvider clock) : IInventoryService
{
    public async Task<StockView> SetStockAsync(Guid productId, int onHand, CancellationToken cancellationToken)
    {
        var item = await stock.GetAsync(productId, cancellationToken);
        if (item is null)
        {
            item = new StockItem(productId, onHand);
            stock.Add(item);
        }
        else
        {
            item.SetOnHand(onHand);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToView(item);
    }

    public async Task<StockView> AdjustStockAsync(Guid productId, int delta, CancellationToken cancellationToken)
    {
        var item = await stock.GetAsync(productId, cancellationToken);
        if (item is null)
        {
            item = new StockItem(productId, 0);
            stock.Add(item);
        }

        item.Adjust(delta);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToView(item);
    }

    public async Task<StockView> GetStockAsync(Guid productId, CancellationToken cancellationToken)
        => ToView(await stock.GetAsync(productId, cancellationToken)
            ?? throw InventoryException.NotFound($"No hay registro de stock para el producto {productId}."));

    public async Task<IReadOnlyList<StockView>> ListStockAsync(CancellationToken cancellationToken)
        => (await stock.ListAsync(cancellationToken)).Select(ToView).ToList();

    public async Task<ReservationView> ReserveAsync(
        Guid orderId, IReadOnlyCollection<ReservationLine> lines, CancellationToken cancellationToken)
    {
        var existing = await reservations.GetByOrderAsync(orderId, cancellationToken);
        if (existing is not null)
        {
            return existing.Status == ReservationStatus.Active
                ? ToView(existing)
                : throw InventoryException.Conflict($"La reserva del pedido {orderId} ya fue liberada.");
        }

        var reservation = Reservation.Create(orderId, lines, clock.GetUtcNow());

        var items = await stock.GetManyAsync(reservation.Lines.Select(l => l.ProductId).ToList(), cancellationToken);
        var byProduct = items.ToDictionary(i => i.ProductId);

        // Todo o nada: la validación ocurre en el dominio antes de persistir.
        foreach (var line in reservation.Lines)
        {
            if (!byProduct.TryGetValue(line.ProductId, out var item))
            {
                throw InventoryException.Conflict($"Stock insuficiente: el producto {line.ProductId} no tiene existencias.");
            }

            item.Reserve(line.Quantity);
        }

        reservations.Add(reservation);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToView(reservation);
    }

    public async Task ReleaseAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var reservation = await reservations.GetByOrderAsync(orderId, cancellationToken)
            ?? throw InventoryException.NotFound($"No existe reserva para el pedido {orderId}.");

        if (reservation.Status == ReservationStatus.Released)
        {
            return;
        }

        var items = await stock.GetManyAsync(reservation.Lines.Select(l => l.ProductId).ToList(), cancellationToken);
        var byProduct = items.ToDictionary(i => i.ProductId);

        foreach (var line in reservation.Lines)
        {
            if (byProduct.TryGetValue(line.ProductId, out var item))
            {
                item.ReleaseReserved(line.Quantity);
            }
        }

        reservation.Release();
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<StockView> EnsureInitialStockAsync(Guid productId, int initialOnHand, CancellationToken cancellationToken)
    {
        var existing = await stock.GetAsync(productId, cancellationToken);
        if (existing is not null)
        {
            return ToView(existing);
        }

        var item = new StockItem(productId, initialOnHand);
        stock.Add(item);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToView(item);
    }

    public async Task CommitReservationAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var reservation = await reservations.GetByOrderAsync(orderId, cancellationToken);
        if (reservation is null || reservation.Status != ReservationStatus.Active)
        {
            return;
        }

        var items = await stock.GetManyAsync(reservation.Lines.Select(l => l.ProductId).ToList(), cancellationToken);
        var byProduct = items.ToDictionary(i => i.ProductId);

        foreach (var line in reservation.Lines)
        {
            if (byProduct.TryGetValue(line.ProductId, out var item))
            {
                item.CommitReserved(line.Quantity);
            }
        }

        reservation.Commit();
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<ReservationView> GetReservationAsync(Guid orderId, CancellationToken cancellationToken)
        => ToView(await reservations.GetByOrderAsync(orderId, cancellationToken)
            ?? throw InventoryException.NotFound($"No existe reserva para el pedido {orderId}."));

    private static StockView ToView(StockItem i) => new(i.ProductId, i.OnHand, i.Reserved, i.Available);

    private static ReservationView ToView(Reservation r)
        => new(r.OrderId, r.Status.ToString(), r.CreatedAt, r.Lines.ToList());
}
