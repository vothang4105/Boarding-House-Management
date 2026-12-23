<#
.SYNOPSIS
    Sao lưu tự động Cơ sở dữ liệu PostgreSQL (MBHMS) nén gzip, kiểm tra SHA-256 và tự động dọn bản cũ quá 30 ngày (NFR-10, NFR-13).
.DESCRIPTION
    Hỗ trợ 2 chế độ:
      1. Khi đặt biến môi trường $env:MBHMS_BACKUP_DB_URL: chạy pg_dump trực tiếp vào PostgreSQL/Supabase.
      2. Mặc định cục bộ: chạy pg_dump bên trong Docker container PostgreSQL (mbhms-postgres).
    Tên tệp luôn dùng mốc thời gian Asia/Ho_Chi_Minh (UTC+7) và tự động giữ tối đa RetentionDays (mặc định 30 ngày).
#>
[CmdletBinding()]
param(
    [string]$OutputDir = "backups",
    [ValidateRange(1, 365)]
    [int]$RetentionDays = 30,
    [string]$ContainerName = "mbhms-postgres",
    [string]$DatabaseName = "mbhms_db",
    [string]$DatabaseUser = "postgres",
    [switch]$DryRun
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

# Khóa cứng múi giờ Việt Nam (Asia/Ho_Chi_Minh = UTC+7 — NFR-13)
$vnOffset = [TimeSpan]::FromHours(7)
$nowVietnam = [DateTimeOffset]::UtcNow.ToOffset($vnOffset)
$timestamp = $nowVietnam.ToString("yyyyMMdd_HHmmss")
$backupFileName = "mbhms_backup_${timestamp}_ICT.sql.gz"
$resolvedOutputDir = if ([System.IO.Path]::IsPathRooted($OutputDir)) {
    $OutputDir
} else {
    Join-Path -Path (Get-Location).Path -ChildPath $OutputDir
}

$backupFilePath = Join-Path -Path $resolvedOutputDir -ChildPath $backupFileName
$checksumFilePath = "${backupFilePath}.sha256"
$cutoffUtc = [DateTime]::UtcNow.AddDays(-$RetentionDays)
$connectionUrl = $env:MBHMS_BACKUP_DB_URL

Write-Output "=== MBHMS Database Backup (NFR-10 / NFR-13) ==="
Write-Output "Timestamp (UTC+7): $($nowVietnam.ToString('yyyy-MM-dd HH:mm:ss zzz'))"
Write-Output "Output File      : $backupFilePath"
Write-Output "Retention Policy : $RetentionDays days"
Write-Output "Mode             : $(if ([string]::IsNullOrWhiteSpace($connectionUrl)) { "Docker ($ContainerName/$DatabaseName)" } else { 'Direct Connection (MBHMS_BACKUP_DB_URL)' })"

if ($DryRun) {
    Write-Output "[DRY-RUN] Backup validation succeeded. No files were written or deleted."
    exit 0
}

if (-not (Test-Path -Path $resolvedOutputDir)) {
    New-Item -ItemType Directory -Path $resolvedOutputDir -Force | Out-Null
}

$tempSqlPath = Join-Path -Path $resolvedOutputDir -ChildPath "mbhms_backup_${timestamp}_ICT.sql"

try {
    if (-not [string]::IsNullOrWhiteSpace($connectionUrl)) {
        & pg_dump $connectionUrl --no-owner --no-acl --format=plain --file=$tempSqlPath
        if ($LASTEXITCODE -ne 0) {
            throw "pg_dump exited with code $LASTEXITCODE"
        }
    } else {
        $sqlBytes = & docker exec $ContainerName pg_dump -U $DatabaseUser -d $DatabaseName --no-owner --no-acl --format=plain
        if ($LASTEXITCODE -ne 0) {
            throw "docker exec pg_dump exited with code $LASTEXITCODE"
        }
        [System.IO.File]::WriteAllLines($tempSqlPath, $sqlBytes, [System.Text.UTF8Encoding]::new($false))
    }

    if (-not (Test-Path -Path $tempSqlPath) -or (Get-Item -Path $tempSqlPath).Length -eq 0) {
        throw "Backup SQL output is empty."
    }

    # Nén gzip bằng .NET GZipStream
    $sourceStream = [System.IO.File]::OpenRead($tempSqlPath)
    try {
        $destStream = [System.IO.File]::Create($backupFilePath)
        try {
            $gzipStream = [System.IO.Compression.GZipStream]::new($destStream, [System.IO.Compression.CompressionLevel]::Optimal)
            try {
                $sourceStream.CopyTo($gzipStream)
            } finally {
                $gzipStream.Dispose()
            }
        } finally {
            $destStream.Dispose()
        }
    } finally {
        $sourceStream.Dispose()
    }

    # Sinh tệp kiểm tra toàn vẹn SHA-256
    $hash = (Get-FileHash -Path $backupFilePath -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -Path $checksumFilePath -Value "$hash  $backupFileName" -Encoding Ascii

    $sizeKb = [Math]::Round((Get-Item -Path $backupFilePath).Length / 1KB, 2)
    Write-Output "[OK] Backup created: $backupFileName ($sizeKb KB, SHA256: $hash)"
} finally {
    if (Test-Path -Path $tempSqlPath) {
        Remove-Item -Path $tempSqlPath -Force
    }
}

# Tự động dọn bản sao lưu cũ hơn RetentionDays (30 ngày)
$expiredFiles = Get-ChildItem -Path $resolvedOutputDir -Filter "mbhms_backup_*" -File |
    Where-Object { $_.LastWriteTimeUtc -lt $cutoffUtc }

$removedCount = 0
foreach ($file in $expiredFiles) {
    Remove-Item -Path $file.FullName -Force
    $removedCount++
}

Write-Output "[OK] Retention cleanup completed: removed $removedCount expired file(s) older than $RetentionDays days."
