#!/usr/bin/env python3
"""Unity2DTemplate project workflow. No automatic installation, publication or Editor startup."""

import argparse
import json
from pathlib import Path
import sys
import time
import uuid

sys.dont_write_bytecode = True

from workflow_lib import checks
from workflow_lib.core import Context, Run, WorkflowError, approve, project_lock, read_json, render_report, redact
from workflow_lib.pipeline import decode_response
from workflow_lib.unity import Unity
from workflow_lib.transport import PipelineTransport


def parser():
    root = argparse.ArgumentParser(description=__doc__)
    root.add_argument("--project", type=Path, help="Explicit Unity project root; defaults to this script's project.")
    commands = root.add_subparsers(dest="command", required=True)
    commands.add_parser("doctor", help="Read-only environment and project connection preflight.")
    commands.add_parser("check", help="Check maintained project files and run workflow regression tests.")
    verify = commands.add_parser("verify", help="Run a validation profile; defaults are project smoke suites.")
    verify.add_argument("--profile", choices=("docs", "code", "unity", "full"), required=True)
    verify.add_argument("--test-filter", help="Override the configured smoke filter; never implicitly run all tests.")
    verify.add_argument("--filter-type", choices=("assembly", "testName", "category"))
    verify.add_argument("--test-mode", choices=("all", "editor", "playmode"), default="all")
    verify.add_argument("--timeout", type=int, default=300)
    verify.add_argument("--asset", action="append", default=[], help="Read importer metadata for an explicit Assets/... target.")
    approval = commands.add_parser("approve", help="Record the user's actual confirmation of a reviewed preview.")
    approval.add_argument("--plan", required=True, type=Path)
    approval.add_argument("--by", required=True)
    approval.add_argument("--reason", required=True)
    approval.add_argument("--high-risk", action="store_true")
    report = commands.add_parser("report", help="Render only already-recorded evidence.")
    report.add_argument("--run", required=True, type=Path)
    unity = commands.add_parser("unity", help="Project-bound Unity Pipeline operations over local HTTP.")
    sub = unity.add_subparsers(dest="action", required=True)
    sub.add_parser("list")
    for action in ("query", "preview"):
        command = sub.add_parser(action)
        command.add_argument("name")
        command.add_argument("--params-file", type=Path)
    apply = sub.add_parser("apply")
    apply.add_argument("--plan", type=Path, required=True)
    apply.add_argument("--approval", type=Path, required=True)
    runtime = sub.add_parser("runtime-status", help="Read a specifically located Development Player.")
    runtime.add_argument("--runtime-path", type=Path, required=True)
    shot = sub.add_parser("screenshot", help="Capture the Editor Game/Scene view as PNG evidence "
                                            "(renders offscreen, so the window need not be focused).")
    shot.add_argument("--view", choices=("game", "scene", "both"), default="game")
    shot.add_argument("--camera", help="Explicit game-view camera name, e.g. the FairyGUI 'Stage Camera'.")
    shot.add_argument("--output", type=Path, help="PNG path; defaults to <run>/screenshots/.")
    shot.add_argument("--width", type=int, default=0, help="0 uses the camera's current size.")
    shot.add_argument("--height", type=int, default=0, help="0 uses the camera's current size.")
    shot.add_argument("--play", action="store_true", help="Enter play mode first when the Editor is stopped.")
    shot.add_argument("--settle", type=float, default=None,
                      help="Seconds to wait in play mode before capturing (default 8, or 0.6 after a scenario).")
    shot.add_argument("--world", action="store_true",
                      help="Boot into the demo/world scene through the validation driver before capturing.")
    shot.add_argument("--panel", help="Panel name to open inside the demo/world scene (e.g. Template); implies --world.")
    shot.add_argument("--seed", type=int, default=0,
                      help="Optional scenario seed passed to the validation driver (0 uses default).")
    shot.add_argument("--keep-playing", action="store_true",
                      help="Leave play mode running when this command started it.")
    shot.add_argument("--allow-uniform", action="store_true", help="Accept a single flat color capture.")
    shot.add_argument("--timeout", type=int, default=90)
    pt = sub.add_parser("playtest", help="On-demand PlayMode playtest action (click_ui, key, mouse_click, "
                                         "mouse_scroll, time_scale, open_panel).")
    pt.add_argument("playtest_action",
                    choices=("click_ui", "key", "mouse_click", "mouse_scroll", "time_scale", "open_panel"))
    pt.add_argument("--target", default="", help="FairyGUI path/name/title (click_ui) or panel name (open_panel).")
    pt.add_argument("--key", default="", help="Unity InputSystem Key name (for key, e.g. w, d, space, escape).")
    pt.add_argument("--release", action="store_true", help="Send release instead of press (for key / mouse_click).")
    pt.add_argument("--x", type=float, default=0.0, help="Screen X coordinate (for mouse_click).")
    pt.add_argument("--y", type=float, default=0.0, help="Screen Y coordinate (for mouse_click).")
    pt.add_argument("--value", type=float, default=0.0, help="Scroll delta (mouse_scroll) or scale (time_scale).")
    pt.add_argument("--wait", type=float, default=0.0, help="Seconds to wait after the action before reading state/screenshot.")
    pt.add_argument("--screenshot", action="store_true", help="Capture a composed game screenshot after the action.")
    pt.add_argument("--timeout", type=int, default=60)
    return root


