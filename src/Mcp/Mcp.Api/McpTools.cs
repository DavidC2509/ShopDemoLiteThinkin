using System.Text.Json;

namespace ShopDemo.Mcp.Api;

public sealed record JsonRpcRequest(string Jsonrpc, JsonElement? Id, string Method, JsonElement? Params);

public sealed record McpToolDefinition(string Name, string Description, object InputSchema);

/// <summary>Ejecuta las herramientas MCP consultando los microservicios de ShopDemo por HTTP.</summary>
public sealed class ShopDemoMcpTools(IHttpClientFactory httpFactory)
{
    public static readonly IReadOnlyList<McpToolDefinition> Definitions =
    [
        new("list_products", "Lista productos del catálogo con filtros opcionales de categoría o texto.", new
        {
            type = "object",
            properties = new
            {
                category = new { type = "string", description = "Categoría exacta opcional" },
                search = new { type = "string", description = "Texto a buscar en el nombre" }
            }
        }),
        new("get_product", "Obtiene el detalle de un producto por su GUID.", new
        {
            type = "object",
            required = new[] { "productId" },
            properties = new { productId = new { type = "string", format = "uuid" } }
        }),
        new("get_stock", "Consulta existencias (onHand, reserved, available) de un producto en Inventory.", new
        {
            type = "object",
            required = new[] { "productId" },
            properties = new { productId = new { type = "string", format = "uuid" } }
        }),
        new("get_order", "Obtiene el estado, líneas y total de un pedido en Orders.", new
        {
            type = "object",
            required = new[] { "orderId" },
            properties = new { orderId = new { type = "string", format = "uuid" } }
        }),
        new("get_analytics_summary", "Obtiene el resumen de eventos registrados en Analytics.", new
        {
            type = "object",
            properties = new { }
        }),
        new("check_system_health", "Verifica /health en Catalog, Orders, Inventory y Analytics para diagnóstico y alertas.", new
        {
            type = "object",
            properties = new { }
        })
    ];

    public async Task<(string Text, bool IsError)> ExecuteAsync(string name, JsonElement? args, CancellationToken ct)
    {
        try
        {
            return name switch
            {
                "list_products" => await ListProductsAsync(args, ct),
                "get_product" => await ForwardGetAsync("catalog", $"api/products/{RequireString(args, "productId")}", ct),
                "get_stock" => await ForwardGetAsync("inventory", $"api/inventory/stock/{RequireString(args, "productId")}", ct),
                "get_order" => await ForwardGetAsync("orders", $"api/orders/{RequireString(args, "orderId")}", ct),
                "get_analytics_summary" => await ForwardGetAsync("analytics", "api/analytics/summary", ct),
                "check_system_health" => await CheckHealthAsync(ct),
                _ => ($"Tool '{name}' no reconocida.", true)
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return ($"Error ejecutando '{name}': {ex.Message}", true);
        }
    }

    private Task<(string Text, bool IsError)> ListProductsAsync(JsonElement? args, CancellationToken ct)
    {
        var query = new List<string>();
        if (TryGetString(args, "category", out var cat))
        {
            query.Add($"category={Uri.EscapeDataString(cat)}");
        }

        if (TryGetString(args, "search", out var search))
        {
            query.Add($"search={Uri.EscapeDataString(search)}");
        }

        var path = query.Count == 0 ? "api/products" : $"api/products?{string.Join('&', query)}";
        return ForwardGetAsync("catalog", path, ct);
    }

    private async Task<(string Text, bool IsError)> ForwardGetAsync(string clientName, string path, CancellationToken ct)
    {
        var client = httpFactory.CreateClient(clientName);
        using var resp = await client.GetAsync(path, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        return resp.IsSuccessStatusCode ? (body, false) : ($"HTTP {(int)resp.StatusCode}: {body}", true);
    }

    private async Task<(string Text, bool IsError)> CheckHealthAsync(CancellationToken ct)
    {
        var services = new[] { "catalog", "orders", "inventory", "analytics" };
        var results = new Dictionary<string, object>();
        var anyFailed = false;

        foreach (var svc in services)
        {
            try
            {
                var client = httpFactory.CreateClient(svc);
                using var resp = await client.GetAsync("health", ct);
                results[svc] = new { status = resp.IsSuccessStatusCode ? "Healthy" : "Unhealthy", statusCode = (int)resp.StatusCode };
                if (!resp.IsSuccessStatusCode)
                {
                    anyFailed = true;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                anyFailed = true;
                results[svc] = new { status = "Unreachable", error = ex.Message };
            }
        }

        return (JsonSerializer.Serialize(new { overall = anyFailed ? "Degraded" : "Healthy", services = results }), anyFailed);
    }

    private static string RequireString(JsonElement? args, string key)
        => TryGetString(args, key, out var value)
            ? value
            : throw new ArgumentException($"Falta el parámetro obligatorio '{key}'.");

    private static bool TryGetString(JsonElement? args, string key, out string value)
    {
        if (args is { ValueKind: JsonValueKind.Object } obj
            && obj.TryGetProperty(key, out var prop)
            && prop.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(prop.GetString()))
        {
            value = prop.GetString()!;
            return true;
        }

        value = string.Empty;
        return false;
    }
}
