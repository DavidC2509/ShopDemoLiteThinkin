using Core.Cqrs.Domain.Exceptions;

namespace ShopDemo.Orders.Domain;

public sealed class OrdersException : ServiceException
{
    private OrdersException(int status, string message, Dictionary<string, List<string>>? errors = null)
        : base(message)
    {
        HttpStatusCode = status;
        Errors = errors ?? [];
    }

    public override int HttpStatusCode { get; }

    public override string ErrorMessage => Message;

    public override Dictionary<string, List<string>> Errors { get; }

    public static OrdersException Invalid(string field, string message)
        => new(400, message, new() { [field] = [message] });

    public static OrdersException NotFound(string message) => new(404, message);

    public static OrdersException Conflict(string message) => new(409, message);

    /// <summary>Un servicio dependiente (Catalog/Inventory) no responde.</summary>
    public static OrdersException Unavailable(string message) => new(503, message);
}
