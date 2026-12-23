using ShopDemo.Inventory.Application;
using ShopDemo.Inventory.Application.Domain;
using ShopDemo.Inventory.Application.Ports.Out;

namespace ShopDemo.Tests.Inventory;

/// <summary>Puertos de salida falsos: prueban el núcleo hexagonal sin EF ni HTTP.</summary>
internal sealed class FakeStore : IStockRepository, IReservationRepository, IInventoryUnitOfWork
{
    public Dictionary<Guid, StockItem> Stock { get; } = [];

    public Dictionary<Guid, Reservation> Reservations { get; } = [];

    public int Saves { get; private set; }

    public Task<StockItem?> GetAsync(Guid productId, CancellationToken cancellationToken)
        => Task.FromResult(Stock.GetValueOrDefault(productId));

    public Task<IReadOnlyList<StockItem>> GetManyAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<StockItem>>(productIds.Where(Stock.ContainsKey).Select(id => Stock[id]).ToList());

    public Task<IReadOnlyList<StockItem>> ListAsync(CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<StockItem>>(Stock.Values.ToList());

    public void Add(StockItem item) => Stock[item.ProductId] = item;

    public Task<Reservation?> GetByOrderAsync(Guid orderId, CancellationToken cancellationToken)
        => Task.FromResult(Reservations.GetValueOrDefault(orderId));

    public void Add(Reservation reservation) => Reservations[reservation.OrderId] = reservation;

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        Saves++;
        return Task.CompletedTask;
    }
}

public sealed class InventoryServiceTests
{
    private readonly FakeStore _store = new();
    private readonly InventoryService _sut;

    public InventoryServiceTests()
    {
        _sut = new InventoryService(_store, _store, _store, TimeProvider.System);
    }

    private static ReservationLine Line(Guid id, int qty) => new(id, qty);

    [Fact]
    public async Task Reserve_decrements_available_stock()
    {
        var pid = Guid.NewGuid();
        await _sut.SetStockAsync(pid, 10, default);

        await _sut.ReserveAsync(Guid.NewGuid(), [Line(pid, 4)], default);

        var stock = await _sut.GetStockAsync(pid, default);
        Assert.Equal(10, stock.OnHand);
        Assert.Equal(4, stock.Reserved);
        Assert.Equal(6, stock.Available);
    }

    [Fact]
    public async Task Reserve_is_all_or_nothing()
    {
        var ok = Guid.NewGuid();
        var scarce = Guid.NewGuid();
        await _sut.SetStockAsync(ok, 10, default);
        await _sut.SetStockAsync(scarce, 1, default);

        var ex = await Assert.ThrowsAsync<InventoryException>(
            () => _sut.ReserveAsync(Guid.NewGuid(), [Line(ok, 5), Line(scarce, 2)], default));

        Assert.Equal(InventoryErrorKind.Conflict, ex.Kind);
        Assert.Empty(_store.Reservations);
        Assert.Equal(0, (await _sut.GetStockAsync(scarce, default)).Reserved);
    }

    [Fact]
    public async Task Reserve_is_idempotent_per_order()
    {
        var pid = Guid.NewGuid();
        var order = Guid.NewGuid();
        await _sut.SetStockAsync(pid, 10, default);

        await _sut.ReserveAsync(order, [Line(pid, 3)], default);
        await _sut.ReserveAsync(order, [Line(pid, 3)], default);

        Assert.Equal(3, (await _sut.GetStockAsync(pid, default)).Reserved);
    }

    [Fact]
    public async Task Reserve_fails_for_unknown_product()
    {
        var ex = await Assert.ThrowsAsync<InventoryException>(
            () => _sut.ReserveAsync(Guid.NewGuid(), [Line(Guid.NewGuid(), 1)], default));
        Assert.Equal(InventoryErrorKind.Conflict, ex.Kind);
    }

    [Fact]
    public async Task Release_returns_stock_and_is_idempotent()
    {
        var pid = Guid.NewGuid();
        var order = Guid.NewGuid();
        await _sut.SetStockAsync(pid, 10, default);
        await _sut.ReserveAsync(order, [Line(pid, 7)], default);

        await _sut.ReleaseAsync(order, default);
        await _sut.ReleaseAsync(order, default);

        var stock = await _sut.GetStockAsync(pid, default);
        Assert.Equal(0, stock.Reserved);
        Assert.Equal(10, stock.Available);
    }

    [Fact]
    public async Task Release_unknown_order_is_not_found()
    {
        var ex = await Assert.ThrowsAsync<InventoryException>(() => _sut.ReleaseAsync(Guid.NewGuid(), default));
        Assert.Equal(InventoryErrorKind.NotFound, ex.Kind);
    }

    [Fact]
    public async Task Cannot_lower_stock_below_reserved()
    {
        var pid = Guid.NewGuid();
        await _sut.SetStockAsync(pid, 10, default);
        await _sut.ReserveAsync(Guid.NewGuid(), [Line(pid, 8)], default);

        await Assert.ThrowsAsync<InventoryException>(() => _sut.SetStockAsync(pid, 5, default));
    }

    [Fact]
    public async Task Negative_stock_is_invalid()
    {
        var ex = await Assert.ThrowsAsync<InventoryException>(() => _sut.SetStockAsync(Guid.NewGuid(), -1, default));
        Assert.Equal(InventoryErrorKind.Invalid, ex.Kind);
    }
}
