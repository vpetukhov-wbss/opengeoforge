#!/usr/bin/env python3
"""Create development-only credentials without printing or replacing them."""

import os
from pathlib import Path
import re
import secrets
import stat


def main() -> None:
    root = Path(__file__).resolve().parents[2]
    directory = root / ".local" / "development" / "secrets"
    directory.mkdir(parents=True, exist_ok=True, mode=0o700)
    directory.chmod(0o700)

    for name in (
        "postgres_password", "geoserver_password", "redis_password",
        "migration_password", "app_writer_password", "render_reader_password",
        "query_reader_password", "workspace_directory_password", "audit_api_password",
    ):
        path = directory / name
        try:
            descriptor = os.open(path, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
        except FileExistsError:
            if path.is_symlink() or not stat.S_ISREG(path.stat().st_mode):
                raise SystemExit(f"Refusing a non-regular secret file: {path.name}")
            if not re.fullmatch(r"[0-9a-f]{64}\n?", path.read_text()):
                raise SystemExit(f"Invalid existing secret: {path.name}; no files were replaced.")
            path.chmod(0o600)
        else:
            with os.fdopen(descriptor, "w") as target:
                target.write(secrets.token_hex(32) + "\n")

    print("Development secret files are ready; existing credentials were preserved.")


if __name__ == "__main__":
    main()
