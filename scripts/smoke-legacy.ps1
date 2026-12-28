<#
.SYNOPSIS
  Checks the business rules of a running legacy application over HTTP.
  It adds products and orders, so rebuild the database afterwards with setup-database.ps1 -Recreate.
#>
param([string]$BaseUrl = 'http://localhost:8048')

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Net.Http
[Net.ServicePointManager]::DefaultConnectionLimit = 64
$script:failed = 0

$settings = @{}
Get-Content (Join-Path (Split-Path $PSScriptRoot -Parent) '.env') |
    Where-Object { $_ -cmatch '^\s*([A-Z_]+)=(.*)$' } | ForEach-Object { $settings[$Matches[1]] = $Matches[2].Trim() }

function Assert([string]$Name, [bool]$Condition, $Detail = '') {
    if ($Condition) { Write-Host "PASS  $Name" }
    else { $script:failed++; Write-Host "FAIL  $Name  $Detail" }
}
function New-Client {
    $handler = New-Object Net.Http.HttpClientHandler
    $handler.AllowAutoRedirect = $false
    $client = New-Object Net.Http.HttpClient($handler)
    $client.BaseAddress = $BaseUrl
    $client.Timeout = [TimeSpan]::FromSeconds(60)
    return $client
}
function Read-Response($Response) {
    return @{ Status = [int]$Response.StatusCode; Location = "$($Response.Headers.Location)"; Body = $Response.Content.ReadAsStringAsync().Result }
}
function Get-Page($Client, [string]$Url) { return Read-Response $Client.GetAsync($Url).Result }
function Get-Field([string]$Html, [string]$Name) {
    if ($Html -cmatch "name=""$Name""[^>]*value=""([^""]*)""") { return [Net.WebUtility]::HtmlDecode($Matches[1]) }
    return $null
}
function New-Content([hashtable]$Fields) {
    $pairs = New-Object 'Collections.Generic.List[Collections.Generic.KeyValuePair[string,string]]'
    foreach ($key in $Fields.Keys) { $pairs.Add((New-Object 'Collections.Generic.KeyValuePair[string,string]'($key, "$($Fields[$key])"))) }
    return [Net.Http.FormUrlEncodedContent]::new($pairs)
}
function Send-Form($Client, [string]$Url, [hashtable]$Fields) { return Read-Response $Client.PostAsync($Url, (New-Content $Fields)).Result }
function Get-Token($Client, [string]$Url) { return Get-Field (Get-Page $Client $Url).Body '__RequestVerificationToken' }
function Connect-User([string]$UserName, [string]$Password, [string]$ReturnUrl = '') {
    $client = New-Client
    $url = "/Account/Login?returnUrl=$([Uri]::EscapeDataString($ReturnUrl))"
    $token = Get-Token $client $url
    $response = Send-Form $client $url @{ __RequestVerificationToken = $token; UserName = $UserName; Password = $Password }
    return @{ Client = $client; Response = $response }
}
function Get-Product($Client, [string]$Sku) { return (Get-Page $Client "/Products/Lookup?term=$Sku").Body | ConvertFrom-Json | Select-Object -First 1 }
function New-OrderFields([string]$Token, [object[]]$Lines) {
    $fields = @{ __RequestVerificationToken = $Token; CustomerName = 'Smoke Test' }
    for ($i = 0; $i -lt $Lines.Count; $i++) {
        $fields["Lines[$i].ProductId"] = $Lines[$i][0]
        $fields["Lines[$i].Quantity"] = $Lines[$i][1]
    }
    return $fields
}
function Send-Parallel($Client, [string]$Url, [hashtable]$Fields, [int]$Count) {
    $tasks = 1..$Count | ForEach-Object { $Client.PostAsync($Url, (New-Content $Fields)) }
    [Threading.Tasks.Task]::WaitAll([Threading.Tasks.Task[]]$tasks)
    return $tasks | ForEach-Object { Read-Response $_.Result }
}

