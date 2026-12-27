# Remove what install.ps1 and install-runner.ps1 installed: the scheduled task of the runner, the program and the entry in
# your PATH. For Windows.
# Usage: .\uninstall.ps1 [-DeleteSettings]
#   -DeleteSettings    Also delete the enrollment and unsent results of the runner, your profiles and journals.
[CmdletBinding(PositionalBinding = $false)]
param([switch]$DeleteSettings, [switch]$Help)

function Uninstall-Waffle {
    $ErrorActionPreference = 'Stop'
    if ($Help) {
        'Usage: uninstall.ps1 [-DeleteSettings]'
        '  -DeleteSettings    Also delete the enrollment and unsent results of the runner, your profiles and journals.'
        return
    }
    if ($env:OS -ne 'Windows_NT') { throw 'This script is for Windows. Use uninstall.sh on macOS and Linux.' }
    if (-not $env:LOCALAPPDATA) { throw 'LOCALAPPDATA is needed.' }
    $root = Join-Path $env:LOCALAPPDATA 'Programs\Waffle'
    $app = Join-Path $root 'app'
    $exe = Join-Path $app 'waffle.exe'
    $found = $false

    # Only a task that starts this program. One of another installation stays.
    $task = Get-ScheduledTask -TaskName 'WaffleRunner' -ErrorAction SilentlyContinue
    if ($task -and (Test-Path -LiteralPath $exe) -and (($task.Actions | ForEach-Object { "$($_.Execute) $($_.Arguments)" }) -join ' ').Contains($exe)) {
        & $exe runner uninstall-service
        if ($LASTEXITCODE -ne 0) { throw 'The scheduled task of the runner was not removed, so nothing else was.' }
        $found = $true
    }
    for ($i = 0; $i -lt 20 -and (Get-Process -Name 'waffle' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }); $i++) { Start-Sleep -Milliseconds 500 }
    if (Get-Process -Name 'waffle' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }) { throw 'waffle is running. Close it and try again.' }
    if (Test-Path -LiteralPath $app) {
        Remove-Item -LiteralPath $app -Recurse -Force
        $found = $true
        "Removed $app"
    }
    if ((Test-Path -LiteralPath $root) -and -not (Get-ChildItem -LiteralPath $root -Force)) { Remove-Item -LiteralPath $root }
    $path = [string][Environment]::GetEnvironmentVariable('Path', 'User')
    if (($path -split ';') -contains $app) {
        [Environment]::SetEnvironmentVariable('Path', (($path -split ';') | Where-Object { $_ -and $_ -ne $app }) -join ';', 'User')
        'Removed the folder from your PATH.'
    }
    $config = if ($env:WAFFLE_CONFIG_DIR) { $env:WAFFLE_CONFIG_DIR } else { Join-Path ([Environment]::GetFolderPath('ApplicationData')) 'waffle' }
    if ($DeleteSettings) {
        # By name, so that nothing else in the folder is lost.
        foreach ($name in 'runner', 'journals', 'run-profiles', 'profiles.json', 'settings.json') {
            $item = Join-Path $config $name
            if (Test-Path -LiteralPath $item) { Remove-Item -LiteralPath $item -Recurse -Force }
        }
        if ((Test-Path -LiteralPath $config) -and -not (Get-ChildItem -LiteralPath $config -Force)) { Remove-Item -LiteralPath $config }
        "Deleted the settings in $config"
    }
    elseif (Test-Path -LiteralPath $config) { "Your settings stay in $config. -DeleteSettings deletes them too." }
    if ($found) { 'Waffle is removed.' } else { 'There was no installation of Waffle by its installer.' }
}

Uninstall-Waffle
