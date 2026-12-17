"""Compile and run the existing C harnesses without shell command lines."""
import os
import re
import shutil
import subprocess
import tempfile
from pathlib import Path

from lib.environment import DIFF, FW, SAN, clang, run, script

BASE = DIFF / 'baseline'
CASES = {'led': 1000000, 'cmd': 300000, 'init': 200000, 'robust': 300}
MAXIMUM = re.compile(rb'^(#define OUTPUT_TYPE_MAX[ \t]+)(\d+)', re.M)


def maximum(folder):
    match = MAXIMUM.search((folder / 'app.h').read_bytes())
    if not match:
        raise ValueError(f'OUTPUT_TYPE_MAX missing: {folder}')
    return int(match[2])


def changed_types():
    path = DIFF / 'changed_patterns.txt'
    changed = set()
    if path.exists():
        for line in path.read_text(encoding='utf-8-sig').splitlines():
            fields = line.partition('#')[0].split()
            if fields:
                changed.add(int(fields[0]))
    if any(t < 1 or t > maximum(BASE) for t in changed):
        raise ValueError('changed_patterns.txt must list existing nonzero types')
    return changed


def generate_init(src, dest):
    raw = src.read_bytes()
    try:
        text = raw.decode('utf-8')
    except UnicodeDecodeError:
        text = raw.decode('cp932')
    text = text.replace('\r\n', '\n')
    start = text.index('\t// EEPROM\n')
    last = '\teeprom_data_sw = uc_temp;\n'
    end = text.index(last, start) + len(last)
    dest.write_text('void init_eeprom_part(void)\n{\n\tBYTE fi,fj;\n\tBYTE uc_temp = 0;\n'
                    + text[start:end] + '}\n', encoding='utf-8')


def compile_test(name, src, work, types, ref_max=None):
    work.mkdir()
    header = (src / 'app.h').read_bytes()
    if ref_max is not None and name in ('cmd', 'init'):
        header, count = MAXIMUM.subn(lambda m: m[1] + str(ref_max).encode(), header)
        if count != 1:
            raise ValueError('cannot override reference OUTPUT_TYPE_MAX')
    (work / 'app.h').write_bytes(header)
    shutil.copyfile(DIFF / 'GenericTypeDefs.h', work / 'GenericTypeDefs.h')
    gen = work / 'gen.c'
    if name == 'init':
        generate_init(src / 'main.c', gen)
    elif name == 'cmd':
        script(DIFF / 'gen_cmd.py', src / 'main.c', gen)
    else:
        script(DIFF / 'gen.py', src / 'main.c', src / 'l_lib.c', gen)
        shutil.copyfile(src / 'l_lib.h', work / 'l_lib.h')
    args = [clang(), '-O1', '-w', f'-I{work}', '-DGENFILE="gen.c"']
    mask = sum(1 << t for t in set(types))
    if name == 'led':
        args.append(f'-DEXCLUDE_MASK={mask}')
    if name == 'robust':
        if not mask:
            raise ValueError('no target pattern types')
        args.extend([f'-DTARGET_MASK={mask}', *SAN])
    harness = DIFF / ('harness.c' if name == 'led' else f'harness_{name}.c')
    exe = work / 'test.exe'
    run([*args, harness, '-o', exe])
    return exe


def execute(exe, seed, count, robust=False):
    args = [exe, str(seed), str(count)]
    limit = int(os.getenv('ROBUST_TIME_LIMIT', '300')) if robust else 300
    try:
        p = subprocess.run(args, capture_output=True, timeout=limit)
    except subprocess.TimeoutExpired as exc:
        raise RuntimeError(f'HANG: seed {seed}, limit {limit}s') from exc
    (exe.parent / f'cov_{seed}.txt').write_bytes(p.stderr)
    lines = p.stdout.decode('utf-8', 'replace').splitlines()
    if p.returncode not in (0, 1) or not lines:
        if robust:
            try:
                trace = subprocess.run([*args, 'v'], capture_output=True, timeout=limit).stdout
            except subprocess.TimeoutExpired as exc:
                trace = exc.stdout or b''
            last = next((x for x in reversed(trace.splitlines()) if x.startswith(b'case ')), b'?')
            print('last case:', last.decode('ascii', 'replace'))
        raise RuntimeError(f'CRASH: seed {seed}, exit {p.returncode}')
    if p.returncode:
        print('\n'.join(lines[:5]))
    return p.returncode, lines[-1], p.stderr.decode('utf-8', 'replace').strip()


