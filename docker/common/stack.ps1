# Does the work of start.bat, update.bat and factory\reset.bat. Usage: stack.ps1 start [-Postgres] | update | reset
param([Parameter(Mandatory = $true)][ValidateSet('start', 'update', 'reset')][string]$Action, [switch]$Postgres)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
$envFile = Join-Path (Get-Location) '.env'

function Get-Value([string]$Name) {
  $line = @([IO.File]::ReadAllLines($envFile) | Where-Object { $_ -match "^$Name=" }) | Select-Object -Last 1
  if ($null -eq $line) { return '' }
  return $line.Substring($Name.Length + 1).Trim().Trim('"', "'").Trim()
}

function Set-Value([string]$Name, [string]$Value) {
  # Get-Content of Windows PowerShell would read UTF-8 as the code page of the computer and damage it.
  $lines = @([IO.File]::ReadAllLines($envFile))
  if (@($lines | Where-Object { $_ -match "^$Name=" }).Count -gt 0) { $lines = $lines -replace "^$Name=.*", "$Name=$Value" }
  else { $lines += "$Name=$Value" }
  # No byte order mark and no CRLF, so that Compose and the shell scripts read the same file.
  [IO.File]::WriteAllText($envFile, ($lines -join "`n") + "`n")
}

function Initialize-Env {
  if (-not (Test-Path $envFile)) { Copy-Item '.env.example' $envFile }
  foreach ($name in 'WAFFLE_SECURITY_MASTER_KEY', 'WAFFLE_DATABASE_PASSWORD') {
    if ((Get-Value $name) -ne '') { continue }
    $bytes = New-Object byte[] 32
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    Set-Value $name ([BitConverter]::ToString($bytes).Replace('-', '').ToLowerInvariant())
    Write-Host "Created $name in docker\.env."
  }
}

function Invoke-Docker {
  & docker @args
  if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

function Start-Stack {
  Initialize-Env
  if ($Postgres) {
    Set-Value 'WAFFLE_DATABASE_TYPE' 'postgresql'
    Set-Value 'COMPOSE_PROFILES' 'postgres'
  }
  & docker compose up -d --wait
  if ($LASTEXITCODE -ne 0) {
    $code = $LASTEXITCODE
    Write-Host "The stack did not start. If an image of Waffle was not found, build it for this computer: build-all.bat --local $(Get-Value 'WAFFLE_IMAGE_TAG')"
    exit $code
  }
  Invoke-Docker compose ps -a
  $port = Get-Value 'WAFFLE_DASHBOARD_PORT'
  if ($port -eq '') { $port = '8841' }
  Write-Host ''
  Write-Host "Waffle is ready: http://127.0.0.1:$port"
  Write-Host 'After a first start or a reset, sign in as admin@waffle with the password "password".'
  Write-Host 'Keep a copy of docker\.env. Without its master key, stored endpoint keys cannot be read.'
}

if ($Action -eq 'start') { Start-Stack }
elseif ($Action -eq 'update') {
  Invoke-Docker compose pull
  Invoke-Docker compose down
  Invoke-Docker compose up -d --wait
  Invoke-Docker compose ps -a
}
else {
  Initialize-Env
  $project = ((Invoke-Docker compose config --format json) -join "`n" | ConvertFrom-Json).name
  if ([string]::IsNullOrEmpty($project)) { throw 'The name of the Compose project could not be read.' }
  Write-Host "This deletes all data of the Compose project `"$project`": users, endpoint keys, runs, reports, metrics, traces and logs."
  Write-Host 'Containers:'
  Invoke-Docker ps -a --filter "label=com.docker.compose.project=$project" --format '  {{.Names}}'
  Write-Host 'Volumes:'
  Invoke-Docker volume ls --filter "label=com.docker.compose.project=$project" --format '  {{.Name}}'
  if ((Read-Host 'Type RESET to continue') -cne 'RESET') { Write-Host 'Nothing was changed.'; exit 1 }
  Invoke-Docker compose --profile postgres down -v
  Start-Stack
}
