"""Firmware and .NET builds. Only the explicit app golden --save updates references."""
import hashlib
import os
import shutil
import tempfile
from pathlib import Path

from .environment import FW, ROOT, TOOLS, c18, msbuilds, run, script


def firmware(mode='nopa'):
    home = c18()
    if mode not in ('pa', 'nopa'):
        raise ValueError(mode)
    out = FW / ('out_' + mode)
    if out.exists():
        shutil.rmtree(out)
    out.mkdir()
    objs = []
    options = ['-Opa-'] if mode == 'nopa' else []
    for source in ['usb_descriptors.c', 'main.c', r'Microchip\USB\usb_device.c',
                   r'Microchip\USB\HID Device Driver\usb_function_hid.c', 'eeprom.c', 'l_lib.c']:
        obj = Path(source).with_suffix('.o').name
        run([home / 'bin/mcc18.exe', '-p=18F14K50', *options, r'-I=.\Microchip\Include',
             f'-I={home / "h"}', source, f'-fo={out / obj}'], FW)
        objs.append(obj)

    def link(lkr, name, log):
        run([home / 'bin/mplink.exe', '/p18F14K50', lkr, *objs, '/l' + str(home / 'lib'),
             f'/o{name}.cof', f'/M{name}.map', '/W'], out, log=out / log)
        return out / (name + '.hex')

    original = FW / 'rm18f14k50.lkr'
    try:
        result = link(original, 'LEDCtrl', 'link.log')
        fit = result.is_file() and b'Errors    : 0' in (out / 'link.log').read_bytes()
    except RuntimeError as exc:
        print(exc)
        fit = False
    measure = out / 'measure.lkr'
    measure.write_bytes(original.read_bytes().replace(b'START=0x1000           END=0x3FFF',
                                                       b'START=0x1000           END=0x7FFF'))
    try:
        hexf = link(measure.name, 'Measure', 'measure.log')
    finally:
        # The measurement image can exceed the device and must never be flashed.
        image = out / 'Measure.hex'
        contents = image.read_bytes() if image.is_file() else b''
        image.unlink(missing_ok=True)
    base = size = high = 0
    for line in contents.decode('ascii').splitlines():
        if not line.startswith(':'):
            continue
        data = bytes.fromhex(line[1:])
        addr = base + int.from_bytes(data[1:3], 'big')
        if data[3] == 4:
            base = int.from_bytes(data[4:6], 'big') << 16
        elif data[3] == 0 and 0x1000 <= addr < 0x200000:
            high = max(high, addr + data[0])
            size += data[0]
    for file in [measure, hexf, hexf.with_suffix('.cof')]:
        file.unlink(missing_ok=True)
    print(f"[{mode}] fit={'OK' if fit else 'NG'}  app_bytes={size}  end={high:#06x}  margin={0x4000-high:+d} bytes")
    if not fit or not size:
        raise RuntimeError(f'firmware build failed, see {out}')
    return result


def managed(target, kind=None, tmp=None, golden=False):
    builds = msbuilds()
    kind = kind or os.getenv('APP_MSBUILD') or next(iter(builds), None)
    if kind not in builds:
        raise RuntimeError(f'MSBuild ({kind}) not found')
    app = target == 'app'
    project = 'MMLB6_ConfigTool.csproj' if app else 'MMLB6_Flash.csproj'
    exe = 'LED_Controller_for_Models_CT.exe' if app else 'MMLB6_Flash.exe'
    folder = ROOT / target
    dest = folder / ('bin/x86/Release' if app else 'bin/Release')
    args = [builds[kind], project, '/p:Configuration=Release', '/p:Platform=x86']
    if tmp:
        dest = tmp / 'out'
        args.extend([f'/p:OutDir={dest}\\', f'/p:BaseIntermediateOutputPath={tmp / "obj"}\\'])
    if golden:
        args += ['/p:DebugType=none', '/p:DebugSymbols=false']
        if kind == 'vs':
            args.append('/p:Deterministic=true')
    print(f'MSBuild ({kind}): {builds[kind]}')
    text = run([*args, '/t:Rebuild', '/nologo', '/v:minimal'], folder,
               log=tmp / 'build.log' if tmp else None)
    if not tmp:
        print(text)
    if not (dest / exe).is_file():
        raise FileNotFoundError(dest / exe)
    if app and not tmp:
        shutil.copy2(ROOT / 'official/MMLB_UpdateTool.exe', dest)
    print('OK:', dest / exe)
    return dest / exe


def golden(target, save):
    if target in ('all', 'firmware'):
        for mode in ('pa', 'nopa'):
            ref = FW / 'golden' / f'LEDCtrl_{mode}.hex'
            if firmware(mode).read_bytes() != ref.read_bytes():
                raise RuntimeError(f'GOLDEN: DIFFERENT ({mode})')
        print('GOLDEN: IDENTICAL')
    if target in ('all', 'app'):
        kinds = [os.environ['APP_MSBUILD']] if os.getenv('APP_MSBUILD') else list(msbuilds())
        if not kinds:
            raise RuntimeError('No MSBuild found')
        hashes = {}
        for kind in kinds:
            with tempfile.TemporaryDirectory() as tmp:
                exe = managed('app', kind, Path(tmp), golden=True)
                suffix = '.exe.sha256' if kind == 'vs' else '.builtin.sha256'
                ref = ROOT / 'app/golden' / (exe.stem + suffix)
                digest = (hashlib.sha256(exe.read_bytes()).hexdigest() if kind == 'vs'
                          else script(TOOLS / 'app_normalize.py', exe).splitlines()[0])
                print(kind, digest)
                if not save and digest != ref.read_text(encoding='ascii').strip():
                    raise RuntimeError(f'APP GOLDEN: DIFFERENT ({kind})')
                hashes[ref] = digest
        if save:
            for ref, digest in hashes.items():
                ref.write_bytes((digest + '\n').encode('ascii'))
        print('APP GOLDEN: SAVED' if save else 'APP GOLDEN: IDENTICAL')