# Sign-in
$r = Get-Page (New-Client) '/Products'
Assert 'anonymous users are sent to the login page' ($r.Status -eq 302 -and $r.Location -match 'Account/Login') $r.Status
$r = (Connect-User 'admin' 'wrong-password').Response
Assert 'a wrong password is rejected' ($r.Status -eq 200 -and $r.Body -match 'incorrect') $r.Status
$admin = Connect-User 'admin' $settings.DEMO_ADMIN_PASSWORD
Assert 'admin can sign in' ($admin.Response.Status -eq 302) $admin.Response.Status
$staff = Connect-User 'staff' $settings.DEMO_STAFF_PASSWORD 'https://example.com/'
Assert 'staff can sign in and an external return URL is ignored' ($staff.Response.Status -eq 302 -and $staff.Response.Location -notmatch 'example') $staff.Response.Location
$admin = $admin.Client; $staff = $staff.Client

# Listing
$r = Get-Page $admin '/Products'
Assert 'products are listed' ($r.Status -eq 200 -and ([regex]::Matches($r.Body, '<tr>').Count -eq 21) -and $r.Body -match 'Edit') $r.Status
$r = Get-Page $admin '/Products?search=HT-00001'
Assert 'products can be searched by SKU' ($r.Body -match 'Compact Hammer M10' -and $r.Body -match '>1 records') $r.Status
Assert 'a search without matches shows an empty state' ((Get-Page $admin '/Products?search=zzzz').Body -match 'No products found')
Assert 'a page number past the end shows the last page' ((Get-Page $admin '/Products?page=999999').Status -eq 200)
$r = Get-Page $staff '/Orders'
Assert 'orders are listed' ($r.Status -eq 200 -and ([regex]::Matches($r.Body, '<tr>').Count -eq 21)) $r.Status
Assert 'order details are shown' ((Get-Page $staff '/Orders/Details/1').Status -eq 200)
Assert 'an unknown order returns 404' ((Get-Page $staff '/Orders/Details/99999999').Status -eq 404)

# Product permissions and editing
$sku = 'SMOKE-' + [Guid]::NewGuid().ToString('N').Substring(0, 8)
$productFields = @{ Sku = $sku; Name = "Smoke $sku"; Category = 'Test'; UnitPrice = '12.50'; StockQuantity = '10' }
Assert 'staff see no edit links' ((Get-Page $staff '/Products').Body -notmatch 'Products/Edit')
Assert 'staff cannot open the product form' ((Get-Page $staff '/Products/Create').Status -eq 403)
$staffToken = Get-Token $staff '/Orders/Create'
$r = Send-Form $staff '/Products/Create' ($productFields + @{ __RequestVerificationToken = $staffToken })
Assert 'staff cannot post a product' ($r.Status -eq 403 -and -not (Get-Product $admin $sku)) $r.Status
$r = Send-Form $admin '/Products/Create' $productFields
Assert 'a post without an anti-forgery token is rejected' ($r.Status -eq 500 -and -not (Get-Product $admin $sku)) $r.Status
$adminToken = Get-Token $admin '/Products/Create'
$r = Send-Form $admin '/Products/Create' ($productFields + @{ __RequestVerificationToken = $adminToken })
$product = Get-Product $admin $sku
Assert 'admin can add a product' ($r.Status -eq 302 -and $product.stock -eq 10 -and $product.price -eq 12.5) $r.Status
$r = Send-Form $admin '/Products/Create' ($productFields + @{ __RequestVerificationToken = $adminToken })
Assert 'a duplicate SKU is rejected' ($r.Status -eq 200 -and $r.Body -match 'already uses this SKU') $r.Status
$bad = $productFields.Clone(); $bad.Sku = "$sku-B"; $bad.StockQuantity = '-1'; $bad.__RequestVerificationToken = $adminToken
Assert 'negative stock is rejected' ((Send-Form $admin '/Products/Create' $bad).Status -eq 200 -and -not (Get-Product $admin "$sku-B"))
$staleForm = Get-Page $admin "/Products/Edit/$($product.id)"
$edit = $productFields.Clone(); $edit.UnitPrice = '20.00'; $edit.__RequestVerificationToken = $adminToken
$edit.RowVersion = Get-Field $staleForm.Body 'RowVersion'
$r = Send-Form $admin "/Products/Edit/$($product.id)" $edit
Assert 'admin can edit a product' ($r.Status -eq 302 -and (Get-Product $admin $sku).price -eq 20) $r.Status
$r = Send-Form $admin "/Products/Edit/$($product.id)" $edit
Assert 'a stale edit is rejected' ($r.Status -eq 200 -and $r.Body -match 'changed by someone else') $r.Status

