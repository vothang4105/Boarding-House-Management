<#
.SYNOPSIS
    MBHMS Day 63 Live Cloud UAT Walkthrough Verification Suite (4 Roles: Guest, Owner, Manager BR-14, Tenant VietQR).
.DESCRIPTION
    Thực thi phiên UAT không phá hủy dữ liệu trực tiếp trên Public URL (Render Backend + Vercel Frontend + Supabase):
      - Guest & Infra: /api/health (UTC+7), Frontend routes (/, /rooms, /login), CORS Preflight, SePay Webhook 401 guard
      - Owner (Chị Lan): Login HTTPS Cookie, Dashboard 64 phòng (< 3s), Buildings, Rooms, Grid, Tenants, Contracts,
        Utility Prices, Invoices + PDF (%PDF-), Tickets, Notifications, 3 Reports + 3 Excel .xlsx (PK)
      - Manager (Anh Bảo — BR-14): Chỉ thấy 1 dãy / 22 phòng Dãy A, bị chặn 403 trên Dãy B (Rooms/Invoices/Tickets/Debts)
        và bị chặn 403 trên các API OwnerOnly (Dashboard/Revenue/Excel)
      - Tenant (Chị Ngọc Anh): Hợp đồng của mình, Hóa đơn (0 DRAFT), SePay VietQR (VCB 1037854755 VO LE HUU THANG),
        PDF hóa đơn (%PDF-), Tickets, Notifications, và chặn IDOR hóa đơn khách khác (403/404)
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/uat-cloud-walkthrough.ps1 `
        -BackendUrl "https://mbhms-api.onrender.com" `
        -FrontendUrl "https://boarding-house-management-xi.vercel.app"
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory = $false)]
    [string]$BackendUrl = "https://mbhms-api.onrender.com",

    [Parameter(Mandatory = $false)]
    [string]$FrontendUrl = "https://boarding-house-management-xi.vercel.app",

    [Parameter(Mandatory = $false)]
    [string]$OwnerEmail = "lan.owner@mbhms.vn",

    [Parameter(Mandatory = $false)]
    [string]$OwnerPassword = "Owner@2026!",

    [Parameter(Mandatory = $false)]
    [string]$ManagerEmail = "bao.manager@mbhms.vn",

    [Parameter(Mandatory = $false)]
    [string]$TenantEmail = "anh.a102@sv.vn",

    [Parameter(Mandatory = $false)]
    [string]$DemoPassword = "Demo@2026!",

    [Parameter(Mandatory = $false)]
    [int]$TimeoutSeconds = 60
)

$ErrorActionPreference = "Stop"

$api = $BackendUrl.TrimEnd("/")
$web = $FrontendUrl.TrimEnd("/")
$results = New-Object System.Collections.Generic.List[object]

function Add-Result {
    param([string]$Role, [string]$Check, [string]$Status, [string]$Detail)
    $results.Add([PSCustomObject]@{
        Role   = $Role
        Check  = $Check
        Status = $Status
        Detail = $Detail
    })
}

function Invoke-ApiJson {
    param(
        [string]$Method,
        [string]$Path,
        [string]$Token = "",
        [object]$Body = $null
    )
    $headers = @{}
    if ($Token) { $headers["Authorization"] = "Bearer $Token" }
    $params = @{
        Uri             = "$api$Path"
        Method          = $Method
        Headers         = $headers
        TimeoutSec      = $TimeoutSeconds
        UseBasicParsing = $true
    }
    if ($null -ne $Body) {
        $params["Body"] = ($Body | ConvertTo-Json -Depth 5)
        $params["ContentType"] = "application/json"
    }
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $resp = Invoke-WebRequest @params
    $sw.Stop()
    return [PSCustomObject]@{
        StatusCode = [int]$resp.StatusCode
        Headers    = $resp.Headers
        Json       = ($resp.Content | ConvertFrom-Json)
        ElapsedMs  = $sw.ElapsedMilliseconds
    }
}

function Get-HttpStatusOnly {
    param(
        [string]$Method,
        [string]$Path,
        [string]$Token = "",
        [object]$Body = $null
    )
    $headers = @{}
    if ($Token) { $headers["Authorization"] = "Bearer $Token" }
    $params = @{
        Uri             = "$api$Path"
        Method          = $Method
        Headers         = $headers
        TimeoutSec      = $TimeoutSeconds
        UseBasicParsing = $true
    }
    if ($null -ne $Body) {
        $params["Body"] = ($Body | ConvertTo-Json -Depth 5)
        $params["ContentType"] = "application/json"
    }
    try {
        $r = Invoke-WebRequest @params
        return [int]$r.StatusCode
    }
    catch {
        if ($_.Exception.Response) {
            return [int]$_.Exception.Response.StatusCode
        }
        return -1
    }
}

