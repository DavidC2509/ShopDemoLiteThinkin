using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShopDemo.Mcp.Api;
using ShopDemo.Tests.Messaging;
using ShopDemo.Tests.Support;

namespace ShopDemo.Tests.Platform;

internal sealed class MapHttpClientFactory(IReadOnlyDictionary<string, HttpClient> clients) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) => clients[name];
}

public sealed class McpFactory(IReadOnlyDictionary<string, HttpClient> clients) : WebApplicationFactory<ShopDemoMcpTools>
{
    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        => builder.ConfigureServices(s =>
        {
            s.RemoveAll<IHttpClientFactory>();
            s.AddSingleton<IHttpClientFactory>(new MapHttpClientFactory(clients));
        });
}

/// <summary>Hitos 12, 13, 14 y 14b: X-Trace-Id, /health + /alive con DB check, y Servidor MCP (/mcp).</summary>
public sealed class ObservabilityAndMcpTests : IAsyncLifetime
{
    private CatalogFactory _catalogFactory = null!;
    private InventoryFactory _inventoryFactory = null!;
    private OrdersFactory _ordersFactory = null!;
    private AnalyticsFactory _analyticsFactory = null!;
    private McpFactory _mcpFactory = null!;
    private HttpClient _catalog = null!;
    private HttpClient _mcp = null!;

    public Task InitializeAsync()
    {
        _catalogFactory = new CatalogFactory();
        _inventoryFactory = new InventoryFactory();
        _ordersFactory = new OrdersFactory(_catalogFactory, _inventoryFactory);
        _analyticsFactory = new AnalyticsFactory();

        _catalog = _catalogFactory.CreateApiClient();
        var clients = new Dictionary<string, HttpClient>
        {
            ["catalog"] = _catalog,
            ["inventory"] = _inventoryFactory.CreateApiClient(),
            ["orders"] = _ordersFactory.CreateApiClient(),
            ["analytics"] = _analyticsFactory.CreateClient()
        };

        _mcpFactory = new McpFactory(clients);
        _mcp = _mcpFactory.CreateClient();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _mcpFactory.DisposeAsync();
        await _analyticsFactory.DisposeAsync();
        await _ordersFactory.DisposeAsync();
        await _inventoryFactory.DisposeAsync();
        await _catalogFactory.DisposeAsync();
    }

    [Fact]
    public async Task Responses_include_trace_id_header_and_health_reports_db_check()
    {
        var resp = await _catalog.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.True(resp.Headers.Contains("X-Trace-Id"));

        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Healthy", json.GetProperty("status").GetString());
        Assert.Contains(json.GetProperty("checks").EnumerateArray(),
            c => c.GetProperty("name").GetString() == "catalog-db");

        var alive = await _catalog.GetAsync("/alive");
        Assert.Equal(HttpStatusCode.OK, alive.StatusCode);
    }

    [Fact]
    public async Task Mcp_supports_initialize_tools_list_and_tools_call()
    {
        Assert.Equal(HttpStatusCode.OK, (await _mcp.GetAsync("/health")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _mcp.GetAsync("/mcp")).StatusCode);

        var init = await (await _mcp.PostAsJsonAsync("/mcp",
            new { jsonrpc = "2.0", id = 1, method = "initialize" })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("shopdemo-mcp", init.GetProperty("result").GetProperty("serverInfo").GetProperty("name").GetString());

        var list = await (await _mcp.PostAsJsonAsync("/mcp",
            new { jsonrpc = "2.0", id = 2, method = "tools/list" })).Content.ReadFromJsonAsync<JsonElement>();
        var names = list.GetProperty("result").GetProperty("tools").EnumerateArray()
            .Select(t => t.GetProperty("name").GetString()).ToList();
        Assert.Contains("list_products", names);
        Assert.Contains("check_system_health", names);

        // Crea un producto y verifica que el tool MCP list_products lo devuelve.
        await _catalog.PostAsJsonAsync("/api/products",
            new { sku = "MCP-1", name = "Webcam 4K", price = 89.99m, category = "Video" });

        var callProducts = await (await _mcp.PostAsJsonAsync("/mcp", new
        {
            jsonrpc = "2.0",
            id = 3,
            method = "tools/call",
            @params = new { name = "list_products", arguments = new { category = "Video" } }
        })).Content.ReadFromJsonAsync<JsonElement>();

        Assert.False(callProducts.GetProperty("result").GetProperty("isError").GetBoolean());
        var text = callProducts.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!;
        Assert.Contains("Webcam 4K", text);

        // Verifica check_system_health sobre los 4 microservicios.
        var callHealth = await (await _mcp.PostAsJsonAsync("/mcp", new
        {
            jsonrpc = "2.0",
            id = 4,
            method = "tools/call",
            @params = new { name = "check_system_health" }
        })).Content.ReadFromJsonAsync<JsonElement>();

        Assert.False(callHealth.GetProperty("result").GetProperty("isError").GetBoolean());
        var healthText = callHealth.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!;
        Assert.Contains("Healthy", healthText);
    }
}
