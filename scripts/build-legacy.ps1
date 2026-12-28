<#
.SYNOPSIS
  Restores and builds the legacy application, then compiles its Razor views.
  Works with Visual Studio, Build Tools or the MSBuild that ships with JetBrains Rider.
#>
param([ValidateSet('Debug', 'Release')][string]$Configuration = 'Release')

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$tools = Join-Path $root '.tools'
$legacy = Join-Path $root 'legacy'

$nuget = Join-Path $tools 'nuget.exe'
if (-not (Test-Path $nuget)) {
    New-Item -ItemType Directory -Force $tools | Out-Null
    $ProgressPreference = 'SilentlyContinue'
    Invoke-WebRequest 'https://dist.nuget.org/win-x86-commandline/latest/nuget.exe' -OutFile $nuget -UseBasicParsing
}

function Find-MSBuild {
    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    if (Test-Path $vswhere) {
        $targets = & $vswhere -latest -products * -find 'MSBuild\Microsoft\VisualStudio\v*\WebApplications\Microsoft.WebApplication.targets' | Select-Object -First 1
        $exe = & $vswhere -latest -products * -find 'MSBuild\Current\Bin\MSBuild.exe' | Select-Object -First 1
        if ($targets -and $exe) { return @{ Exe = $exe; VSToolsPath = Split-Path (Split-Path $targets) } }
    }
    $candidates = Get-ChildItem "$env:ProgramFiles\JetBrains", "$env:LOCALAPPDATA\Programs" -Directory -Filter '*Rider*' -ErrorAction SilentlyContinue
    foreach ($candidate in $candidates) {
        $msbuild = Join-Path $candidate.FullName 'tools\MSBuild'
        $exe = Join-Path $msbuild 'Current\Bin\MSBuild.exe'
        $targets = Get-ChildItem "$msbuild\Microsoft\VisualStudio\v*\WebApplications\Microsoft.WebApplication.targets" -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($targets -and (Test-Path $exe)) { return @{ Exe = $exe; VSToolsPath = $targets.Directory.Parent.FullName } }
    }
    throw 'MSBuild with web application targets was not found. Install Visual Studio, Build Tools (web workload) or JetBrains Rider.'
}

& $nuget restore "$legacy\StockOrders.Web\packages.config" -PackagesDirectory "$legacy\packages" -NonInteractive -Verbosity quiet
if ($LASTEXITCODE -ne 0) { throw 'NuGet restore failed.' }

$msbuild = Find-MSBuild
& $msbuild.Exe "$legacy\StockOrders.sln" -nologo -v:m "-p:Configuration=$Configuration" "-p:VSToolsPath=$($msbuild.VSToolsPath)"
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\aspnet_compiler.exe" -nologo -v / -p "$legacy\StockOrders.Web"
if ($LASTEXITCODE -ne 0) { throw 'View compilation failed.' }
Write-Host "Legacy build succeeded ($Configuration)."
