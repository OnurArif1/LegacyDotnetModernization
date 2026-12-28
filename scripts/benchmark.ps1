<#
.SYNOPSIS
  Compares the published modern application with the legacy application on this machine.
.DESCRIPTION
  Rebuilds both databases, so both applications start with identical data. Build first with
  build-legacy.ps1 and publish-modern.ps1. Needs k6 in .tools\k6 or on the PATH.
  Writes every single run to a CSV file.
.PARAMETER LegacyPath
  Measures another build of the legacy application, for example one with a changed query.
#>
param(
    [string[]]$Scenarios = @('products', 'search', 'orders'),
    [int[]]$Users = @(1, 16),
    [int]$Rounds = 5,
    [int]$Seconds = 5,
    [int]$WarmupSeconds = 5,
    [string]$LegacyPath,
    [string]$Output
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$k6 = Join-Path $root '.tools\k6\k6.exe'
if (-not (Test-Path $k6)) { $k6 = (Get-Command k6).Source }
$iisExpress = "$root\.tools\iisexpress\iisexpress.exe", "$env:ProgramFiles\IIS Express\iisexpress.exe" |
    Where-Object { Test-Path $_ } | Select-Object -First 1
$modern = Join-Path $root 'artifacts\modern'
$summary = Join-Path ([IO.Path]::GetTempPath()) "stock-orders-benchmark-$PID.json"
$urls = @{ legacy = 'http://localhost:8048'; modern = 'http://localhost:5080' }
if (-not $LegacyPath) { $LegacyPath = "$root\legacy\StockOrders.Web" }
if (-not $Output) { $Output = "$root\docs\benchmark-results.csv" }

& "$PSScriptRoot\setup-database.ps1" -Recreate | Out-Null

$password = Get-Content "$root\.env" | Where-Object { $_ -clike 'DEMO_STAFF_PASSWORD=*' } | ForEach-Object { ($_ -split '=', 2)[1].Trim() }

function Invoke-Run([string]$App, [string]$Scenario, [int]$UserCount, [int]$Duration) {
    $env:APP = $App
    $env:SCENARIO = $Scenario
    $env:BASE_URL = $urls[$App]
    $env:USER_PASSWORD = $password
    $env:VUS = $UserCount
    $env:SECONDS = $Duration
    $env:OUT = $summary
    & $k6 run --quiet "$PSScriptRoot\benchmark.js" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "k6 failed for $App/$Scenario." }
    $result = Get-Content $summary -Raw | ConvertFrom-Json
    if ($result.failures -gt 0) { throw "$App/$Scenario returned $($result.failures) unexpected responses." }
    return $result
}

$processes = @()
$results = @()
try {
    $processes += Start-Process $iisExpress -ArgumentList "`"/path:$LegacyPath`"", '/port:8048', '/systray:false' `
        -PassThru -WindowStyle Hidden -RedirectStandardOutput 'NUL'
    $processes += Start-Process "$modern\StockOrders.Api.exe" -ArgumentList '--urls', $urls.modern -WorkingDirectory $modern `
        -PassThru -WindowStyle Hidden -RedirectStandardOutput "$summary.log"
    foreach ($url in "$($urls.legacy)/Account/Login", "$($urls.modern)/api/auth/csrf") {
        $ready = $false
        for ($i = 0; $i -lt 60 -and -not $ready; $i++) {
            try { $null = Invoke-WebRequest $url -UseBasicParsing -TimeoutSec 30; $ready = $true } catch { Start-Sleep -Milliseconds 500 }
        }
        if (-not $ready) { throw "$url did not respond." }
    }

    foreach ($app in 'legacy', 'modern') {
        foreach ($scenario in $Scenarios) { $null = Invoke-Run $app $scenario ($Users | Measure-Object -Maximum).Maximum $WarmupSeconds }
    }

    for ($round = 1; $round -le $Rounds; $round++) {
        # Swap the order every round so that heat or background work does not always hit the same application.
        $order = if ($round % 2) { 'legacy', 'modern' } else { 'modern', 'legacy' }
        foreach ($userCount in $Users) {
            foreach ($scenario in $Scenarios) {
                foreach ($app in $order) {
                    $run = Invoke-Run $app $scenario $userCount $Seconds
                    $results += $run | Select-Object @{ n = 'round'; e = { $round } }, app, scenario, users, seconds, requests, failures,
                        @{ n = 'requestsPerSecond'; e = { [math]::Round($_.requestsPerSecond, 1) } },
                        @{ n = 'medianMs'; e = { [math]::Round($_.medianMs, 2) } },
                        @{ n = 'p95Ms'; e = { [math]::Round($_.p95Ms, 2) } },
                        @{ n = 'maxMs'; e = { [math]::Round($_.maxMs, 2) } },
                        @{ n = 'averageBytes'; e = { [math]::Round($_.averageBytes) } }
                }
            }
        }
        Write-Host "Round $round of $Rounds finished."
    }
}
finally {
    $processes | Where-Object { -not $_.HasExited } | ForEach-Object { Stop-Process -Id $_.Id -Confirm:$false }
    Remove-Item Env:USER_PASSWORD -ErrorAction SilentlyContinue
    Remove-Item $summary, "$summary.log" -ErrorAction SilentlyContinue
}

# Invariant numbers, whatever the Windows locale is.
[Threading.Thread]::CurrentThread.CurrentCulture = [Globalization.CultureInfo]::InvariantCulture
$results | ConvertTo-Csv -NoTypeInformation | ForEach-Object { $_ -replace '"', '' } |
    Set-Content $Output -Encoding ascii

function Get-Median($Values) {
    $sorted = @($Values | Sort-Object)
    $middle = [math]::Floor($sorted.Count / 2)
    if ($sorted.Count % 2) { return $sorted[$middle] }
    return ($sorted[$middle - 1] + $sorted[$middle]) / 2
}
$results | Group-Object users, scenario, app | ForEach-Object {
    $rps = $_.Group.requestsPerSecond | Measure-Object -Minimum -Maximum
    [pscustomobject]@{
        Users = $_.Group[0].users; Scenario = $_.Group[0].scenario; App = $_.Group[0].app
        MedianMs = Get-Median $_.Group.medianMs; P95Ms = Get-Median $_.Group.p95Ms
        RequestsPerSecond = Get-Median $_.Group.requestsPerSecond; RpsRange = "$($rps.Minimum)-$($rps.Maximum)"
        Bytes = Get-Median $_.Group.averageBytes
    }
} | Format-Table -AutoSize | Out-String -Width 160 | Write-Host
