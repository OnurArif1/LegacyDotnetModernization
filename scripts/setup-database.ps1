<#
.SYNOPSIS
  Starts SQL Server in Docker and creates one identically seeded database per application.
.PARAMETER Recreate
  Drops and recreates databases that already exist. All changes in them are lost.
#>
param([switch]$Recreate)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$envFile = Join-Path $root '.env'
$databases = 'StockOrdersLegacy', 'StockOrdersModern'

# Windows PowerShell can prepend a byte order mark to piped input, which sqlcmd rejects.
[Console]::InputEncoding = New-Object Text.UTF8Encoding($false)
$OutputEncoding = New-Object Text.UTF8Encoding($false)

function New-RandomPassword {
    $alphabet = 'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789'
    $bytes = New-Object byte[] 24
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    $rng.GetBytes($bytes)
    $rng.Dispose()
    # The suffix guarantees SQL Server's password complexity rule.
    return (-join ($bytes | ForEach-Object { $alphabet[$_ % $alphabet.Length] })) + 'Aa1'
}

# Same format as System.Web.Helpers.Crypto.HashPassword: 0x00 + 16 byte salt + 32 byte PBKDF2-SHA1 key.
function Get-PasswordHash([string]$Password) {
    $kdf = New-Object Security.Cryptography.Rfc2898DeriveBytes($Password, 16, 1000)
    $result = [byte[]](, [byte]0 + $kdf.Salt + $kdf.GetBytes(32))
    $kdf.Dispose()
    return [Convert]::ToBase64String($result)
}

function Invoke-Sql([string]$Sql, [string]$Database = 'master') {
    $Sql | docker compose exec -T -e SQLCMDPASSWORD db /opt/mssql-tools18/bin/sqlcmd -C -b -I -h -1 -W -S localhost -U sa -d $Database
    if ($LASTEXITCODE -ne 0) { throw "SQL failed on $Database." }
}

function Invoke-SqlFile([string]$File, [string]$Database) {
    docker compose exec -T -e SQLCMDPASSWORD db /opt/mssql-tools18/bin/sqlcmd -C -b -I -S localhost -U sa -d $Database -i "/database/$File"
    if ($LASTEXITCODE -ne 0) { throw "$File failed on $Database." }
}

if (-not (Test-Path $envFile)) {
    'MSSQL_SA_PASSWORD', 'APP_DB_PASSWORD', 'DEMO_ADMIN_PASSWORD', 'DEMO_STAFF_PASSWORD' |
        ForEach-Object { "$_=$(New-RandomPassword)" } | Set-Content $envFile -Encoding ascii
    Write-Host 'Created .env with random passwords.'
}
# Case-sensitive on purpose: under a Turkish locale, case-insensitive [A-Z] does not match "I".
$settings = @{}
Get-Content $envFile | Where-Object { $_ -cmatch '^\s*([A-Z_]+)=(.*)$' } | ForEach-Object { $settings[$Matches[1]] = $Matches[2].Trim() }
foreach ($key in 'MSSQL_SA_PASSWORD', 'APP_DB_PASSWORD', 'DEMO_ADMIN_PASSWORD', 'DEMO_STAFF_PASSWORD') {
    if ($settings[$key] -cnotmatch '^[A-Za-z0-9]{8,}$') { throw "$key in .env must be at least 8 letters and digits." }
}

Push-Location $root
try {
    docker compose up -d --wait
    if ($LASTEXITCODE -ne 0) { throw 'SQL Server did not start.' }
    $env:SQLCMDPASSWORD = $settings.MSSQL_SA_PASSWORD

    Invoke-Sql @"
IF SUSER_ID(N'stockorders_app') IS NULL CREATE LOGIN stockorders_app WITH PASSWORD = N'$($settings.APP_DB_PASSWORD)';
ELSE ALTER LOGIN stockorders_app WITH PASSWORD = N'$($settings.APP_DB_PASSWORD)';
"@
    $adminHash = Get-PasswordHash $settings.DEMO_ADMIN_PASSWORD
    $staffHash = Get-PasswordHash $settings.DEMO_STAFF_PASSWORD

    foreach ($database in $databases) {
        $exists = (Invoke-Sql "SET NOCOUNT ON; SELECT COUNT(*) FROM sys.databases WHERE name = N'$database';" | Out-String).Trim() -eq '1'
        if ($exists -and -not $Recreate) {
            Write-Host "$database already exists, skipped. Use -Recreate to rebuild it."
            continue
        }
        if ($exists) { Invoke-Sql "ALTER DATABASE [$database] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$database];" }
        Invoke-Sql "CREATE DATABASE [$database];`nGO`nALTER DATABASE [$database] SET READ_COMMITTED_SNAPSHOT ON;"
        Invoke-SqlFile '01-schema.sql' $database
        Invoke-Sql @"
SET NOCOUNT ON;
INSERT dbo.Users (UserName, DisplayName, PasswordHash, Role) VALUES
(N'admin', N'Demo Admin', N'$adminHash', N'Admin'),
(N'staff', N'Demo Staff', N'$staffHash', N'Staff');
CREATE USER stockorders_app FOR LOGIN stockorders_app;
ALTER ROLE db_datareader ADD MEMBER stockorders_app;
ALTER ROLE db_datawriter ADD MEMBER stockorders_app;
"@ $database
        Invoke-SqlFile '02-seed.sql' $database
        Write-Host "$database created."
    }
}
finally {
    Remove-Item Env:SQLCMDPASSWORD -ErrorAction SilentlyContinue
    Pop-Location
}

function Get-ConnectionString([string]$Database) {
    return "Server=127.0.0.1,14333;Database=$Database;User Id=stockorders_app;Password=$($settings.APP_DB_PASSWORD);TrustServerCertificate=True"
}
@"
<?xml version="1.0" encoding="utf-8"?>
<connectionStrings>
  <add name="StockOrders" connectionString="$(Get-ConnectionString 'StockOrdersLegacy')" providerName="System.Data.SqlClient" />
</connectionStrings>
"@ | Set-Content (Join-Path $root 'legacy\StockOrders.Web\connectionStrings.config') -Encoding utf8

@{ ConnectionStrings = @{ StockOrders = Get-ConnectionString 'StockOrdersModern' } } | ConvertTo-Json |
    Set-Content (Join-Path $root 'modern\api\appsettings.Local.json') -Encoding ascii

Write-Host 'Done. Demo users are "admin" and "staff"; their passwords are in .env.'