# Orders and stock
$r = Send-Form $staff '/Orders/Create' (New-OrderFields $staffToken @(, @($product.id, 3)))
$orderUrl = $r.Location
Assert 'an order reduces stock' ($r.Status -eq 302 -and (Get-Product $staff $sku).stock -eq 7) $r.Status
Assert 'the order total uses the server price' ((Get-Page $staff $orderUrl).Body -match '60\.00')
$r = Send-Form $staff '/Orders/Create' (New-OrderFields $staffToken @(, @($product.id, 8)))
Assert 'an order above stock is rejected' ($r.Status -eq 200 -and $r.Body -match 'Not enough stock' -and (Get-Product $staff $sku).stock -eq 7) $r.Status
$first = Get-Product $staff 'HT-00001'
$r = Send-Form $staff '/Orders/Create' (New-OrderFields $staffToken @(@($first.id, 1), @($product.id, 8)))
Assert 'a rejected order leaves its other products unchanged' ($r.Status -eq 200 -and (Get-Product $staff 'HT-00001').stock -eq $first.stock) $r.Status
$r = Send-Form $staff '/Orders/Create' (New-OrderFields $staffToken @(@($product.id, 4), @($product.id, 4)))
Assert 'repeated lines are added up before the stock check' ($r.Status -eq 200 -and (Get-Product $staff $sku).stock -eq 7) $r.Status
$r = Send-Form $staff '/Orders/Create' @{ __RequestVerificationToken = $staffToken; CustomerName = 'Smoke Test' }
Assert 'an order without lines is rejected' ($r.Status -eq 200 -and $r.Body -match 'at least one product') $r.Status
$r = Send-Form $staff '/Orders/Create' (New-OrderFields $staffToken (1..51 | ForEach-Object { , @($_, 1) }))
Assert 'an order with more than 50 products is rejected' ($r.Status -eq 200 -and $r.Body -match 'at most 50 products') $r.Status

$cancelUrl = $orderUrl -replace 'Details', 'Cancel'
$null = Send-Parallel $staff $cancelUrl @{ __RequestVerificationToken = $staffToken } 10
Assert 'ten simultaneous cancellations return stock once' ((Get-Product $staff $sku).stock -eq 10) (Get-Product $staff $sku).stock
Assert 'the order is shown as cancelled' ((Get-Page $staff $orderUrl).Body -match 'Cancelled \(UTC\)')

$results = Send-Parallel $staff '/Orders/Create' (New-OrderFields $staffToken @(, @($product.id, 1))) 30
$created = @($results | Where-Object { $_.Status -eq 302 }).Count
$rejected = @($results | Where-Object { $_.Status -eq 200 -and $_.Body -match 'Not enough stock' }).Count
$stock = (Get-Product $staff $sku).stock
Assert '30 simultaneous orders for 10 items: 10 created, 20 rejected, stock 0' ($created -eq 10 -and $rejected -eq 20 -and $stock -eq 0) "created=$created rejected=$rejected stock=$stock"

$r = Send-Form $staff '/Account/Logout' @{ __RequestVerificationToken = $staffToken }
Assert 'signing out ends access' ($r.Status -eq 302 -and (Get-Page $staff '/Orders').Status -eq 302) $r.Status

if ($script:failed) { Write-Host "$script:failed check(s) failed."; exit 1 }
Write-Host 'All checks passed.'
