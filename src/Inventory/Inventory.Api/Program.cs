using ShopDemo.Inventory.Api;
using ShopDemo.Inventory.Infrastructure;
using ShopDemo.Inventory.Infrastructure.Messaging;
using ShopDemo.Messaging;
using ShopDemo.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<InventoryExceptionHandler>();

var connectionString = builder.Configuration.GetConnectionString("InventoryDatabase")
    ?? throw new InvalidOperationException("Falta la cadena de conexión 'InventoryDatabase'.");

builder.Services.AddInventory(connectionString);
builder.Services.AddShopDemoMessaging(builder.Configuration);
builder.Services.AddIntegrationEventHandler<InventoryIntegrationEventHandler>();
builder.Services.AddHealthChecks().AddDatabaseReadinessCheck("inventory-db", async (sp, ct) =>
{
    using var scope = sp.CreateScope();
    return await scope.ServiceProvider.GetRequiredService<ShopDemo.Inventory.Infrastructure.Persistence.InventoryDbContext>().Database.CanConnectAsync(ct);
});

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

await app.Services.InitializeInventoryDatabaseAsync();

app.MapInventory();
app.MapDefaultEndpoints();

app.Run();

public partial class Program;
