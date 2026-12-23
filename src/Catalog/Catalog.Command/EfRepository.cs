using Core.Cqrs.CommandAndQueryHandler.Repository;
using Core.Cqrs.Domain;
using Core.Cqrs.Domain.Domain;
using Core.Cqrs.Domain.Repository;
using ShopDemo.Catalog.Command.Database;

namespace ShopDemo.Catalog.Command;

public sealed class EfRepository<T>(CatalogDbContext context)
    : BaseRepository<T, CatalogDbContext>(context), IRepository<T>
    where T : BaseEntity, IAggregateRoot;
