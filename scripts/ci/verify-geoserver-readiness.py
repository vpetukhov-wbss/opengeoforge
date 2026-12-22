#!/usr/bin/env python3
"""Verify the Gateway observes a real GeoServer outage and recovery."""

import json
import os
import re
import subprocess
import time


def await_health(compose: list[str], path: str, expected: int) -> None:
    deadline = time.monotonic() + 75
    while time.monotonic() < deadline:
        result = subprocess.run(
            compose + ["exec", "-T", "redis", "busybox", "wget", "-S", "-T", "5", "-O", "-",
                       f"http://gateway:8080{path}"],
            text=True, capture_output=True, timeout=10, check=False,
        )
        match = re.search(r"HTTP/1\.[01] (\d{3})", result.stderr)
        if match:
            status = int(match.group(1))
            if status not in (200, 503):
                raise RuntimeError(f"{path}: unexpected HTTP {status}")
            if status == expected:
                if status == 200:
                    assert result.returncode == 0
                    assert json.loads(result.stdout) == {"service": "OpenGeoForge", "status": "Healthy"}
                print(f"{path}: HTTP {status}")
                return
        time.sleep(0.5)
    raise RuntimeError(f"{path}: did not reach HTTP {expected} before the deadline")


def main() -> None:
    if not os.environ.get("COMPOSE_PROJECT_NAME", "").startswith("opengeoforge-ci-"):
        raise SystemExit("A unique opengeoforge-ci-* project name is required.")

    compose = ["docker", "compose", "--file", "compose.yaml", "--file", "compose.ci.yaml"]
    await_health(compose, "/health/ready", 200)
    try:
        subprocess.run(compose + ["stop", "geoserver"], timeout=45, check=True)
        await_health(compose, "/health/ready", 503)
        await_health(compose, "/health/live", 200)
    finally:
        subprocess.run(
            compose + ["up", "--detach", "--wait", "--wait-timeout", "180", "geoserver"],
            timeout=210, check=True,
        )
    await_health(compose, "/health/ready", 200)
    print("GeoServer readiness: real outage, process liveness and recovery verified.")


if __name__ == "__main__":
    main()
