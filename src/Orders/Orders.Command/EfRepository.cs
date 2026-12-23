using Core.Cqrs.CommandAndQueryHandler.Repository;
using Core.Cqrs.Domain;
using Core.Cqrs.Domain.Domain;
using Core.Cqrs.Domain.Repository;
using ShopDemo.Orders.Command.Database;

namespace ShopDemo.Orders.Command;

public sealed class EfRepository<T>(OrdersDbContext context)
    : BaseRepository<T, OrdersDbContext>(context), IRepository<T>
    where T : BaseEntity, IAggregateRoot;