def runtime_status(run, path):
    transport = PipelineTransport(run, runtime_path=path)
    descriptor = transport.descriptor()
    value = decode_response(json.dumps(transport.request("/api/exec", {"command": "runtime_status", "parameters": {}})))
    if not isinstance(value, dict) or not descriptor.get("buildGuid") or value.get("buildGuid") != descriptor["buildGuid"]:
        raise WorkflowError("Runtime build identity does not match the explicitly selected Player.", "blocked")
    return {"workingDirectory": str(path.resolve()), "runtime": value}


def capture(unity, run, args):
    """Capture screenshot evidence; a scenario boots the world so the changed feature is on screen."""
    if args.width < 0 or args.height < 0:
        raise WorkflowError("Screenshot width and height must be >= 0.")
    if args.output and args.view == "both":
        raise WorkflowError("--output needs a single --view; 'both' writes two files.")
    scenario = bool(args.world or args.panel)
    if scenario and args.view == "scene":
        raise WorkflowError("--world/--panel capture the game view; drop --view scene.")
    play = args.play or scenario
    settle = args.settle if args.settle is not None else (0.6 if scenario else 8.0)
    started = False
    nonce = None
    if scenario:
        nonce = uuid.uuid4().hex
        unity.begin_scenario({
            "seed": args.seed,
            "panel": args.panel or "",
        }, nonce)
    try:
        if play:
            if scenario and unity.play_mode() == "playing":
                entry = run.step("restart-play-mode", unity.stop)
                if entry["status"] != "passed":
                    return
            entry = run.step("enter-play-mode", lambda: unity.play(args.timeout))
            if entry["status"] != "passed":
                return
            started = entry.get("result") is True
            if scenario:
                entry = run.step("scenario-ready", lambda: unity.wait_scenario(nonce, args.timeout))
                if entry["status"] != "passed":
                    return
            if settle > 0:
                time.sleep(settle)
        views = ("game", "scene") if args.view == "both" else (args.view,)
        for view in views:
            output = args.output if args.output and len(views) == 1 else None
            run.step(f"screenshot-{view}",
                     lambda view=view, output=output: unity.screenshot(
                         view=view, output=output, width=args.width, height=args.height,
                         camera=args.camera if view == "game" else None,
                         allow_uniform=args.allow_uniform, timeout=args.timeout))
    finally:
        if started and not args.keep_playing:
            run.step("leave-play-mode", lambda: unity.stop(args.timeout))
        if scenario:
            unity.end_scenario()


