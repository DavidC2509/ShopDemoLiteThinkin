using Core.Cqrs.CommandAndQueryHandler;
using Core.Cqrs.Domain.Repository;
using MediatR;
using ShopDemo.Messaging;
using ShopDemo.Orders.Domain;
using ShopDemo.Orders.Domain.OrderAggregate;
using ShopDemo.Orders.Domain.Ports;
using ShopDemo.Orders.Services.Models;

namespace ShopDemo.Orders.Services.Command;

public sealed record OrderLine(Guid ProductId, int Quantity);

public sealed record CreateOrderCommand(Guid CustomerId, IReadOnlyList<OrderLine> Items) : IRequest<OrderModel>;

public sealed record ConfirmOrderCommand(Guid OrderId) : IRequest<OrderModel>;

public sealed record CancelOrderCommand(Guid OrderId) : IRequest<OrderModel>;

/// <summary>Crea el pedido tomando precio y nombre de Catalog (snapshot).</summary>
public sealed class CreateOrderHandler(IRepository<Order> repository, ICatalogClient catalog)
    : BaseCommandHandler<IRepository<Order>, CreateOrderCommand, OrderModel>(repository)
{
    public override async Task<OrderModel> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        if (request.Items is null || request.Items.Count == 0)
        {
            throw OrdersException.Invalid("items", "El pedido debe tener al menos un producto.");
        }

        var items = new List<OrderItem>();
        foreach (var line in request.Items)
        {
            var product = await catalog.GetProductAsync(line.ProductId, cancellationToken)
                ?? throw OrdersException.NotFound($"Producto {line.ProductId} no existe en el catálogo.");

            if (!product.IsActive)
            {
                throw OrdersException.Conflict($"El producto '{product.Name}' no está disponible.");
            }

            items.Add(new OrderItem(product.Id, product.Sku, product.Name, product.Price, line.Quantity));
        }

        var order = Order.Create(request.CustomerId, items);
        _repository.Add(order);
        await _repository.UnitOfWork.SaveEntitiesAsync(cancellationToken);
        return OrderModel.From(order);
    }
}

/// <summary>Reserva stock en Inventory y confirma; compensa (libera) si falla la persistencia.</summary>
public sealed class ConfirmOrderHandler(IRepository<Order> repository, IInventoryClient inventory)
    : BaseCommandHandler<IRepository<Order>, ConfirmOrderCommand, OrderModel>(repository)
{
    public override async Task<OrderModel> Handle(ConfirmOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await _repository.GetByIdAsync(request.OrderId, cancellationToken)
            ?? throw OrdersException.NotFound($"Pedido {request.OrderId} no encontrado.");

        order.EnsureCanConfirm();

        var lines = order.Items.Select(i => new StockLine(i.ProductId, i.Quantity)).ToList();
        var reservation = await inventory.ReserveAsync(order.Id, lines, cancellationToken);
        if (!reservation.Success)
        {
            throw OrdersException.Conflict($"No se pudo reservar stock: {reservation.Error}");
        }

        try
        {
            order.Confirm();
            await _repository.UnitOfWork.SaveEntitiesAsync(cancellationToken);
        }
        catch
        {
            // Compensación: no dejar stock reservado para un pedido no confirmado.
            await inventory.ReleaseAsync(order.Id, CancellationToken.None);
            throw;
        }

        return OrderModel.From(order);
    }
}

public sealed class CancelOrderHandler(IRepository<Order> repository, IInventoryClient inventory, IEventPublisher publisher)
    : BaseCommandHandler<IRepository<Order>, CancelOrderCommand, OrderModel>(repository)
{
    public override async Task<OrderModel> Handle(CancelOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await _repository.GetByIdAsync(request.OrderId, cancellationToken)
            ?? throw OrdersException.NotFound($"Pedido {request.OrderId} no encontrado.");

        var wasConfirmed = order.Status == OrderStatus.Confirmed;
        order.Cancel();

        if (wasConfirmed)
        {
            await inventory.ReleaseAsync(order.Id, cancellationToken);
        }

        await _repository.UnitOfWork.SaveEntitiesAsync(cancellationToken);

        await publisher.PublishAsync(
            EventTypes.OrderCancelled,
            "orders",
            new OrderCancelledIntegrationEvent(order.Id, order.CustomerId),
            cancellationToken);

        return OrderModel.From(order);
    }
}
