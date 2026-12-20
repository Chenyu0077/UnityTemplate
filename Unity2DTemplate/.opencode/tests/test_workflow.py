"""Behavioral regressions; use temporary projects and loopback fixtures, never the live Editor."""

import json
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
import struct
import sys
import tempfile
import threading
import unittest
from unittest.mock import Mock, patch
import zlib

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "scripts"))

from workflow_lib import checks
from workflow_lib.core import (Context, Run, WorkflowError, aggregate, approve, consume_approval,
                               make_plan, redact, render_report, validate_plan, write_json)
from workflow_lib.pipeline import (decode_response, test_listing as select_tests,
                                   validate_test_result)
from workflow_lib.screenshots import png_summary
from workflow_lib.transport import PipelineTransport
from workflow_lib.unity import Unity


def encode_png(width, height, rows, color_type=2):
    """Encode minimal 8-bit PNG rows (list of raw scanline bytes without the filter byte)."""
    def chunk(kind, body):
        return (struct.pack(">I", len(body)) + kind + body
                + struct.pack(">I", zlib.crc32(kind + body) & 0xFFFFFFFF))

    raw = b"".join(b"\x00" + row for row in rows)
    return (b"\x89PNG\r\n\x1a\n"
            + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, color_type, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(raw)) + chunk(b"IEND", b""))


