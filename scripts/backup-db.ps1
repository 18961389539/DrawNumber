param(
    [string]$DatabasePath = "",
    [string]$OutputDir = "",
    [switch]$Offline
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
if (-not $DatabasePath) { $DatabasePath = Join-Path $repoRoot "server\Data\platform.db" }
if (-not $OutputDir) { $OutputDir = Join-Path $repoRoot "backups" }
if (-not (Test-Path -LiteralPath $DatabasePath)) {
    throw "数据库不存在：$DatabasePath"
}

$hasSqlite = [bool](Get-Command sqlite3 -ErrorAction SilentlyContinue)
$mode = "offline"
if ($hasSqlite -and -not $Offline) { $mode = "online" }

$apiDll = Get-ChildItem (Join-Path $repoRoot "server\bin") -Recurse -Filter DigitalPainting.Api.dll -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1

if ($mode -eq "offline") {
    if (-not $Offline) {
        throw "未检测到 sqlite3。文件级备份要求应用已停止，请先停服并使用 -Offline 参数重新执行。"
    }
    if (-not $apiDll) {
        throw "离线备份需要已构建的 DigitalPainting.Api.dll 执行 WAL checkpoint 和可恢复性校验。请先执行 dotnet build。"
    }

    # 停服前置校验：无法独占打开说明仍有进程占用数据库。
    try {
        $probe = [System.IO.File]::Open(
            $DatabasePath,
            [System.IO.FileMode]::Open,
            [System.IO.FileAccess]::ReadWrite,
            [System.IO.FileShare]::None)
        $probe.Close()
    }
    catch {
        throw "数据库仍被占用，请先停止应用后再执行离线备份。"
    }

    $checkpointOutput = (& dotnet $apiDll.FullName --checkpoint-db $DatabasePath 2>&1) -join "`n"
    if ($LASTEXITCODE -ne 0) { throw "WAL checkpoint 失败：$checkpointOutput" }
}

$timestamp = Get-Date -Format "yyyyMMdd_HHmmss"
$targetDir = Join-Path $OutputDir "db_$timestamp"
New-Item -ItemType Directory -Path $targetDir -Force | Out-Null

$baseName = Split-Path -Leaf $DatabasePath
$dest = Join-Path $targetDir $baseName
$files = @()

if ($mode -eq "online") {
    # 在线模式只保留 sqlite3 生成的一致快照，绝不混入源库的 -wal / -shm。
    & sqlite3 $DatabasePath ".backup '$dest'"
    if ($LASTEXITCODE -ne 0) { throw "sqlite3 在线备份失败" }

    $check = ((& sqlite3 $dest "PRAGMA integrity_check;") -join "`n").Trim()
    if ($check -ne "ok") { throw "备份快照完整性校验失败：$check" }
}
else {
    # WAL 已合并回主库，备份为单文件快照，不复制 -wal / -shm。
    Copy-Item -LiteralPath $DatabasePath -Destination $dest -Force
}

$files += [pscustomobject]@{
    name = $baseName
    sha256 = (Get-FileHash -LiteralPath $dest -Algorithm SHA256).Hash.ToLowerInvariant()
    length = (Get-Item -LiteralPath $dest).Length
}

if ($apiDll) {
    $verifyOutput = (& dotnet $apiDll.FullName --verify-db $dest 2>&1) -join "`n"
    if ($LASTEXITCODE -ne 0) { throw "备份可恢复性校验失败：$verifyOutput" }
    Write-Host "备份校验通过：$verifyOutput"
}
elseif ($mode -eq "offline") {
    throw "未找到已构建的 DigitalPainting.Api.dll，无法验证离线备份可恢复。请先执行 dotnet build。"
}
else {
    Write-Warning "未找到已构建的 DigitalPainting.Api.dll，已保留 sqlite3 integrity_check 结果。"
}

$manifest = [pscustomobject]@{
    createdAt = (Get-Date).ToString("o")
    source = (Resolve-Path -LiteralPath $DatabasePath).Path
    database = $baseName
    mode = $mode
    sqliteCli = $hasSqlite
    files = $files
}
$manifestPath = Join-Path $targetDir "manifest.json"
[System.IO.File]::WriteAllText($manifestPath, ($manifest | ConvertTo-Json -Depth 5), (New-Object System.Text.UTF8Encoding($false)))

Write-Host "备份完成：$targetDir（模式：$mode）"
