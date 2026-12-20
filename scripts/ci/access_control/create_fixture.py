#!/usr/bin/env python3
"""Create disposable CI-only RS256 access tokens; never print or publish credentials."""

import base64
import json
import os
from pathlib import Path
import subprocess
import time

ROOT = Path(__file__).resolve().parents[3]


def encoded(value: bytes) -> str:
    return base64.urlsafe_b64encode(value).rstrip(b"=").decode("ascii")


def main() -> None:
    if not os.environ.get("COMPOSE_PROJECT_NAME", "").startswith("opengeoforge-ci-"):
        raise SystemExit("A unique opengeoforge-ci-* project name is required.")
    target = ROOT / ".local/development/auth"
    target.mkdir(mode=0o700, parents=True, exist_ok=True)
    target.chmod(0o700)
    private = target / "signing.pem"
    # OpenSSL owns RSA generation/signing. No production signing implementation is added.
    subprocess.run(["openssl", "genpkey", "-algorithm", "RSA", "-pkeyopt", "rsa_keygen_bits:2048",
                    "-pkeyopt", "rsa_keygen_pubexp:65537", "-out", str(private)],
                   capture_output=True, check=True, timeout=30)
    private.chmod(0o600)
    modulus = subprocess.run(["openssl", "rsa", "-in", str(private), "-noout", "-modulus"],
                             capture_output=True, text=True, check=True, timeout=5).stdout.strip().split("=", 1)[1]
    public = {"keys": [{"kty": "RSA", "kid": "ci-ephemeral", "use": "sig", "alg": "RS256",
                        "n": encoded(bytes.fromhex(modulus)), "e": "AQAB"}]}
    keys = target / "public-jwks.json"
    keys.write_text(json.dumps(public) + "\n")
    keys.chmod(0o444)  # Only public material is mounted in the non-root Gateway.
    now = int(time.time())
    base = {"iss": "https://opengeoforge-ci.invalid", "aud": "opengeoforge-ci", "sub": "ci-user",
            "iat": now, "nbf": now - 60, "exp": now + 3600, "tenant_id": "ci-tenant",
            "scope": "ogf.layers.read ogf.features.read ogf.maps.read",
            "ogf_layer": ["reference-points", "reference-lines", "reference-polygons", "unpublished"]}
    operations = "ogf.layers.read ogf.features.read ogf.maps.read ogf.features.write"
    variants = {
        "console-platform": {"sub": "console-platform", "ogf_layer": [],
                             "scope": "ogf.admin.platform.read ogf.admin.platform.write ogf.admin.platform.delegate " + operations},
        "console-workspace": {"sub": "console-workspace", "ogf_layer": [],
                              "scope": "ogf.admin.workspace.read ogf.admin.workspace.write " + operations},
        "console-workspace-reader": {"sub": "console-workspace", "ogf_layer": [],
                                     "scope": "ogf.admin.workspace.read " + operations},
        "console-member": {"sub": "console-member", "ogf_layer": [], "scope": operations},
        "user": {}, "service": {"sub": "ci-service", "client_id": "ci-client"},
        "platform-admin": {"sub": "ci-platform-admin", "scope": "ogf.admin.platform.read", "ogf_layer": []},
        "platform-writer": {"sub": "ci-platform-writer", "scope": "ogf.admin.platform.write", "ogf_layer": []},
        "platform-delegate": {"sub": "ci-platform-delegate", "scope": "ogf.admin.platform.delegate", "ogf_layer": []},
        "workspace-admin": {"sub": "ci-workspace-admin", "scope": "ogf.admin.workspace.read",
                            "ogf_workspace_admin": ["workspace-a"], "ogf_layer": []},
        "wrong-audience": {"aud": "another-api"},
        "expired": {"iat": now - 7200, "nbf": now - 7200, "exp": now - 3600},
        "wrong-tenant": {"tenant_id": "another-tenant"},
        "no-layer": {"ogf_layer": ["reference-lines"]},
        "no-query-scope": {"scope": "ogf.layers.read"},
        "no-map-scope": {"scope": "ogf.layers.read ogf.features.read"},
        "limited": {"sub": "ci-rate-probe", "ogf_layer": ["reference-points"]},
    }
    header = encoded(json.dumps({"alg": "RS256", "typ": "at+jwt", "kid": "ci-ephemeral"}).encode())
    tokens = {}
    for name, changes in variants.items():
        payload = encoded(json.dumps(base | changes).encode())
        message = f"{header}.{payload}"
        signature = subprocess.run(["openssl", "dgst", "-sha256", "-sign", str(private)],
                                   input=message.encode(), capture_output=True, check=True, timeout=5).stdout
        tokens[name] = message + "." + encoded(signature)
    destination = target / "tokens.json"
    destination.touch(mode=0o600, exist_ok=True)
    destination.chmod(0o600)
    destination.write_text(json.dumps(tokens) + "\n")
    # The probes only need signed tokens; do not retain a private signing key.
    private.unlink()
    print("Created isolated ephemeral access fixtures; only the public JWKS is mounted.")


if __name__ == "__main__":
    main()
