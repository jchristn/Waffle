# Install the waffle command line tool for the current user, or with it a runner of a Waffle server. For Windows.
# Needs no administrator rights, no .NET and no copy of the repository. Works in Windows PowerShell 5.1 and PowerShell 7.
# Usage: .\install.ps1 [options]           the tool
#        .\install-runner.ps1 [options]    the tool, enrolled as a runner and started now and at each logon
# -Help lists the options.
[CmdletBinding(PositionalBinding = $false)]
param(
    [string]$Server = $env:WAFFLE_SERVER,
    [string]$Token = $env:WAFFLE_RUNNER_TOKEN,
    [string]$Name = '',
    [string]$Labels = '',
    [switch]$Replace,
    [switch]$AllowInsecure,
    [switch]$NoService,
    [switch]$NoPath,
    [switch]$Help
)

$given = @($PSBoundParameters.Keys)

# In a function, so that a download that was cut off does nothing and a failure does not close the window.
function Install-Waffle {
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'
    $version = '@VERSION@'
    $runner = '@MODE@' -eq 'runner'
    if ($Help) {
        if ($runner) { 'Usage: install-runner.ps1 -Server <url> -Token <token> [options]' } else { 'Usage: install.ps1 [options]' }
        "Installs waffle $version for the current user."
        '  -NoPath            Do not add the folder of the program to your PATH.'
        if ($runner) {
            '  -Server <url>      Address of the Waffle server. Default: WAFFLE_SERVER.'
            '  -Token <token>     One-time token from the Runners page. Default: WAFFLE_RUNNER_TOKEN.'
            '  -Name <name>       Name of the runner, when the server has none for it.'
            '  -Labels <a,b>      Labels that help the server to choose a runner.'
            '  -Replace           Replace an earlier enrollment of this computer.'
            '  -AllowInsecure     Allow http to another computer. The credential then travels unprotected.'
            '  -NoService         Only enroll. Start it yourself with: waffle runner run'
        }
        return
    }
    if ($version.StartsWith('@')) { throw 'This is the source of the installer. Use the one of a release: https://github.com/jchristn/Waffle/releases' }
    if (-not $runner) {
        foreach ($option in 'Server', 'Token', 'Name', 'Labels', 'Replace', 'AllowInsecure', 'NoService') { if ($given -contains $option) { throw "-$option belongs to install-runner.ps1." } }
    }
    if ($env:OS -ne 'Windows_NT') { throw 'This installer is for Windows. Use install.sh on macOS and Linux.' }
    # A 32-bit or emulated PowerShell names its own architecture first.
    $machine = [Environment]::GetEnvironmentVariable('PROCESSOR_ARCHITECTURE', 'Machine')
    switch ($machine) {
        'AMD64' { $rid = 'win-x64' }
        'ARM64' { $rid = 'win-arm64' }
        default { throw "There is no program for $machine." }
    }
    $root = Join-Path $env:LOCALAPPDATA 'Programs\Waffle'
    $app = Join-Path $root 'app'
    $exe = Join-Path $app 'waffle.exe'

    # A wrong call should fail before anything is installed.
    $enrolled = $false
    if ($runner) {
        if (-not $Token -and (Test-Path -LiteralPath $exe)) { & $exe runner status | Out-Null; $enrolled = $LASTEXITCODE -eq 0 }
        if (-not $enrolled -and (-not $Server -or -not $Token)) { throw '-Server and -Token are needed. The Runners page of the dashboard makes a token.' }
    }
    if (Get-Process -Name 'waffle' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }) {
        throw "waffle is running, so Windows does not let it be replaced. Close it, and stop the runner with: waffle runner uninstall-service"
    }

    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    $source = if ($env:WAFFLE_DOWNLOAD_URL) { $env:WAFFLE_DOWNLOAD_URL } else { "https://github.com/jchristn/Waffle/releases/download/v$version" }
    $archive = "waffle-$rid.zip"
    $work = Join-Path $root ('install-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Force -Path $work | Out-Null
    try {
        "Downloading waffle $version for $rid"
        Invoke-WebRequest -UseBasicParsing -Uri "$source/SHA256SUMS" -OutFile (Join-Path $work 'SHA256SUMS')
        Invoke-WebRequest -UseBasicParsing -Uri "$source/$archive" -OutFile (Join-Path $work $archive)
        $wanted = ''
        foreach ($line in Get-Content -LiteralPath (Join-Path $work 'SHA256SUMS')) {
            $parts = $line -split '\s+', 2
            if ($parts.Count -eq 2 -and $parts[1].TrimStart('*') -eq $archive) { $wanted = $parts[0] }
        }
        if (-not $wanted) { throw "SHA256SUMS does not name $archive." }
        if ((Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $work $archive)).Hash -ne $wanted) { throw "The checksum of $archive is wrong. Nothing was installed." }
        Expand-Archive -LiteralPath (Join-Path $work $archive) -DestinationPath $work
        $new = Join-Path $work "waffle-$rid"
        & (Join-Path $new 'waffle.exe') --version | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'The program does not start on this computer. Nothing was changed.' }
        $before = Join-Path $work 'before'
        if (Test-Path -LiteralPath $app) { Move-Item -LiteralPath $app -Destination $before }
        try { Move-Item -LiteralPath $new -Destination $app }
        catch {
            if (Test-Path -LiteralPath $before) { Move-Item -LiteralPath $before -Destination $app }
            throw
        }
    }
    finally { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue }
    "Installed $(& $exe --version) in $app"

    if (-not $NoPath) {
        $path = [string][Environment]::GetEnvironmentVariable('Path', 'User')
        if (($path -split ';') -notcontains $app) {
            [Environment]::SetEnvironmentVariable('Path', (@($path.TrimEnd(';'), $app) | Where-Object { $_ }) -join ';', 'User')
            "Added $app to your PATH. Open a new terminal to use the command."
        }
    }
    $other = Get-Command waffle -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($other -and $other.Source -ne $exe) { "Note: $($other.Source) comes first on your PATH. It is another installation of waffle." }

    if ($runner) {
        if (-not $enrolled) {
            $arguments = @('runner', 'enroll', '--server', $Server)
            if ($Name) { $arguments += @('--name', $Name) }
            if ($Labels) { $arguments += @('--labels', $Labels) }
            if ($Replace) { $arguments += '--replace' }
            if ($AllowInsecure) { $arguments += '--allow-insecure' }
            # Not as an argument, because other programs can see those.
            $earlier = $env:WAFFLE_RUNNER_TOKEN
            $env:WAFFLE_RUNNER_TOKEN = $Token
            try { & $exe @arguments } finally { $env:WAFFLE_RUNNER_TOKEN = $earlier }
            if ($LASTEXITCODE -ne 0) { throw 'The tool is installed, but the runner was not enrolled.' }
        }
        if ($NoService) { "Start the runner with: $exe runner run" }
        else {
            & $exe runner install-service
            if ($LASTEXITCODE -ne 0) { throw "The runner is enrolled, but the service was not installed. Start it with: $exe runner run" }
        }
    }
}

Install-Waffle
