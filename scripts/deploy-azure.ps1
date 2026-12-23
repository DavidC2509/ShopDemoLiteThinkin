<#
.SYNOPSIS
  Despliegue completo de ShopDemo en Azure Container Apps (Hito 7).
  Usa `az acr build` para construir las imágenes directamente en Azure (no requiere Docker local).
.EXAMPLE
  ./scripts/deploy-azure.ps1 -ResourceGroup rg-shopdemo -Location eastus2 -SqlAdminPassword $env:SQL_ADMIN_PASSWORD
#>
param(
    [Parameter(Mandatory)] [string]$ResourceGroup,
    [string]$Location = 'eastus2',
    [string]$EnvironmentName = 'shopdemo',
    [Parameter(Mandatory)] [string]$SqlAdminPassword,
    [string]$ImageTag = (git rev-parse --short HEAD 2>$null | ForEach-Object { $_ }) ?? 'latest'
)
$ErrorActionPreference = 'Stop'

Write-Host "==> 1. Creando Resource Group '$ResourceGroup' en '$Location'" -ForegroundColor Cyan
az group create --name $ResourceGroup --location $Location --output none

Write-Host "==> 2. Aprovisionando infraestructura base (ACR, SQL, Event Hubs, ACA) con imágenes placeholder" -ForegroundColor Cyan
$init = az deployment group create `
    --resource-group $ResourceGroup `
    --template-file infra/azure/main.bicep `
    --parameters environmentName=$EnvironmentName sqlAdminPassword=$SqlAdminPassword imageTag=$ImageTag usePlaceholderImages=true `
    --query properties.outputs -o json | ConvertFrom-Json

$acrName = $init.acrName.value
Write-Host "    ACR creado: $acrName" -ForegroundColor Green

$services = @(
    @{ Name = 'shopdemo-catalog';   Project = 'Catalog/Catalog.Api' }
    @{ Name = 'shopdemo-orders';    Project = 'Orders/Orders.Api' }
    @{ Name = 'shopdemo-inventory'; Project = 'Inventory/Inventory.Api' }
    @{ Name = 'shopdemo-analytics'; Project = 'Analytics/Analytics.Api' }
    @{ Name = 'shopdemo-mcp';       Project = 'Mcp/Mcp.Api' }
)

Write-Host "==> 3. Construyendo y subiendo las 4 imágenes en ACR ($acrName:$ImageTag)" -ForegroundColor Cyan
foreach ($svc in $services) {
    Write-Host "    -> $($svc.Name):$ImageTag"
    az acr build --registry $acrName --image "$($svc.Name):$ImageTag" --build-arg "PROJECT=$($svc.Project)" --file Dockerfile . --only-show-errors
}

Write-Host "==> 4. Desplegando imágenes reales en Azure Container Apps" -ForegroundColor Cyan
$out = az deployment group create `
    --resource-group $ResourceGroup `
    --template-file infra/azure/main.bicep `
    --parameters environmentName=$EnvironmentName sqlAdminPassword=$SqlAdminPassword imageTag=$ImageTag usePlaceholderImages=false `
    --query properties.outputs -o json | ConvertFrom-Json

Write-Host "`n==> 5. Validando /health y ejecutando E2E contra Azure" -ForegroundColor Cyan
Write-Host "    Catalog:   $($out.catalogUrl.value)"
Write-Host "    Orders:    $($out.ordersUrl.value)"
Write-Host "    Inventory: $($out.inventoryUrl.value)"
Write-Host "    Analytics: $($out.analyticsUrl.value)"
Write-Host "    MCP:       $($out.mcpUrl.value)/mcp"

./scripts/e2e.ps1 -Catalog $out.catalogUrl.value -Orders $out.ordersUrl.value -Inventory $out.inventoryUrl.value
