"""Read cache service status from the private Compose stack, without changing it."""

from datetime import datetime, timezone
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import time
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts/geoserver"))
from catalog import GeoServerCatalog  # noqa: E402

REDIS_METRICS = {"usedMemoryBytes": None, "maxMemoryBytes": None}
GWC_METRICS = {"quotaEnabled": None, "globalQuotaBytes": None,
               "filesystemSizeBytes": None, "filesystemAvailableBytes": None}


def private_exec(service: str, *command: str) -> str:
    result = subprocess.run(
        ["docker", "compose", "--file", "compose.yaml", "exec", "-T", service, *command],
        cwd=ROOT, capture_output=True, timeout=15, check=True,
    )
    if len(result.stdout) > 65536:
        raise ValueError("Unexpected cache metrics response size.")
    return result.stdout.decode("utf-8")


def redis_metrics(response: str) -> dict:
    lines = response.splitlines()
    if not lines or lines[0] != "PONG":
        raise ValueError("Redis did not return an authenticated PONG.")
    fields = {}
    for line in lines[1:]:
        key, _, value = line.partition(":")
        if key in ("used_memory", "maxmemory"):
            if key in fields or not value.isascii() or not value.isdecimal():
                raise ValueError("Invalid Redis memory field.")
            fields[key] = int(value)
    return {"usedMemoryBytes": fields["used_memory"], "maxMemoryBytes": fields["maxmemory"]}


def probe_redis() -> tuple[str, dict]:
    response = private_exec("redis", "sh", "-ec", """
export REDISCLI_AUTH="$(cat /run/secrets/redis_password)"
redis-cli --no-auth-warning --raw PING
redis-cli --no-auth-warning --raw INFO memory
""")
    metrics = redis_metrics(response)
    status = "healthy" if metrics["maxMemoryBytes"] > 0 else "degraded"
    return status, metrics


def quota_metrics(payload: bytes) -> dict:
    root = ET.fromstring(payload)
    for node in root.iter():
        node.tag = node.tag.split("}")[-1]
    enabled = root.findtext("enabled")
    if enabled not in ("true", "false"):
        raise ValueError("Missing GWC quota state.")
    quota = root.findtext("globalQuota/bytes")
    if quota is not None and (not quota.isascii() or not quota.isdecimal()):
        raise ValueError("Invalid GWC global quota.")
    return {"quotaEnabled": enabled == "true", "globalQuotaBytes": int(quota) if quota is not None else None}


def filesystem_metrics(response: str) -> dict:
    lines = response.splitlines()
    if len(lines) != 2:
        raise ValueError("Unexpected filesystem response.")
    fields = lines[1].split()
    if len(fields) != 6 or not all(value.isascii() and value.isdecimal() for value in (fields[1], fields[3])):
        raise ValueError("Invalid filesystem capacity.")
    size, available = int(fields[1]) * 1024, int(fields[3]) * 1024
    if size <= 0 or available > size:
        raise ValueError("Invalid filesystem capacity.")
    return {"filesystemSizeBytes": size, "filesystemAvailableBytes": available}


def probe_geowebcache() -> tuple[str, dict]:
    catalog = GeoServerCatalog()
    _, capabilities = catalog.request(
        "GET", "gwc/service/wmts?SERVICE=WMTS&VERSION=1.0.0&REQUEST=GetCapabilities",
        authenticated=False, allowed=(200,),
    )
    root = ET.fromstring(capabilities)
    if root.tag.split("}")[-1] != "Capabilities" or root.find(".//{*}Contents/{*}Layer") is None:
        raise ValueError("No WMTS tile layers were advertised.")
    _, quota = catalog.request("GET", "gwc/rest/diskquota.xml", allowed=(200,))
    metrics = quota_metrics(quota)
    metrics.update(filesystem_metrics(private_exec("geoserver", "df", "-Pk", "/opt/geowebcache")))
    healthy = metrics["quotaEnabled"] and (metrics["globalQuotaBytes"] or 0) > 0 and metrics["filesystemAvailableBytes"] > 0
    return ("healthy" if healthy else "degraded"), metrics


def observe(probe, empty_metrics: dict) -> dict:
    started = time.monotonic()
    try:
        status, metrics = probe()
    except (OSError, subprocess.SubprocessError, ValueError, KeyError, RuntimeError, ET.ParseError):
        # Never pass backend exceptions, commands, stderr, addresses or response bodies to the caller.
        status, metrics = "unavailable", dict(empty_metrics)
    return {
        "status": status,
        "observedAt": datetime.now(timezone.utc).isoformat(timespec="seconds"),
        "durationMs": round((time.monotonic() - started) * 1000),
        "metrics": metrics,
    }


def snapshot() -> dict:
    return {"redis": observe(probe_redis, REDIS_METRICS),
            "geowebcache": observe(probe_geowebcache, GWC_METRICS)}


def main() -> int:
    # The staging wrapper also verifies checkout ownership of the running services.
    project = os.environ.get("COMPOSE_PROJECT_NAME", "")
    marker = ROOT / ".local/staging/project"
    if not re.fullmatch(r"opengeoforge-staging(-[a-z0-9]+)*", project) or not marker.is_file() \
            or marker.is_symlink() or marker.read_text().strip() != project:
        raise SystemExit("Run the cache status command from a dedicated staging checkout.")
    result = snapshot()
    print(json.dumps(result, indent=2))
    return 0 if all(service["status"] == "healthy" for service in result.values()) else 1


if __name__ == "__main__":
    sys.exit(main())
