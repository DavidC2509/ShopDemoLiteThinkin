using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using ShopDemo.Inventory.Application.Domain;

namespace ShopDemo.Inventory.Api;

/// <summary>Adaptador de entrada: traduce errores del núcleo a ProblemDetails (RFC 9457).</summary>
public sealed class InventoryExceptionHandler(IProblemDetailsService problemDetails, ILogger<InventoryExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title) = exception switch
        {
            InventoryException { Kind: InventoryErrorKind.Invalid } => (StatusCodes.Status400BadRequest, "Solicitud inválida"),
            InventoryException { Kind: InventoryErrorKind.NotFound } => (StatusCodes.Status404NotFound, "No encontrado"),
            InventoryException { Kind: InventoryErrorKind.Conflict } => (StatusCodes.Status409Conflict, "Conflicto de inventario"),
            ConcurrencyConflictException => (StatusCodes.Status409Conflict, "Conflicto de concurrencia"),
            _ => (StatusCodes.Status500InternalServerError, "Error inesperado")
        };

        if (status == StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Excepción no controlada en {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path.Value);
        }

        httpContext.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = title,
                Detail = status == StatusCodes.Status500InternalServerError ? null : exception.Message
            }
        });
    }
}
