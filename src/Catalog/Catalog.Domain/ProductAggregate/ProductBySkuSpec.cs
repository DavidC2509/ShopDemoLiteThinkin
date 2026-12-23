using Ardalis.Specification;

namespace ShopDemo.Catalog.Domain.ProductAggregate;

public sealed class ProductBySkuSpec : Specification<Product>
{
    public ProductBySkuSpec(string sku)
    {
        var normalized = sku.Trim().ToUpperInvariant();
        Query.Where(x => x.Sku == normalized);
    }
}
