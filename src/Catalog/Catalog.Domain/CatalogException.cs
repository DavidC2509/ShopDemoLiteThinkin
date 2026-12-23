using Core.Cqrs.Domain.Exceptions;

namespace ShopDemo.Catalog.Domain;

/// <summary>Error de negocio de Catalog, traducido a ProblemDetails por ControllerCqrs.</summary>
public sealed class CatalogException : ServiceException
{
    private CatalogException(int status, string message, Dictionary<string, List<string>>? errors = null)
        : base(message)
    {
        HttpStatusCode = status;
        Errors = errors ?? [];
    }

    public override int HttpStatusCode { get; }

    public override string ErrorMessage => Message;

    public override Dictionary<string, List<string>> Errors { get; }

    public static CatalogException Invalid(string field, string message)
        => new(400, message, new() { [field] = [message] });

    public static CatalogException NotFound(string message) => new(404, message);

    public static CatalogException Conflict(string message) => new(409, message);
}
