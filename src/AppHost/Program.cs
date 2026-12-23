var builder = DistributedApplication.CreateBuilder(args);

// Hito 7: Entorno Azure Container Apps (usado por `azd up` / `aspire publish`; en local corre en contenedores).
builder.AddAzureContainerAppEnvironment("shopdemo-env");

var sql = builder.AddSqlServer("sqlserver")
    .WithLifetime(ContainerLifetime.Persistent);

var catalogDb = sql.AddDatabase("CatalogDatabase", "ShopDemoCatalog");
var ordersDb = sql.AddDatabase("OrdersDatabase", "ShopDemoOrders");
var inventoryDb = sql.AddDatabase("InventoryDatabase", "ShopDemoInventory");

var analytics = builder.AddDotnetProject("analytics", "../Analytics/Analytics.Api/Analytics.Api.csproj")
    .WithHttpEndpoint()
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health");

var inventory = builder.AddDotnetProject("inventory", "../Inventory/Inventory.Api/Inventory.Api.csproj")
    .WithHttpEndpoint()
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health")
    .WithReference(inventoryDb)
    .WaitFor(inventoryDb)
    .WithEnvironment("Messaging__LocalForwardUrls__0",
        ReferenceExpression.Create($"{analytics.GetEndpoint("http")}/api/analytics/events"));

var catalog = builder.AddDotnetProject("catalog", "../Catalog/Catalog.Api/Catalog.Api.csproj")
    .WithHttpEndpoint()
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health")
    .WithReference(catalogDb)
    .WaitFor(catalogDb)
    .WithEnvironment("Messaging__LocalForwardUrls__0",
        ReferenceExpression.Create($"{inventory.GetEndpoint("http")}/api/inventory/events"))
    .WithEnvironment("Messaging__LocalForwardUrls__1",
        ReferenceExpression.Create($"{analytics.GetEndpoint("http")}/api/analytics/events"));

var orders = builder.AddDotnetProject("orders", "../Orders/Orders.Api/Orders.Api.csproj")
    .WithHttpEndpoint()
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health")
    .WithReference(ordersDb)
    .WaitFor(ordersDb)
    .WithReference(catalog)
    .WithReference(inventory)
    .WithEnvironment("Services__Catalog__BaseUrl", catalog.GetEndpoint("http"))
    .WithEnvironment("Services__Inventory__BaseUrl", inventory.GetEndpoint("http"))
    .WithEnvironment("Messaging__LocalForwardUrls__0",
        ReferenceExpression.Create($"{inventory.GetEndpoint("http")}/api/inventory/events"))
    .WithEnvironment("Messaging__LocalForwardUrls__1",
        ReferenceExpression.Create($"{analytics.GetEndpoint("http")}/api/analytics/events"));

// Hito 14 / 14b: Servidor MCP de IA
builder.AddDotnetProject("mcp", "../Mcp/Mcp.Api/Mcp.Api.csproj")
    .WithHttpEndpoint()
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health")
    .WithEnvironment("Services__Catalog__BaseUrl", catalog.GetEndpoint("http"))
    .WithEnvironment("Services__Orders__BaseUrl", orders.GetEndpoint("http"))
    .WithEnvironment("Services__Inventory__BaseUrl", inventory.GetEndpoint("http"))
    .WithEnvironment("Services__Analytics__BaseUrl", analytics.GetEndpoint("http"));

builder.Build().Run();
