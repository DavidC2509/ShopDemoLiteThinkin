using Core.Cqrs.Domain;
using Core.Cqrs.Domain.Domain;

namespace ShopDemo.Catalog.Domain.ProductAggregate;

public sealed class Product : BaseEntity, IAggregateRoot
{
    // Requerido por EF Core.
    private Product()
    {
        Sku = string.Empty;
        Name = string.Empty;
        Category = string.Empty;
    }

    public Product(string sku, string name, string? description, decimal price, string category, TimeProvider? clock = null)
    {
        Id = Guid.CreateVersion7();
        Sku = Require(sku, nameof(sku), 50).ToUpperInvariant();
        Name = Require(name, nameof(name), 200);
        Description = Optional(description, nameof(description), 2000);
        Price = ValidatePrice(price);
        Category = Require(category, nameof(category), 100);
        IsActive = true;
        CreatedAt = (clock ?? TimeProvider.System).GetUtcNow();
    }

    public string Sku { get; private set; }

    public string Name { get; private set; }

    public string? Description { get; private set; }

    public decimal Price { get; private set; }

    public string Category { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public void Update(string name, string? description, decimal price, string category)
    {
        Name = Require(name, nameof(name), 200);
        Description = Optional(description, nameof(description), 2000);
        Price = ValidatePrice(price);
        Category = Require(category, nameof(category), 100);
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    private static decimal ValidatePrice(decimal price)
        => price <= 0
            ? throw CatalogException.Invalid("price", "El precio debe ser mayor que cero.")
            : decimal.Round(price, 2);

    private static string Require(string? value, string field, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw CatalogException.Invalid(field, $"'{field}' es obligatorio.");
        }

        var trimmed = value.Trim();
        return trimmed.Length > max
            ? throw CatalogException.Invalid(field, $"'{field}' no puede superar {max} caracteres.")
            : trimmed;
    }

    private static string? Optional(string? value, string field, int max)
    {
        var trimmed = value?.Trim();
        return trimmed is { Length: > 0 } && trimmed.Length > max
            ? throw CatalogException.Invalid(field, $"'{field}' no puede superar {max} caracteres.")
            : string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
