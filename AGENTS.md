---
description: Reglas del repositorio ShopDemo (reto de microservicios .NET 10: Catalog, Orders, Inventory).
---

# Reglas del proyecto ShopDemo

- **Catalog y Orders**: Clean + CQRS con `Core.Cqrs.*` (Domain → Command(infra) → Services → Api). **Inventory**: hexagonal; `Inventory.Application` no puede referenciar EF Core, Messaging ni ASP.NET. **Analytics**: Minimal API que consume eventos.
- **Mensajería (Hito 5)**: `ShopDemo.Messaging` soporta Azure Event Hubs (`Messaging__EventHubsConnectionString`) y modo local/HTTP (`Messaging__LocalForwardUrls`).
- **Aspire y ServiceDefaults (Hito 6)**: `src/AppHost` orquesta SQL Server + los 4 servicios; `ShopDemo.ServiceDefaults` aporta OpenTelemetry, `/health`, `/alive`, service discovery y resiliencia HTTP.
- **Migraciones EF Core**: usar `dotnet tool run dotnet-ef migrations add <Nombre> --project <Infra> --startup-project <Infra>`. Al arrancar se aplica `MigrateAsync()` en BD relacional y `EnsureCreatedAsync()` en InMemory.
- Cada servicio tiene su propia BD; la comunicación síncrona es HTTP y la asíncrona por eventos de integración (`IntegrationEventEnvelope`).
- Errores de negocio: `CatalogException` / `OrdersException` (`ServiceException`) o `InventoryException`; siempre `ProblemDetails`. No usar `[Produces("application/json")]` en controllers (anula `application/problem+json`).
- Paquetes: versiones solo en `Directory.Packages.props`; no añadir versiones en los `.csproj`. `TreatWarningsAsErrors` está activo: no suprimir avisos de vulnerabilidad, fijar versión parcheada.
- Configuración por variables de entorno (`ConnectionStrings__*`, `Services__*__BaseUrl`); nunca secretos reales en `appsettings.json` (las contraseñas actuales son solo de demo local).
- Antes de terminar una tarea: `dotnet build` y `dotnet test` (30 tests; el E2E en proceso usa EF InMemory). Para validar con SQL Server real: `docker compose up -d --build` + `./scripts/e2e.ps1`.
- Los hitos 5-14 y su siguiente paso concreto están en `docs/ROADMAP.md`; actualizarlo al avanzar.
