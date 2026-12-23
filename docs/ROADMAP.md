# Roadmap de hitos (Enfoque 100% Azure)

Estado: ✅ implementado · ⏭️ omitido (solo Azure)

| Hito | Qué demuestras | Validación | Estado | Implementación |
|---|---|---|---|---|
| 0 | Dominio y APIs | `docs/shopdemo.http`, [GUIA-ENDPOINTS](GUIA-ENDPOINTS.md) | ✅ | Contratos OpenAPI y ProblemDetails RFC 9457 |
| 1 | Catalog Clean + CQRS | `POST /api/products` | ✅ | `Core.Cqrs.*` + migración `InitialCatalog` |
| 2 | Orders Clean + CQRS | crear y confirmar pedido | ✅ | `Core.Cqrs.*` + migración `InitialOrders` |
| 3 | Inventory hexagonal | stock y reservas | ✅ | Núcleo puro + migración `InitialInventory` |
| 4 | Integración E2E | `scripts/e2e.ps1`, `PurchaseFlowTests` | ✅ | Flujo completo validado en tests y compose |
| 5 | Mensajería Azure Event Hubs | auto-stock y eventos | ✅ | `ShopDemo.Messaging` (Event Hubs + local forward), auto-stock y commit de reserva |
| 6 | Aspire + Analytics | `GET /api/analytics/events` | ✅ | `AppHost` (Aspire 17) + `ServiceDefaults` + `Analytics.Api` |
| 7 | Release Azure (ACA) | APIs en Container Apps | ✅ | `AppHost` ACA + `azure.yaml` + [main.bicep](../infra/azure/main.bicep) + [guía](HITO-07-AZURE-ACA.md) |
| 8 | Release AWS (ECS) | — | ⏭️ | Omitido por decisión Azure-only |
| 9 | Kubernetes local (Minikube) | Pods y HPA en `shopdemo` | ✅ | [k8s/base](../k8s/base) + `scripts/deploy-minikube.ps1` + [guía](HITO-09-10-K8S-AKS.md) |
| 10 | Azure AKS | ShopDemo en cluster AKS | ✅ | [aks.bicep](../infra/azure/aks.bicep) + [k8s/overlays/aks](../k8s/overlays/aks) + `scripts/deploy-aks.ps1` |
| 11 | Amazon EKS | — | ⏭️ | Omitido por decisión Azure-only |
| 12 | Observabilidad Azure | Logs, `X-Trace-Id`, alertas | ✅ | `Azure.Monitor.OpenTelemetry.AspNetCore`, `X-Trace-Id`, [alerts.bicep](../infra/azure/alerts.bicep) |
| 13 | Resiliencia | `/health`, `/alive`, recuperación | ✅ | DB readiness checks reales + `AddStandardResilienceHandler()` + compensación en Orders |
| 14 | Integración IA (MCP) | Tools MCP y alertas | ✅ | `ShopDemo.Mcp.Api` (`POST /mcp` con 6 tools incl. `check_system_health`) |
| 14b | MCP en contenedores/K8s | `curl .../health` y `/mcp` | ✅ | Dockerfile, Compose (:5105), Aspire, ACA (`shopdemo-mcp`) y K8s/AKS |
