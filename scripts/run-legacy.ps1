<#
.SYNOPSIS
  Serves the built legacy application with IIS Express until it is stopped with Ctrl+C.
#>
param([int]$Port = 8048)

$root = Split-Path $PSScriptRoot -Parent
$exe = "$root\.tools\iisexpress\iisexpress.exe", "$env:ProgramFiles\IIS Express\iisexpress.exe" |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $exe) { throw 'IIS Express 10 was not found. Install it from the Microsoft Download Center.' }

& $exe "/path:$root\legacy\StockOrders.Web" "/port:$Port" /systray:false
