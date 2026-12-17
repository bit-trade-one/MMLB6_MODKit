"""Windows build and verification commands. No pip dependencies."""
import argparse
import os
import subprocess
import sys
from pathlib import Path

if sys.version_info < (3, 9):
    sys.exit('Python 3.9+ required. Run tools/doctor.ps1')
# Support -I without relying on the working directory or PYTHONPATH.
sys.path.insert(0, str(Path(__file__).resolve().parent))
from lib import build, environment, verify
from difftest import runner


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    commands = cli.add_subparsers(dest='command', required=True)
    commands.add_parser('doctor', help='check build tools')
    commands.add_parser('encoding', help='validate tracked files')
    b = commands.add_parser('build')
    b.add_argument('target', choices=['firmware', 'app', 'flash'])
    b.add_argument('mode', nargs='?', choices=['nopa', 'pa'])
    v = commands.add_parser('verify')
    v.add_argument('--quick', action='store_true', help='skip mutations and shorten robustness tests')
    g = commands.add_parser('golden', help='compare reference builds')
    g.add_argument('target', nargs='?', default='all', choices=['all', 'firmware', 'app'])
    g.add_argument('--save', action='store_true', help='update app hashes (app only)')
    for command in ['test', 'mutate']:
        sub = commands.add_parser(command)
        sub.add_argument('name', help='led, cmd, init, pattern_NAME or robust (test only)')
        if command == 'test':
            sub.add_argument('--source', type=Path, default=environment.FW)
            sub.add_argument('--cases', type=int)
            sub.add_argument('--seeds', nargs='+', type=int, default=[1, 2, 3])
            sub.add_argument('--types', nargs='+', type=int, help='robustness targets')
    args = cli.parse_args()
    if args.command == 'doctor':
        return environment.doctor()
    if args.command == 'build':
        if args.target == 'firmware':
            return build.firmware(args.mode or 'nopa')
        if args.mode:
            cli.error('mode is only valid for firmware')
        return build.managed(args.target)
    if args.command == 'golden':
        if args.save and args.target != 'app':
            cli.error('use golden app --save to update app hashes')
        build.golden(args.target, args.save)
        return True
    if args.command == 'test':
        if args.types and (args.name != 'robust' or not all(1 <= t <= runner.maximum(args.source) for t in args.types)):
            cli.error('--types requires robust and valid nonzero pattern numbers')
        try:
            return runner.test(args.name, args.source.resolve(), args.cases, args.seeds, args.types)
        except (OSError, RuntimeError, ValueError, subprocess.SubprocessError) as exc:
            print(f'ERROR: {exc}')
            print('RESULT: FAIL')
            return False
    if args.command == 'mutate':
        return runner.mutate(args.name)
    os.environ['PATH'] = str(environment.git().parent) + os.pathsep + os.getenv('PATH', '')
    if args.command == 'encoding':
        return verify.encoding()
    return verify.verify(args.quick)


if __name__ == '__main__':
    if not sys.stdout.isatty():
        sys.stdout.reconfigure(encoding='utf-8')
    try:
        sys.exit(0 if main() else 1)
    except (OSError, RuntimeError, ValueError, subprocess.SubprocessError) as exc:
        print(f'ERROR: {exc}', file=sys.stderr)
        sys.exit(1)
