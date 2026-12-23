<#
.SYNOPSIS
  Hito 4 - compra completa end-to-end contra los servicios levantados (docker compose up -d --build).
#>
param(
    [string]$Catalog   = 'http://localhost:5101',
    [string]$Orders    = 'http://localhost:5102',
    [string]$Inventory = 'http://localhost:5103'
)
$ErrorActionPreference = 'Stop'

function Step($m) { Write-Host "`n==> $m" -ForegroundColor Cyan }
function Assert-That($cond, $msg) { if (-not $cond) { throw "FALLO: $msg" } else { Write-Host "  OK  $msg" -ForegroundColor Green } }
function Call($method, $url, $body) {
    $p = @{ Method = $method; Uri = $url; ContentType = 'application/json'; SkipHttpErrorCheck = $true; StatusCodeVariable = 'sc' }
    if ($body) { $p.Body = ($body | ConvertTo-Json -Depth 5) }
    $r = Invoke-RestMethod @p
    [pscustomobject]@{ Status = $sc; Body = $r }
}

Step 'Health'
foreach ($u in $Catalog, $Orders, $Inventory) {
    $h = Invoke-WebRequest "$u/health" -SkipHttpErrorCheck
    Assert-That ($h.StatusCode -eq 200) "$u/health"
}

Step 'Hito 1 - crear producto'
$sku = "E2E-$([guid]::NewGuid().ToString('N').Substring(0,8))"
$p = Call POST "$Catalog/api/products" @{ sku = $sku; name = 'Teclado mecánico'; price = 49.90; category = 'Periféricos' }
Assert-That ($p.Status -eq 201) 'POST /api/products -> 201'
$productId = $p.Body.id

Step 'Hito 3 - fijar stock'
$s = Call PUT "$Inventory/api/inventory/stock/$productId" @{ onHand = 10 }
Assert-That ($s.Status -eq 200 -and $s.Body.available -eq 10) 'stock = 10'

Step 'Hito 2 - crear pedido'
$customer = [guid]::NewGuid()
$o = Call POST "$Orders/api/orders" @{ customerId = $customer; items = @(@{ productId = $productId; quantity = 3 }) }
Assert-That ($o.Status -eq 201 -and $o.Body.status -eq 'Pending') 'pedido Pending'
Assert-That ([math]::Abs($o.Body.total - 149.7) -lt 0.001) 'total = 149.70'
$orderId = $o.Body.id

Step 'Hito 2/3 - confirmar (reserva stock)'
$c = Call POST "$Orders/api/orders/$orderId/confirm"
Assert-That ($c.Status -eq 200 -and $c.Body.status -eq 'Confirmed') 'pedido Confirmed'
$s = Call GET "$Inventory/api/inventory/stock/$productId"
Assert-That ($s.Body.reserved -eq 3 -and $s.Body.available -eq 7) 'reservado 3 / disponible 7'

Step 'Stock insuficiente -> 409'
$o2 = Call POST "$Orders/api/orders" @{ customerId = $customer; items = @(@{ productId = $productId; quantity = 8 }) }
$c2 = Call POST "$Orders/api/orders/$($o2.Body.id)/confirm"
Assert-That ($c2.Status -eq 409) 'confirmación rechazada por stock'

Step 'Cancelar libera stock'
$x = Call POST "$Orders/api/orders/$orderId/cancel"
Assert-That ($x.Status -eq 200 -and $x.Body.status -eq 'Cancelled') 'pedido Cancelled'
$s = Call GET "$Inventory/api/inventory/stock/$productId"
Assert-That ($s.Body.reserved -eq 0) 'reservado = 0'

Write-Host "`nE2E completado correctamente." -ForegroundColor Green
