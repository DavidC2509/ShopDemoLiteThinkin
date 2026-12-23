using Core.Cqrs.CommandAndQueryHandler;
using Core.Cqrs.Domain.Repository;
using MediatR;
using ShopDemo.Catalog.Domain;
using ShopDemo.Catalog.Domain.ProductAggregate;
using ShopDemo.Catalog.Services.Models;
using ShopDemo.Messaging;

namespace ShopDemo.Catalog.Services.Command;

public sealed record CreateProductCommand(string Sku, string Name, string? Description, decimal Price, string Category)
    : IRequest<ProductModel>;

public sealed record UpdateProductCommand(Guid Id, string Name, string? Description, decimal Price, string Category)
    : IRequest<ProductModel>;

public sealed record DeactivateProductCommand(Guid Id) : IRequest;

public sealed class CreateProductHandler(IRepository<Product> repository, IEventPublisher publisher)
    : BaseCommandHandler<IRepository<Product>, CreateProductCommand, ProductModel>(repository)
{
    public override async Task<ProductModel> Handle(CreateProductCommand request, CancellationToken cancellationToken)
    {
        var product = new Product(request.Sku, request.Name, request.Description, request.Price, request.Category);

        if (await _repository.AnyAsync(new ProductBySkuSpec(product.Sku), cancellationToken))
        {
            throw CatalogException.Conflict($"Ya existe un producto con SKU '{product.Sku}'.");
        }

        _repository.Add(product);
        await _repository.UnitOfWork.SaveEntitiesAsync(cancellationToken);

        await publisher.PublishAsync(
            EventTypes.ProductCreated,
            "catalog",
            new ProductCreatedIntegrationEvent(product.Id, product.Sku, product.Name, product.Price, product.Category),
            cancellationToken);

        return ProductModel.From(product);
    }
}

public sealed class UpdateProductHandler(IRepository<Product> repository)
    : BaseCommandHandler<IRepository<Product>, UpdateProductCommand, ProductModel>(repository)
{
    public override async Task<ProductModel> Handle(UpdateProductCommand request, CancellationToken cancellationToken)
    {
        var product = await _repository.GetByIdAsync(request.Id, cancellationToken)
            ?? throw CatalogException.NotFound($"Producto {request.Id} no encontrado.");

        product.Update(request.Name, request.Description, request.Price, request.Category);
        await _repository.UnitOfWork.SaveEntitiesAsync(cancellationToken);
        return ProductModel.From(product);
    }
}

public sealed class DeactivateProductHandler(IRepository<Product> repository) : IRequestHandler<DeactivateProductCommand>
{
    public async Task Handle(DeactivateProductCommand request, CancellationToken cancellationToken)
    {
        var product = await repository.GetByIdAsync(request.Id, cancellationToken)
            ?? throw CatalogException.NotFound($"Producto {request.Id} no encontrado.");

        product.Deactivate();
        await repository.UnitOfWork.SaveEntitiesAsync(cancellationToken);
    }
}