function Get-BinaryBytes {
    param([string]$Path, [string]$Token)
    $tmp = [System.IO.Path]::GetTempFileName()
    try {
        $headers = @{ "Authorization" = "Bearer $Token" }
        Invoke-WebRequest -Uri "$api$Path" -Method Get -Headers $headers -OutFile $tmp -TimeoutSec $TimeoutSeconds -UseBasicParsing
        return [System.IO.File]::ReadAllBytes($tmp)
    }
    finally {
        if (Test-Path $tmp) { Remove-Item $tmp -Force -ErrorAction SilentlyContinue }
    }
}

Write-Host "==================================================================" -ForegroundColor Cyan
Write-Host " MBHMS DAY-063 LIVE CLOUD UAT WALKTHROUGH (4 ROLES)" -ForegroundColor Cyan
Write-Host " Backend : $api"
Write-Host " Frontend: $web"
Write-Host "==================================================================" -ForegroundColor Cyan

# ------------------------------------------------------------------------------
# 1. GUEST & INFRASTRUCTURE
# ------------------------------------------------------------------------------
try {
    $h = Invoke-ApiJson -Method Get -Path "/api/health"
    $ok = ($h.StatusCode -eq 200 -and $h.Json.data.status -eq "Healthy" -and $h.Json.data.database -eq "Connected" -and $h.Json.data.timeZone -like "*Asia/Ho_Chi_Minh*")
    Add-Result "GUEST" "Health & UTC+7" ($(if ($ok) { "PASS" } else { "FAIL" })) "HTTP $($h.StatusCode) | $($h.Json.data.status) | DB=$($h.Json.data.database) | $($h.ElapsedMs)ms"
}
catch { Add-Result "GUEST" "Health & UTC+7" "FAIL" $_.Exception.Message }

try {
    $routes = @("/", "/rooms", "/login")
    $routeLogs = New-Object System.Collections.Generic.List[string]
    $allFeOk = $true
    foreach ($rt in $routes) {
        $r = Invoke-WebRequest -Uri "$web$rt" -Method Get -TimeoutSec $TimeoutSeconds -UseBasicParsing
        $routeLogs.Add("$rt=$($r.StatusCode)")
        if ($r.StatusCode -ne 200) { $allFeOk = $false }
    }
    Add-Result "GUEST" "Frontend Public Routes" ($(if ($allFeOk) { "PASS" } else { "FAIL" })) ($routeLogs -join ", ")
}
catch { Add-Result "GUEST" "Frontend Public Routes" "FAIL" $_.Exception.Message }

try {
    $corsResp = Invoke-WebRequest -Uri "$api/api/auth/login" -Method Options -Headers @{
        "Origin"                         = $web
        "Access-Control-Request-Method"  = "POST"
        "Access-Control-Request-Headers" = "content-type,authorization"
    } -TimeoutSec $TimeoutSeconds -UseBasicParsing
    $corsOk = ($corsResp.Headers["Access-Control-Allow-Origin"] -eq $web -and $corsResp.Headers["Access-Control-Allow-Credentials"] -eq "true")
    Add-Result "GUEST" "CORS Preflight" ($(if ($corsOk) { "PASS" } else { "FAIL" })) "Origin=$($corsResp.Headers['Access-Control-Allow-Origin']) | Creds=$($corsResp.Headers['Access-Control-Allow-Credentials'])"
}
catch { Add-Result "GUEST" "CORS Preflight" "FAIL" $_.Exception.Message }

$whStatus = Get-HttpStatusOnly -Method Post -Path "/api/webhooks/sepay" -Body @{
    id = 888888; gateway = "VCB"; transactionDate = "2027-01-21 10:00:00";
    accountNumber = "1037854755"; content = "MBHMS UNAUTH TEST"; transferType = "in"; transferAmount = 10000
}
Add-Result "GUEST" "SePay Webhook 401 Guard" ($(if ($whStatus -eq 401) { "PASS" } else { "FAIL" })) "HTTP $whStatus (expected 401)"

