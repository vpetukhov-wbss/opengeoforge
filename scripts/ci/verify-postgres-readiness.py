#!/usr/bin/env python3
"""Verify the running Gateway observes a real PostgreSQL outage and recovery."""

import json
import os
import subprocess
import time

from access_control.http_probe import request


def await_health(compose: list[str], path: str, expected: int, state: str) -> None:
    # Recovery also waits for the WMS probe to see GeoServer reconnect to PostgreSQL.
    deadline = time.monotonic() + (90 if expected == 200 else 40)
    while time.monotonic() < deadline:
        status, headers, body = request(compose, path, token=None)
        if status == expected:
            assert json.loads(body) == {"service": "OpenGeoForge", "status": state}
            assert "no-store" in headers.get("cache-control", "")
            print(f"{path}: HTTP {expected} {state}")
            return
        if status not in (200, 503):
            raise RuntimeError(f"{path}: unexpected HTTP {status}")
        time.sleep(0.5)
    raise RuntimeError(f"{path}: did not reach HTTP {expected} before the deadline")


def main() -> None:
    if not os.environ.get("COMPOSE_PROJECT_NAME", "").startswith("opengeoforge-ci-"):
        raise SystemExit("A unique opengeoforge-ci-* project name is required.")

    compose = ["docker", "compose", "--file", "compose.yaml", "--file", "compose.ci.yaml"]
    await_health(compose, "/health/ready", 200, "Healthy")
    try:
        subprocess.run(compose + ["stop", "postgres"], timeout=45, check=True)
        await_health(compose, "/health/ready", 503, "Unhealthy")
        await_health(compose, "/health/live", 200, "Healthy")
    finally:
        subprocess.run(
            compose + ["up", "--detach", "--wait", "--wait-timeout", "60", "postgres"],
            timeout=90, check=True,
        )
    await_health(compose, "/health/ready", 200, "Healthy")
    print("PostgreSQL readiness: real outage, no diagnostic disclosure, and recovery verified.")


if __name__ == "__main__":
    main()
