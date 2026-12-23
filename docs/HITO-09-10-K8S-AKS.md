# Hitos 9 y 10 — Kubernetes local (Minikube) y Azure AKS

## Hito 9 — Minikube (namespace `shopdemo` + HPA)
```powershell
minikube start --cpus=4 --memory=6144
./scripts/deploy-minikube.ps1
```
Validación:
```powershell
kubectl -n shopdemo get pods,svc,hpa
kubectl -n shopdemo port-forward svc/catalog 5101:80
kubectl -n shopdemo port-forward svc/mcp 5105:80
curl http://localhost:5101/health
curl http://localhost:5105/mcp
```

## Hito 10 — Azure AKS
1. Aprovisionar el cluster AKS (conectado al ACR y Log Analytics del Hito 7):
```powershell
az deployment group create --resource-group rg-shopdemo --template-file infra/azure/aks.bicep --parameters acrName=<acrName> logAnalyticsWorkspaceId=<lawId>
```
2. Desplegar el overlay Kustomize con Ingress:
```powershell
./scripts/deploy-aks.ps1 -ResourceGroup rg-shopdemo -AksName shopdemo-aks -AcrLoginServer <acr>.azurecr.io -ImageTag latest
```
3. Obtener IP pública del Ingress (`kubectl -n shopdemo get ingress`) y validar `/api/products`, `/api/orders`, `/api/inventory/stock`, `/api/analytics/events` y `/mcp`.