# ------------------------------------------------------------------------------
# 2. OWNER (CHI LAN — 3 BUILDINGS / 64 ROOMS)
# ------------------------------------------------------------------------------
$ownerToken = ""
$buildingAId = ""
$buildingBId = ""
$otherTenantInvoiceId = ""
$ownerSampleInvoiceId = ""

try {
    $loginOwner = Invoke-ApiJson -Method Post -Path "/api/auth/login" -Body @{
        email = $OwnerEmail; password = $OwnerPassword; rememberMe = $true
    }
    $ownerToken = $loginOwner.Json.data.accessToken
    $cookie = ($loginOwner.Headers["Set-Cookie"] -join "; ")
    $cookieOk = ($cookie -match "httponly" -and $cookie -match "secure" -and $cookie -match "samesite=none")
    Add-Result "OWNER" "Login & Cross-Site Cookie" ($(if ($ownerToken -and $cookieOk) { "PASS" } else { "FAIL" })) "Role=$($loginOwner.Json.data.user.role) | Cookie HTTPS SameSite=None OK"
}
catch { Add-Result "OWNER" "Login & Cross-Site Cookie" "FAIL" $_.Exception.Message }

if ($ownerToken) {
    try {
        $dash = Invoke-ApiJson -Method Get -Path "/api/dashboard/summary" -Token $ownerToken
        $kpis = $dash.Json.data.kpis
        $bldCount = @($dash.Json.data.buildings).Count
        $dashOk = ($kpis.totalRooms -ge 64 -and $bldCount -ge 3 -and $dash.ElapsedMs -lt 3000)
        Add-Result "OWNER" "Dashboard 64 Rooms < 3s" ($(if ($dashOk) { "PASS" } else { "FAIL" })) "Rooms=$($kpis.totalRooms) | Buildings=$bldCount | Occupied=$($kpis.occupiedRooms) | $($dash.ElapsedMs)ms"
    }
    catch { Add-Result "OWNER" "Dashboard 64 Rooms < 3s" "FAIL" $_.Exception.Message }

    try {
        $blds = Invoke-ApiJson -Method Get -Path "/api/buildings" -Token $ownerToken
        $bldItems = @($blds.Json.data)
        $bldA = $bldItems | Where-Object { $_.name -like "*Dãy A*" } | Select-Object -First 1
        $bldB = $bldItems | Where-Object { $_.name -like "*Dãy B*" } | Select-Object -First 1
        if ($bldA) { $buildingAId = $bldA.id }
        if ($bldB) { $buildingBId = $bldB.id }

        $rooms = Invoke-ApiJson -Method Get -Path "/api/rooms?pageSize=100" -Token $ownerToken
        $tenants = Invoke-ApiJson -Method Get -Path "/api/tenants?pageSize=50" -Token $ownerToken
        $contracts = Invoke-ApiJson -Method Get -Path "/api/contracts?pageSize=50" -Token $ownerToken
        $prices = Invoke-ApiJson -Method Get -Path "/api/utility-prices" -Token $ownerToken

        $coreOk = ($bldItems.Count -ge 3 -and $rooms.Json.data.totalCount -ge 64 -and $tenants.Json.data.totalCount -ge 10 -and $contracts.Json.data.totalCount -ge 10 -and $prices.Json.data.electricityUnitPrice -gt 0)
        Add-Result "OWNER" "Core Entities & Prices" ($(if ($coreOk) { "PASS" } else { "FAIL" })) "Bld=$($bldItems.Count), Rooms=$($rooms.Json.data.totalCount), Tenants=$($tenants.Json.data.totalCount), Contracts=$($contracts.Json.data.totalCount)"
    }
    catch { Add-Result "OWNER" "Core Entities & Prices" "FAIL" $_.Exception.Message }

    try {
        $invs = Invoke-ApiJson -Method Get -Path "/api/invoices?pageSize=50" -Token $ownerToken
        $invItems = @($invs.Json.data.invoices.items)
        if ($invItems.Count -gt 0) {
            $ownerSampleInvoiceId = $invItems[0].id
            $otherInv = $invItems | Where-Object { $_.roomNumber -ne "A102" } | Select-Object -First 1
            if ($otherInv) { $otherTenantInvoiceId = $otherInv.id }
        }
        $pdfBytes = Get-BinaryBytes -Path "/api/invoices/$ownerSampleInvoiceId/pdf" -Token $ownerToken
        $pdfSig = [System.Text.Encoding]::ASCII.GetString($pdfBytes[0..4])
        $pdfOk = ($pdfBytes.Length -gt 1000 -and $pdfSig -eq "%PDF-")
        Add-Result "OWNER" "Invoices & PDF Export" ($(if ($pdfOk) { "PASS" } else { "FAIL" })) "Invoices=$($invs.Json.data.invoices.totalCount) | PDF=$($pdfBytes.Length)B ($pdfSig)"
    }
    catch { Add-Result "OWNER" "Invoices & PDF Export" "FAIL" $_.Exception.Message }

    try {
        $tkts = Invoke-ApiJson -Method Get -Path "/api/tickets?pageSize=50" -Token $ownerToken
        $notifs = Invoke-ApiJson -Method Get -Path "/api/notifications" -Token $ownerToken
        $rev = Invoke-ApiJson -Method Get -Path "/api/reports/revenue" -Token $ownerToken
        $debts = Invoke-ApiJson -Method Get -Path "/api/reports/overdue-debts" -Token $ownerToken
        $occ = Invoke-ApiJson -Method Get -Path "/api/reports/occupancy" -Token $ownerToken

        $xlsxChecks = @("revenue", "overdue-debts", "occupancy")
        $xlsxOk = $true
        $xlsxSizes = New-Object System.Collections.Generic.List[string]
        foreach ($xt in $xlsxChecks) {
            $bytes = Get-BinaryBytes -Path "/api/reports/export-excel?type=$xt" -Token $ownerToken
            $sig = [System.Text.Encoding]::ASCII.GetString($bytes[0..1])
            $xlsxSizes.Add("$xt=$($bytes.Length)B($sig)")
            if ($bytes.Length -lt 1000 -or $sig -ne "PK") { $xlsxOk = $false }
        }
        $seriesCount = @($rev.Json.data.series).Count
        $repOk = ($tkts.StatusCode -eq 200 -and $notifs.StatusCode -eq 200 -and $seriesCount -eq 12 -and $debts.StatusCode -eq 200 -and $occ.StatusCode -eq 200 -and $xlsxOk)
        Add-Result "OWNER" "Tickets, Notifs & 3 Excel" ($(if ($repOk) { "PASS" } else { "FAIL" })) "Tickets=$($tkts.Json.data.totalCount) | RevSeries=$seriesCount | $($xlsxSizes -join ', ')"
    }
    catch { Add-Result "OWNER" "Tickets, Notifs & 3 Excel" "FAIL" $_.Exception.Message }
}

