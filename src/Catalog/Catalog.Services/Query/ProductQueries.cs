using Core.Cqrs.CommandAndQueryHandler;
using Core.Cqrs.Domain.Repository;
using MediatR;
using ShopDemo.Catalog.Domain.ProductAggregate;
using ShopDemo.Catalog.Services.Models;

namespace ShopDemo.Catalog.Services.Query;

public sealed record GetProductByIdQuery(Guid Id) : IRequest<ProductModel>;

public sealed record ListProductsQuery(string? Category = null, string? Search = null, bool OnlyActive = true)
    : IRequest<IEnumerable<ProductModel>>;

public sealed class GetProductByIdHandler(IReadRepository<Product> repository)
    : BaseQueryHandler<Product, GetProductByIdQuery, ProductModel>(repository)
{
    public override async Task<ProductModel> Handle(GetProductByIdQuery request, CancellationToken cancellationToken)
        => await _repository.FirstOrDefaultAsync(new ProductModelByIdSpec(request.Id), cancellationToken)
           ?? throw Domain.CatalogException.NotFound($"Producto {request.Id} no encontrado.");
}

public sealed class ListProductsHandler(IReadRepository<Product> repository)
    : BaseQueryHandler<Product, ListProductsQuery, IEnumerable<ProductModel>>(repository)
{
    public override async Task<IEnumerable<ProductModel>> Handle(ListProductsQuery request, CancellationToken cancellationToken)
        => await _repository.ListAsync(
            new ProductsSpec(request.Category, request.Search, request.OnlyActive), cancellationToken);
}
