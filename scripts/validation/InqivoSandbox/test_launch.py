import contextlib
import io
import os
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import Mock, patch

import launch


# Format-only synthetic values; never sent to a provider.
STRIPE = ("sk_" + "test_" + "A" * 20, "wh" + "sec_" + "B" * 20,
          "pk_" + "test_" + "C" * 20)
PASSWORD = "synthetic-local-only" * 2


class LauncherTests(unittest.TestCase):
    def test_reject_non_test_billing_credentials(self):
        for index, bad in ((0, "sk_" + "live_" + "A" * 20),
                           (0, "rk_" + "test_" + "A" * 20),
                           (1, "missing"), (2, "pk_" + "live_" + "B" * 20),
                           (0, STRIPE[0] + "\n")):
            with self.subTest(index=index):
                credentials = list(STRIPE)
                credentials[index] = bad
                with self.assertRaises(launch.SetupError) as error:
                    launch.test_credentials(*credentials)
                self.assertNotIn(bad, str(error.exception))
        launch.test_credentials(*STRIPE)

    def test_staging_api_is_loopback_only_and_never_inherits_settings(self):
        inherited = {
            "PATH": "local-sdk", "Ecosystem__Commerce__Provider": "Test",
            "ECOSYSTEM__COMMERCE__STRIPESECRETKEY": "unwanted-secret",
            "ConnectionStrings__Default": "unwanted-db",
            "ASPNETCORE_ENVIRONMENT": "Production",
            "ASPNETCORE_URLS": "http://0.0.0.0:80",
            "DOTNET_ENVIRONMENT": "Production",
            "Ecosystem__Email__SmtpPassword": "unwanted-mail",
            "Ecosystem__LicenceSigning__KeyVaultKeyId": "unwanted-vault",
            "HTTP_PROXY": "unwanted-proxy", "UMBFY__Portal__ApiBaseUrl": "unwanted-api",
        }
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            env = launch.child_environment("Api", inherited, root, stripe=STRIPE, admin_password=PASSWORD)
            self.assertEqual(env["PATH"], inherited["PATH"])
            self.assertEqual(env["DOTNET_ENVIRONMENT"], "Staging")
            self.assertEqual(env["ASPNETCORE_ENVIRONMENT"], "Staging")
            self.assertEqual(env["ASPNETCORE_URLS"], launch.API_HTTP + ";" + launch.API_HTTPS)
            self.assertEqual(env["ConnectionStrings__Default"], "Data Source=Data/inqivo-sandbox.db")
            self.assertEqual(env["Ecosystem__Database__Provider"], "Sqlite")
            self.assertEqual(env["Ecosystem__Commerce__Provider"], "Stripe")
            self.assertEqual(env["Ecosystem__Commerce__StripeSecretKey"], STRIPE[0])
            self.assertEqual(env["Ecosystem__Commerce__StripeWebhookSecret"], STRIPE[1])
            self.assertEqual(env["Ecosystem__Email__Provider"], "Development")
            self.assertEqual(env["TEMP"], str(root / "temp"))
            self.assertEqual(env["Ecosystem__Commerce__EnableDemoCatalogSeed"], "false")
            self.assertEqual(env["Ecosystem__Admin__EnableDemoOperatorSeed"], "false")
            self.assertEqual(env["Ecosystem__Portal__EnableDemoSeed"], "false")
            self.assertEqual(env["Ecosystem__Releases__EnableDemoReleaseSeed"], "false")
            self.assertEqual(env["Ecosystem__Admin__BootstrapOperatorPassword"], PASSWORD)
            self.assertGreaterEqual(len(env["Ecosystem__Portal__JwtSigningKey"]), 32)
            self.assertNotEqual(env["Ecosystem__Admin__JwtSigningKey"], env["Ecosystem__Portal__JwtSigningKey"])
            for key in ("ECOSYSTEM__COMMERCE__STRIPESECRETKEY", "Ecosystem__Email__SmtpPassword",
                        "Ecosystem__LicenceSigning__KeyVaultKeyId", "HTTP_PROXY",
                        "UMBFY__Portal__ApiBaseUrl"):
                self.assertNotIn(key, env)
            self.assertFalse(any("unwanted" in value for value in env.values()))

    def test_ui_does_not_get_api_secrets_or_db_configuration(self):
        for role, origin in (("Portal", launch.PORTAL), ("Admin", launch.ADMIN)):
            with self.subTest(role=role):
                env = launch.child_environment(
                    role, {"Ecosystem__Commerce__StripeSecretKey": STRIPE[0]}, Path("private")
                )
                self.assertEqual(env["ASPNETCORE_URLS"], origin)
                self.assertEqual(env[f"UMBFY__{role}__ApiBaseUrl"], launch.API_HTTPS + "/")
                self.assertTrue(all(not key.startswith(("Ecosystem__", "ConnectionStrings__")) for key in env))
                self.assertNotIn(STRIPE[0], env.values())

    def test_missing_checkout_fails_before_any_child(self):
        with tempfile.TemporaryDirectory() as temp, patch.object(launch.subprocess, "run") as run:
            with self.assertRaisesRegex(launch.SetupError, "full checkout"):
                launch.preflight(Path(temp))
            run.assert_not_called()

    def test_fresh_output_drops_copied_configuration(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            original = root / "source"
            original.mkdir()
            source_config = original / "appsettings.Staging.json"
            source_config.write_text("source unchanged", encoding="utf-8")

            def fake_build(args, **kwargs):
                target = Path(args[args.index("-o") + 1])
                self.assertNotIn("Ecosystem__Commerce__StripeSecretKey", kwargs["env"])
                for name in ("appsettings.json", "appsettings.Staging.json", "appsettings.Production.json"):
                    (target / name).write_text("copied config", encoding="utf-8")
                return subprocess.CompletedProcess(args, 0)

            with patch.dict(os.environ, {"Ecosystem__Commerce__StripeSecretKey": STRIPE[0]}), \
                 patch.object(launch.subprocess, "run", side_effect=fake_build):
                output = launch.publish_local("dotnet", original, root, "Api")
            self.assertEqual(list(output.glob("appsettings*.json")), [output / "appsettings.json"])
            self.assertEqual((output / "appsettings.json").read_text(), "{}\n")
            self.assertEqual(source_config.read_text(), "source unchanged")
            self.assertTrue((output / "Data").is_dir())

    def test_no_cli_secret_argument_and_no_echoed_failure(self):
        error_output = io.StringIO()
        with patch.object(launch.sys, "argv", ["launch.py"]), \
             patch.object(launch, "preflight", side_effect=OSError(STRIPE[0])), \
             contextlib.redirect_stderr(error_output):
            self.assertEqual(launch.main(), 1)
        self.assertNotIn(STRIPE[0], error_output.getvalue())

    def test_partial_startup_stops_only_started_children(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            proc = Mock()
            proc.poll.return_value = None
            with patch.object(launch, "create_run_root", return_value=root), \
                 patch.object(launch, "publish_local", side_effect=lambda d, r, t, role: root / role), \
                 patch.object(launch, "prompt_secrets", return_value=(STRIPE, PASSWORD)), \
                 patch.object(launch, "check_ports"), \
                 patch.object(launch.subprocess, "Popen", return_value=proc) as start, \
                 patch.object(launch, "wait_ready", side_effect=launch.SetupError("not ready")), \
                 contextlib.redirect_stdout(io.StringIO()):
                with self.assertRaisesRegex(launch.SetupError, "not ready"):
                    launch.run("dotnet", root)
            start.assert_called_once()
            proc.terminate.assert_called_once()
            proc.wait.assert_called_once_with(timeout=10)
            self.assertTrue(root.exists())

    def test_preflight_only_never_runs_services(self):
        with patch.object(launch.sys, "argv", ["launch.py"]), \
             patch.object(launch, "preflight", return_value="dotnet"), \
             patch.object(launch, "run") as run, contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(launch.main(), 0)
            run.assert_not_called()


if __name__ == "__main__":
    unittest.main()
