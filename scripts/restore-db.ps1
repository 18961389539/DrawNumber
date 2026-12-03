param(
    [Parameter(Mandatory = $true)][string]$BackupDir,
    [string]$DatabasePath = ""
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
if (-not $DatabasePath) { $DatabasePath = Join-Path $repoRoot "server\Data\platform.db" }

$manifestPath = Join-Path $BackupDir "manifest.json"
if (-not (Test-Path -LiteralPath $manifestPath)) {
    throw "备份目录缺少 manifest.json：$BackupDir"
}
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json

function Get-ApiDll {
    return Get-ChildItem (Join-Path $repoRoot "server\bin") -Recurse -Filter DigitalPainting.Api.dll -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
}

function Invoke-DbVerify([string]$dbPath) {
    $apiDll = Get-ApiDll
    if ($apiDll) {
        $output = (& dotnet $apiDll.FullName --verify-db $dbPath 2>&1) -join "`n"
        if ($LASTEXITCODE -ne 0) { throw "数据库可读性校验失败：$output" }
        Write-Host "数据库校验通过：$output"
        return
    }

    $sqliteCli = Get-Command sqlite3 -ErrorAction SilentlyContinue
    if ($sqliteCli) {
        $check = ((& sqlite3 $dbPath "PRAGMA integrity_check;") -join "`n").Trim()
        if ($check -ne "ok") { throw "数据库完整性校验失败：$check" }
        Write-Host "数据库 integrity_check 通过"
        return
    }

    throw "找不到可用的数据库校验程序。请先执行 dotnet build，或安装 sqlite3 后重试。"
}

foreach ($file in $manifest.files) {
    # -shm 是 SQLite 的临时索引文件，不承载持久数据，旧备份中可能因校验过程变化，跳过哈希。
    if ($file.name -like "*-shm") { continue }
    $path = Join-Path $BackupDir $file.name
    if (-not (Test-Path -LiteralPath $path)) { throw "备份文件缺失：$($file.name)" }
    $hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($hash -ne $file.sha256) { throw "备份文件校验失败：$($file.name)" }
}

# 1. 在临时目录验证备份可以实际打开，避免污染备份文件，也避免先覆盖再发现备份损坏。
$verifyDir = Join-Path ([System.IO.Path]::GetTempPath()) ("dp_restore_verify_" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $verifyDir -Force | Out-Null
try {
    foreach ($file in $manifest.files) {
        $source = Join-Path $BackupDir $file.name
        if (Test-Path -LiteralPath $source) {
            Copy-Item -LiteralPath $source -Destination (Join-Path $verifyDir $file.name) -Force
        }
    }
    Invoke-DbVerify (Join-Path $verifyDir $manifest.database)
}
finally {
    Remove-Item -Recurse -Force $verifyDir -ErrorAction SilentlyContinue
}

# 2. 覆盖前确认目标数据库未被应用占用；无法独占打开则直接中止。
if (Test-Path -LiteralPath $DatabasePath) {
    try {
        $probe = [System.IO.File]::Open(
            $DatabasePath,
            [System.IO.FileMode]::Open,
            [System.IO.FileAccess]::ReadWrite,
            [System.IO.FileShare]::None)
        $probe.Close()
    }
    catch {
        throw "目标数据库仍被占用，请先停止应用后再执行恢复。"
    }
}

$targetDir = Split-Path -Parent $DatabasePath
if (-not (Test-Path -LiteralPath $targetDir)) {
    New-Item -ItemType Directory -Path $targetDir -Force | Out-Null
}

# 3. 覆盖前保留当前数据库，便于回滚。
if (Test-Path -LiteralPath $DatabasePath) {
    $stamp = Get-Date -Format "yyyyMMdd_HHmmss"
    foreach ($suffix in @("", "-wal", "-shm")) {
        $old = "$DatabasePath$suffix"
        if (Test-Path -LiteralPath $old) {
            Copy-Item -LiteralPath $old -Destination "$DatabasePath.pre-restore-$stamp$suffix" -Force
        }
    }
}

foreach ($suffix in @("-wal", "-shm")) {
    $old = "$DatabasePath$suffix"
    if (Test-Path -LiteralPath $old) { Remove-Item -LiteralPath $old -Force }
}

foreach ($file in $manifest.files) {
    if ($file.name -like "*-shm") { continue }
    $source = Join-Path $BackupDir $file.name
    if ($file.name -eq $manifest.database) {
        $destination = $DatabasePath
    }
    else {
        $suffix = $file.name.Substring($manifest.database.Length)
        $destination = "$DatabasePath$suffix"
    }
    Copy-Item -LiteralPath $source -Destination $destination -Force
}

$restoredHash = (Get-FileHash -LiteralPath $DatabasePath -Algorithm SHA256).Hash.ToLowerInvariant()
$expected = ($manifest.files | Where-Object { $_.name -eq $manifest.database }).sha256
if ($restoredHash -ne $expected) { throw "恢复后数据库校验失败" }

# 4. 覆盖后再做一次实际可读性校验。
Invoke-DbVerify $DatabasePath

Write-Host "恢复完成：$DatabasePath（备份模式：$($manifest.mode)）"
