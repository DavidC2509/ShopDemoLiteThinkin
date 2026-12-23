# Arquitectura y decisiones

## Estilos por servicio
- **Catalog / Orders — Clean + CQRS** sobre los NuGets `Core.Cqrs.*` (`BaseDbContext`, `BaseRepository`, `BaseQueryHandler`, `ServiceBaseController`).
  - `Domain` solo referencia `Core.Cqrs.Domain`; las invariantes viven en el agregado (setters privados, constructores que validan) y se expresan con `ServiceException` (`CatalogException`, `OrdersException`) → `ProblemDetails` automático.
  - Queries: `Specification<T, TResult>` con proyección directa a DTO (`record`), sin AutoMapper.
  - Commands: `IRepository<T>` + `UnitOfWork.SaveEntitiesAsync(ct)`.
- **Inventory — Hexagonal**: `Inventory.Application` no referencia EF ni ASP.NET.
  - Puertos de entrada: `IInventoryService`. Puertos de salida: `IStockRepository`, `IReservationRepository`, `IInventoryUnitOfWork`.
  - Adaptadores: `Inventory.Infrastructure` (EF Core) y `Inventory.Api` (Minimal APIs + `IExceptionHandler`).
  - Probado con puertos falsos (`FakeStore`) sin base de datos.

## Decisiones clave
| Tema | Decisión |
|---|---|
| Consistencia pedido ↔ stock | `confirm` reserva en Inventory y luego persiste; si falla el guardado se **compensa** liberando la reserva. Reservas **idempotentes** por `orderId` y todo-o-nada. |
| Concurrencia en stock | `rowversion` en `StockItem` (shadow property); un conflicto devuelve 409 reintentable. |
| Precios | Orders guarda un *snapshot* (sku, nombre, precio) del producto al crear el pedido. |
| Eventos | `Order.Confirm()` registra `OrderConfirmedEvent` (post-save) vía `DomainEventEntity`; base del Hito 5. |
| Tiempo/IDs | `TimeProvider`, `Guid.CreateVersion7()`; sin `DateTime.Now`. |
| Errores | RFC 9457 (`ProblemDetails`) en los tres servicios. |
| Paquetes | Central Package Management (`Directory.Packages.props`); transitivas vulnerables fijadas (SqlClient → `System.Security.Cryptography.*`, `Microsoft.OpenApi`). |

## Deuda conocida (a cerrar en próximos hitos)
1. **Sin autenticación/autorización** ni HTTPS redirection (los contenedores hablan HTTP interno; TLS lo termina el ingress/ACA/ALB).
2. **Sin FluentValidation**: la validación está en el dominio. Añadir `IPipelineBehavior` si crece la superficie de entrada.
3. **Outbox transaccional**: hoy los eventos se publican inmediatamente tras `SaveEntitiesAsync`; agregar Outbox antes de producción crítica.
4. Los NuGets `Core.Cqrs.*` se consumen del feed local `.nuget-local`; publicar en NuGet.org y retirar el feed.
5. `docker compose` y `AppHost` requieren Docker activo en la máquina para levantar SQL Server real; la lógica completa está verificada con `dotnet test` (33 tests). Ejecutar `scripts/e2e.ps1` con Docker activo para validar contra SQL Server real.
