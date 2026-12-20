#!/usr/bin/env python3
"""Check real same-origin staging without printing tokens or sensitive payloads."""
import argparse
import json
from pathlib import Path
from urllib.parse import urlencode
import os
from urllib.error import HTTPError
from urllib.request import Request, urlopen

BASE = 'http://127.0.0.1:' + os.environ.get('OGF_STAGING_PORT', '18095')


def request(path: str, status: int = 200, token: str = '') -> tuple[bytes, str]:
    headers = {'Authorization': 'Bearer ' + token} if token else {}
    try:
        with urlopen(Request(BASE + path, headers=headers), timeout=15) as result:
            code, payload, kind = result.status, result.read(2_000_000), result.headers.get_content_type()
    except HTTPError as error:
        code, payload, kind = error.code, b'', ''
    if code != status:
        raise RuntimeError(f'{path.split("?")[0]}: expected {status}, got {code}')
    return payload, kind


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--platform-token", type=Path)
    parser.add_argument("--member-token", type=Path)
    args = parser.parse_args()
    import time
    for attempt in range(30):
        try:
            request('/health/ready')
            break
        except (OSError, RuntimeError):
            if attempt == 29:
                raise
            time.sleep(2)
    for path in ('/admin', '/map/'):
        body, kind = request(path)
        assert kind == 'text/html' and b'<script' in body
    request('/api/v1/layers', 401)
    request('/api/v1/admin/context', 401)
    request('/geoserver/web/', 404)
    request('/openapi/v1.json', 404)
    if args.platform_token:
        token = args.platform_token.read_text().strip()
        access = json.loads(request('/api/v1/admin/context', token=token)[0])
        assert access['canReadPlatform'] and access['canWritePlatform'] and access['canDelegatePlatform']
        request('/api/v1/admin/workspaces', token=token)
        assert json.loads(request('/api/v1/layers', token=token)[0])
        query = urlencode({'SERVICE': 'WMS', 'REQUEST': 'GetMap', 'VERSION': '1.1.1',
            'LAYERS': 'reference-points', 'STYLES': '', 'FORMAT': 'image/png', 'WIDTH': 256,
            'HEIGHT': 256, 'SRS': 'EPSG:4326', 'BBOX': '23.3179,42.6937,23.3259,42.7017'})
        payload, kind = request('/maps/wms?' + query, token=token)
        assert kind == 'image/png' and payload.startswith(b'\x89PNG')
    if args.member_token:
        request('/api/v1/admin/workspaces', 403, token=args.member_token.read_text().strip())
    print('Staging edge: UI, map, catalogue, protected admin and private paths verified.')


if __name__ == '__main__':
    main()
