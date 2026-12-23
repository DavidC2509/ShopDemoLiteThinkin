using ControllerCqrs;
using ShopDemo.Catalog.Command;
using ShopDemo.Catalog.Services;
using ShopDemo.Messaging;
using ShopDemo.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddCqrsExceptionHandling();

var connectionString = builder.Configuration.GetConnectionString("CatalogDatabase")
    ?? throw new InvalidOperationException("Falta la cadena de conexión 'CatalogDatabase'.");

builder.Services.AddInfrastructure(connectionString);
builder.Services.AddApplication();
builder.Services.AddShopDemoMessaging(builder.Configuration);
builder.Services.AddHealthChecks().AddDatabaseReadinessCheck("catalog-db", async (sp, ct) =>
{
    using var scope = sp.CreateScope();
    return await scope.ServiceProvider.GetRequiredService<ShopDemo.Catalog.Command.Database.CatalogDbContext>().Database.CanConnectAsync(ct);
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

// Necesario para WebApplicationFactory<Program> en los tests de integración.
public partial class Program;
