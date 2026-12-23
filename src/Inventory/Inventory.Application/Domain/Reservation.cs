namespace ShopDemo.Inventory.Application.Domain;

public enum ReservationStatus
{
    Active = 0,
    Released = 1,
    Committed = 2
}

public sealed record ReservationLine(Guid ProductId, int Quantity);

/// <summary>Reserva de stock asociada a un pedido (una por pedido: idempotente).</summary>
public sealed class Reservation
{
    private readonly List<ReservationLine> _lines = [];

    private Reservation()
    {
    }

    public Guid OrderId { get; private set; }

    public ReservationStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyCollection<ReservationLine> Lines => _lines.AsReadOnly();

    public static Reservation Create(Guid orderId, IEnumerable<ReservationLine> lines, DateTimeOffset now)
    {
        if (orderId == Guid.Empty)
        {
            throw InventoryException.Invalid("orderId es obligatorio.");
        }

        var merged = lines
            .GroupBy(l => l.ProductId)
            .Select(g => new ReservationLine(g.Key, g.Sum(l => l.Quantity)))
            .ToList();

        if (merged.Count == 0)
        {
            throw InventoryException.Invalid("La reserva debe tener al menos una línea.");
        }

        if (merged.Any(l => l.Quantity <= 0))
        {
            throw InventoryException.Invalid("Todas las cantidades deben ser mayores que cero.");
        }

        var reservation = new Reservation { OrderId = orderId, Status = ReservationStatus.Active, CreatedAt = now };
        reservation._lines.AddRange(merged);
        return reservation;
    }

    public void Release()
    {
        Status = ReservationStatus.Released;
    }

    public void Commit()
    {
        Status = ReservationStatus.Committed;
    }
}
