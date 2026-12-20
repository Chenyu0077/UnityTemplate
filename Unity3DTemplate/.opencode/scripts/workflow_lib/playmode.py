"""Play-mode transitions and Editor readiness waits.

Entering/leaving play mode briefly drops the Pipeline server, so every observation
re-reads the descriptor through Unity.ready() and tolerates blocked responses.
"""

from __future__ import annotations

import time

from .core import WorkflowError, blocked


def mode(unity):
    return unity.ready(require_ready=False).get("playMode")


def _await(unity, done, timeout, interval=1, stalled=None):
    """Poll editor_status until done(value); returns None on timeout instead of raising."""
    deadline = time.monotonic() + timeout
    while True:
        try:
            value = unity.ready(require_ready=False,
                                timeout=min(15, max(1, int(deadline - time.monotonic()))))
        except WorkflowError as exc:
            if exc.status != "blocked":
                raise
        else:
            if done(value):
                return value
            if stalled is not None:
                stalled(value)
        if time.monotonic() >= deadline:
            return None
        time.sleep(interval)


def wait_ready(unity, timeout=120):
    """Wait until compilation/import/domain reload finishes and the Editor is idle."""
    value = _await(unity, lambda state: state.get("status") == "ready"
                   and not state.get("compiling") and not state.get("domainReloadInProgress"),
                   timeout)
    if value is None:
        blocked("Editor did not become ready after compilation/import.")
    return value


def wait_play(unity, target, timeout, explain_after=None):
    """Wait through the play-mode domain reload, which briefly drops the HTTP server."""
    started, explained = time.monotonic(), False

    def stalled(value):
        nonlocal explained
        if (not explained and explain_after is not None and not value.get("compiling")
                and time.monotonic() - started >= explain_after):
            explained = True
            explain_failure(unity, target)

    value = _await(unity, lambda state: state.get("playMode") == target, timeout, stalled=stalled)
    if value is None:
        explain_failure(unity, target)
        blocked(f"Editor did not reach playMode={target}.")
    return value


def explain_failure(unity, target):
    """Unity refuses play mode while compilation fails; surface that instead of a bare timeout."""
    if target != "playing":
        return
    try:
        logs = unity.call("get_console_logs", {"count": 20})
    except WorkflowError:
        return
    errors = [entry.get("message", "") for entry in logs.get("logs", [])
              if "error CS" in str(entry.get("message", ""))]
    if errors:
        raise WorkflowError("Play mode did not start; compilation errors must be fixed first: "
                            + " | ".join(errors[:3]), "blocked")


def ensure_bootstrap_scene(unity, timeout):
    """Open workflow.json's bootstrapScene before Play, so Enter Play Mode starts from Boot."""
    scene = (unity.context.config or {}).get("bootstrapScene")
    if not isinstance(scene, str) or not scene.strip():
        return None
    target = scene.strip().replace("\\", "/")
    try:
        opened = unity.call("list_open_scenes", {})
    except WorkflowError:
        opened = {}
    paths = [str(entry.get("path") or "").replace("\\", "/")
             for entry in (opened.get("scenes") or []) if isinstance(entry, dict)]
    if target in paths:
        return target
    unity.call("open_scene", {"path": target}, mutating=True)
    wait_ready(unity, timeout)
    return target


def play(unity, timeout=90):
    """Enter play mode when stopped; return True only when this call started it."""
    value = unity.ready(require_ready=False)
    if value.get("playMode") == "playing":
        return False
    wait_ready(unity, timeout)  # leaving play mode may trigger a pending recompile
    ensure_bootstrap_scene(unity, timeout)
    unity.call("editor_play", {}, timeout=30, mutating=True)
    wait_play(unity, "playing", timeout, explain_after=10)
    return True


def stop(unity, timeout=90):
    unity.ready(require_ready=False)
    if unity.capabilities is None:
        unity.discover(require_ready=False)
    if unity.ready(require_ready=False).get("playMode") == "stopped":
        return
    unity.call("editor_stop", {}, timeout=30, mutating=True)
    wait_play(unity, "stopped", timeout)
