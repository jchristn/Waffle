# Shared steps for install.bat, uninstall.bat and reinstall.bat. Run those, not this file.
#
# Builds the Waffle.Eval.Cli package from this checkout, installs it as a .NET global tool
# (command: waffle, in %USERPROFILE%\.dotnet\tools) and makes sure that folder is on the user PATH.
# The package is built under artifacts\tool-packages\<framework>.
# The .bat file passes its own arguments in WAFFLE_SCRIPT_ARGS, so that -f or --help are never
# read as PowerShell parameters.
param(
    [Parameter(Mandatory = $true)][ValidateSet('Install', 'Reinstall', 'Uninstall')][string]$Action
)

$ErrorActionPreference = 'Stop'
$PackageId = 'Waffle.Eval.Cli'
$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$ToolsDir = Join-Path $env:USERPROFILE '.dotnet\tools'
$Rest = @()
if ($env:WAFFLE_SCRIPT_ARGS) { $Rest = @($env:WAFFLE_SCRIPT_ARGS.Trim() -split '\s+' | ForEach-Object { $_.Trim('"') }) }

function Fail([string]$Message) {
    [Console]::Error.WriteLine("Error: $Message")
    exit 1
}

function Get-Framework([string[]]$Arguments) {
    $tfm = if ($env:WAFFLE_TFM) { $env:WAFFLE_TFM } else { 'net10.0' }
    $args2 = @($Arguments | Where-Object { $_ -ne $null -and $_ -ne '' })
    if ($args2.Count -gt 0) {
        $first = $args2[0]
        if ($first -in @('-h', '--help', '/?')) {
            Write-Output "Usage: scripts\windows\$($Action.ToLower()).bat [net8.0|net10.0]   (default net10.0)"
            exit 0
        }
        if ($first -in @('--framework', '-f')) {
            if ($args2.Count -lt 2) { Fail "Missing framework value after $first." }
            $tfm = $args2[1]; $args2 = @($args2 | Select-Object -Skip 2)
        }
        elseif ($first -like 'net*') {
            $tfm = $first; $args2 = @($args2 | Select-Object -Skip 1)
        }
        if ($args2.Count -gt 0) { Fail "Unexpected argument: $($args2[0])" }
    }
    switch ($tfm) {
        { $_ -in @('net8', 'net8.0') } { return 'net8.0' }
        { $_ -in @('net10', 'net10.0') } { return 'net10.0' }
        default { Fail "Unsupported framework '$tfm'. Use net8.0 or net10.0." }
    }
}

function Test-Installed {
    # Without 2>$null, because Windows PowerShell then stops at the first line on the error output.
    $list = & dotnet tool list -g
    foreach ($line in $list) {
        if ($line -match '^\s*(\S+)\s' -and $Matches[1] -ieq $PackageId) { return $true }
    }
    return $false
}

function Assert-NotRunning {
    $running = Get-Process -Name 'waffle' -ErrorAction SilentlyContinue
    if ($running) { Fail 'waffle is running. Quit every waffle session (Ctrl+Q in the terminal UI) and try again.' }
}

function Remove-Tool {
    if (Test-Installed) {
        & dotnet tool uninstall -g $PackageId
        if ($LASTEXITCODE -ne 0) { Fail 'dotnet tool uninstall failed.' }
    }
    else {
        Write-Output 'waffle is not installed; nothing to remove.'
    }
}

# The version does not change between builds, so the copy NuGet cached from an earlier install is
# removed first; otherwise the old build would be reinstalled.
function Install-Tool([string]$Tfm) {
    $source = Join-Path $RepoRoot "artifacts\tool-packages\$Tfm"
    $packages = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $env:USERPROFILE '.nuget\packages' }
    $cache = Join-Path $packages $PackageId.ToLowerInvariant()
    if (Test-Path $source) { Remove-Item -Recurse -Force $source }
    New-Item -ItemType Directory -Force -Path $source | Out-Null
    & dotnet pack (Join-Path $RepoRoot 'src\Waffle.Cli\Waffle.Cli.csproj') --configuration Release "-p:TargetFrameworks=$Tfm" --output $source
    if ($LASTEXITCODE -ne 0) { Fail 'Build failed.' }
    if (Test-Path $cache) { Remove-Item -Recurse -Force $cache }
    & dotnet tool install -g --source $source --framework $Tfm --disable-parallel $PackageId
    if ($LASTEXITCODE -ne 0) { Fail 'dotnet tool install failed.' }
}

