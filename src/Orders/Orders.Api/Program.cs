using ControllerCqrs;
using ShopDemo.Messaging;
using ShopDemo.Orders.Command;
using ShopDemo.Orders.Services;
using ShopDemo.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddCqrsExceptionHandling();

var connectionString = builder.Configuration.GetConnectionString("OrdersDatabase")
    ?? throw new InvalidOperationException("Falta la cadena de conexión 'OrdersDatabase'.");
var catalogUrl = builder.Configuration["Services:Catalog:BaseUrl"]
    ?? throw new InvalidOperationException("Falta 'Services:Catalog:BaseUrl'.");
var inventoryUrl = builder.Configuration["Services:Inventory:BaseUrl"]
    ?? throw new InvalidOperationException("Falta 'Services:Inventory:BaseUrl'.");

builder.Services.AddInfrastructure(connectionString, new Uri(catalogUrl), new Uri(inventoryUrl));
builder.Services.AddApplication();
builder.Services.AddShopDemoMessaging(builder.Configuration);
builder.Services.AddHealthChecks().AddDatabaseReadinessCheck("orders-db", async (sp, ct) =>
{
    using var scope = sp.CreateScope();
    return await scope.ServiceProvider.GetRequiredService<ShopDemo.Orders.Command.Database.OrdersDbContext>().Database.CanConnectAsync(ct);
});

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

await app.Services.InitializeDatabaseAsync();

app.MapControllers();
app.MapDefaultEndpoints();

app.Run();

public partial class Program;
