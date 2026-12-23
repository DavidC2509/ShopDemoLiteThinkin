# Guía de endpoints (Hito 0)

Errores: `application/problem+json` (RFC 9457) con `status`, `title`, `detail` y, en Catalog/Orders, `errors`.

## Catalog — `http://localhost:5101`
| Método | Ruta | Descripción | Respuestas |
|---|---|---|---|
| POST | `/api/products` | Crea producto `{sku,name,description?,price,category}` | 201, 400, 409 (SKU duplicado) |
| GET | `/api/products?category=&search=&onlyActive=true` | Lista con filtros | 200 |
| GET | `/api/products/{id}` | Detalle | 200, 404 |
| PUT | `/api/products/{id}` | Actualiza `{name,description?,price,category}` | 200, 400, 404 |
| DELETE | `/api/products/{id}` | Desactiva (borrado lógico) | 200, 404 |

## Inventory — `http://localhost:5103`
| Método | Ruta | Descripción | Respuestas |
|---|---|---|---|
| GET | `/api/inventory/stock` | Lista stock | 200 |
| GET | `/api/inventory/stock/{productId}` | `{onHand,reserved,available}` | 200, 404 |
| PUT | `/api/inventory/stock/{productId}` | Fija existencias `{onHand}` | 200, 400, 409 (bajo lo reservado) |
| POST | `/api/inventory/stock/{productId}/adjust` | Ajuste `{delta}` (entradas/salidas) | 200, 400, 409 |
| POST | `/api/inventory/reservations` | Reserva todo-o-nada `{orderId,items:[{productId,quantity}]}`; **idempotente por orderId** | 201, 400, 409 |
| GET | `/api/inventory/reservations/{orderId}` | Estado de la reserva | 200, 404 |
| POST | `/api/inventory/reservations/{orderId}/release` | Libera y devuelve stock; idempotente | 204, 404 |

## Orders — `http://localhost:5102`
| Método | Ruta | Descripción | Respuestas |
|---|---|---|---|
| POST | `/api/orders` | Crea pedido `Pending` `{customerId,items:[{productId,quantity}]}`; precio/nombre se toman de Catalog | 201, 400, 404 (producto), 409 (inactivo), 503 |
| GET | `/api/orders?customerId=` | Lista | 200 |
| GET | `/api/orders/{id}` | Detalle con líneas y total | 200, 404 |
| POST | `/api/orders/{id}/confirm` | Reserva stock y pasa a `Confirmed` | 200, 404, 409 (stock/estado), 503 |
| POST | `/api/orders/{id}/cancel` | Cancela; si estaba confirmado libera stock | 200, 404, 409 |

Todos exponen `GET /health` y `GET /alive`. En Development: `GET /openapi/v1.json`.

## Analytics — `http://localhost:5104` (Hito 6)
| Método | Ruta | Descripción | Respuestas |
|---|---|---|---|
| GET | `/api/analytics/events?eventType=&source=&limit=100` | Lista eventos de integración registrados | 200 |
| GET | `/api/analytics/summary` | Conteo total, por `eventType` y por `source` | 200 |
| POST | `/api/analytics/events` | Ingesta HTTP local (cuando no se usa Azure Event Hubs) | 202 |

## Flujo de compra (Hito 4)
1. `POST /api/products` → `productId`
2. `PUT /api/inventory/stock/{productId}` `{onHand:10}`
3. `POST /api/orders` → `orderId` (Pending)
4. `POST /api/orders/{orderId}/confirm` → Confirmed, stock reservado
5. `POST /api/orders/{orderId}/cancel` → stock liberado

Se automatiza en `scripts/e2e.ps1` y, en proceso, en `tests/Tests/E2E/PurchaseFlowTests.cs`.
