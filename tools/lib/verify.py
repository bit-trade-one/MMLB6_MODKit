"""Run the complete suite and retain per-stage UTF-8 diagnostics."""
import contextlib
import shutil
import subprocess
import time

from . import build
from .environment import DIFF, FW, TOOLS, script
from difftest.runner import BASE, changed_types, maximum, mutate, test


def encoding():
    result = script(TOOLS / 'check_encoding.py')
    print(result)
    return result.endswith('ENCODING: OK')


def verify(quick):
    start = time.monotonic()
    logs = DIFF / 'work_verify'
    if logs.exists():
        shutil.rmtree(logs)
    logs.mkdir()
    failures = []

    def stage(name, action, *args, **kwargs):
        path = logs / (name + '.log')
        print(f'-- {name}', flush=True)
        with path.open('w', encoding='utf-8') as f, contextlib.redirect_stdout(f):
            try:
                ok = bool(action(*args, **kwargs))
            except (OSError, ValueError, RuntimeError, subprocess.SubprocessError) as exc:
                print(exc)
                ok = False
        lines = path.read_text(encoding='utf-8').splitlines()
        if ok:
            print('OK', lines[-1].removeprefix('OK: ') if lines else name)
        else:
            failures.append(name)
            print('NG', path, *lines[-8:], sep='\n')
        return ok

    stage('encoding', encoding)
    if stage('build_nopa', build.firmware):
        ref = FW / 'golden/LEDCtrl_nopa.hex'
        if ref.exists():
            print('firmware matches golden:', ref.read_bytes() == (FW / 'out_nopa/LEDCtrl.hex').read_bytes())
    try:
        types = changed_types()
        types.update(range(maximum(BASE) + 1, maximum(FW) + 1))
    except (OSError, ValueError) as exc:
        print(exc)
        print('VERIFY: FAIL')
        return False
    patterns = sorted(p.stem[len('harness_'):] for p in DIFF.glob('harness_pattern_*.c'))
    if len(patterns) < len(types):
        print(f'NG: {len(patterns)} tests for types {sorted(types)}. See tools/difftest/templates')
        failures.append('pattern tests')
    names = ['led', 'cmd', 'init', *patterns]
    for name in names:
        stage('diff_' + name, test, name)
    if types:
        stage('robust', test, 'robust', count=100 if quick else 300,
              seeds=(1,) if quick else (1, 2, 3), targets=types)
    if not quick:
        for name in names:
            stage('mut_' + name, mutate, name)
    stage('app_build', build.managed, 'app', 'builtin', logs / 'app')
    print(f'{time.monotonic() - start:.1f}s, failures: {failures}')
    print('VERIFY: FAIL' if failures else 'VERIFY: PASS')
    return not failures
