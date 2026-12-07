# Environment check for the MMLB6 custom firmware / app (check only: this script installs nothing).
# Usage (PowerShell):  powershell -ExecutionPolicy Bypass -File tools\doctor.ps1
# Prints one line per item: OK / MISSING / WARN, and for each missing item the command or manual step to fix it.
# The last line is "DOCTOR: OK" or "DOCTOR: MISSING n". ASCII only (Windows PowerShell 5.1 reads scripts as ANSI).
$ErrorActionPreference = 'SilentlyContinue'
$missing = 0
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

# --- Git for Windows (git + Git Bash; the build/test scripts are bash scripts)
$bash = Find-Exe 'nothing-here' @('C:\Program Files\Git\bin\bash.exe')
$git = Find-Exe 'git' @('C:\Program Files\Git\cmd\git.exe')
if ($git -and $bash) { Report 'OK' 'Git for Windows' "$git ; $bash" $null }
else { $missing++; Report 'MISSING' 'Git for Windows' 'git / Git Bash not found' @('winget install --id Git.Git -e --accept-package-agreements --accept-source-agreements', '(a Windows UAC prompt appears: a person must click Yes)') }

# --- Python 3 (a real interpreter, not the Microsoft Store stub)
$py = $null
foreach ($cand in @((Find-Exe 'python' @()), (Get-Item "$env:LOCALAPPDATA\Programs\Python\Python3*\python.exe" -ErrorAction SilentlyContinue | Select-Object -Last 1).FullName)) {
    if ($cand) { $v = & $cand -c "import sys;print(sys.version.split()[0])" 2>$null; if ($LASTEXITCODE -eq 0 -and $v -match '^3\.') { $py = "$cand ($v)"; break } }
}
if ($py) { Report 'OK' 'Python 3' $py $null }
else { $missing++; Report 'MISSING' 'Python 3' 'python not found (or only the Microsoft Store stub)' @('winget install --id Python.Python.3.13 -e --accept-package-agreements --accept-source-agreements', 'if "python" opens the Microsoft Store: Settings > Apps > Advanced app settings > App execution aliases > turn off python.exe / python3.exe') }

# --- C compiler for the PC tests: a clang that can really build and run a program
#     Same order as tools/env.sh: LLVM-MinGW first (it has its own C runtime: no Visual Studio needed),
#     then any other clang (the official LLVM links with the Visual Studio libraries, so it works only where VS is installed)
$lm = $null
if ($env:LLVM_MINGW_DIR -and (Test-Path (Join-Path $env:LLVM_MINGW_DIR 'clang.exe'))) { $lm = $env:LLVM_MINGW_DIR }
if (-not $lm) {
    foreach ($base in @("$env:LOCALAPPDATA\Microsoft\WinGet\Packages", "$env:ProgramFiles\WinGet\Packages")) {
        $g = Get-ChildItem "$base\MartinStorsjo.LLVM-MinGW.UCRT_*\llvm-mingw-*-ucrt-x86_64\bin\clang.exe" -ErrorAction SilentlyContinue | Sort-Object FullName | Select-Object -Last 1
        if ($g) { $lm = $g.DirectoryName }
    }
}
if ($lm) { $clang = Join-Path $lm 'clang.exe'; $kind = 'LLVM-MinGW' }
else { $clang = Find-Exe 'clang' @('C:\Program Files\LLVM\bin\clang.exe'); $kind = 'needs the Visual Studio libraries' }
$ccok = $false
if ($clang) {
    $t = Join-Path $env:TEMP ("mmlb6_doctor_" + $PID); New-Item -ItemType Directory -Force $t | Out-Null
    Set-Content -Path "$t\t.c" -Encoding ASCII -Value '#include <stdio.h>', 'int main(void){ printf("ok\n"); return 0; }'
    & $clang -O1 '-fsanitize=bounds,integer-divide-by-zero,shift' '-fsanitize-trap=all' "$t\t.c" -o "$t\t.exe" 2>$null | Out-Null
    if ((Test-Path "$t\t.exe") -and ((& "$t\t.exe") -eq 'ok')) { $ccok = $true }
    Remove-Item -Recurse -Force $t -ErrorAction SilentlyContinue
}
$fixcc = @('winget install --id MartinStorsjo.LLVM-MinGW.UCRT -e --accept-package-agreements --accept-source-agreements',
           '(installed for the current user: no UAC prompt. tools/env.sh finds it without restarting the shell)')
