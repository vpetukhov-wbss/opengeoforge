import json
from pathlib import Path
import subprocess
import sys
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts/operations"))
import cache_status


class CacheStatusTests(unittest.TestCase):
    def test_redis_uses_only_numeric_memory_fields(self):
        actual = cache_status.redis_metrics("PONG\r\n# Memory\r\nused_memory:1024\r\nmaxmemory:2048\r\nsecret:hidden\r\n")
        self.assertEqual({"usedMemoryBytes": 1024, "maxMemoryBytes": 2048}, actual)

    def test_redis_rejects_missing_authentication_and_malformed_fields(self):
        for response in ("NOAUTH Authentication required", "PONG\nused_memory:1", "PONG\nused_memory:1\nmaxmemory:-1",
                         "PONG\nused_memory:1\nused_memory:2\nmaxmemory:4"):
            with self.subTest(response=response), self.assertRaises((ValueError, KeyError)):
                cache_status.redis_metrics(response)

    def test_actual_quota_byte_value_and_namespace(self):
        actual = cache_status.quota_metrics(
            b'<quota xmlns="urn:fixture"><enabled>true</enabled><globalQuota><bytes>67108864</bytes></globalQuota></quota>')
        self.assertEqual({"quotaEnabled": True, "globalQuotaBytes": 67108864}, actual)
        self.assertEqual({"quotaEnabled": False, "globalQuotaBytes": None},
                         cache_status.quota_metrics(b"<quota><enabled>false</enabled></quota>"))

    def test_disk_capacity_is_kibibytes_and_not_cache_quota_usage(self):
        actual = cache_status.filesystem_metrics("Filesystem 1024-blocks Used Available Capacity Mounted on\n"
                                                 "/dev/private 100 30 70 30% /opt/geowebcache\n")
        self.assertEqual({"filesystemSizeBytes": 102400, "filesystemAvailableBytes": 71680}, actual)

    def test_disabled_redis_memory_limit_is_degraded(self):
        with patch.object(cache_status, "private_exec", return_value="PONG\nused_memory:1024\nmaxmemory:0\n"):
            state, metrics = cache_status.probe_redis()
        self.assertEqual("degraded", state)
        self.assertEqual(0, metrics["maxMemoryBytes"])

    def test_failed_probe_has_null_metrics_and_no_diagnostics(self):
        for error in (RuntimeError("redis://hidden:secret@private"), subprocess.TimeoutExpired("private", 15),
                      subprocess.CalledProcessError(1, ["private"], stderr=b"secret")):
            with self.subTest(error=type(error).__name__):
                with patch.object(cache_status, "probe_redis", side_effect=error):
                    result = cache_status.observe(cache_status.probe_redis, cache_status.REDIS_METRICS)
                self.assertEqual("unavailable", result["status"])
                self.assertEqual({"usedMemoryBytes": None, "maxMemoryBytes": None}, result["metrics"])
                self.assertIsInstance(result["durationMs"], int)
                self.assertTrue(result["observedAt"].endswith("+00:00"))
                self.assertNotIn("secret", json.dumps(result))
                self.assertNotIn("private", json.dumps(result))

    def test_wait_for_healthy_returns_only_a_new_healthy_observation(self):
        failed = {"redis": {"status": "healthy"}, "geowebcache": {"status": "unavailable"}}
        recovered = {"redis": {"status": "healthy"}, "geowebcache": {"status": "healthy"}}
        with patch.object(cache_status, "snapshot", side_effect=[failed, recovered]) as read, \
                patch.object(cache_status.time, "monotonic", side_effect=[100, 101]), \
                patch.object(cache_status.time, "sleep") as pause:
            self.assertEqual(recovered, cache_status.wait_for_healthy(75))
        self.assertEqual(2, read.call_count)
        pause.assert_called_once_with(2)

    def test_wait_for_healthy_does_not_hide_unavailable_status_after_deadline(self):
        failed = {"redis": {"status": "healthy"}, "geowebcache": {"status": "unavailable"}}
        with patch.object(cache_status, "snapshot", return_value=failed), \
                patch.object(cache_status.time, "monotonic", side_effect=[100, 175]), \
                patch.object(cache_status.time, "sleep") as pause:
            self.assertEqual(failed, cache_status.wait_for_healthy(75))
        pause.assert_not_called()

    def test_geowebcache_failed_stage_is_safe_and_specific(self):
        with patch.object(cache_status, "GeoServerCatalog") as catalog:
            catalog.return_value.request.side_effect = [
                (200, b"<Capabilities><Contents><Layer/></Contents></Capabilities>"),
                RuntimeError("secret private upstream diagnostic"),
            ]
            result = cache_status.observe(cache_status.probe_geowebcache, cache_status.GWC_METRICS)
        self.assertEqual("unavailable", result["status"])
        self.assertEqual("disk-quota", result["failedStage"])
        self.assertTrue(all(value is None for value in result["metrics"].values()))
        self.assertNotIn("secret", json.dumps(result))

    def test_geowebcache_quota_off_is_degraded(self):
        with patch.object(cache_status, "GeoServerCatalog") as catalog, \
                patch.object(cache_status, "private_exec", return_value="Filesystem 1024-blocks Used Available Capacity Mounted on\n"
                                                                     "/dev/private 100 30 70 30% /opt/geowebcache\n"):
            catalog.return_value.request.side_effect = [
                (200, b"<Capabilities><Contents><Layer/></Contents></Capabilities>"),
                (200, b"<quota><enabled>false</enabled></quota>"),
            ]
            state, metrics = cache_status.probe_geowebcache()
        catalog.return_value.request.assert_any_call(
            "GET", "reference/gwc/service/wmts?SERVICE=WMTS&VERSION=1.0.0&REQUEST=GetCapabilities", allowed=(200,))
        self.assertEqual("degraded", state)
        self.assertFalse(metrics["quotaEnabled"])
        self.assertIsNone(metrics["globalQuotaBytes"])


if __name__ == "__main__":
    unittest.main()
