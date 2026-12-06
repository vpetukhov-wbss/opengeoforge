"""Bounded GeoServer REST/WMS transport through this checkout's private Compose service."""

import json
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parents[2]


class GeoServerCatalog:
    def request(
        self, method: str, path: str, body: bytes = b"", *,
        content_type: str = "application/json", authenticated: bool = True,
        allowed: tuple[int, ...] = (200, 201),
        response_headers: dict[str, str] | None = None,
    ) -> tuple[int, bytes]:
        result = subprocess.run(
            ["docker", "compose", "--file", "compose.yaml", "exec", "-T", "geoserver",
             "sh", "/opt/opengeoforge/geoserver-http.sh", method, path, content_type,
             "admin" if authenticated else "anonymous"],
            cwd=ROOT, input=body, capture_output=True, timeout=45,
        )
        # Never echo HTTP bodies, subprocess stderr or credential-bearing request payloads.
        if result.returncode != 0:
            raise RuntimeError(f"Internal GeoServer transport failed: {method} {path.split('?')[0]}")
        payload, _, status = result.stdout.rpartition(b"\n")
        if not status.isdigit() or int(status) not in allowed:
            code = int(status) if status.isdigit() else "unknown"
            raise RuntimeError(f"Internal GeoServer HTTP {code}: {method} {path.split('?')[0]}")
        headers, separator, payload = payload.partition(b"\r\n\r\n")
        if not separator:
            raise RuntimeError("Internal GeoServer response has no HTTP header boundary.")
        if response_headers is not None:
            response_headers.update(
                (name.strip().lower(), value.strip())
                for line in headers.decode("iso-8859-1").splitlines()[1:] if ":" in line
                for name, value in [line.split(":", 1)]
            )
        return int(status), payload

    def get(self, path: str) -> dict:
        return json.loads(self.request("GET", path)[1])

    def put(self, path: str, document: dict) -> None:
        self.request("PUT", path, json.dumps(document).encode())

    def upsert(self, item: str, collection: str, document: dict) -> None:
        status, _ = self.request("GET", item + "?quietOnNotFound=true", allowed=(200, 404))
        self.request("PUT" if status == 200 else "POST", item if status == 200 else collection,
                     json.dumps(document).encode())
