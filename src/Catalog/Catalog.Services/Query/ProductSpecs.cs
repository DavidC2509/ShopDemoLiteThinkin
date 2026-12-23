using Ardalis.Specification;
using ShopDemo.Catalog.Domain.ProductAggregate;
using ShopDemo.Catalog.Services.Models;

namespace ShopDemo.Catalog.Services.Query;

/// <summary>Proyección directa a SQL con filtros opcionales.</summary>
public sealed class ProductsSpec : Specification<Product, ProductModel>
{
    public ProductsSpec(string? category, string? search, bool onlyActive)
    {
        Query.Select(x => new ProductModel(x.Id, x.Sku, x.Name, x.Description, x.Price, x.Category, x.IsActive));
        Query.Where(x => x.IsActive, onlyActive);
        Query.Where(x => x.Category == category!, !string.IsNullOrWhiteSpace(category));
        Query.Where(x => x.Name.Contains(search!), !string.IsNullOrWhiteSpace(search));
        Query.OrderBy(x => x.Name);
    }
}

public sealed class ProductModelByIdSpec : Specification<Product, ProductModel>
{
    public ProductModelByIdSpec(Guid id)
    {
        Query.Select(x => new ProductModel(x.Id, x.Sku, x.Name, x.Description, x.Price, x.Category, x.IsActive));
        Query.Where(x => x.Id == id);
    }
}
