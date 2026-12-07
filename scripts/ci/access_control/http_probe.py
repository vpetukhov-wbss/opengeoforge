"""Private-network HTTP probe with bearer headers supplied through stdin, never argv."""

import json
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parents[3]


def request(compose: list[str], path: str, token: str | None = "user") -> tuple[int, dict, str]:
    header = ""
    if token is not None:
        tokens = json.loads((ROOT / ".local/development/auth/tokens.json").read_text())
        header = "Authorization: Bearer " + tokens[token] + "\n"
    result = subprocess.run(compose + ["exec", "-T", "geoserver", "curl", "--disable", "--silent", "--show-error",
                                      "--max-time", "8", "--include", "--http1.0", "--header", "@-",
                                      "--header", "Accept: application/geo+json, application/json",
                                      f"http://gateway:8080{path}"],
                            cwd=ROOT, input=header, text=True, capture_output=True, timeout=12, check=True)
    head, separator, body = result.stdout.partition("\n\n")
    if not separator:
        raise RuntimeError("Private HTTP response has no header/body boundary.")
    lines = head.splitlines()
    status = int(lines[0].split()[1])
    headers = {name.lower(): value for line in lines[1:] if ":" in line
               for name, value in [line.split(":", 1)]}
    return status, headers, body