# ------------------------------------------------------------------------------
# 3. MANAGER (ANH BAO — DAY A 22 ROOMS, BR-14 ISOLATION PROOF)
# ------------------------------------------------------------------------------
$managerToken = ""
try {
    $loginMgr = Invoke-ApiJson -Method Post -Path "/api/auth/login" -Body @{
        email = $ManagerEmail; password = $DemoPassword; rememberMe = $false
    }
    $managerToken = $loginMgr.Json.data.accessToken
    $mgrBlds = Invoke-ApiJson -Method Get -Path "/api/buildings" -Token $managerToken
    $mgrRooms = Invoke-ApiJson -Method Get -Path "/api/rooms?pageSize=100" -Token $managerToken
    $scopeOk = (@($mgrBlds.Json.data).Count -eq 1 -and $mgrRooms.Json.data.totalCount -eq 22)
    Add-Result "MANAGER" "BR-14 Scope (Day A Only)" ($(if ($scopeOk) { "PASS" } else { "FAIL" })) "Buildings=$(@($mgrBlds.Json.data).Count) | Rooms=$($mgrRooms.Json.data.totalCount) (expected 1 & 22)"
}
catch { Add-Result "MANAGER" "BR-14 Scope (Day A Only)" "FAIL" $_.Exception.Message }

