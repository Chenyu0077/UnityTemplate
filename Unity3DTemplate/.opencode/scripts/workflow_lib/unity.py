"""Unity command facade: audited command policies plus Pipeline operations.

Response contracts live in `pipeline.py`, capture in `screenshots.py`, play-mode
transitions in `playmode.py`, and the validation handshake in `scenario.py`.
"""

from __future__ import annotations

import json
import time

from . import playmode, scenario, screenshots
from .core import WorkflowError, blocked, consume_approval, digest, make_plan
from .pipeline import command_names, decode_response, test_listing, validate_parameters, validate_test_result
from .transport import PipelineTransport


READ_ONLY = frozenset({
    "editor_status", "list_open_scenes", "get_scene_hierarchy", "get_build_settings",
    "list_build_targets", "list_build_profiles", "list_tests", "test_status", "recompile_status",
    "get_player_settings", "get_audio_settings", "get_graphics_settings", "get_input_settings",
    "get_physics_settings", "get_quality_settings", "get_tags_layers", "get_time_settings",
    "get_console_logs", "get_performance_stats", "get_authoring_root", "get_selection",
    "find_assets", "find_gameobjects", "get_component_properties", "get_serialized_fields",
    "get_import_settings", "get_material_properties", "list_shaders", "get_shader_properties",
    "get_animation_clip", "get_animator_controller", "get_timeline", "get_lighting_settings",
    "get_navmesh_settings", "build_status", "switch_build_target_status", "package_list",
    "package_status", "lighting_bake_status", "navmesh_bake_status", "occlusion_bake_status",
    "get_game_state",
})

# Explicit catalog, not a prefix heuristic. Only implemented return/poll contracts are admitted.
MUTATIONS = {
    "delete_asset": {"dry_run": True, "confirm": True, "poll": None},
    "set_player_settings": {"dry_run": True, "confirm": True, "poll": None},
    "set_build_settings": {"dry_run": True, "confirm": True, "poll": None},
    "build": {"dry_run": True, "confirm": True, "poll": "build_status"},
}

STATUS_QUERIES = frozenset({
    "editor_status", "test_status", "recompile_status", "build_status", "switch_build_target_status",
    "package_status", "lighting_bake_status", "navmesh_bake_status", "occlusion_bake_status",
    "get_console_logs", "get_game_state",
})


