<#
.SYNOPSIS
  Hito 10 - Despliega ShopDemo en Azure AKS reutilizando las imágenes del ACR.
.EXAMPLE
  ./scripts/deploy-aks.ps1 -ResourceGroup rg-shopdemo -AksName shopdemo-aks -AcrLoginServer shopdemoacrxxx.azurecr.io -ImageTag latest
#>
param(
    [Parameter(Mandatory)] [string]$ResourceGroup,
    [Parameter(Mandatory)] [string]$AksName,
    [Parameter(Mandatory)] [string]$AcrLoginServer,
    [string]$ImageTag = 'latest'
)
$ErrorActionPreference = 'Stop'

az aks get-credentials --resource-group $ResourceGroup --name $AksName --overwrite-existing

kubectl apply -k k8s/overlays/aks

foreach ($svc in 'catalog','orders','inventory','analytics','mcp') {
    kubectl -n shopdemo set image "deployment/$svc" "$svc=$AcrLoginServer/shopdemo-${svc}:$ImageTag"
}

kubectl -n shopdemo rollout status deployment/catalog deployment/orders deployment/inventory deployment/analytics deployment/mcp --timeout=240s
kubectl -n shopdemo get pods,svc,hpa,ingress