class ProjectCase(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.addCleanup(self.temporary.cleanup)
        self.root = (Path(self.temporary.name) / "Unity2DTemplate").resolve()
        for folder in ("Assets", "Packages", "ProjectSettings", ".opencode"):
            (self.root / folder).mkdir(parents=True, exist_ok=True)
        write_json(self.root / ".opencode/workflow.json", {"solution": "Unity2DTemplate.sln", "tests": {}})
        self.context = Context(self.root)
        self.run = Run(self.context, "regression-fixture")

    def descriptor(self, port=1, **overrides):
        value = {"projectPath": str(self.root), "port": port, "evalToken": "fixture-private-token"}
        value.update(overrides)
        write_json(self.root / "Library/Pipeline/.unity-pipeline-port", value)


class TransportTests(ProjectCase):
    def setUp(self):
        super().setUp()
        self.requests = []
        owner = self

        class Handler(BaseHTTPRequestHandler):
            def log_message(self, *args):
                pass

            def do_GET(self):
                owner.requests.append({"path": self.path, "authorization": self.headers.get("Authorization")})
                if getattr(owner, "redirect", False):
                    self.send_response(302)
                    self.send_header("Location", "http://127.0.0.1:1/untrusted")
                    self.end_headers()
                    return
                if getattr(owner, "unauthorized", False):
                    self.send_response(401)
                    self.end_headers()
                    return
                value = {"projectPath": str(getattr(owner, "server_project", owner.root)),
                         "status": getattr(owner, "state", "ready"), "compiling": False,
                         "domainReloadInProgress": False, "evalToken": "fixture-private-token"}
                self.send_json(value)

            def do_POST(self):
                body = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
                owner.requests.append(body)
                if getattr(owner, "bad_request", False):
                    error = {"success": False, "command": body["command"], "result": None,
                             "error": "Parameter Validation Failed",
                             "errorDetails": "No camera found to capture."}
                    self.send_json(error, status=400)
                    return
                self.send_json({"success": True, "command": body["command"], "result": body["parameters"]})

            def send_json(self, value, status=200):
                data = json.dumps(value).encode()
                self.send_response(status)
                self.send_header("Content-Type", "application/json")
                self.send_header("Content-Length", str(len(data)))
                self.end_headers()
                self.wfile.write(data)

        self.server = ThreadingHTTPServer(("127.0.0.1", 0), Handler)
        self.thread = threading.Thread(target=self.server.serve_forever, daemon=True)
        self.thread.start()
        self.addCleanup(self.stop_server)
        self.descriptor(port=self.server.server_port)
        self.transport = PipelineTransport(self.run)

    def stop_server(self):
        self.server.shutdown()
        self.server.server_close()
        self.thread.join()

    def test_status_authenticates_and_evidence_redacts_credentials(self):
        self.assertEqual(self.transport.status()["status"], "ready")
        self.assertEqual(self.requests[0]["authorization"], "Bearer fixture-private-token")
        self.assertNotIn("fixture-private-token", (self.run.path / "report.json").read_text())

    def test_descriptor_for_another_project_is_rejected_before_network(self):
        self.descriptor(port=self.server.server_port, projectPath=str(self.root.parent))
        with self.assertRaisesRegex(WorkflowError, "different project"):
            self.transport.status()
        self.assertEqual(self.requests, [])

    def test_live_server_project_must_match_descriptor(self):
        self.server_project = self.root.parent
        with self.assertRaisesRegex(WorkflowError, "does not match"):
            self.transport.status()

    def test_invalid_port_is_rejected_before_network(self):
        self.descriptor(port=True)
        with self.assertRaisesRegex(WorkflowError, "Invalid Pipeline port"):
            self.transport.status()
        self.assertEqual(self.requests, [])

    def test_busy_editor_allows_observation_but_blocks_start(self):
        self.state = "playing"
        with self.assertRaisesRegex(WorkflowError, "not ready"):
            self.transport.status()
        self.assertEqual(self.transport.status(require_ready=False)["status"], "playing")

    def test_redirect_is_not_followed(self):
        self.redirect = True
        with self.assertRaisesRegex(WorkflowError, "redirects are refused"):
            self.transport.status()
        self.assertEqual(len(self.requests), 1)

    def test_unauthorized_is_blocked_and_not_replayed(self):
        self.unauthorized = True
        with self.assertRaises(WorkflowError) as result:
            self.transport.status()
        self.assertEqual(result.exception.status, "blocked")
        self.assertEqual(len(self.requests), 1)

    def test_command_error_detail_reaches_the_caller(self):
        self.bad_request = True
        unity = Unity(self.run)
        unity.capabilities = {"capture_game_view"}
        with self.assertRaisesRegex(WorkflowError, "No camera found to capture"):
            unity.call("capture_game_view", {"camera": "Stage Camera"})

    def test_nested_parameters_remain_typed_json(self):
        unity = Unity(self.run)
        unity.capabilities = {"get_component_properties"}
        parameters = {"target": {"path": "Assets/A.prefab"}, "values": [0, False, "中文"]}
        result = unity.call("get_component_properties", parameters)
        self.assertEqual(result, parameters)
        self.assertEqual(self.requests[0]["parameters"], parameters)

    def test_mutation_timeout_has_unknown_outcome_and_no_retry(self):
        self.transport.opener = Mock()
        self.transport.opener.open.side_effect = TimeoutError()
        with self.assertRaisesRegex(WorkflowError, "outcome is unknown"):
            self.transport.request("/api/exec", {"command": "build"}, mutating=True)
        self.assertEqual(self.transport.opener.open.call_count, 1)

    def test_runtime_descriptor_requires_explicit_matching_directory(self):
        runtime = self.root / "Builds/Player"
        runtime.mkdir(parents=True)
        write_json(runtime / ".unity-pipeline-runtime-port", {"port": self.server.server_port,
                   "evalToken": "fixture-private-token", "workingDirectory": str(self.root)})
        with self.assertRaisesRegex(WorkflowError, "different project/Player"):
            PipelineTransport(self.run, runtime).descriptor()


class EvidenceTests(ProjectCase):
    def test_context_uses_project_configuration_and_nearest_git_root(self):
        (self.root.parent / ".git").mkdir()
        context = Context(self.root)
        self.assertEqual(context.repo, self.root.parent)
        self.assertEqual(context.solution, self.root / "Unity2DTemplate.sln")

    def test_solution_cannot_escape_project(self):
        write_json(self.root / ".opencode/workflow.json", {"solution": "../elsewhere.sln"})
        with self.assertRaisesRegex(WorkflowError, "escapes"):
            Context(self.root)

    def test_approval_is_single_attempt_even_when_approved_twice(self):
        with patch("workflow_lib.core.workspace_fingerprint", return_value="stable"):
            plan = make_plan(self.run, "unity", "delete_asset", {"path": "Assets/A.asset"}, high_risk=True)
            first = approve(self.run, plan["plan"], "fixture", "test confirmation", True)
            second = approve(self.run, plan["plan"], "fixture", "test confirmation", True)
            saved = json.loads(Path(plan["plan"]).read_text())
            consume_approval(self.run, saved, first["approval"])
            with self.assertRaisesRegex(WorkflowError, "already consumed"):
                consume_approval(self.run, saved, second["approval"])

    def test_input_change_invalidates_preview(self):
        source = self.root / "Assets/input.txt"
        source.write_text("before")
        with patch("workflow_lib.core.workspace_fingerprint", return_value="stable"):
            result = make_plan(self.run, "unity", "build", {}, inputs=[source])
            source.write_text("after")
            with self.assertRaisesRegex(WorkflowError, "Input changed"):
                validate_plan(self.context, json.loads(Path(result["plan"]).read_text()))

    def test_interrupted_report_cannot_claim_pass(self):
        self.run.data["steps"] = [{"status": "passed", "name": "one", "required": True}]
        self.run.save()
        self.assertEqual(render_report(self.run.path), "blocked")
        self.assertEqual(aggregate([{"status": "skipped", "required": True}]), "blocked")

    def test_redacts_nested_json_strings(self):
        text = json.dumps({"result": json.dumps({"authorization": "Bearer fixture-private-token"})})
        self.assertNotIn("fixture-private-token", json.dumps(redact(text)))

    def test_large_base64_payloads_stay_out_of_the_evidence_text(self):
        text = json.dumps({"result": {"base64": "A" * 5000, "width": 1280}})
        redacted = redact(text)
        self.assertIn("[base64 5000 chars]", redacted)
        self.assertIn('"width": 1280', redacted)

    def test_solution_inputs_accepts_unity_utf16_declared_utf8_csproj(self):
        cs = self.root / "Assets/Sample.cs"
        cs.write_text("class Sample {}\n", encoding="utf-8")
        self.context.solution.write_text(
            'Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "GameLogic", "GameLogic.csproj", "{0}"\n',
            encoding="utf-8")
        (self.root / "GameLogic.csproj").write_bytes(
            b'\xef\xbb\xbf<?xml version="1.0" encoding="utf-16"?>\r\n'
            b'<Project><ItemGroup><Compile Include="Assets\\Sample.cs" /></ItemGroup></Project>\r\n')
        self.assertEqual(checks.solution_inputs(self.context), {"projects": 1, "sources": 1})

    def test_solution_inputs_supports_slnx_fallback(self):
        cs = self.root / "Assets/Sample.cs"
        cs.write_text("class Sample {}\n", encoding="utf-8")
        (self.root / "Unity2DTemplate.slnx").write_text(
            '<Solution>\n  <Project Path="GameLogic.csproj" />\n</Solution>\n', encoding="utf-8")
        (self.root / "GameLogic.csproj").write_text(
            '<Project><ItemGroup><Compile Include="Assets\\Sample.cs" /></ItemGroup></Project>\n',
            encoding="utf-8")
        context = Context(self.root)
        self.assertEqual(context.solution.name, "Unity2DTemplate.slnx")
        self.assertEqual(checks.solution_inputs(context), {"projects": 1, "sources": 1})


class ScreenshotTests(ProjectCase):
    def write(self, rows, width=2, height=2, name="shot.png"):
        target = self.root / name
        target.write_bytes(encode_png(width, height, rows))
        return target

    def test_png_summary_counts_colors_and_flags_flat_captures(self):
        colorful = self.write([b"\xff\x00\x00" * 2, b"\x00\x00\xff\x00\xff\x00"], name="colorful.png")
        self.assertEqual(png_summary(colorful)["colors"], 3)
        self.assertFalse(png_summary(colorful)["uniform"])
        flat = self.write([b"\x14\x17\x1f" * 2] * 2, name="flat.png")
        self.assertTrue(png_summary(flat)["uniform"])

    def test_screenshot_reads_png_even_while_playing(self):
        target = self.write([b"\xff\x00\x00\x00\xff\x00", b"\x00\x00\xff\xff\xff\xff"])
        data = target.read_bytes()
        unity = Unity(self.run)
        unity.ready = Mock(return_value={"playMode": "playing"})
        unity.discover = Mock()

        def capture(command, parameters, timeout=60):
            target.write_bytes(data)  # the real Editor writes the requested path
            return {"success": True, "path": str(target)}

        unity.call = Mock(side_effect=capture)
        result = unity.screenshot(output=target)
        unity.ready.assert_called_with(require_ready=False)
        unity.discover.assert_called_with(require_ready=False)
        self.assertEqual(result["path"], str(target))
        self.assertEqual(result["colors"], 4)

    def test_screenshot_rejects_flat_capture_and_bad_parameters(self):
        target = self.write([b"\x00\x00\x00" * 2] * 2)
        data = target.read_bytes()
        unity = Unity(self.run)
        unity.ready, unity.discover = Mock(), Mock()
        unity.call = Mock(side_effect=lambda *args, **kwargs: (
            target.write_bytes(data), {"success": True, "path": str(target)})[1])
        with self.assertRaisesRegex(WorkflowError, "flat color"):
            unity.screenshot(output=target)
        self.assertTrue(unity.screenshot(output=target, allow_uniform=True)["uniform"])
        unity.transport.request = Mock()
        with self.assertRaisesRegex(WorkflowError, "Unknown screenshot view"):
            unity.screenshot(view="panorama")
        with self.assertRaisesRegex(WorkflowError, ">= 0"):
            unity.screenshot(width=-1)
        unity.transport.request.assert_not_called()

    def test_screenshot_requires_the_reported_path(self):
        unity = Unity(self.run)
        unity.ready, unity.discover = Mock(), Mock()
        unity.call = Mock(return_value={"success": True, "path": str(self.root / "elsewhere.png")})
        with self.assertRaisesRegex(WorkflowError, "requested output path"):
            unity.screenshot()

    def test_game_capture_uses_the_composed_command_when_available(self):
        target = self.write([b"\xff\x00\x00\x00\xff\x00", b"\x00\x00\xff\xff\xff\xff"])
        data = target.read_bytes()
        unity = Unity(self.run)
        unity.ready = Mock()
        unity.capabilities = {"capture_game_screen"}
        calls = []

        def capture(command, parameters, timeout=60):
            calls.append(command)
            target.write_bytes(data)
            return {"success": True, "path": str(target)}

        unity.call = Mock(side_effect=capture)
        result = unity.screenshot(output=target)
        self.assertEqual(calls, ["capture_game_screen"])
        self.assertEqual(result["camera"], "composed")

    def test_scenario_request_and_status_use_the_run_folder(self):
        unity = Unity(self.run)
        unity.begin_scenario({"seed": 7, "panel": "Template"}, "nonce-1")
        folder = self.run.path.parent
        request = json.loads((folder / "screenshot-scenario.json").read_text(encoding="utf-8"))
        self.assertEqual(request["panel"], "Template")
        self.assertEqual(request["nonce"], "nonce-1")
        # Contract shared with ValidationScenarioDriver.ScenarioRequest; renames must update both sides.
        self.assertEqual(set(request), {"schemaVersion", "nonce", "seed", "panel"})

        write_json(folder / "screenshot-scenario-status.json", {"nonce": "other", "state": "ready"})
        self.assertIsNone(unity.scenario_status("nonce-1"))

        write_json(folder / "screenshot-scenario-status.json", {"nonce": "nonce-1", "state": "ready", "seed": 7})
        self.assertEqual(unity.wait_scenario("nonce-1", timeout=2)["seed"], 7)

        unity.end_scenario()
        self.assertFalse((folder / "screenshot-scenario.json").exists())

    def test_failed_scenario_is_reported_not_polled_out(self):
        unity = Unity(self.run)
        unity.begin_scenario({"seed": 7}, "nonce-2")
        write_json(self.run.path.parent / "screenshot-scenario-status.json",
                   {"nonce": "nonce-2", "state": "failed", "error": "world timeout"})
        with self.assertRaisesRegex(WorkflowError, "world timeout"):
            unity.wait_scenario("nonce-2", timeout=2)

    def test_play_tolerates_the_domain_reload_and_stops_once(self):
        unity = Unity(self.run)
        unity.capabilities = {"editor_play", "editor_stop"}
        unity.ready = Mock(side_effect=[
            {"playMode": "stopped"},
            {"status": "ready", "playMode": "stopped", "compiling": False},
            WorkflowError("reload", "blocked"),
            {"status": "playing", "playMode": "playing"},
            {"playMode": "playing"},
            {"playMode": "playing"},
            WorkflowError("reload", "blocked"),
            {"playMode": "stopped"}])
        unity.call = Mock(return_value={})
        self.assertTrue(unity.play(timeout=5))
        unity.stop(timeout=5)
        self.assertEqual([call.args[0] for call in unity.call.call_args_list], ["editor_play", "editor_stop"])

    def test_play_explains_compilation_errors(self):
        unity = Unity(self.run)
        unity.call = Mock(return_value={"logs": [{"message": "Assets/A.cs(1,2): error CS1002: ; expected"}]})
        with self.assertRaisesRegex(WorkflowError, "compilation errors"):
            unity.explain_play_failure("playing")
        unity.call = Mock(return_value={"logs": [{"message": "ordinary log"}]})
        self.assertIsNone(unity.explain_play_failure("playing"))


class ResultTests(unittest.TestCase):
    def listing(self):
        return {"Tests": [{"FullName": "Camera.Math.Test", "Mode": "EditMode", "Assembly": "GameScripts.Camera.Tests"},
                          {"FullName": "Camera.Hidden", "Mode": "EditMode", "Assembly": "GameScripts.Camera.Tests", "Explicit": True}]}

    def completed(self):
        return {"status": "completed", "summary": {"total": 1, "passed": 1, "failed": 0, "skipped": 0, "inconclusive": 0},
                "results": [{"FullName": "Camera.Math.Test", "Status": "Passed"}]}

    def test_discovery_excludes_explicit_and_wrong_modes(self):
        self.assertEqual(select_tests(self.listing(), "editor", "GameScripts.Camera.Tests", "assembly"), {"Camera.Math.Test"})
        with self.assertRaisesRegex(WorkflowError, "No runnable"):
            select_tests(self.listing(), "playmode", "GameScripts.Camera.Tests", "assembly")

    def test_empty_test_selection_is_blocked(self):
        with self.assertRaisesRegex(WorkflowError, "No runnable"):
            select_tests({"tests": []}, "editor", "GameScripts.", "assembly")

    def test_pascal_case_individual_results_are_supported(self):
        self.assertEqual(validate_test_result(self.completed(), {"Camera.Math.Test"})["passed"], 1)

    def test_retained_result_for_different_tests_is_rejected(self):
        with self.assertRaisesRegex(WorkflowError, "identities/count differ"):
            validate_test_result(self.completed(), {"Camera.Other.Test"})

    def test_zero_or_all_skipped_cannot_pass(self):
        value = self.completed()
        value["summary"].update(total=0, passed=0)
        with self.assertRaises(WorkflowError):
            validate_test_result(value, set())
        value["summary"].update(total=1, skipped=1)
        with self.assertRaises(WorkflowError):
            validate_test_result(value, {"Camera.Math.Test"})

    def test_mismatched_summary_is_rejected(self):
        value = self.completed()
        value["results"][0]["Status"] = "Failed"
        with self.assertRaisesRegex(WorkflowError, "disagree"):
            validate_test_result(value, {"Camera.Math.Test"})

    def test_nested_pipeline_envelopes_and_business_failure(self):
        value = {"success": True, "command": "run_tests", "result": {"success": True, "command": "run_tests",
                 "result": "running", "Summary": {}, "Results": [], "StatusPath": "fixture"}}
        self.assertEqual(decode_response(json.dumps(value))["result"], "running")
        with self.assertRaisesRegex(WorkflowError, "business failure"):
            decode_response('{"success":true,"command":"build","result":{"success":false}}')

    def test_read_only_poll_survives_more_than_five_reload_observations(self):
        unity = Unity(Mock())
        unity.ready = Mock(side_effect=[WorkflowError("reload", "blocked")] * 6 + [{"status": "ready"}])
        unity.call = Mock(return_value={"status": "completed"})
        with patch("workflow_lib.unity.time.sleep"):
            self.assertEqual(unity.poll("test_status", {"completed"}, timeout=2)["status"], "completed")
        self.assertEqual(unity.ready.call_count, 7)
        unity.call.assert_called_once()

    def test_mutation_cannot_be_sent_through_query(self):
        unity = Unity(Mock())
        unity.transport.request = Mock()
        with self.assertRaisesRegex(WorkflowError, "Not an audited read-only"):
            unity.query("delete_asset", {"path": "Assets/A.asset"})
        unity.transport.request.assert_not_called()

    def test_unacknowledged_test_start_is_not_replayed(self):
        unity = Unity(Mock())
        unity.ready = Mock()
        unity.call = Mock(side_effect=[self.listing(), {"status": "no_tests"}, {"result": "ambiguous"}])
        unity.poll = Mock()
        with self.assertRaisesRegex(WorkflowError, "not acknowledged"):
            unity.tests("editor", "GameScripts.Camera.Tests", "assembly", 30)
        self.assertEqual(sum(c.args[0] == "run_tests" for c in unity.call.call_args_list), 1)
        unity.poll.assert_not_called()


if __name__ == "__main__":
    unittest.main()
