<#
.SYNOPSIS
  1-Click Demo Rehearsal Prep Script for MBHMS Video Demo Recording (DAY-068).
  Wakes up Render Cloud API, verifies Vercel Frontend, validates demo accounts
  and data readiness (64 rooms, BR-14 Manager, Tenant VietQR invoice), and prints
  a concise recording cheat-sheet.
.PARAMETER ApiBaseUrl
  Backend API base URL (default: https://mbhms-api.onrender.com).
.PARAMETER FrontendUrl
  Frontend Web App URL (default: https://boarding-house-management-xi.vercel.app).
.PARAMETER MaxWaitSeconds
  Maximum seconds to wait for Cloud cold start (default: 90).
#>

param(
    [string]$ApiBaseUrl = "https://mbhms-api.onrender.com",
    [string]$FrontendUrl = "https://boarding-house-management-xi.vercel.app",
    [int]$MaxWaitSeconds = 90
)

$ErrorActionPreference = "Stop"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
try {
    [Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
} catch {}

$ApiBaseUrl = $ApiBaseUrl.TrimEnd("/")
$FrontendUrl = $FrontendUrl.TrimEnd("/")

$checks = [System.Collections.Generic.List[object]]::new()

function Add-CheckResult {
    param([string]$Name, [bool]$Passed, [string]$Detail)
    $status = if ($Passed) { "PASS" } else { "FAIL" }
    $color = if ($Passed) { "Green" } else { "Red" }
    Write-Host ("[{0}] {1} - {2}" -f $status, $Name, $Detail) -ForegroundColor $color
    $checks.Add([PSCustomObject]@{ Name = $Name; Passed = $Passed; Detail = $Detail })
}

function Invoke-JsonApi {
    param(
        [string]$Method,
        [string]$Path,
        [object]$Body = $null,
        [string]$Token = ""
    )
    $headers = @{ "Accept" = "application/json" }
    if (-not [string]::IsNullOrWhiteSpace($Token)) {
        $headers["Authorization"] = "Bearer $Token"
    }
    $params = @{
        Method          = $Method
        Uri             = "$ApiBaseUrl$Path"
        Headers         = $headers
        TimeoutSec      = 45
        UseBasicParsing = $true
    }
    if ($null -ne $Body) {
        $params["ContentType"] = "application/json; charset=utf-8"
        $params["Body"] = ($Body | ConvertTo-Json -Depth 10 -Compress)
    }
    $resp = Invoke-WebRequest @params
    return ($resp.Content | ConvertFrom-Json)
}

Write-Host "=================================================================" -ForegroundColor Cyan
Write-Host " MBHMS VIDEO DEMO REHEARSAL PREP (DAY-068)" -ForegroundColor Cyan
Write-Host " API     : $ApiBaseUrl" -ForegroundColor Gray
Write-Host " Frontend: $FrontendUrl" -ForegroundColor Gray
Write-Host "=================================================================" -ForegroundColor Cyan

# 1. Wake up Backend Health Check (handles Render Free Tier cold start)
$healthOk = $false
$healthDetail = ""
$sw = [System.Diagnostics.Stopwatch]::StartNew()
while ($sw.Elapsed.TotalSeconds -lt $MaxWaitSeconds) {
    try {
        $h = Invoke-JsonApi -Method "GET" -Path "/api/health"
        $statusText = if ($h.status) { $h.status } elseif ($h.data -and $h.data.status) { $h.data.status } else { "OK" }
        $healthOk = $true
        $healthDetail = "Status=$statusText ($([math]::Round($sw.Elapsed.TotalSeconds, 1))s)"
        break
    } catch {
        Start-Sleep -Seconds 3
    }
}
$sw.Stop()
if (-not $healthOk) {
    $healthDetail = "Khong ket noi duoc sau ${MaxWaitSeconds}s"
}
Add-CheckResult -Name "1. Backend Health Wake-Up" -Passed $healthOk -Detail $healthDetail

# 2. Verify Frontend reachable
try {
    $fe = Invoke-WebRequest -Uri "$FrontendUrl/rooms" -UseBasicParsing -TimeoutSec 30
    Add-CheckResult -Name "2. Frontend Public /rooms" -Passed ($fe.StatusCode -eq 200) -Detail "HTTP $($fe.StatusCode)"
} catch {
    Add-CheckResult -Name "2. Frontend Public /rooms" -Passed $false -Detail $_.Exception.Message
}

# 3. Verify Owner Login & 3 Buildings / 64 Rooms
$ownerToken = ""
try {
    $loginOwner = Invoke-JsonApi -Method "POST" -Path "/api/auth/login" -Body @{
        email      = "lan.owner@mbhms.vn"
        password   = "Owner@2026!"
        rememberMe = $true
    }
    $ownerToken = $loginOwner.data.accessToken
    $buildings = Invoke-JsonApi -Method "GET" -Path "/api/buildings" -Token $ownerToken
    $bCount = @($buildings.data).Count
    $grid = Invoke-JsonApi -Method "GET" -Path "/api/rooms/grid" -Token $ownerToken
    $rCount = $grid.data.summary.totalRooms
    Add-CheckResult -Name "3. Owner Login & 64-Room Dataset" -Passed ($bCount -ge 3 -and $rCount -ge 64) -Detail "$bCount day / $rCount phong san sang"
} catch {
    Add-CheckResult -Name "3. Owner Login & 64-Room Dataset" -Passed $false -Detail $_.Exception.Message
}

# 4. Verify Manager BR-14 (Day A only)
try {
    $loginMgr = Invoke-JsonApi -Method "POST" -Path "/api/auth/login" -Body @{
        email      = "bao.manager@mbhms.vn"
        password   = "Demo@2026!"
        rememberMe = $false
    }
    $mgrBuildings = Invoke-JsonApi -Method "GET" -Path "/api/buildings" -Token $loginMgr.data.accessToken
    $mgrCount = @($mgrBuildings.data).Count
    Add-CheckResult -Name "4. Manager BR-14 Scope (Day A)" -Passed ($mgrCount -eq 1) -Detail "Manager chi thay $mgrCount day (BR-14 PASS)"
} catch {
    Add-CheckResult -Name "4. Manager BR-14 Scope (Day A)" -Passed $false -Detail $_.Exception.Message
}

# 5. Verify Tenant A102 & VietQR Invoice readiness
try {
    $loginTenant = Invoke-JsonApi -Method "POST" -Path "/api/auth/login" -Body @{
        email      = "anh.a102@sv.vn"
        password   = "Demo@2026!"
        rememberMe = $false
    }
    $tToken = $loginTenant.data.accessToken
    $invResp = Invoke-JsonApi -Method "GET" -Path "/api/invoices?page=1&pageSize=10" -Token $tToken
    $invItems = if ($invResp.data.invoices -and $invResp.data.invoices.items) { @($invResp.data.invoices.items) } else { @() }
    $unpaid = @($invItems | Where-Object { $_.status -eq "SENT" -or $_.status -eq "OVERDUE" })
    if ($unpaid.Count -gt 0) {
        $qrResp = Invoke-JsonApi -Method "GET" -Path "/api/invoices/$($unpaid[0].id)/qr" -Token $tToken
        $hasQr = -not [string]::IsNullOrWhiteSpace($qrResp.data.qrImageUrl)
        Add-CheckResult -Name "5. Tenant A102 & SePay VietQR" -Passed $hasQr -Detail "Hoa don $($unpaid[0].invoiceCode) san sang ma VietQR"
    } else {
        Add-CheckResult -Name "5. Tenant A102 & SePay VietQR" -Passed ($invItems.Count -gt 0) -Detail "Co $($invItems.Count) hoa don (khong co hoa don SENT/OVERDUE)"
    }
} catch {
    Add-CheckResult -Name "5. Tenant A102 & SePay VietQR" -Passed $false -Detail $_.Exception.Message
}

# Summary & Cheat-sheet
$failedCount = @($checks | Where-Object { -not $_.Passed }).Count
Write-Host ""
Write-Host "---------------- RECORDING CHEAT-SHEET (<= 5 MIN) ----------------" -ForegroundColor Yellow
Write-Host " Canh 1 (00:00-00:35) Guest   : $FrontendUrl/rooms"
Write-Host " Canh 2 (00:35-01:30) Owner   : lan.owner@mbhms.vn / Owner@2026! -> /dashboard, /room-grid, /buildings"
Write-Host " Canh 3 (01:30-02:20) Manager : bao.manager@mbhms.vn / Demo@2026! -> /electricity (Bat/Tat Offline)"
Write-Host " Canh 4 (02:20-03:20) Tenant  : anh.a102@sv.vn / Demo@2026! -> /portal (Mobile 390x844 -> VietQR)"
Write-Host " Canh 5 (03:20-04:05) Reports : /my-tickets -> /tickets -> /reports (Xuat Excel .xlsx)"
Write-Host " Canh 6 (04:05-04:45) Wrap-up : GitHub README.md + $ApiBaseUrl/swagger"
Write-Host "------------------------------------------------------------------" -ForegroundColor Yellow

if ($failedCount -gt 0) {
    Write-Host ("KET QUA: {0} / {1} buoc that bai." -f $failedCount, $checks.Count) -ForegroundColor Red
    exit 1
} else {
    Write-Host ("SAN SANG QUAY DEMO: {0} / {0} buoc PASS!" -f $checks.Count) -ForegroundColor Green
    exit 0
}
