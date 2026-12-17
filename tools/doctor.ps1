# Environment check for the MMLB6 custom firmware / app (check only: this script installs nothing).
# Usage (PowerShell):  powershell -ExecutionPolicy Bypass -File tools\doctor.ps1
# Prints one line per item: OK / MISSING / WARN, and for each missing item the command or manual step to fix it.
# The last line is "DOCTOR: OK" or "DOCTOR: MISSING n". ASCII only (Windows PowerShell 5.1 reads scripts as ANSI).
$ErrorActionPreference = 'SilentlyContinue'

function Report($state, $name, $detail, $fix) {
    "{0,-8} {1,-22} {2}" -f $state, $name, $detail
    if ($fix) { foreach ($l in $fix) { "         -> $l" } }
}
function Find-Exe($cmd, [string[]]$candidates) {
    $c = Get-Command $cmd -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($c) { return $c.Source }
    foreach ($p in $candidates) { $g = Get-Item $p -ErrorAction SilentlyContinue | Select-Object -First 1; if ($g) { return $g.FullName } }
    return $null
}

# --- Windows / winget
$os = [Environment]::OSVersion.Version
Report 'OK' 'Windows' ("{0}.{1} build {2}" -f $os.Major, $os.Minor, $os.Build) $null
$winget = Find-Exe 'winget' @()
if ($winget) { Report 'OK' 'winget' (& winget --version) $null }
else { Report 'WARN' 'winget' 'not found (install "App Installer" from Microsoft Store, or install the tools below manually)' $null }

# --- repository path (recommended: C:\work\<repo>; no spaces, no non-ASCII characters, not under OneDrive.
#     The scripts work with spaces / Japanese, but other tools may not, and OneDrive sync can lock files during a build)
$repo = Split-Path -Parent $PSScriptRoot
$od = @($env:OneDrive, $env:OneDriveConsumer, $env:OneDriveCommercial) | Where-Object { $_ }
if ($od | Where-Object { $repo.StartsWith($_, [StringComparison]::OrdinalIgnoreCase) }) { Report 'WARN' 'repository path' $repo @('the repository is under OneDrive (sync can lock files during a build); recommended: C:\work\<repo>') }
elseif ($repo -match '[^\x21-\x7E\\:]') { Report 'WARN' 'repository path' $repo @('the path has spaces or non-ASCII characters (the scripts work, other tools may not); recommended: C:\work\<repo>') }
else { Report 'OK' 'repository path' $repo $null }

# --- the board (optional; only informational)
$app = Get-PnpDevice -PresentOnly | Where-Object { $_.InstanceId -like 'USB\VID_22EA&PID_0088*' }
$boot = Get-PnpDevice -PresentOnly | Where-Object { $_.InstanceId -like 'USB\VID_04D8&PID_003C*' }
if ($app) { Report 'OK' 'MMLB6 board' 'connected (application mode)' $null }
elseif ($boot) { Report 'OK' 'MMLB6 board' 'connected (bootloader mode)' $null }
else { Report 'WARN' 'MMLB6 board' 'not connected (needed only for flashing / the hardware check)' $null }

# Python bootstrap. Permits a fresh install before PATH is refreshed.
$candidates = @((Find-Exe 'python.exe' @()))
foreach ($pattern in @("$env:LOCALAPPDATA\Programs\Python\Python3*\python.exe",
                       "$env:LOCALAPPDATA\Python\pythoncore-*\python.exe",
                       "$env:ProgramFiles\Python3*\python.exe")) {
    $candidates += @(Get-Item $pattern | Sort-Object FullName -Descending | ForEach-Object { $_.FullName })
}
foreach ($exe in $candidates) {
    if (-not $exe) { continue }
    $real = & $exe -I -c "import sys; print(int(sys.version_info >= (3,9)))" 2>$null
    if ($real -eq '1' -and $LASTEXITCODE -eq 0) {
        Report 'OK' 'Python command' $exe $null
        & $exe -I (Join-Path $PSScriptRoot 'modkit.py') doctor
        exit $LASTEXITCODE
    }
}
Report 'MISSING' 'Python 3.9+' 'Install Python first, then rerun this check.' @(
    'winget install --id Python.Python.3.13 -e',
    'If python opens the Store, check the Windows App execution aliases.',
    'Git for Windows: winget install --id Git.Git -e',
    'PC tests: winget install --id MartinStorsjo.LLVM-MinGW.UCRT -e (or use working clang)',
    'MPLAB C18 v3.47: https://www.microchip.com/en-us/development-tool/SW006011',
    '.NET Framework 4.8: available from Microsoft.')
'DOCTOR: MISSING Python (other tools not checked)'
exit 1
