using ControllerCqrs;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using ShopDemo.Catalog.Services.Command;
using ShopDemo.Catalog.Services.Models;
using ShopDemo.Catalog.Services.Query;

namespace ShopDemo.Catalog.Api.Controllers;

public sealed record UpdateProductRequest(string Name, string? Description, decimal Price, string Category);

[ApiController]
[Route("api/products")]
public sealed class ProductsController(IMediator mediator) : ServiceBaseController(mediator)
{
    /// <summary>Crea un producto (Hito 1).</summary>
    [HttpPost]
    [ProducesResponseType<ProductModel>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ProductModel>> Create(CreateProductCommand command, CancellationToken cancellationToken)
    {
        var result = await SendRequest(command, cancellationToken);
        return result.Value is { } created
            ? CreatedAtAction(nameof(GetById), new { id = created.Id }, created)
            : result;
    }

    [HttpGet]
    public Task<ActionResult<IEnumerable<ProductModel>>> List(
        [FromQuery] string? category, [FromQuery] string? search, [FromQuery] bool onlyActive = true,
        CancellationToken cancellationToken = default)
        => SendRequest(new ListProductsQuery(category, search, onlyActive), cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<ActionResult<ProductModel>> GetById(Guid id, CancellationToken cancellationToken)
        => SendRequest(new GetProductByIdQuery(id), cancellationToken);

    [HttpPut("{id:guid}")]
    public Task<ActionResult<ProductModel>> Update(Guid id, UpdateProductRequest body, CancellationToken cancellationToken)
        => SendRequest(new UpdateProductCommand(id, body.Name, body.Description, body.Price, body.Category), cancellationToken);

    /// <summary>Desactiva el producto (borrado lógico).</summary>
    [HttpDelete("{id:guid}")]
    public Task<ActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
        => SendRequestNoResponse(new DeactivateProductCommand(id), cancellationToken);
}
