<#
.SYNOPSIS
  Serves the published modern application until it is stopped with Ctrl+C.
#>
param([int]$Port = 5080)

$output = Join-Path (Split-Path $PSScriptRoot -Parent) 'artifacts\modern'
if (-not (Test-Path "$output\StockOrders.Api.exe")) { throw 'Run scripts/publish-modern.ps1 first.' }

Push-Location $output
try { & .\StockOrders.Api.exe --urls "http://localhost:$Port" }
finally { Pop-Location }