if ($ccok) { Report 'OK' 'C compiler (clang)' "$clang ($kind)" $null }
elseif ($clang) { $missing++; Report 'MISSING' 'C compiler (clang)' "$clang cannot build a program (the official LLVM needs the Visual Studio libraries)" $fixcc }
else { $missing++; Report 'MISSING' 'C compiler (clang)' 'clang not found' $fixcc }

# --- MPLAB C18 v3.47 (not available from winget). Any install folder works; same search order as tools/env.sh:
#     $env:C18_DIR, C:\MCC18, the installer's default folder under Program Files, mcc18 on PATH
$c18 = $null
$cands = @()
if ($env:C18_DIR) { $cands += $env:C18_DIR }
$cands += @('C:\MCC18', "${env:ProgramFiles(x86)}\Microchip\mplabc18\v3.47", "$env:ProgramFiles\Microchip\mplabc18\v3.47")
$cands += @(Get-ChildItem "${env:ProgramFiles(x86)}\Microchip\mplabc18\v*", "$env:ProgramFiles\Microchip\mplabc18\v*" -ErrorAction SilentlyContinue | ForEach-Object { $_.FullName })
foreach ($d in $cands) { if ($d -and (Test-Path (Join-Path $d 'bin\mcc18.exe'))) { $c18 = $d; break } }
if (-not $c18) { $p = Get-Command mcc18 -ErrorAction SilentlyContinue | Select-Object -First 1; if ($p) { $c18 = Split-Path -Parent (Split-Path -Parent $p.Source) } }
if ($c18) {
    $mcc = Join-Path $c18 'bin\mcc18.exe'
    $v = (& $mcc -v 2>&1 | Out-String)
    $ver = ([regex]::Match($v, 'MPLAB C18 [0-9.]+[^\r\n]*')).Value
    $days = ([regex]::Match($v, 'Days remaining[^\r\n]*')).Value
    if (-not (Test-Path (Join-Path $c18 'bin\mplink.exe')) -or -not (Test-Path (Join-Path $c18 'lib\p18f14k50.lib'))) { $missing++; Report 'MISSING' 'MPLAB C18' "$ver in $c18 (but bin\mplink.exe or lib\p18f14k50.lib is missing)" @('reinstall MPLAB C18 v3.47 with the default components') }
    else { Report 'OK' 'MPLAB C18' ("$ver in $c18 $days").Trim() $null }
    if ($ver -notmatch '3\.47') { Report 'WARN' 'MPLAB C18 version' 'the reference build uses v3.47; other versions may give a different hex' $null }
} else {
    $missing++
    Report 'MISSING' 'MPLAB C18' 'mcc18.exe not found (not available from winget)' @(
        'a person downloads "MPLAB C18 v3.47 (Standard Eval) for Windows" from https://www.microchip.com/en-us/development-tool/SW006011',
        '  (or the MPLAB Ecosystem Downloads Archive: https://www.microchip.com/en-us/tools-resources/archives/mplab-ecosystem; no third-party mirrors)',
        '  and installs it (default components; recommended folder C:\MCC18, the default folder also works). The 60-day evaluation limit does not matter: the firmware is built without procedural abstraction (nopa)',
        'installed in another folder: set C18_DIR to the folder that has bin, h and lib')
}

# --- .NET Framework 4.8 + built-in MSBuild (app / flash tool build)
$rel = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full' -Name Release).Release
$msb = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\MSBuild.exe'
if ($rel -ge 528040 -and (Test-Path $msb)) { Report 'OK' '.NET Framework 4.8' "release $rel ; $msb" $null }
else { $missing++; Report 'MISSING' '.NET Framework 4.8' "release $rel" @('install .NET Framework 4.8 (or later 4.8.x) from Microsoft (included in Windows 10 1903+ / Windows 11)') }

# --- the board (optional; only informational)
$app = Get-PnpDevice -PresentOnly | Where-Object { $_.InstanceId -like 'USB\VID_22EA&PID_0088*' }
$boot = Get-PnpDevice -PresentOnly | Where-Object { $_.InstanceId -like 'USB\VID_04D8&PID_003C*' }
if ($app) { Report 'OK' 'MMLB6 board' 'connected (application mode)' $null }
elseif ($boot) { Report 'OK' 'MMLB6 board' 'connected (bootloader mode)' $null }
else { Report 'WARN' 'MMLB6 board' 'not connected (needed only for flashing / the hardware check)' $null }

if ($missing -eq 0) { 'DOCTOR: OK' } else { "DOCTOR: MISSING $missing" }
