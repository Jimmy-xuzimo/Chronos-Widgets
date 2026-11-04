"""Fail closed on known private deployment identifiers or credential-shaped files.
This is a reproducible guard, not a substitute for manual review.
"""
import argparse
import pathlib
import re
import subprocess

ROOT = pathlib.Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser()
parser.add_argument('--source', action='store_true')
parser.add_argument('--binary', type=pathlib.Path)
args = parser.parse_args()
# Split literals ensure the scanner does not flag its own definition.
patterns = [rb'gh[pousr]_[A-Za-z0-9]{25,}', rb'github_pat_[A-Za-z0-9_]{40,}',
            rb'-----BEGIN (?:RSA |OPENSSH |EC )?PRIVATE KEY-----',
            (b'xuzimo' + rb'\.top'), (b'106' + rb'\.15\.126\.75'),
            (b'192' + rb'\.168\.31\.'), rb'C:[\\/]Users[\\/][^\\/\s]+']
secret_name = re.compile(r'^(credentials\.dat|settings\.json|\.env|.*\.(?:pfx|snk|sqlite|db))$', re.I)
if args.binary:
    folder = args.binary.resolve()
    if not folder.is_relative_to(ROOT / 'artifacts'):
        raise SystemExit('Only the release artifacts folder can be scanned')
    files = [p for p in folder.rglob('*') if p.is_file()]
    for required in ['licenses/Microsoft.NETCore.App/LICENSE.TXT',
                     'licenses/Microsoft.NETCore.App/THIRD-PARTY-NOTICES.TXT',
                     'licenses/Microsoft.WindowsDesktop.App/LICENSE']:
        if not (folder / required).is_file():
            raise SystemExit(f'Missing runtime notice: {required}')
else:
    try:
        names = subprocess.check_output(['git', 'ls-files', '--cached', '--others', '--exclude-standard', '-z'], cwd=ROOT).decode().split('\0')
        files = [ROOT / n for n in names if n]
    except subprocess.CalledProcessError:
        files = [p for p in ROOT.rglob('*') if p.is_file() and not set(p.relative_to(ROOT).parts) & {'.git', '.runtime', 'artifacts', 'obj', 'bin'}]
if not files:
    raise SystemExit("No public files selected for audit")
failures = []
for p in files:
    relative = p.relative_to(ROOT)
    if secret_name.match(p.name):
        failures.append(f'{relative}: private configuration filename')
    raw = p.read_bytes()
    for pattern in patterns:
        if re.search(pattern, raw, re.I) or re.search(pattern, raw.replace(b'\0', b''), re.I):
            failures.append(f'{relative}: sensitive identifier pattern')
if failures:
    raise SystemExit('\n'.join(failures))
print(f'Public audit passed: {len(files)} files; no matched private deployment identifiers.')
