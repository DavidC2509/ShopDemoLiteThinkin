using System.Text.Json.Serialization;
using ShopDemo.Orders.Domain.OrderAggregate;

namespace ShopDemo.Orders.Services.Models;

public sealed record OrderItemModel(Guid ProductId, string Sku, string ProductName, decimal UnitPrice, int Quantity, decimal Subtotal);

public sealed record OrderModel(
    Guid Id,
    Guid CustomerId,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] OrderStatus Status,
    decimal Total,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ConfirmedAt,
    IReadOnlyList<OrderItemModel> Items)
{
    public static OrderModel From(Order o)
        => new(
            o.Id,
            o.CustomerId,
            o.Status,
            o.Total,
            o.CreatedAt,
            o.ConfirmedAt,
            o.Items.Select(i => new OrderItemModel(i.ProductId, i.Sku, i.ProductName, i.UnitPrice, i.Quantity, i.Subtotal)).ToList());
}