def test(name, src=FW, count=None, seeds=(1, 2, 3), targets=None, verbose=True):
    if name not in CASES and not re.fullmatch(r'pattern_[\w-]+', name):
        raise ValueError(f'unknown test: {name}')
    count = count if count is not None else CASES.get(name, 3000)
    if count <= 0 or not seeds:
        raise ValueError('positive case count and seeds required')
    types = changed_types() if targets is None else targets
    if name == 'robust' and targets is None:
        types.update(range(maximum(BASE) + 1, maximum(src) + 1))
    work = DIFF / ('work_' + name)
    if work.exists():
        shutil.rmtree(work)
    work.mkdir()
    diff = name in ('led', 'cmd', 'init')
    if diff:
        ref = compile_test(name, BASE, work / 'A', types, maximum(src))
    exe = compile_test(name, src, work / 'B', types)
    ok = True
    for seed in seeds:
        code, last, coverage = execute(exe, seed, count, name == 'robust')
        if diff:
            refcode, expected, _ = execute(ref, seed, count)
            if code or refcode or not all(re.fullmatch('final [0-9a-f]{16}', x) for x in (last, expected)):
                raise RuntimeError(f'invalid test output: {last} / {expected}')
            ok &= last == expected
            if verbose:
                print(f'seed {seed}: A={expected} B={last}')
        else:
            ok &= code == 0
            if verbose:
                print(f'seed {seed}: {last} [{coverage}]')
    if verbose:
        status = ('ALL MATCH' if ok else 'MISMATCH') if diff else ('PASS' if ok else 'FAIL')
        print('RESULT:', status)
    return ok


def mutate(name):
    if name not in ('led', 'cmd', 'init') and not re.fullmatch(r'pattern_[\w-]+', name):
        raise ValueError(f'unknown mutation test: {name}')
    changed = changed_types()
    total = detected = 0
    lines = (DIFF / f'mutations_{name}.txt').read_text(encoding='utf-8-sig').splitlines()
    for line in lines:
        if not line.strip() or line.startswith('#'):
            continue
        tag = re.search(r'\|type=(\d+)$', line)
        if tag and int(tag[1]) in changed:
            continue
        total += 1
        with tempfile.TemporaryDirectory(dir=DIFF, prefix='work_mut_') as tmp:
            folder = Path(tmp)
            for part in ['app.h', 'l_lib.c', 'l_lib.h']:
                shutil.copyfile(FW / part, folder / part)
            text = (FW / 'main.c').read_bytes().decode('utf-8')
            before, after, nth = line.split('|')[:3]
            pos = -1
            for _ in range(int(nth)):
                pos = text.find(before, pos + 1)
                if pos == -1:
                    break
            if pos == -1:
                print('SKIP', line)
                continue
            (folder / 'main.c').write_bytes((text[:pos] + after + text[pos+len(before):]).encode('utf-8'))
            pattern = name.startswith('pattern_')
            count = int(os.getenv('PATTERN_CASES', '1000')) if pattern else 300000
            passed = test(name, folder, count, (1, 2), verbose=False)
            detected += not passed
            print('MISSED' if passed else ('FAIL' if pattern else 'MISMATCH'), line, flush=True)
    print(f'mut_{name}: {detected}/{total} detected')
    return total > 0 and total == detected
