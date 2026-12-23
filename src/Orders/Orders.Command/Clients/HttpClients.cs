using System.Net;
using System.Net.Http.Json;
using ShopDemo.Orders.Domain;
using ShopDemo.Orders.Domain.Ports;

namespace ShopDemo.Orders.Command.Clients;

/// <summary>Adaptador HTTP hacia Catalog.</summary>
public sealed class CatalogClient(HttpClient http) : ICatalogClient
{
    public async Task<CatalogProduct?> GetProductAsync(Guid productId, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.GetAsync($"api/products/{productId}", cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<CatalogProduct>(cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            throw OrdersException.Unavailable($"Catalog no disponible: {ex.Message}");
        }
    }
}

/// <summary>Adaptador HTTP hacia Inventory.</summary>
public sealed class InventoryClient(HttpClient http) : IInventoryClient
{
    private sealed record ReserveItem(Guid ProductId, int Quantity);

    private sealed record ReserveRequest(Guid OrderId, IReadOnlyCollection<ReserveItem> Items);

    private sealed record ProblemBody(string? Title, string? Detail);

    public async Task<ReservationResult> ReserveAsync(
        Guid orderId, IReadOnlyCollection<StockLine> lines, CancellationToken cancellationToken)
    {
        try
        {
            var body = new ReserveRequest(orderId, lines.Select(l => new ReserveItem(l.ProductId, l.Quantity)).ToList());
            using var response = await http.PostAsJsonAsync("api/inventory/reservations", body, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                return new ReservationResult(true);
            }

            if (response.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.NotFound or HttpStatusCode.BadRequest)
            {
                var problem = await response.Content.ReadFromJsonAsync<ProblemBody>(cancellationToken);
                return new ReservationResult(false, problem?.Detail ?? problem?.Title ?? "Reserva rechazada.");
            }

            response.EnsureSuccessStatusCode();
            return new ReservationResult(false, "Respuesta inesperada de Inventory.");
        }
        catch (HttpRequestException ex)
        {
            throw OrdersException.Unavailable($"Inventory no disponible: {ex.Message}");
        }
    }

    public async Task ReleaseAsync(Guid orderId, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.PostAsync($"api/inventory/reservations/{orderId}/release", null, cancellationToken);
            if (response.StatusCode != HttpStatusCode.NotFound)
            {
                response.EnsureSuccessStatusCode();
            }
        }
        catch (HttpRequestException ex)
        {
            throw OrdersException.Unavailable($"Inventory no disponible: {ex.Message}");
        }
    }
}
