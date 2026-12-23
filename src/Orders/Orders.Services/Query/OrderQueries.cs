using Ardalis.Specification;
using Core.Cqrs.CommandAndQueryHandler;
using Core.Cqrs.Domain.Repository;
using MediatR;
using ShopDemo.Orders.Domain;
using ShopDemo.Orders.Domain.OrderAggregate;
using ShopDemo.Orders.Services.Models;

namespace ShopDemo.Orders.Services.Query;

public sealed record GetOrderByIdQuery(Guid Id) : IRequest<OrderModel>;

public sealed record ListOrdersQuery(Guid? CustomerId = null) : IRequest<IEnumerable<OrderModel>>;

internal static class OrderProjection
{
    public static void Apply(ISpecificationBuilder<Order, OrderModel> query)
        => query.Select(x => new OrderModel(
            x.Id,
            x.CustomerId,
            x.Status,
            x.Items.Sum(i => i.UnitPrice * i.Quantity),
            x.CreatedAt,
            x.ConfirmedAt,
            x.Items.Select(i => new OrderItemModel(i.ProductId, i.Sku, i.ProductName, i.UnitPrice, i.Quantity, i.UnitPrice * i.Quantity)).ToList()));
}

public sealed class OrderByIdSpec : Specification<Order, OrderModel>
{
    public OrderByIdSpec(Guid id)
    {
        OrderProjection.Apply(Query);
        Query.Where(x => x.Id == id);
    }
}

public sealed class OrdersSpec : Specification<Order, OrderModel>
{
    public OrdersSpec(Guid? customerId)
    {
        OrderProjection.Apply(Query);
        Query.Where(x => x.CustomerId == customerId!.Value, customerId.HasValue);
        Query.OrderByDescending(x => x.CreatedAt);
    }
}

public sealed class GetOrderByIdHandler(IReadRepository<Order> repository)
    : BaseQueryHandler<Order, GetOrderByIdQuery, OrderModel>(repository)
{
    public override async Task<OrderModel> Handle(GetOrderByIdQuery request, CancellationToken cancellationToken)
        => await _repository.FirstOrDefaultAsync(new OrderByIdSpec(request.Id), cancellationToken)
           ?? throw OrdersException.NotFound($"Pedido {request.Id} no encontrado.");
}

public sealed class ListOrdersHandler(IReadRepository<Order> repository)
    : BaseQueryHandler<Order, ListOrdersQuery, IEnumerable<OrderModel>>(repository)
{
    public override async Task<IEnumerable<OrderModel>> Handle(ListOrdersQuery request, CancellationToken cancellationToken)
        => await _repository.ListAsync(new OrdersSpec(request.CustomerId), cancellationToken);
}
