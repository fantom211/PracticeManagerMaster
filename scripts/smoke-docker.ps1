# Smoke test for the root docker-compose stack.
# Usage:  powershell -ExecutionPolicy Bypass -File scripts/smoke-docker.ps1
# Optional env overrides: PORTAL_URL, STUDENT_API_URL, STAFF_API_URL

$ErrorActionPreference = 'Stop'
$failed = 0

function EnvOr([string]$name, [string]$fallback) {
  $value = [Environment]::GetEnvironmentVariable($name)
  if ($value) { return $value }
  return $fallback
}

$portal      = EnvOr 'PORTAL_URL' 'http://localhost:35067'
$studentApi  = EnvOr 'STUDENT_API_URL' 'http://localhost:35068'
$staffApi    = EnvOr 'STAFF_API_URL' 'http://localhost:35069'
$teacherMail = EnvOr 'DEMO_TEACHER_EMAIL' 'teacher@example.com'
$teacherPass = EnvOr 'DEMO_TEACHER_PASSWORD' 'Teacher123!'
$adminMail   = EnvOr 'DEMO_ADMIN_EMAIL' 'admin@example.com'
$adminPass   = EnvOr 'DEMO_ADMIN_PASSWORD' 'Admin123!'

function Check([string]$name, [scriptblock]$body) {
  try {
    $result = & $body
    Write-Host ("  OK   {0,-34} {1}" -f $name, $result) -ForegroundColor Green
  } catch {
    $script:failed++
    Write-Host ("  FAIL {0,-34} {1}" -f $name, $_.Exception.Message) -ForegroundColor Red
  }
}

function Login([string]$email, [string]$password) {
  $json = @{ email = $email; password = $password } | ConvertTo-Json
  Invoke-WebRequest -UseBasicParsing -Method POST "$portal/api/staff/auth/login" `
    -ContentType 'application/json' -Body $json -SessionVariable session | Out-Null
  return $session
}

Write-Host "`nContainers" -ForegroundColor Cyan
Check 'compose services running' {
  $rows = docker compose ps --status running --format '{{.Service}}'
  $count = @($rows | Where-Object { $_ }).Count
  if ($count -lt 4) { throw "running services: $count (expected >= 4)" }
  "services=$count"
}

Write-Host "`nStudent API" -ForegroundColor Cyan
Check 'GET /health' { (Invoke-WebRequest -UseBasicParsing "$studentApi/health").StatusCode }
Check 'GET /api/me' {
  $me = Invoke-RestMethod "$studentApi/api/me"
  if (-not $me.fullName) { throw 'no fullName in response' }
  $me.fullName
}

Write-Host "`nStaff API" -ForegroundColor Cyan
Check 'GET /health' { (Invoke-WebRequest -UseBasicParsing "$staffApi/health").StatusCode }
Check 'GET /ready' {
  $ready = Invoke-RestMethod "$staffApi/ready"
  if ($ready.status -ne 'ready') { throw "status=$($ready.status)" }
  $ready.status
}
Check 'POST /api/v1/auth/login (teacher)' {
  $json = @{ email = $teacherMail; password = $teacherPass } | ConvertTo-Json
  (Invoke-WebRequest -UseBasicParsing -Method POST "$staffApi/api/v1/auth/login" `
    -ContentType 'application/json' -Body $json).StatusCode
}

Write-Host "`nPortal (unified frontend)" -ForegroundColor Cyan
Check 'GET /dashboard (student)' { (Invoke-WebRequest -UseBasicParsing "$portal/dashboard").StatusCode }
Check 'GET /staff/login' { (Invoke-WebRequest -UseBasicParsing "$portal/staff/login").StatusCode }
Check 'GET /api/me (proxy)' {
  $me = Invoke-RestMethod "$portal/api/me"
  if (-not $me.fullName) { throw 'no fullName in response' }
  $me.fullName
}
Check 'staff login (teacher)' { (Login $teacherMail $teacherPass).Cookies.Count }
Check 'staff workspace (teacher)' {
  $s = Login $teacherMail $teacherPass
  $ws = Invoke-RestMethod "$portal/api/staff/workspace" -WebSession $s
  "practices=$($ws.practices.Count) periods=$($ws.stages.Count) documents=$($ws.documents.Count)"
}
Check 'staff lookups (teacher)' {
  $s = Login $teacherMail $teacherPass
  $lk = Invoke-RestMethod "$portal/api/staff/lookups" -WebSession $s
  "groups=$($lk.groups.Count) students=$($lk.students.Count) documentTypes=$($lk.'document-types'.Count)"
}
Check 'staff login (academic)' { (Login $adminMail $adminPass).Cookies.Count }

Write-Host ''
if ($failed -gt 0) {
  Write-Host "$failed check(s) FAILED" -ForegroundColor Red
  exit 1
}
Write-Host 'All checks passed.' -ForegroundColor Green
Write-Host "Student:  $portal/dashboard"
Write-Host "Staff:    $portal/staff/login"
Write-Host "Student API: $studentApi"
Write-Host "Staff API:   $staffApi"
