"""Exercise real signed user/service claims against the actual private Gateway/PostGIS."""

import json
import math
import time
from concurrent.futures import ThreadPoolExecutor
from .http_probe import request


def verify_admin_context(compose: list[str]) -> dict[str, int]:
    path = "/api/v1/admin/context"
    default_context = {"canReadPlatform": False, "canWritePlatform": False, "canDelegatePlatform": False,
                       "workspaceIds": [], "workspaceNames": {}, "canWriteWorkspace": False, "platformGrantScopes": None}
    expected_contexts = {
        "platform-admin": default_context | {"canReadPlatform": True},
        "platform-writer": default_context | {"canWritePlatform": True},
        "platform-delegate": default_context | {"canDelegatePlatform": True, "platformGrantScopes": {
            "discover": False, "query": False, "render": False, "edit": False}},
    }
    evidence = {}
    for token, expected in expected_contexts.items():
        status, headers, body = request(compose, path, token)
        assert status == 200 and headers["cache-control"].strip() == "no-store"
        assert json.loads(body) == expected
        evidence[token] = status
    # A legacy workspace claim gives no administrative authority on a directory-backed deployment.
    for token, expected in ((None, 401), ("user", 403), ("workspace-admin", 403)):
        status, headers, body = request(compose, path, token)
        assert status == expected and headers["cache-control"].strip() == "no-store"
        assert headers["content-type"].strip().startswith("application/problem+json")
        problem = json.loads(body)
        assert problem["status"] == expected and problem.get("traceId") and not problem.get("detail")
        if expected == 401:
            assert headers["www-authenticate"].strip() == "Bearer"
        evidence[token or "missing"] = status
    return evidence


def verify(compose: list[str]) -> dict:
    paths = ["/api/v1/layers", "/api/v1/layers/reference-points",
             "/api/v1/features/reference-points?bbox=23.31,42.69,23.33,42.71",
             "/api/v1/features/reference-points/00000000-0000-4000-8000-000000000001",
             "/api/v1/identify/reference-points?bbox=23.31,42.69,23.33,42.71&longitude=23.3219&latitude=42.6977&radiusMeters=1"]
    evidence = {"userAndService": [], "negativeCases": []}
    for token in ("user", "service"):
        for path in paths:
            status, _, body = request(compose, path, token)
            assert status == 200 and json.loads(body)
        evidence["userAndService"].append(token)
    for token, expected in ((None, 401), ("wrong-audience", 401), ("expired", 401),
                            ("wrong-tenant", 403), ("no-layer", 403)):
        for path in paths[1:] if token == "no-layer" else paths if token is None else paths[:2]:
            status, headers, body = request(compose, path, token)
            assert status == expected and headers["cache-control"].strip() == "no-store"
            assert headers["content-type"].strip().startswith("application/problem+json")
            problem = json.loads(body)
            assert problem["status"] == expected and problem.get("traceId") and not problem.get("detail")
            if expected == 401:
                assert headers["www-authenticate"].strip() == "Bearer"
            for forbidden in ("IDX", "ci-tenant", "another-tenant", "opengeoforge-ci.invalid", "postgres"):
                assert forbidden not in body
        evidence["negativeCases"].append({"case": token or "missing", "status": expected})
    for path in paths[2:]:
        status, _, _ = request(compose, path, "no-query-scope")
        assert status == 403
    evidence["adminContext"] = verify_admin_context(compose)
    directory_statuses = {}
    for token, expected in (("platform-admin", 200), ("platform-writer", 403), ("platform-delegate", 403),
                            ("workspace-admin", 403), (None, 401)):
        status, headers, body = request(compose, "/api/v1/admin/workspaces", token)
        assert status == expected and headers["cache-control"].strip() == "no-store"
        if expected == 200:
            assert json.loads(body) == {"workspaces": [], "nextCursor": None}
        directory_statuses[token or "missing"] = status
    evidence["workspaceDirectory"] = directory_statuses
    # A token bucket permits an initial burst and replenishes during transport time.
    started = time.monotonic()
    with ThreadPoolExecutor(max_workers=8) as pool:
        statuses = list(pool.map(lambda _: request(compose, "/api/v1/layers/reference-points", "limited")[0], range(120)))
    assert statuses == [200] * 120, f"Unexpected statuses inside the caller allowance: {sorted(set(statuses))}"
    permitted = 120
    for _ in range(120):
        assert time.monotonic() - started < 30, "Rate probe exceeded its bounded test deadline."
        status, headers, body = request(compose, "/api/v1/layers/reference-points", "limited")
        if status == 429:
            break
        assert status == 200, f"Unexpected status while exhausting caller allowance: HTTP {status}."
        permitted += 1
    else:
        raise RuntimeError("Caller limiter did not reject within the bounded request allowance.")
    elapsed = time.monotonic() - started
    assert permitted <= 120 + math.ceil(2 * elapsed), "Caller exceeded initial burst plus its 120/min refill envelope."
    assert int(headers.get("retry-after", "0")) >= 1, "429 response lacks a positive Retry-After."
    assert json.loads(body)["type"] == "urn:opengeoforge:problem:request-budget-exceeded"
    evidence["rateLimit"] = {"initialBurst": 120, "refillPerMinute": 120, "permittedBeforeRejection": permitted,
                             "elapsedSeconds": round(elapsed, 3), "exhaustedStatus": status, "retryAfterPresent": True}
    print("Real JWT user/service, 401/403, tenant/layer/scope isolation and 429 contracts passed.")
    return evidence
