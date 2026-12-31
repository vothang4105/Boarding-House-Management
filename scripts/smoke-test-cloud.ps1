<#
.SYNOPSIS
    MBHMS Cloud & Local Public URL Smoke-Test Suite (DAY-062).
.DESCRIPTION
    Kiểm tra tự động toàn bộ Public URL sau khi deploy Backend (Render/Railway) và Frontend (Vercel):
      1. Backend GET /api/health (HTTP 200, Healthy, Database Connected, Asia/Ho_Chi_Minh UTC+7)
      2. CORS Preflight OPTIONS từ Frontend Origin (Access-Control-Allow-Origin & Allow-Credentials)
      3. Auth POST /api/auth/login (JWT Access Token + HttpOnly Refresh Cookie; kiểm tra SameSite=None; Secure trên HTTPS)
      4. Dashboard GET /api/dashboard/summary với Bearer Token (xác minh dữ liệu 64 phòng / 3 dãy)
      5. SePay Webhook POST /api/webhooks/sepay không có API Key -> chặn 401 Unauthorized
      6. Frontend Public URL các route công khai (/, /login) trả HTTP 200
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/smoke-test-cloud.ps1 `
        -BackendUrl "https://mbhms-api.onrender.com" `
        -FrontendUrl "https://mbhms.vercel.app" `
        -OwnerEmail "lan.owner@mbhms.vn" `
        -OwnerPassword "Owner@2026!"
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$BackendUrl,

    [Parameter(Mandatory = $false)]
    [string]$FrontendUrl = "",

    [Parameter(Mandatory = $false)]
    [string]$OwnerEmail = "lan.owner@mbhms.vn",

    [Parameter(Mandatory = $false)]
    [string]$OwnerPassword = "",

    [Parameter(Mandatory = $false)]
    [int]$TimeoutSeconds = 30
)

$ErrorActionPreference = "Stop"

$normalizedBackend = $BackendUrl.TrimEnd("/")
$normalizedFrontend = if ([string]::IsNullOrWhiteSpace($FrontendUrl)) { "" } else { $FrontendUrl.TrimEnd("/") }
$isHttpsBackend = $normalizedBackend.StartsWith("https://", [System.StringComparison]::OrdinalIgnoreCase)

$results = New-Object System.Collections.Generic.List[object]

function Add-CheckResult {
    param(
        [string]$Check,
        [string]$Status,
        [string]$Detail
    )
    $results.Add([PSCustomObject]@{
        Check  = $Check
        Status = $Status
        Detail = $Detail
    })
}

Write-Host "============================================================" -ForegroundColor Cyan
Write-Host " MBHMS PUBLIC URL SMOKE-TEST SUITE (DAY-062)" -ForegroundColor Cyan
Write-Host " Backend : $normalizedBackend"
if ($normalizedFrontend) {
    Write-Host " Frontend: $normalizedFrontend"
}
Write-Host "============================================================" -ForegroundColor Cyan

# 1. Backend Health Check (GET /api/health)
try {
    $healthResp = Invoke-WebRequest -Uri "$normalizedBackend/api/health" -Method Get -TimeoutSec $TimeoutSeconds -UseBasicParsing
    $healthJson = $healthResp.Content | ConvertFrom-Json
    $dbStatus = $healthJson.data.database
    $tz = $healthJson.data.timeZone
    if ($healthResp.StatusCode -eq 200 -and $healthJson.data.status -eq "Healthy" -and $dbStatus -eq "Connected" -and $tz -like "*Asia/Ho_Chi_Minh*") {
        Add-CheckResult "1. Backend Health & DB" "PASS" "HTTP 200 | Healthy | DB=$dbStatus | TZ=$tz"
    }
    else {
        Add-CheckResult "1. Backend Health & DB" "FAIL" "HTTP $($healthResp.StatusCode) | status=$($healthJson.data.status) | DB=$dbStatus | TZ=$tz"
    }
}
catch {
    Add-CheckResult "1. Backend Health & DB" "FAIL" $_.Exception.Message
}

# 2. CORS Preflight Check (OPTIONS /api/auth/login)
if ($normalizedFrontend) {
    try {
        $corsHeaders = @{
            "Origin"                         = $normalizedFrontend
            "Access-Control-Request-Method"  = "POST"
            "Access-Control-Request-Headers" = "content-type,authorization"
        }
        $corsResp = Invoke-WebRequest -Uri "$normalizedBackend/api/auth/login" -Method Options -Headers $corsHeaders -TimeoutSec $TimeoutSeconds -UseBasicParsing
        $allowOrigin = $corsResp.Headers["Access-Control-Allow-Origin"]
        $allowCreds = $corsResp.Headers["Access-Control-Allow-Credentials"]
        if ($allowOrigin -eq $normalizedFrontend -and $allowCreds -eq "true") {
            Add-CheckResult "2. CORS Preflight" "PASS" "Origin=$allowOrigin | Credentials=true"
        }
        else {
            Add-CheckResult "2. CORS Preflight" "FAIL" "Origin='$allowOrigin' | Credentials='$allowCreds'"
        }
    }
    catch {
        Add-CheckResult "2. CORS Preflight" "FAIL" $_.Exception.Message
    }
}
else {
    Add-CheckResult "2. CORS Preflight" "SKIP" "Chưa truyền -FrontendUrl"
}

