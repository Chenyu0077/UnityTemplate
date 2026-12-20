"""Validation scenario handshake with the Editor driver.

The workflow writes a request next to the run evidence; `ValidationScenarioDriver`
consumes it once when play mode starts, boots into the world, and writes status back.
"""

from __future__ import annotations

import time

from .core import WorkflowError, blocked, read_json, write_json


REQUEST = "screenshot-scenario.json"
STATUS = "screenshot-scenario-status.json"
FIELDS = {"seed": 0, "panel": ""}


def begin(unity, settings, nonce):
    """Write the request read by the Editor driver when play mode starts."""
    folder = unity.run.context.runs
    folder.mkdir(parents=True, exist_ok=True)
    # Keep the full contract even when a caller only overrides a few fields.
    fields = {**FIELDS, **settings}
    write_json(folder / REQUEST, {"schemaVersion": 1, "nonce": nonce, **fields})
    (folder / STATUS).unlink(missing_ok=True)


def end(unity):
    (unity.run.context.runs / REQUEST).unlink(missing_ok=True)


def status(unity, nonce):
    try:
        value = read_json(unity.run.context.runs / STATUS)
    except WorkflowError:
        return None
    return value if isinstance(value, dict) and value.get("nonce") == nonce else None


def wait(unity, nonce, timeout=120):
    deadline = time.monotonic() + timeout
    while time.monotonic() < deadline:
        value = status(unity, nonce)
        if value:
            if value.get("state") == "ready":
                return value
            if value.get("state") == "failed":
                raise WorkflowError("Screenshot scenario failed: " + str(value.get("error") or "unknown"))
        time.sleep(0.5)
    blocked("Screenshot scenario did not become ready; check the Editor console and that "
            "GameScripts.Editor (validation driver) compiled.")