def playtest(unity, run, args):
    """Execute one on-demand PlayMode playtest action and optionally capture state/screenshot."""
    if args.wait < 0:
        raise WorkflowError("Playtest --wait must be >= 0.")
    if unity.play_mode() != "playing":
        raise WorkflowError("Playtest actions require PlayMode; start with `unity screenshot --play --keep-playing` first.", "blocked")
    if unity.capabilities is None:
        unity.discover(require_ready=False)
    params = {
        "action": args.playtest_action,
        "target": args.target,
        "key": args.key,
        "pressed": not args.release,
        "x": args.x,
        "y": args.y,
        "value": args.value,
    }
    entry = run.step("playtest-action", lambda: unity.call("playtest_action", params, timeout=args.timeout))
    if entry["status"] != "passed":
        return
    if args.wait > 0:
        time.sleep(args.wait)
    if args.screenshot:
        run.step("screenshot-game", lambda: unity.screenshot(view="game", timeout=args.timeout))
    if "get_game_state" in (unity.capabilities or ()):
        run.step("game-state", lambda: unity.call("get_game_state", {}, timeout=args.timeout))


def dispatch(run, args):
    if args.command == "doctor":
        checks.doctor(run)
    elif args.command == "check":
        run.step("project-layout", lambda: checks.structure(run.context))
        run.step("skill-regression-tests", lambda: checks.skill_tests(run))
        run.step("workflow-regression-tests", lambda: checks.unit_tests(run))
    elif args.command == "verify":
        if args.timeout < 1 or (args.test_filter is not None and not args.test_filter.strip()):
            raise WorkflowError("Timeout and explicit test filter must be nonempty/positive.")
        if args.filter_type and not args.test_filter:
            raise WorkflowError("--filter-type requires --test-filter.")
        checks.verify(run, args.profile, args.test_filter, args.filter_type, args.timeout, args.asset, args.test_mode)
    elif args.command == "approve":
        run.step("approval-record", lambda: approve(run, args.plan, args.by, args.reason, args.high_risk))
    elif args.command == "unity":
        unity = Unity(run)
        with project_lock(run.context):
            if args.action == "list":
                run.step("registered-commands", unity.discover)
            elif args.action == "screenshot":
                capture(unity, run, args)
            elif args.action == "playtest":
                playtest(unity, run, args)
            elif args.action == "runtime-status":
                run.step("runtime-status", lambda: runtime_status(run, args.runtime_path))
            elif args.action == "apply":
                run.step("unity-mutation", lambda: unity.apply(read_json(args.plan), args.approval))
            else:
                params = read_json(args.params_file) if args.params_file else {}
                method = unity.query if args.action == "query" else unity.preview
                run.step("unity-" + args.action, lambda: method(args.name, params))


def main(argv=None):
    args = parser().parse_args(argv)
    if sys.version_info < (3, 11):
        print("Python 3.11 or newer is required.", file=sys.stderr)
        return 2
    if args.command == "report":
        try:
            status = render_report(args.run)
            print(f"{status}: {args.run / 'report.md'}")
            return {"passed": 0, "failed": 1, "blocked": 2}[status]
        except (OSError, WorkflowError, KeyError) as exc:
            print(str(exc), file=sys.stderr)
            return 2
    try:
        context = Context(args.project)
    except WorkflowError as exc:
        print(str(exc), file=sys.stderr)
        return 2
    run = Run(context, " ".join(argv if argv is not None else sys.argv[1:]))
    try:
        dispatch(run, args)
    except WorkflowError as exc:
        run.data["steps"].append({"name": "dispatch", "status": exc.status, "message": str(exc), "required": True})
    except KeyboardInterrupt:
        run.data["steps"].append({"name": "interrupted", "status": "blocked", "message": "Inspect in-flight operation before retrying.", "required": True})
    except Exception as exc:
        run.data["steps"].append({"name": "unexpected-error", "status": "failed", "message": f"{type(exc).__name__}: {exc}", "required": True})
    code = run.finish()
    print(f"{run.data['status']}: {run.path / 'report.md'}")
    for step in run.data["steps"]:
        print(f"  {step['name']}: {step['status']}")
        if step.get("message"):
            print("    " + str(redact(step["message"])))
        elif step.get("result") and args.command not in ("verify", "check", "doctor"):
            text = json.dumps(redact(step["result"]), ensure_ascii=False)
            print("    " + (text if len(text) < 12000 else text[:12000] + " ... (full evidence in report.json)"))
    return code


if __name__ == "__main__":
    raise SystemExit(main())
