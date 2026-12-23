using ControllerCqrs;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using ShopDemo.Orders.Services.Command;
using ShopDemo.Orders.Services.Models;
using ShopDemo.Orders.Services.Query;

namespace ShopDemo.Orders.Api.Controllers;

[ApiController]
[Route("api/orders")]
public sealed class OrdersController(IMediator mediator) : ServiceBaseController(mediator)
{
    /// <summary>Crea un pedido Pending con precios tomados de Catalog (Hito 2).</summary>
    [HttpPost]
    [ProducesResponseType<OrderModel>(StatusCodes.Status201Created)]
    public async Task<ActionResult<OrderModel>> Create(CreateOrderCommand command, CancellationToken cancellationToken)
    {
        var result = await SendRequest(command, cancellationToken);
        return result.Value is { } created
            ? CreatedAtAction(nameof(GetById), new { id = created.Id }, created)
            : result;
    }

    [HttpGet]
    public Task<ActionResult<IEnumerable<OrderModel>>> List([FromQuery] Guid? customerId, CancellationToken cancellationToken)
        => SendRequest(new ListOrdersQuery(customerId), cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<ActionResult<OrderModel>> GetById(Guid id, CancellationToken cancellationToken)
        => SendRequest(new GetOrderByIdQuery(id), cancellationToken);

    /// <summary>Reserva stock en Inventory y confirma el pedido.</summary>
    [HttpPost("{id:guid}/confirm")]
    public Task<ActionResult<OrderModel>> Confirm(Guid id, CancellationToken cancellationToken)
        => SendRequest(new ConfirmOrderCommand(id), cancellationToken);

    /// <summary>Cancela el pedido; si estaba confirmado libera el stock.</summary>
    [HttpPost("{id:guid}/cancel")]
    public Task<ActionResult<OrderModel>> Cancel(Guid id, CancellationToken cancellationToken)
        => SendRequest(new CancelOrderCommand(id), cancellationToken);
}
