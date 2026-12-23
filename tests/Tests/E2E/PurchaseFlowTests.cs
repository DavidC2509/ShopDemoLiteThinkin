using System.Net;
using System.Net.Http.Json;
using ShopDemo.Catalog.Services.Models;
using ShopDemo.Inventory.Application.Ports.In;
using ShopDemo.Orders.Domain.OrderAggregate;
using ShopDemo.Orders.Services.Models;
using ShopDemo.Tests.Support;

namespace ShopDemo.Tests.E2E;

/// <summary>
/// Hitos 2-4 en proceso: Orders habla por HTTP con Catalog e Inventory reales (sólo la BD es InMemory).
/// Equivale a scripts/e2e.ps1, que ejecuta el mismo flujo contra docker compose.
/// </summary>
public sealed class PurchaseFlowTests : IAsyncLifetime
{
    private CatalogFactory _catalogFactory = null!;
    private InventoryFactory _inventoryFactory = null!;
    private OrdersFactory _ordersFactory = null!;
    private HttpClient _catalog = null!;
    private HttpClient _inventory = null!;
    private HttpClient _orders = null!;

    public Task InitializeAsync()
    {
        _catalogFactory = new CatalogFactory();
        _inventoryFactory = new InventoryFactory();
        _ordersFactory = new OrdersFactory(_catalogFactory, _inventoryFactory);
        _catalog = _catalogFactory.CreateApiClient();
        _inventory = _inventoryFactory.CreateApiClient();
        _orders = _ordersFactory.CreateApiClient();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _ordersFactory.DisposeAsync();
        await _inventoryFactory.DisposeAsync();
        await _catalogFactory.DisposeAsync();
    }

    private async Task<ProductModel> CreateProduct(string sku, decimal price, int stock)
    {
        var product = (await (await _catalog.PostAsJsonAsync("/api/products",
            new { sku, name = $"Producto {sku}", price, category = "Demo" })).Content.ReadFromJsonAsync<ProductModel>())!;
        var set = await _inventory.PutAsJsonAsync($"/api/inventory/stock/{product.Id}", new { onHand = stock });
        Assert.True(set.IsSuccessStatusCode);
        return product;
    }

    private async Task<OrderModel> CreateOrder(Guid productId, int quantity)
    {
        var response = await _orders.PostAsJsonAsync("/api/orders",
            new { customerId = Guid.Parse("11111111-1111-1111-1111-111111111111"), items = new[] { new { productId, quantity } } });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<OrderModel>())!;
    }

    private Task<StockView?> Stock(Guid productId)
        => _inventory.GetFromJsonAsync<StockView>($"/api/inventory/stock/{productId}");

    [Fact]
    public async Task Full_purchase_creates_confirms_and_reserves_stock()
    {
        var product = await CreateProduct("e2e-1", 20m, stock: 10);

        var order = await CreateOrder(product.Id, 3);
        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(60m, order.Total);

        var confirmed = await (await _orders.PostAsync($"/api/orders/{order.Id}/confirm", null))
            .Content.ReadFromJsonAsync<OrderModel>();

        Assert.Equal(OrderStatus.Confirmed, confirmed!.Status);
        var stock = await Stock(product.Id);
        Assert.Equal(3, stock!.Reserved);
        Assert.Equal(7, stock.Available);

        var fetched = await _orders.GetFromJsonAsync<OrderModel>($"/api/orders/{order.Id}");
        Assert.Equal(OrderStatus.Confirmed, fetched!.Status);
    }

    [Fact]
    public async Task Confirm_without_enough_stock_returns_409_and_keeps_order_pending()
    {
        var product = await CreateProduct("e2e-2", 5m, stock: 2);
        var order = await CreateOrder(product.Id, 5);

        var response = await _orders.PostAsync($"/api/orders/{order.Id}/confirm", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(OrderStatus.Pending, (await _orders.GetFromJsonAsync<OrderModel>($"/api/orders/{order.Id}"))!.Status);
        Assert.Equal(0, (await Stock(product.Id))!.Reserved);
    }

    [Fact]
    public async Task Confirming_twice_is_rejected_and_does_not_double_reserve()
    {
        var product = await CreateProduct("e2e-3", 5m, stock: 10);
        var order = await CreateOrder(product.Id, 4);

        await _orders.PostAsync($"/api/orders/{order.Id}/confirm", null);
        var second = await _orders.PostAsync($"/api/orders/{order.Id}/confirm", null);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal(4, (await Stock(product.Id))!.Reserved);
    }

    [Fact]
    public async Task Cancelling_a_confirmed_order_releases_stock_for_the_next_one()
    {
        var product = await CreateProduct("e2e-4", 5m, stock: 10);
        var first = await CreateOrder(product.Id, 8);
        var second = await CreateOrder(product.Id, 8);

        Assert.True((await _orders.PostAsync($"/api/orders/{first.Id}/confirm", null)).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _orders.PostAsync($"/api/orders/{second.Id}/confirm", null)).StatusCode);

        var cancel = await _orders.PostAsync($"/api/orders/{first.Id}/cancel", null);
        Assert.True(cancel.IsSuccessStatusCode);
        Assert.Equal(0, (await Stock(product.Id))!.Reserved);

        Assert.True((await _orders.PostAsync($"/api/orders/{second.Id}/confirm", null)).IsSuccessStatusCode);
        Assert.Equal(8, (await Stock(product.Id))!.Reserved);
    }

    [Fact]
    public async Task Order_for_unknown_product_returns_404()
    {
        var response = await _orders.PostAsJsonAsync("/api/orders",
            new { customerId = Guid.NewGuid(), items = new[] { new { productId = Guid.NewGuid(), quantity = 1 } } });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Order_for_deactivated_product_returns_409()
    {
        var product = await CreateProduct("e2e-5", 5m, stock: 3);
        await _catalog.DeleteAsync($"/api/products/{product.Id}");

        var response = await _orders.PostAsJsonAsync("/api/orders",
            new { customerId = Guid.NewGuid(), items = new[] { new { productId = product.Id, quantity = 1 } } });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Services_expose_health_endpoints()
    {
        Assert.Equal(HttpStatusCode.OK, (await _catalog.GetAsync("/health")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _inventory.GetAsync("/health")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _orders.GetAsync("/health")).StatusCode);
    }
}
