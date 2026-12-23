using System.Net;
using System.Net.Http.Json;
using ShopDemo.Catalog.Services.Models;
using ShopDemo.Tests.Support;

namespace ShopDemo.Tests.Catalog;

/// <summary>Hito 1: Catalog (POST /api/products y resto del CRUD).</summary>
public sealed class CatalogApiTests : IClassFixture<CatalogFactory>
{
    private readonly HttpClient _client;

    public CatalogApiTests(CatalogFactory factory) => _client = factory.CreateApiClient();

    private static object NewProduct(string sku, decimal price = 25.5m, string category = "Perifericos")
        => new { sku, name = $"Producto {sku}", description = "demo", price, category };

    [Fact]
    public async Task Post_creates_product_and_returns_201_with_location()
    {
        var response = await _client.PostAsJsonAsync("/api/products", NewProduct("kb-001"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var product = await response.Content.ReadFromJsonAsync<ProductModel>();
        Assert.Equal("KB-001", product!.Sku);

        var fetched = await _client.GetFromJsonAsync<ProductModel>($"/api/products/{product.Id}");
        Assert.Equal(product, fetched);
    }

    [Fact]
    public async Task Post_duplicate_sku_returns_409()
    {
        await _client.PostAsJsonAsync("/api/products", NewProduct("dup-1"));
        var response = await _client.PostAsJsonAsync("/api/products", NewProduct("DUP-1"));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Post_invalid_price_returns_400_problem_details()
    {
        var response = await _client.PostAsJsonAsync("/api/products", NewProduct("bad-1", price: 0));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Get_unknown_returns_404()
    {
        var response = await _client.GetAsync($"/api/products/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Put_updates_product()
    {
        var created = await (await _client.PostAsJsonAsync("/api/products", NewProduct("upd-1")))
            .Content.ReadFromJsonAsync<ProductModel>();

        var response = await _client.PutAsJsonAsync($"/api/products/{created!.Id}",
            new { name = "Nuevo nombre", description = (string?)null, price = 99m, category = "Otros" });

        var updated = await response.Content.ReadFromJsonAsync<ProductModel>();
        Assert.Equal("Nuevo nombre", updated!.Name);
        Assert.Equal(99m, updated.Price);
    }

    [Fact]
    public async Task List_filters_by_category_and_hides_deactivated()
    {
        var keep = await (await _client.PostAsJsonAsync("/api/products", NewProduct("lst-1", category: "Cat-X")))
            .Content.ReadFromJsonAsync<ProductModel>();
        var drop = await (await _client.PostAsJsonAsync("/api/products", NewProduct("lst-2", category: "Cat-X")))
            .Content.ReadFromJsonAsync<ProductModel>();
        await _client.PostAsJsonAsync("/api/products", NewProduct("lst-3", category: "Cat-Y"));

        var delete = await _client.DeleteAsync($"/api/products/{drop!.Id}");
        Assert.True(delete.IsSuccessStatusCode);

        var list = await _client.GetFromJsonAsync<List<ProductModel>>("/api/products?category=Cat-X");

        Assert.Equal([keep!.Id], list!.Select(p => p.Id));
    }
}
