namespace ShopDemo.Inventory.Application.Domain;

public enum InventoryErrorKind
{
    Invalid,
    NotFound,
    Conflict
}

public sealed class InventoryException : Exception
{
    private InventoryException(InventoryErrorKind kind, string message) : base(message)
    {
        Kind = kind;
    }

    public InventoryErrorKind Kind { get; }

    public static InventoryException Invalid(string message) => new(InventoryErrorKind.Invalid, message);

    public static InventoryException NotFound(string message) => new(InventoryErrorKind.NotFound, message);

    public static InventoryException Conflict(string message) => new(InventoryErrorKind.Conflict, message);
}

/// <summary>Otro proceso modificó el stock a la vez; el llamador puede reintentar.</summary>
public sealed class ConcurrencyConflictException(string message, Exception? inner = null)
    : Exception(message, inner);
