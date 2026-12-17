"""Shared Windows tool discovery for doctor, builds and tests."""
import os
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

TOOLS = Path(__file__).resolve().parents[1]
ROOT = TOOLS.parent
FW = ROOT / 'firmware'
DIFF = TOOLS / 'difftest'
PF = Path(os.getenv('ProgramFiles', r'C:\Program Files'))
PF86 = Path(os.getenv('ProgramFiles(x86)', r'C:\Program Files (x86)'))
LOCAL = Path(os.environ['LOCALAPPDATA'])
BUILTIN = Path(os.environ['SystemRoot']) / 'Microsoft.NET/Framework/v4.0.30319/MSBuild.exe'
SAN = ['-fsanitize=bounds,integer-divide-by-zero,shift', '-fsanitize-trap=all']


def run(args, cwd=ROOT, log=None):
    p = subprocess.run(args, cwd=cwd, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    # MSBuild follows the console code page. Both UTF-8 and legacy
    # Windows output (CP932 on Japanese systems) occur on the same PC.
    try:
        text = p.stdout.decode('utf-8-sig')
    except UnicodeDecodeError:
        text = p.stdout.decode('mbcs', errors='replace')
    text = text.replace('\r\n', '\n')
    if log:
        log.write_text(text, encoding='utf-8')
    if p.returncode:
        raise RuntimeError(f'{args[0]} exited {p.returncode}\n{text}')
    return text


def script(path, *args):
    return run([sys.executable, '-I', path, *args]).strip()


def find(name, paths):
    for path in paths:
        if path.is_file():
            return path.resolve()
    exe = shutil.which(name)
    if exe:
        return Path(exe).resolve()
    raise FileNotFoundError(f'{name} not found. Run tools/doctor.ps1')


def git():
    return find('git.exe', [PF / 'Git/cmd/git.exe', LOCAL / 'Programs/Git/cmd/git.exe'])


def clang():
    paths = []
    if os.getenv('LLVM_MINGW_DIR'):
        paths.append(Path(os.environ['LLVM_MINGW_DIR']) / 'clang.exe')
    for base in [LOCAL / 'Microsoft', PF]:
        paths.extend(sorted(base.glob('WinGet/Packages/MartinStorsjo.LLVM-MinGW.UCRT_*/llvm-mingw-*-ucrt-x86_64/bin/clang.exe'), reverse=True))
    return find('clang.exe', paths + [PF / 'LLVM/bin/clang.exe'])


def c18():
    dirs = [Path(os.environ['C18_DIR'])] if os.getenv('C18_DIR') else []
    dirs.append(Path(r'C:\MCC18'))
    for base in (PF86, PF):
        parent = base / 'Microchip/mplabc18'
        dirs.extend([parent / 'v3.47', *sorted(parent.glob('v*'), reverse=True)])
    home = find('mcc18.exe', (d / 'bin/mcc18.exe' for d in dirs)).parents[1]
    for part in ['bin/mplink.exe', 'lib/p18f14k50.lib', 'h']:
        if not (home / part).exists():
            raise FileNotFoundError(home / part)
    return home


def msbuilds():
    result = {}
    vswhere = PF86 / 'Microsoft Visual Studio/Installer/vswhere.exe'
    vs = PF / 'Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/MSBuild.exe'
    if vswhere.is_file():
        p = subprocess.run([vswhere, '-utf8', '-latest', '-products', '*', '-requires',
                            'Microsoft.Component.MSBuild', '-find', r'MSBuild\**\Bin\MSBuild.exe'],
                           capture_output=True)
        if not p.returncode and p.stdout.strip():
            vs = Path(p.stdout.decode('utf-8-sig').splitlines()[0])
    if vs.is_file():
        result['vs'] = vs
    if BUILTIN.is_file():
        result['builtin'] = BUILTIN
    return result


def check_clang():
    exe = clang()
    with tempfile.TemporaryDirectory() as tmp:
        src = Path(tmp) / 'sample.c'
        target = src.with_suffix('.exe')
        src.write_text('#include <stdio.h>\nint main(void){puts("ok");return 0;}\n', encoding='ascii')
        run([exe, '-O1', *SAN, src, '-o', target])
        if run([target]).strip() != 'ok':
            raise RuntimeError('clang sample failed')
    return exe


def check_c18():
    home = c18()
    p = subprocess.run([home / 'bin/mcc18.exe', '-v'], stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    version = re.findall(r'MPLAB C18 [0-9.]+[^\r\n]*|Days remaining[^\r\n]*', p.stdout.decode('ascii', 'replace'))
    if not version:
        raise RuntimeError(f'cannot identify C18 in {home}')
    if '3.47' not in version[0]:
        print('WARN     reference compiler is C18 v3.47')
    return f"{home} {' '.join(version)}"


def check_framework():
    import winreg
    with winreg.OpenKey(winreg.HKEY_LOCAL_MACHINE, r'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full') as key:
        release = winreg.QueryValueEx(key, 'Release')[0]
    if release < 528040 or not BUILTIN.is_file():
        raise RuntimeError(f'release {release}, expected {BUILTIN}')
    return f'release {release} {BUILTIN}'


def check_git():
    exe = git()
    version = run([exe, '--version']).strip()
    missing = []
    for key in ('user.name', 'user.email'):
        result = subprocess.run([exe, 'config', '--get', key], cwd=ROOT, capture_output=True)
        if result.returncode not in (0, 1):
            raise RuntimeError(f'cannot read Git configuration ({key})')
        if result.returncode == 1 or not result.stdout.strip():
            missing.append(key)
    if missing:
        print(f"INFO     Git identity: {', '.join(missing)} not configured "
              "(per-command fallback: AGENTS.md 4.3)")
    return f'{exe} {version}'


def doctor():
    missing = 0
    print(f'OK       Python {sys.version.split()[0]} {sys.executable}')
    for name, check, hint in [
        ('Git', check_git, 'winget install --id Git.Git -e'),
        ('clang', check_clang, 'winget install --id MartinStorsjo.LLVM-MinGW.UCRT -e'),
        ('MPLAB C18', check_c18, 'Install MPLAB C18 v3.47 with default components or set C18_DIR. https://www.microchip.com/en-us/development-tool/SW006011'),
        ('.NET Framework', check_framework, 'Install .NET Framework 4.8 or later 4.8.x from Microsoft'),
    ]:
        try:
            print(f'OK       {name}: {check()}')
        except (OSError, RuntimeError) as exc:
            missing += 1
            print(f'MISSING  {name}: {exc}\n         -> {hint}')
    print(f'DOCTOR: MISSING {missing}' if missing else 'DOCTOR: OK')
    return not missing
