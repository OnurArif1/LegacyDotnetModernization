<#
.SYNOPSIS
  Builds the Vue app and publishes it together with the API to artifacts/modern (Release).
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$output = Join-Path $root 'artifacts\modern'
$web = Join-Path $root 'modern\web'

# Prefer a project-local Node.js when there is one.
$localNode = Join-Path $root '.tools\node'
if (Test-Path $localNode) { $env:PATH = "$localNode;$env:PATH" }

Push-Location $web
try {
    npm.cmd ci --no-audit --no-fund
    if ($LASTEXITCODE -ne 0) { throw 'npm ci failed.' }
    npm.cmd run build
    if ($LASTEXITCODE -ne 0) { throw 'The web build failed.' }
}
finally { Pop-Location }

# Start clean so that files from an earlier build are not served.
if (Test-Path $output) { Remove-Item $output -Recurse -Force }
dotnet publish "$root\modern\api\StockOrders.Api.csproj" -c Release -o $output --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }
Copy-Item "$web\dist" "$output\wwwroot" -Recurse
Write-Host "Published to $output"
