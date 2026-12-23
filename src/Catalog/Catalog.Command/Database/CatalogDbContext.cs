using Core.Cqrs.CommandAndQueryHandler;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ShopDemo.Catalog.Domain.ProductAggregate;

namespace ShopDemo.Catalog.Command.Database;

public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options, IMediator mediator)
    : BaseDbContext(options, mediator)
{
    public override string Owner => "catalog";

    public override string TablePrefix => "catalog";

    public DbSet<Product> Products => Set<Product>();

    // Las IEntityTypeConfiguration<T> se aplican automáticamente desde BaseDbContext.
    protected override void OnPreModelCreating(ModelBuilder modelBuilder)
    {
    }
}
