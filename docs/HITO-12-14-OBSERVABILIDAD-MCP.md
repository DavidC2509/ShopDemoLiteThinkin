# Hitos 12, 13, 14 y 14b — Observabilidad, Resiliencia y Servidor MCP

## Hito 12 — Observabilidad (Azure Monitor + `X-Trace-Id` + Alertas)
- `ShopDemo.ServiceDefaults` exporta logs, métricas y trazas a **Application Insights** en cuanto existe `APPLICATIONINSIGHTS_CONNECTION_STRING` (`Azure.Monitor.OpenTelemetry.AspNetCore`).
- Cada respuesta HTTP incluye el header `X-Trace-Id` y el scope de logging registra `TraceId` para correlación extremo a extremo.
- Alertas Azure Monitor en [infra/azure/alerts.bicep](../infra/azure/alerts.bicep) (errores 5xx > 5 en 5 min y latencia promedio > 2s):
```powershell
az deployment group create --resource-group rg-shopdemo --template-file infra/azure/alerts.bicep --parameters appInsightsId=<appInsightsId> alertEmail=tu@correo.com
```

## Hito 13 — Resiliencia
- `/alive`: liveness check sin dependencias externas (para reinicio de contenedores).
- `/health`: readiness check con prueba real de BD (`CanConnectAsync`) y salida JSON con `traceId` y duración por check.
- `AddStandardResilienceHandler()` en todos los `HttpClient` (timeouts, retries con backoff y circuit breaker) + compensación automática en `ConfirmOrderHandler`.

## Hitos 14 y 14b — Servidor MCP de IA (`ShopDemo.Mcp.Api`)
Expone Streamable HTTP JSON-RPC 2.0 en `POST /mcp` (y resumen en `GET /mcp` + `GET /health`):
- Tools disponibles: `list_products`, `get_product`, `get_stock`, `get_order`, `get_analytics_summary`, `check_system_health`.

Validación rápida con `curl`:
```bash
curl http://localhost:5105/health
curl http://localhost:5105/mcp
curl -X POST http://localhost:5105/mcp -H "Content-Type: application/json" \
  -d '{"jsonrpc":"2.0","id":1,"method":"tools/list"}'
curl -X POST http://localhost:5105/mcp -H "Content-Type: application/json" \
  -d '{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"check_system_health"}}'
```