class Unity:
    def __init__(self, run):
        self.run = run
        self.context = run.context
        self.capabilities = None
        self.transport = PipelineTransport(run)

    def ready(self, require_ready=True, timeout=15):
        return self.transport.status(require_ready, timeout)

    def discover(self, require_ready=True):
        self.ready(require_ready)
        value = self.transport.request("/api/commands")
        self.capabilities = command_names(value)
        return sorted(name for name in self.capabilities if name)

    def call(self, command, parameters=None, timeout=45, mutating=False):
        if self.capabilities is None:
            self.discover()
        if command not in self.capabilities:
            blocked(f"Command is not registered in this project: {command}")
        payload = {"command": command, "parameters": parameters or {}, "timeout": timeout * 1000}
        return decode_response(json.dumps(self.transport.request("/api/exec", payload, timeout=timeout + 5, mutating=mutating)))

    def query(self, command, parameters):
        validate_parameters(parameters)
        if command not in READ_ONLY:
            blocked(f"Not an audited read-only command: {command}")
        status_query = command in STATUS_QUERIES
        self.ready(require_ready=not status_query)
        if self.capabilities is None:
            self.discover(require_ready=not status_query)
        return self.call(command, parameters)

    def poll(self, command, terminal, timeout=300, interval=1):
        deadline = time.monotonic() + timeout
        while time.monotonic() < deadline:
            try:
                # Domain reload may reconnect to a restarted/other instance; rebind every observation.
                self.ready(require_ready=False, timeout=min(15, max(1, int(deadline - time.monotonic()))))
                value = self.call(command, timeout=min(15, max(1, int(deadline - time.monotonic()))))
            except WorkflowError as exc:
                if exc.status != "blocked":
                    raise
                time.sleep(interval)
                continue
            if isinstance(value, dict) and value.get("status") in terminal:
                return value
            time.sleep(interval)
        blocked(f"Timed out polling {command}. Operation may still be active; do not replay it.")

    def recompile(self, timeout):
        self.ready()
        started = self.call("recompile", mutating=True)
        if not isinstance(started, dict) or started.get("status") not in ("compiling", "up_to_date"):
            blocked("Compilation start not acknowledged; retained results cannot establish success.")
        try:
            value = self.poll("recompile_status", {"completed", "up_to_date"}, timeout)
        except WorkflowError:
            # Import/asmdef errors can prevent compilation callbacks entirely.
            # Collect the read-only console without hiding the original incomplete operation.
            try:
                self.call("get_console_logs")
            except WorkflowError:
                pass
            raise
        if value.get("success") is False or value.get("failed") or value.get("hasErrors") or value.get("errorCount", 0):
            raise WorkflowError("Editor compilation reported errors.")
        self.ready()
        self.discover()
        logs = self.call("get_console_logs")
        return {"compilation": value, "console": logs}

    def screenshot(self, view="game", output=None, width=0, height=0, camera=None,
                   allow_uniform=False, compose=True, timeout=60):
        """Capture the Game/Scene view; the project composes every camera for the game view."""
        return screenshots.capture(self, view=view, output=output, width=width, height=height,
                                   camera=camera, allow_uniform=allow_uniform,
                                   compose=compose, timeout=timeout)

    def begin_scenario(self, settings, nonce):
        """Write the validation scenario consumed when play mode starts."""
        scenario.begin(self, settings, nonce)

    def end_scenario(self):
        scenario.end(self)

    def scenario_status(self, nonce):
        return scenario.status(self, nonce)

    def wait_scenario(self, nonce, timeout=120):
        return scenario.wait(self, nonce, timeout)

    def play_mode(self):
        return playmode.mode(self)

    def wait_ready(self, timeout=120):
        """Wait until compilation/import/domain reload finishes and the Editor is idle."""
        return playmode.wait_ready(self, timeout)

    def wait_play(self, target, timeout, explain_after=None):
        return playmode.wait_play(self, target, timeout, explain_after)

    def explain_play_failure(self, target):
        return playmode.explain_failure(self, target)

    def play(self, timeout=90):
        """Enter play mode when stopped; return True only when this call started it."""
        return playmode.play(self, timeout)

    def stop(self, timeout=90):
        playmode.stop(self, timeout)

    def tests(self, mode, query, filter_type, timeout):
        self.ready()
        expected = test_listing(self.call("list_tests", {"mode": mode}), mode, query, filter_type)
        before = self.call("test_status")
        if isinstance(before, dict) and before.get("status") == "running":
            blocked("Another test run is active.")
        # The package synchronously clears prior status before acknowledging the start.
        # An unacknowledged start is ambiguous; never fall back to a retained completed result.
        started = self.call("run_tests", {"mode": mode, "filter": query, "filter_type": filter_type,
                                        "async_tests": True, "timeout": timeout}, mutating=True)
        if not isinstance(started, dict) or started.get("result", started.get("Result")) != "running":
            blocked("Async test start was not acknowledged; do not accept the last retained result.")
        value = self.poll("test_status", {"completed"}, timeout)
        summary = validate_test_result(value, expected)
        return {"mode": mode, "filter": query, "summary": summary, "results": value["results"]}

    def preview(self, command, parameters, inputs=()):
        validate_parameters(parameters)
        if command not in MUTATIONS:
            blocked(f"Mutation policy/return contract not implemented: {command}")
        self.ready()
        policy = MUTATIONS[command]
        preview = self.call(command, {**parameters, "dry_run": True}) if policy["dry_run"] else {"staticOnly": True}
        return make_plan(self.run, "unity", command, parameters, high_risk=True, inputs=inputs, preview=preview)

    def apply(self, plan, approval_file):
        if plan.get("kind") != "unity" or plan.get("command") not in MUTATIONS:
            blocked("Unsupported Unity mutation plan.")
        validate_parameters(plan["parameters"])
        self.ready()
        self.discover()
        command = plan["command"]
        if command not in self.capabilities:
            blocked(f"Missing capability: {command}")
        current_preview = self.call(command, {**plan["parameters"], "dry_run": True})
        if digest(current_preview) != digest(plan.get("preview")):
            blocked("Editor preview changed since authorization; inspect the new state and authorize a fresh preview.")
        consume_approval(self.run, plan, approval_file)
        result = self.call(command, {**plan["parameters"], "confirm": True, "dry_run": False}, mutating=True)
        poll = MUTATIONS[command]["poll"]
        if poll:
            if not isinstance(result, dict) or result.get("status") != "queued":
                raise WorkflowError("Build was not queued.")
            final = self.poll(poll, {"completed"}, 1800)
            if final.get("buildId") != result.get("buildId") or not final.get("buildId"):
                raise WorkflowError("Build result does not match the submitted operation.")
            if final.get("result") != "Succeeded":
                raise WorkflowError("Player build did not succeed.")
            return final
        return result
