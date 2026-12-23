<#
.SYNOPSIS
  Hito 9 - Despliega ShopDemo en Minikube con pods y HPA en el namespace shopdemo.
#>
$ErrorActionPreference = 'Stop'

Write-Host "==> 1. Habilitando metrics-server en Minikube (requerido para HPA)" -ForegroundColor Cyan
minikube addons enable metrics-server

Write-Host "==> 2. Construyendo las 5 imágenes dentro del daemon Docker de Minikube" -ForegroundColor Cyan
& minikube -p minikube docker-env --shell powershell | Invoke-Expression

$services = @(
    @{ Name = 'shopdemo-catalog';   Project = 'Catalog/Catalog.Api' }
    @{ Name = 'shopdemo-orders';    Project = 'Orders/Orders.Api' }
    @{ Name = 'shopdemo-inventory'; Project = 'Inventory/Inventory.Api' }
    @{ Name = 'shopdemo-analytics'; Project = 'Analytics/Analytics.Api' }
    @{ Name = 'shopdemo-mcp';       Project = 'Mcp/Mcp.Api' }
)
foreach ($svc in $services) {
    docker build --build-arg "PROJECT=$($svc.Project)" -t "$($svc.Name):latest" .
}

Write-Host "==> 3. Aplicando manifiestos Kustomize en namespace shopdemo" -ForegroundColor Cyan
kubectl apply -k k8s/base
kubectl -n shopdemo rollout status deployment/catalog deployment/orders deployment/inventory deployment/analytics deployment/mcp --timeout=180s

Write-Host "`n==> 4. Estado de Pods y HPA:" -ForegroundColor Green
kubectl -n shopdemo get pods,svc,hpa