if ($managerToken -and $buildingBId) {
    $sRoomsB = Get-HttpStatusOnly -Method Get -Path "/api/rooms?buildingId=$buildingBId" -Token $managerToken
    $sInvsB = Get-HttpStatusOnly -Method Get -Path "/api/invoices?buildingId=$buildingBId" -Token $managerToken
    $sTktsB = Get-HttpStatusOnly -Method Get -Path "/api/tickets?buildingId=$buildingBId" -Token $managerToken
    $sDebtsB = Get-HttpStatusOnly -Method Get -Path "/api/reports/overdue-debts?buildingId=$buildingBId" -Token $managerToken
    $sDash = Get-HttpStatusOnly -Method Get -Path "/api/dashboard/summary" -Token $managerToken
    $sRev = Get-HttpStatusOnly -Method Get -Path "/api/reports/revenue" -Token $managerToken
    $sExcel = Get-HttpStatusOnly -Method Get -Path "/api/reports/export-excel?type=revenue" -Token $managerToken

    $secOk = ($sRoomsB -eq 403 -and $sInvsB -eq 403 -and $sTktsB -eq 403 -and $sDebtsB -eq 403 -and $sDash -eq 403 -and $sRev -eq 403 -and $sExcel -eq 403)
    Add-Result "MANAGER" "BR-14 & OwnerOnly 403 Matrix" ($(if ($secOk) { "PASS" } else { "FAIL" })) "RoomsB=$sRoomsB, InvB=$sInvsB, TktB=$sTktsB, DebtB=$sDebtsB, Dash=$sDash, Rev=$sRev, Xlsx=$sExcel"
}

# ------------------------------------------------------------------------------
# 4. TENANT (CHI NGOC ANH A102 — SEPAY VIETQR VCB & IDOR GUARD)
# ------------------------------------------------------------------------------
$tenantToken = ""
try {
    $loginTen = Invoke-ApiJson -Method Post -Path "/api/auth/login" -Body @{
        email = $TenantEmail; password = $DemoPassword; rememberMe = $false
    }
    $tenantToken = $loginTen.Json.data.accessToken
    $tenContracts = Invoke-ApiJson -Method Get -Path "/api/contracts" -Token $tenantToken
    $tenInvoices = Invoke-ApiJson -Method Get -Path "/api/invoices?pageSize=50" -Token $tenantToken
    $tenInvItems = @($tenInvoices.Json.data.invoices.items)
    $hasDraft = (@($tenInvItems | Where-Object { $_.status -eq "DRAFT" }).Count -gt 0)

    $sentInv = $tenInvItems | Where-Object { $_.status -eq "SENT" -or $_.status -eq "OVERDUE" } | Select-Object -First 1
    if (-not $sentInv) { $sentInv = $tenInvItems | Select-Object -First 1 }

    $qr = Invoke-ApiJson -Method Get -Path "/api/invoices/$($sentInv.id)/qr" -Token $tenantToken
    $qrData = $qr.Json.data
    $qrOk = ($qrData.bankCode -eq "VCB" -and $qrData.accountNumber -eq "1037854755" -and $qrData.accountHolder -eq "VO LE HUU THANG" -and $qrData.qrImageUrl -like "*qr.sepay.vn*")

    $tenPdfBytes = Get-BinaryBytes -Path "/api/invoices/$($sentInv.id)/pdf" -Token $tenantToken
    $tenPdfSig = [System.Text.Encoding]::ASCII.GetString($tenPdfBytes[0..4])

    $tenOk = ($tenContracts.Json.data.totalCount -ge 1 -and (-not $hasDraft) -and $qrOk -and $tenPdfSig -eq "%PDF-")
    Add-Result "TENANT" "Contracts, VietQR VCB & PDF" ($(if ($tenOk) { "PASS" } else { "FAIL" })) "NoDraft=$(-not $hasDraft) | QR=$($qrData.bankCode) $($qrData.accountNumber) | PDF=$($tenPdfBytes.Length)B"
}
catch { Add-Result "TENANT" "Contracts, VietQR VCB & PDF" "FAIL" $_.Exception.Message }

if ($tenantToken -and $otherTenantInvoiceId) {
    $idorStatus = Get-HttpStatusOnly -Method Get -Path "/api/invoices/$otherTenantInvoiceId" -Token $tenantToken
    $idorOk = ($idorStatus -eq 403 -or $idorStatus -eq 404)
    Add-Result "TENANT" "Cross-Tenant IDOR Guard" ($(if ($idorOk) { "PASS" } else { "FAIL" })) "HTTP $idorStatus on other tenant invoice (expected 403/404)"
}

Write-Host ""
$results | Format-Table -AutoSize -Wrap

$failedCount = @($results | Where-Object { $_.Status -eq "FAIL" }).Count
if ($failedCount -gt 0) {
    Write-Host "[CLOUD UAT FAILED] Có $failedCount hạng mục không đạt." -ForegroundColor Red
    exit 1
}

Write-Host "[CLOUD UAT PASSED] 100% kịch bản UAT 4 vai trò trên Cloud Public URL đạt PASS!" -ForegroundColor Green
exit 0