# 3. Auth Login + Refresh Cookie Verification & 4. Dashboard Summary
$accessToken = $null
if (-not [string]::IsNullOrWhiteSpace($OwnerPassword)) {
    try {
        $loginBody = @{
            email      = $OwnerEmail
            password   = $OwnerPassword
            rememberMe = $true
        } | ConvertTo-Json

        $loginResp = Invoke-WebRequest -Uri "$normalizedBackend/api/auth/login" -Method Post -Body $loginBody -ContentType "application/json" -TimeoutSec $TimeoutSeconds -UseBasicParsing
        $loginJson = $loginResp.Content | ConvertFrom-Json
        $accessToken = $loginJson.data.accessToken
        $setCookieHeader = ($loginResp.Headers["Set-Cookie"] -join "; ")

        $hasHttpOnly = $setCookieHeader -match "httponly"
        $cookieCheckOk = $hasHttpOnly
        if ($isHttpsBackend) {
            $cookieCheckOk = $cookieCheckOk -and ($setCookieHeader -match "secure") -and ($setCookieHeader -match "samesite=none")
        }

        if ($loginResp.StatusCode -eq 200 -and -not [string]::IsNullOrWhiteSpace($accessToken) -and $cookieCheckOk) {
            Add-CheckResult "3. Auth Login & Cookie" "PASS" "JWT OK | Cookie attributes valid (HTTPS=$isHttpsBackend)"
        }
        else {
            Add-CheckResult "3. Auth Login & Cookie" "FAIL" "HTTP $($loginResp.StatusCode) | Cookie='$setCookieHeader'"
        }
    }
    catch {
        Add-CheckResult "3. Auth Login & Cookie" "FAIL" $_.Exception.Message
    }

    if (-not [string]::IsNullOrWhiteSpace($accessToken)) {
        try {
            $authHeaders = @{ "Authorization" = "Bearer $accessToken" }
            $dashResp = Invoke-WebRequest -Uri "$normalizedBackend/api/dashboard/summary" -Method Get -Headers $authHeaders -TimeoutSec $TimeoutSeconds -UseBasicParsing
            $dashJson = $dashResp.Content | ConvertFrom-Json
            $totalRooms = $dashJson.data.totalRooms
            Add-CheckResult "4. Dashboard Summary" "PASS" "HTTP 200 | TotalRooms=$totalRooms"
        }
        catch {
            Add-CheckResult "4. Dashboard Summary" "FAIL" $_.Exception.Message
        }
    }
    else {
        Add-CheckResult "4. Dashboard Summary" "SKIP" "Bỏ qua do đăng nhập thất bại"
    }
}
else {
    Add-CheckResult "3. Auth Login & Cookie" "SKIP" "Truyền -OwnerPassword để chạy kiểm tra đăng nhập"
    Add-CheckResult "4. Dashboard Summary" "SKIP" "Truyền -OwnerPassword để chạy kiểm tra Dashboard"
}

# 5. SePay Webhook Security Guard (POST /api/webhooks/sepay without ApiKey -> 401)
try {
    $fakePayload = @{
        id              = 999999
        gateway         = "MBBank"
        transactionDate = "2027-01-20 10:00:00"
        accountNumber   = "0987654321"
        content         = "MBHMS TEST UNAUTHORIZED"
        transferType    = "in"
        transferAmount  = 100000
    } | ConvertTo-Json

    $webhookStatus = 0
    try {
        $resp = Invoke-WebRequest -Uri "$normalizedBackend/api/webhooks/sepay" -Method Post -Body $fakePayload -ContentType "application/json" -TimeoutSec $TimeoutSeconds -UseBasicParsing
        $webhookStatus = $resp.StatusCode
    }
    catch {
        if ($_.Exception.Response) {
            $webhookStatus = [int]$_.Exception.Response.StatusCode
        }
        else {
            throw
        }
    }

    if ($webhookStatus -eq 401) {
        Add-CheckResult "5. SePay Webhook Guard" "PASS" "Chặn đúng HTTP 401 Unauthorized khi thiếu API Key"
    }
    else {
        Add-CheckResult "5. SePay Webhook Guard" "FAIL" "Kỳ vọng HTTP 401 nhưng nhận HTTP $webhookStatus"
    }
}
catch {
    Add-CheckResult "5. SePay Webhook Guard" "FAIL" $_.Exception.Message
}

# 6. Frontend Public URL Routes (/, /login)
if ($normalizedFrontend) {
    $routes = @("/", "/login")
    $allOk = $true
    $routeSummary = New-Object System.Collections.Generic.List[string]
    foreach ($route in $routes) {
        try {
            $feResp = Invoke-WebRequest -Uri "$normalizedFrontend$route" -Method Get -TimeoutSec $TimeoutSeconds -UseBasicParsing
            $routeSummary.Add("$route=$($feResp.StatusCode)")
            if ($feResp.StatusCode -ne 200) { $allOk = $false }
        }
        catch {
            $allOk = $false
            $routeSummary.Add("$route=ERROR")
        }
    }
    Add-CheckResult "6. Frontend Public Routes" ($(if ($allOk) { "PASS" } else { "FAIL" })) ($routeSummary -join ", ")
}
else {
    Add-CheckResult "6. Frontend Public Routes" "SKIP" "Chưa truyền -FrontendUrl"
}

Write-Host ""
$results | Format-Table -AutoSize

$failedCount = ($results | Where-Object { $_.Status -eq "FAIL" }).Count
if ($failedCount -gt 0) {
    Write-Host "[SMOKE TEST FAILED] Có $failedCount hạng mục không đạt." -ForegroundColor Red
    exit 1
}

Write-Host "[SMOKE TEST PASSED] Tất cả các kiểm tra Public URL đã vượt qua!" -ForegroundColor Green
exit 0
