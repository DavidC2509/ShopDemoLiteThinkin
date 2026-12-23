using System.Text.Json;
using ShopDemo.Mcp.Api;
using ShopDemo.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

void RegisterServiceClient(string name, string configKey, string fallback)
{
    var url = builder.Configuration[configKey] ?? fallback;
    builder.Services.AddHttpClient(name, c => c.BaseAddress = new Uri(url));
}

RegisterServiceClient("catalog", "Services:Catalog:BaseUrl", "http://localhost:5101/");
RegisterServiceClient("orders", "Services:Orders:BaseUrl", "http://localhost:5102/");
RegisterServiceClient("inventory", "Services:Inventory:BaseUrl", "http://localhost:5103/");
RegisterServiceClient("analytics", "Services:Analytics:BaseUrl", "http://localhost:5104/");

builder.Services.AddSingleton<ShopDemoMcpTools>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Hito 14 / 14b: Endpoint MCP Streamable HTTP (JSON-RPC 2.0)
app.MapGet("/mcp", () => TypedResults.Ok(new
{
    name = "shopdemo-mcp",
    version = "1.0.0",
    protocolVersion = "2025-03-26",
    transport = "streamable-http",
    tools = ShopDemoMcpTools.Definitions.Select(t => t.Name)
}));

app.MapPost("/mcp", async (JsonRpcRequest rpc, ShopDemoMcpTools tools, CancellationToken ct) =>
{
    if (rpc.Method == "notifications/initialized")
    {
        return Results.Accepted();
    }

    object? result = null;
    object? error = null;

    switch (rpc.Method)
    {
        case "initialize":
            result = new
            {
                protocolVersion = "2025-03-26",
                serverInfo = new { name = "shopdemo-mcp", version = "1.0.0" },
                capabilities = new { tools = new { } }
            };
            break;

        case "ping":
            result = new { };
            break;

        case "tools/list":
            result = new { tools = ShopDemoMcpTools.Definitions };
            break;

        case "tools/call":
            if (rpc.Params is not { ValueKind: JsonValueKind.Object } p
                || !p.TryGetProperty("name", out var nameProp)
                || nameProp.ValueKind != JsonValueKind.String)
            {
                error = new { code = -32602, message = "Se requiere params.name" };
            }
            else
            {
                JsonElement? arguments = p.TryGetProperty("arguments", out var argsProp) ? argsProp : null;
                var (text, isError) = await tools.ExecuteAsync(nameProp.GetString()!, arguments, ct);
                result = new
                {
                    content = new[] { new { type = "text", text } },
                    isError
                };
            }
            break;

        default:
            error = new { code = -32601, message = $"Método '{rpc.Method}' no soportado." };
            break;
    }

    return error is not null
        ? Results.Json(new { jsonrpc = "2.0", id = rpc.Id, error })
        : Results.Json(new { jsonrpc = "2.0", id = rpc.Id, result });
});

app.MapDefaultEndpoints();

app.Run();

public partial class Program;
