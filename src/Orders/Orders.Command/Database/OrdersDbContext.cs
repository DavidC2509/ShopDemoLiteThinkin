using Core.Cqrs.CommandAndQueryHandler;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ShopDemo.Orders.Domain.OrderAggregate;

namespace ShopDemo.Orders.Command.Database;

public sealed class OrdersDbContext(DbContextOptions<OrdersDbContext> options, IMediator mediator)
    : BaseDbContext(options, mediator)
{
    public override string Owner => "orders";

    public override string TablePrefix => "orders";

    public DbSet<Order> Orders => Set<Order>();

    protected override void OnPreModelCreating(ModelBuilder modelBuilder)
    {
    }
}
