namespace ShopDemo.Orders.Domain.Ports;

public sealed record CatalogProduct(Guid Id, string Sku, string Name, decimal Price, bool IsActive);

/// <summary>Puerto hacia el microservicio Catalog.</summary>
public interface ICatalogClient
{
    /// <returns>El producto o <c>null</c> si no existe.</returns>
    Task<CatalogProduct?> GetProductAsync(Guid productId, CancellationToken cancellationToken);
}

public sealed record StockLine(Guid ProductId, int Quantity);

public sealed record ReservationResult(bool Success, string? Error = null);

/// <summary>Puerto hacia el microservicio Inventory.</summary>
public interface IInventoryClient
{
    Task<ReservationResult> ReserveAsync(Guid orderId, IReadOnlyCollection<StockLine> lines, CancellationToken cancellationToken);

    Task ReleaseAsync(Guid orderId, CancellationToken cancellationToken);
}
