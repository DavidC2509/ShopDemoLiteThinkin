# ShopDemo

Tienda en línea como sistema distribuido de microservicios en **.NET 10** (Reto 3). Este repositorio implementa los **hitos 0-6**; los hitos 7-14 están planificados en [docs/ROADMAP.md](docs/ROADMAP.md).

| Servicio | Estilo | Puerto (compose) | Base de datos |
|---|---|---|---|
| **Catalog** | Clean Architecture + CQRS (`Core.Cqrs.*`) | 5101 | `ShopDemoCatalog` |
| **Orders** | Clean Architecture + CQRS (`Core.Cqrs.*`) | 5102 | `ShopDemoOrders` |
| **Inventory** | **Hexagonal** (puertos y adaptadores) | 5103 | `ShopDemoInventory` |
| **Analytics** | Minimal API + consumidor de eventos | 5104 | En memoria (acotado) |
| **AppHost** | .NET Aspire (orquestación + dashboard OTel) | Dashboard Aspire | Orquesta SQL Server + 4 APIs |

Cada servicio tiene su propia base de datos (SQL Server); Orders consulta a Catalog y reserva stock en Inventory **solo por HTTP**.

```mermaid
flowchart LR
  C[Cliente] --> O[Orders API]
  O -- "GET /api/products/{id}" --> CA[Catalog API]
  O -- "POST /api/inventory/reservations" --> I[Inventory API]
  CA --> D1[(Catalog DB)]
  O --> D2[(Orders DB)]
  I --> D3[(Inventory DB)]
```

## Requisitos
- .NET SDK 10+ · Docker (para `docker compose`)
- Los paquetes `Core.Cqrs.*` 1.0.4 se resuelven del feed local versionado en [.nuget-local](.nuget-local) (ver [nuget.config](nuget.config)) hasta publicarlos en NuGet.org.

## Ejecutar
```powershell
dotnet test                                # unitarias + integración + E2E + mensajería/analytics
dotnet run --project src/AppHost           # Hito 6: .NET Aspire (dashboard + SQL Server + 4 APIs)
docker compose up -d --build               # SQL Server + 4 APIs
./scripts/e2e.ps1                          # Hito 4: compra completa contra compose
```
Requests de ejemplo: [docs/shopdemo.http](docs/shopdemo.http) · Endpoints: [docs/GUIA-ENDPOINTS.md](docs/GUIA-ENDPOINTS.md).

Para ejecutar un servicio sin Docker: `docker compose up -d sqlserver` y, por ejemplo, `dotnet run --project src/Catalog/Catalog.Api --urls http://localhost:5101` (Orders: `--urls http://localhost:5102`; Inventory: `--urls http://localhost:5103`).

## Estructura
```
src/
  Catalog/   Catalog.Domain · Catalog.Command (EF, repos) · Catalog.Services (CQRS) · Catalog.Api
  Orders/    Orders.Domain  · Orders.Command  (EF, clientes HTTP) · Orders.Services · Orders.Api
  Inventory/ Inventory.Application (dominio + puertos + casos de uso) · Inventory.Infrastructure (adaptador EF) · Inventory.Api (adaptador HTTP)
tests/Tests  xUnit: dominio, núcleo hexagonal con puertos falsos, APIs y flujo E2E
```
Reglas de dependencias, decisiones y deuda conocida: [docs/ARQUITECTURA.md](docs/ARQUITECTURA.md).
