using ShopDemo.Catalog.Domain.ProductAggregate;

namespace ShopDemo.Catalog.Services.Models;

public sealed record ProductModel(
    Guid Id,
    string Sku,
    string Name,
    string? Description,
    decimal Price,
    string Category,
    bool IsActive)
{
    public static ProductModel From(Product p)
        => new(p.Id, p.Sku, p.Name, p.Description, p.Price, p.Category, p.IsActive);
}