function Confirm-Command {
    $exe = Join-Path $ToolsDir 'waffle.exe'
    if (-not (Test-Path $exe)) { Fail "waffle was installed, but $exe was not found." }
    & $exe --version
    if ($LASTEXITCODE -ne 0) { Fail "waffle was installed, but 'waffle --version' failed." }
}

# Adds %USERPROFILE%\.dotnet\tools to the user PATH when it is missing. New terminals pick it up.
function Add-ToolsToPath {
    # Read and written in the registry, so that entries such as %USERPROFILE%\bin keep their variables.
    $key = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey('Environment')
    $userPath = [string]$key.GetValue('Path', '', [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)
    $machinePath = [Environment]::GetEnvironmentVariable('Path', 'Machine')
    if (-not $machinePath) { $machinePath = '' }
    $entries = @($userPath -split ';') + @($machinePath -split ';') | ForEach-Object { [Environment]::ExpandEnvironmentVariables($_).TrimEnd('\') }
    if ($entries -contains $ToolsDir.TrimEnd('\')) {
        Write-Output "$ToolsDir is already on PATH."
        return
    }
    $newPath = if ($userPath.Trim(';')) { $userPath.TrimEnd(';') + ';' + $ToolsDir } else { $ToolsDir }
    $key.SetValue('Path', $newPath, [Microsoft.Win32.RegistryValueKind]::ExpandString)
    $key.Close()
    # Removing a variable that does not exist changes nothing, but tells running programs to read the variables again.
    [Environment]::SetEnvironmentVariable('WAFFLE_PATH_CHANGED', $null, 'User')
    Write-Output "Added $ToolsDir to your user PATH. Open a new terminal to use 'waffle'."
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Fail 'dotnet was not found on PATH. Install the .NET SDK (8.0 or 10.0): https://dotnet.microsoft.com/download'
}

switch ($Action) {
    'Install' {
        $tfm = Get-Framework $Rest
        Write-Output "waffle install (Windows, $tfm)"
        Write-Output '[1/5] Checking for running waffle processes...'
        Assert-NotRunning
        Write-Output '[2/5] Checking for an existing install...'
        if (Test-Installed) { Fail 'waffle is already installed. Run scripts\windows\reinstall.bat to replace it.' }
        Write-Output '[3/5] Building and installing the waffle global tool...'
        Install-Tool $tfm
        Write-Output '[4/5] Verifying the waffle command...'
        Confirm-Command
        Write-Output '[5/5] Checking PATH...'
        Add-ToolsToPath
        Write-Output "Done. Run 'waffle' for the terminal UI or 'waffle --help' for the commands."
    }
    'Reinstall' {
        $tfm = Get-Framework $Rest
        Write-Output "waffle reinstall (Windows, $tfm)"
        Write-Output '[1/5] Checking for running waffle processes...'
        Assert-NotRunning
        Write-Output '[2/5] Removing the existing waffle global tool...'
        Remove-Tool
        Write-Output '[3/5] Building and installing the waffle global tool...'
        Install-Tool $tfm
        Write-Output '[4/5] Verifying the waffle command...'
        Confirm-Command
        Write-Output '[5/5] Checking PATH...'
        Add-ToolsToPath
        Write-Output 'Done.'
    }
    'Uninstall' {
        $extra = @($Rest | Where-Object { $_ })
        if ($extra.Count -gt 0) {
            if ($extra[0] -in @('-h', '--help', '/?')) { Write-Output 'Usage: scripts\windows\uninstall.bat'; exit 0 }
            Fail "Unexpected argument: $($extra[0]) (this script takes no arguments)"
        }
        Write-Output 'waffle uninstall (Windows)'
        Write-Output '[1/2] Checking for running waffle processes...'
        Assert-NotRunning
        Write-Output '[2/2] Removing the waffle global tool...'
        Remove-Tool
        Write-Output 'Done. Settings, saved models and results were left in place.'
    }
}
exit 0
