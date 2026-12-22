#!/usr/bin/env python3
"""Verify the Gateway observes a real GeoServer outage and recovery."""

import json
import os
import re
from pathlib import Path
import subprocess
import sys
import time

from access_control.http_probe import request

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "operations"))
from cache_status import snapshot, wait_for_healthy  # noqa: E402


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


def assert_cache_status(redis: str, geowebcache: str) -> None:
    # Gateway and GeoServer liveness can recover before the embedded GWC catalog.
    # Require an actual healthy sample within a bounded startup window.
    result = wait_for_healthy(75) if redis == geowebcache == "healthy" else snapshot()
    print(json.dumps(result), flush=True)
    for service, expected in (("redis", redis), ("geowebcache", geowebcache)):
        entry = result[service]
        assert entry["status"] == expected, f"{service}: expected {expected}, got {entry['status']}"
        if expected == "unavailable":
            assert all(value is None for value in entry["metrics"].values())
    if redis == "healthy":
        assert result["redis"]["metrics"]["maxMemoryBytes"] == 128 * 1024 * 1024
        assert result["redis"]["metrics"]["usedMemoryBytes"] > 0
    if geowebcache == "healthy":
        assert result["geowebcache"]["metrics"]["globalQuotaBytes"] == 64 * 1024 * 1024
        assert result["geowebcache"]["metrics"]["filesystemAvailableBytes"] > 0


def main() -> None:
    if not os.environ.get("COMPOSE_PROJECT_NAME", "").startswith("opengeoforge-ci-"):
        raise SystemExit("A unique opengeoforge-ci-* project name is required.")

    compose = ["docker", "compose", "--file", "compose.yaml", "--file", "compose.ci.yaml"]
    await_health(compose, "/health/ready", 200)
    assert_cache_status("healthy", "healthy")
    try:
        subprocess.run(compose + ["stop", "geoserver"], timeout=45, check=True)
        await_health(compose, "/health/ready", 503)
        await_health(compose, "/health/live", 200)
        assert_cache_status("healthy", "unavailable")
    finally:
        subprocess.run(
            compose + ["up", "--detach", "--wait", "--wait-timeout", "180", "geoserver"],
            timeout=210, check=True,
        )
    await_health(compose, "/health/ready", 200)
    assert_cache_status("healthy", "healthy")
    print("GeoServer readiness: real outage, process liveness and recovery verified.")

    try:
        subprocess.run(compose + ["stop", "redis"], timeout=45, check=True)
        assert_cache_status("unavailable", "healthy")
        # Redis is auxiliary: Gateway/PostgreSQL/WMS must remain ready during its outage.
        status, _, body = request(compose, "/health/ready", token=None)
        assert status == 200 and json.loads(body) == {"service": "OpenGeoForge", "status": "Healthy"}
    finally:
        subprocess.run(
            compose + ["up", "--detach", "--wait", "--wait-timeout", "60", "redis"],
            timeout=90, check=True,
        )
    assert_cache_status("healthy", "healthy")
    print("Cache status: separate GeoWebCache and Redis availability, capacity and recovery verified.")


if __name__ == "__main__":
    main()
