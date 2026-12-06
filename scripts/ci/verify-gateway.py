#!/usr/bin/env python3
"""Probe the real Gateway through private Compose DNS with a bounded startup wait."""

import json
import os
import subprocess
import time


def main() -> None:
    if not os.environ.get("COMPOSE_PROJECT_NAME", "").startswith("opengeoforge-ci-"):
        raise SystemExit("A unique opengeoforge-ci-* project name is required.")

    compose = ["docker", "compose", "--file", "compose.yaml", "--file", "compose.ci.yaml"]
    for path in ("/health/live", "/health/ready"):
        deadline = time.monotonic() + 60
        last_error = "Gateway did not respond before the deadline."
        while time.monotonic() < deadline:
            try:
                result = subprocess.run(
                    compose + ["exec", "-T", "redis", "busybox", "wget", "-q", "-T", "5", "-O", "-",
                               f"http://gateway:8080{path}"],
                    text=True, capture_output=True, timeout=10, check=False,
                )
            except subprocess.TimeoutExpired:
                last_error = "Private HTTP probe timed out."
            else:
                if result.returncode == 0:
                    actual = json.loads(result.stdout)
                    expected = {"service": "OpenGeoForge", "status": "Healthy"}
                    if actual != expected:
                        raise SystemExit(f"Unexpected public health contract at {path}: {actual!r}")
                    print(f"Private HTTP contract passed: {path}")
                    break
                last_error = result.stderr.strip() or f"HTTP probe exited with {result.returncode}"
            time.sleep(min(0.5, max(0, deadline - time.monotonic())))
        else:
            raise SystemExit(f"Private Gateway probe failed at {path}: {last_error}")


if __name__ == "__main__":
    main()
