#!/usr/bin/env python3
"""Local operator-only staging token issuer. No key or token enters a container or Git."""
import argparse
import base64
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import time

ROOT = Path(__file__).resolve().parents[2]
STATE = ROOT / '.local/staging'
AUTH = STATE / 'auth'
ISSUER = 'https://opengeoforge-staging.invalid'
SCOPES = 'ogf.layers.read ogf.features.read ogf.maps.read ogf.features.write'
ROLES = {
    'platform': 'ogf.admin.platform.read ogf.admin.platform.write ogf.admin.platform.delegate ' + SCOPES,
    'workspace': 'ogf.admin.workspace.read ogf.admin.workspace.write ' + SCOPES,
    'reader': 'ogf.admin.workspace.read ' + SCOPES,
    'member': SCOPES,
}


def encoded(data: bytes) -> str:
    return base64.urlsafe_b64encode(data).rstrip(b'=').decode('ascii')


def openssl(*args: str, data: bytes = b'') -> bytes:
    return subprocess.run(['openssl', *args], input=data, capture_output=True, check=True, timeout=30).stdout


def require_state() -> None:
    if not (STATE / 'project').is_file() or not (STATE / 'project').read_text().strip().startswith('opengeoforge-staging'):
        raise SystemExit('Run staging/up.sh in a dedicated checkout first.')
    if AUTH.is_symlink():
        raise SystemExit('Refusing symlinked staging credentials.')
    AUTH.mkdir(mode=0o700, exist_ok=True)
    AUTH.chmod(0o700)


def initialize() -> tuple[Path, str]:
    require_state()
    private = AUTH / 'signing.pem'
    public = AUTH / 'public-jwks.json'
    if private.is_symlink() or public.is_symlink():
        raise SystemExit('Refusing symlinked keys.')
    if not private.exists():
        if public.exists():
            raise SystemExit('Signing key missing; restore it rather than silently rotating.')
        key = openssl('genpkey', '-algorithm', 'RSA', '-pkeyopt', 'rsa_keygen_bits:2048', '-pkeyopt', 'rsa_keygen_pubexp:65537')
        with private.open('xb') as f:
            f.write(key)
    private.chmod(0o600)
    modulus = bytes.fromhex(openssl('rsa', '-in', str(private), '-noout', '-modulus').decode().strip().split('=', 1)[1])
    kid = 'staging-' + hashlib.sha256(modulus).hexdigest()[:16]
    keys = {'keys': [{'kty': 'RSA', 'kid': kid, 'use': 'sig', 'alg': 'RS256', 'n': encoded(modulus), 'e': 'AQAB'}]}
    if public.exists():
        if json.loads(public.read_text()) != keys:
            raise SystemExit('Signing key and JWKS mismatch; restore matching keys.')
    else:
        with public.open('x') as f:
            json.dump(keys, f)
    public.chmod(0o444)
    return private, kid


def issue(role: str, subject: str, lifetime: int) -> None:
    if not re.fullmatch(r'[A-Za-z0-9][A-Za-z0-9_.@-]{0,127}', subject) or not 1 <= lifetime <= 60:
        raise SystemExit('Use a stable account subject (1–128 safe chars) and 1–60 minutes.')
    private, kid = initialize()
    now = int(time.time())
    header = encoded(json.dumps({'alg': 'RS256', 'typ': 'at+jwt', 'kid': kid}).encode())
    payload = encoded(json.dumps({'iss': ISSUER, 'aud': 'opengeoforge-staging', 'sub': subject,
        'iat': now, 'nbf': now - 5, 'exp': now + lifetime * 60, 'tenant_id': 'staging',
        'scope': ROLES[role], 'ogf_layer': ['reference-points', 'reference-lines', 'reference-polygons']}).encode())
    message = f'{header}.{payload}'
    signature = openssl('dgst', '-sha256', '-sign', str(private), data=message.encode())
    token = AUTH / f'{subject}-{role}.jwt'
    # Atomically publish with restrictive permissions; previously issued tokens expire naturally.
    temporary = token.with_suffix('.tmp')
    with temporary.open('xb') as f:
        f.write((message + '.' + encoded(signature) + '\n').encode())
    os.replace(temporary, token)
    print(f'Token written to {token.relative_to(ROOT)}; expires in {lifetime} minutes.')


def main() -> None:
    os.umask(0o077)
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest='command', required=True)
    commands.add_parser('init')
    mint = commands.add_parser('issue')
    mint.add_argument('role', choices=ROLES)
    mint.add_argument('subject')
    mint.add_argument('--minutes', type=int, default=30)
    args = parser.parse_args()
    if args.command == 'init':
        initialize()
        print('Staging signing material ready; only the public key is mounted.')
    else:
        issue(args.role, args.subject, args.minutes)


if __name__ == '__main__':
    main()
