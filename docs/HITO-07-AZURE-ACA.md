# Hito 7 — Release en Azure Container Apps (ACA)

ShopDemo soporta **dos caminos** para desplegar en Azure Container Apps, ambos usando el mismo código `.NET 10` sin cambios:

---

## Opción A — Con .NET Aspire + Azure Developer CLI (`azd`) (más rápido)

`src/AppHost/Program.cs` ya incluye `builder.AddAzureContainerAppEnvironment("shopdemo-env")` y la raíz tiene `azure.yaml`.

### Requisitos
```powershell
winget install Microsoft.Azd
```

### Despliegue
```powershell
azd auth login
azd init          # confirma el proyecto Aspire existente
azd up            # aprovisiona ACA Environment, ACR, SQL y despliega las 4 APIs
```

---

## Opción B — Infraestructura Bicep completa + `az acr build` (producción / sin Docker local)

Incluye **ACR** (Managed Identity `AcrPull`), **Azure SQL** (3 BDs), **Azure Event Hubs** (`shopdemo-events`), **Log Analytics + Application Insights** y **4 Azure Container Apps** con probes `/health` y `/alive` y autoescalado.

### Requisitos
```powershell
winget install Microsoft.AzureCLI
```

### Despliegue
```powershell
az login
$env:SQL_ADMIN_PASSWORD = "TuPasswordSegura123!"
./scripts/deploy-azure.ps1 -ResourceGroup rg-shopdemo -Location eastus2 -SqlAdminPassword $env:SQL_ADMIN_PASSWORD
```

El script:
1. Crea el Resource Group y aprovisiona la infraestructura con [infra/azure/main.bicep](../infra/azure/main.bicep).
2. Construye las 4 imágenes directamente en Azure (`az acr build`, no requiere Docker local).
3. Actualiza las 4 Container Apps con las imágenes reales y sus secretos (`ConnectionStrings__*`, `Messaging__EventHubsConnectionString`).
4. Ejecuta automáticamente `scripts/e2e.ps1` contra las URLs públicas HTTPS en Azure.

---

## Validación del Hito 7
1. `GET https://<catalog-fqdn>/health` → `200 Healthy`
2. `GET https://<orders-fqdn>/health` → `200 Healthy`
3. `GET https://<inventory-fqdn>/health` → `200 Healthy`
4. `GET https://<analytics-fqdn>/health` → `200 Healthy`
5. Ejecutar `./scripts/e2e.ps1 -Catalog <url> -Orders <url> -Inventory <url>` → compra completa OK.
6. Consultar `GET https://<analytics-fqdn>/api/analytics/events` → aparecen los eventos publicados por Azure Event Hubs.

## Limpieza (evitar costos)
```powershell
az group delete --name rg-shopdemo --yes --no-wait
```
