param(
  [string]$BaseUrl = "http://localhost:5088",
  [string]$Account = "admin",
  [string]$Password = $env:DP_SMOKE_PASSWORD
)

$ErrorActionPreference = "Stop"
$BaseUrl = $BaseUrl.TrimEnd('/')
$script:Failures = @()
$script:Token = $null
$script:CourseId = $null

function Assert-True([bool]$Condition, [string]$Message) {
  if (-not $Condition) { throw $Message }
}

function Invoke-Check([string]$Name, [scriptblock]$Body) {
  try {
    & $Body
    Write-Host "[PASS] $Name" -ForegroundColor Green
  } catch {
    Write-Host "[FAIL] $Name - $($_.Exception.Message)" -ForegroundColor Red
    $script:Failures += $Name
  }
}

if ([string]::IsNullOrWhiteSpace($Password)) {
  Write-Host "缺少烟测账号密码：请传入 -Password 或设置环境变量 DP_SMOKE_PASSWORD" -ForegroundColor Yellow
  exit 2
}

Invoke-Check "存活探针 /api/health" {
  $r = Invoke-RestMethod -Uri "$BaseUrl/api/health" -Method Get
  Assert-True ($r.status -eq "ok") "status=$($r.status)"
}

Invoke-Check "就绪检查 /api/health/ready?deep=true" {
  $r = Invoke-RestMethod -Uri "$BaseUrl/api/health/ready?deep=true" -Method Get
  Assert-True ($r.status -eq "ready") "status=$($r.status)"
  $failed = @($r.checks | Where-Object { $_.status -eq "failed" })
  Assert-True ($failed.Count -eq 0) ("失败项：" + ($failed.name -join ","))
}

Invoke-Check "管理员登录" {
  $body = @{ account = $Account; password = $Password } | ConvertTo-Json
  $r = Invoke-RestMethod -Uri "$BaseUrl/api/auth/login" -Method Post -ContentType "application/json" -Body $body
  Assert-True (-not [string]::IsNullOrWhiteSpace($r.token)) "未返回 token"
  $script:Token = $r.token
}

$headers = @{ Authorization = "Bearer $script:Token" }

Invoke-Check "门户首页课程可读" {
  $r = Invoke-RestMethod -Uri "$BaseUrl/api/portal/home" -Method Get -Headers $headers
  Assert-True ($r.summary.courseCount -gt 0) "已发布课程数为 0"
  $script:CourseId = @($r.courses)[0].id
}

Invoke-Check "课程详情与资源可读" {
  Assert-True ($null -ne $script:CourseId) "缺少课程 ID"
  $r = Invoke-RestMethod -Uri "$BaseUrl/api/courses/$script:CourseId" -Method Get -Headers $headers
  Assert-True (@($r.tasks).Count -gt 0) "课程无学习任务"
  Assert-True (@($r.resources).Count -gt 0) "课程无资源"
}

Invoke-Check "工程包签名下载与 Range" {
  $detail = Invoke-RestMethod -Uri "$BaseUrl/api/courses/$script:CourseId" -Method Get -Headers $headers
  $fileId = @($detail.resources)[0].id
  $ticket = Invoke-RestMethod -Uri "$BaseUrl/api/media/files/$fileId/ticket" -Method Get -Headers $headers
  Assert-True (-not [string]::IsNullOrWhiteSpace($ticket.url)) "未返回下载地址"
  $statusText = & curl.exe -s -o NUL -w "%{http_code}" -H "Range: bytes=0-15" "$BaseUrl$($ticket.url)"
  Assert-True ($statusText -eq "206") "期望 206，实际 $statusText"
}

if ($script:Failures.Count -gt 0) {
  Write-Host ""
  Write-Host ("烟测失败：" + ($script:Failures -join "、")) -ForegroundColor Red
  exit 1
}

Write-Host ""
Write-Host "发布烟测全部通过" -ForegroundColor Green
exit 0
