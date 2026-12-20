"""Project-bound, loopback-only Pipeline HTTP transport (Python standard library)."""

import json
from http.client import HTTPException
import socket
import time
from pathlib import Path
from urllib.error import HTTPError, URLError
from urllib.request import HTTPRedirectHandler, ProxyHandler, Request, build_opener

from .core import WorkflowError, blocked, read_json, redact, utcnow


class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        blocked("Pipeline redirects are refused.")


class PipelineTransport:
    def __init__(self, run, runtime_path=None):
        self.run = run
        self.project = run.context.project
        self.runtime = Path(runtime_path).resolve() if runtime_path is not None else None
        self.opener = build_opener(ProxyHandler({}), NoRedirect())

    def descriptor(self):
        root = self.runtime if self.runtime is not None else self.project
        filename = root / ".unity-pipeline-runtime-port" if self.runtime is not None else root / "Library/Pipeline/.unity-pipeline-port"
        try:
            value = read_json(filename)
        except WorkflowError:
            blocked("Pipeline descriptor unavailable for the explicitly selected project/Player. Open that project and enable its server.")
        if not isinstance(value, dict):
            blocked("Invalid Pipeline descriptor.")
        key = "workingDirectory" if self.runtime is not None else "projectPath"
        if not isinstance(value.get(key), str) or Path(value[key]).resolve() != root:
            blocked("Pipeline descriptor belongs to a different project/Player.")
        port = value.get("port")
        if type(port) is not int or not 1 <= port <= 65535:
            blocked("Invalid Pipeline port.")
        token = value.get("evalToken")
        if not isinstance(token, str) or not token or "\r" in token or "\n" in token:
            blocked("Pipeline authentication is unavailable.")
        return value

    def request(self, endpoint, payload=None, timeout=30, mutating=False):
        if endpoint not in ("/api/editor_status", "/api/commands", "/api/exec"):
            raise WorkflowError("Unsupported Pipeline endpoint.")
        descriptor = self.descriptor()  # Re-read after domain reload; never cache credentials.
        record = {"transport": "pipeline-http", "endpoint": endpoint, "startedAt": utcnow(),
                  "mutating": mutating, "request": redact(payload)}
        self.run.data["commands"].append(record)
        self.run.save()
        body = json.dumps(payload, ensure_ascii=False).encode("utf-8") if payload is not None else None
        request = Request(f"http://127.0.0.1:{descriptor['port']}{endpoint}", data=body,
                          headers={"Authorization": "Bearer " + descriptor["evalToken"], "Content-Type": "application/json"})
        started = time.monotonic()
        try:
            with self.opener.open(request, timeout=timeout) as response:
                text = response.read().decode("utf-8-sig")
            record["response"] = redact(text)
            try:
                return json.loads(text)
            except ValueError:
                raise WorkflowError("Pipeline returned invalid JSON.") from None
        except HTTPError as exc:
            record["httpStatus"] = exc.code
            detail = ""
            try:
                payload = json.loads(exc.read().decode("utf-8-sig"))
                detail = str(payload.get("errorDetails") or payload.get("error") or "")
            except (ValueError, OSError, UnicodeDecodeError):
                pass
            finally:
                exc.close()
            if exc.code in (401, 502, 503):
                blocked(f"Pipeline temporarily unavailable (HTTP {exc.code}); recheck project status.")
            message = f"Pipeline request failed (HTTP {exc.code})"
            raise WorkflowError(message + (f": {redact(detail)}" if detail else "")) from None
        except (URLError, TimeoutError, socket.timeout, ConnectionError, OSError, HTTPException) as exc:
            record["error"] = type(exc).__name__
            suffix = " Mutation outcome is unknown; inspect state, do not replay." if mutating else ""
            blocked("Pipeline connection unavailable or timed out." + suffix)
        finally:
            record["durationSeconds"] = round(time.monotonic() - started, 3)
            record["finishedAt"] = utcnow()
            self.run.save()

    def status(self, require_ready=True, timeout=15):
        value = self.request("/api/editor_status", timeout=timeout)
        if not isinstance(value, dict) or not value.get("projectPath") or Path(value["projectPath"]).resolve() != self.project:
            blocked("Live Pipeline server does not match the selected project.")
        if not value.get("status"):
            blocked("Editor status is missing.")
        if require_ready and (value["status"] != "ready" or value.get("compiling") or value.get("domainReloadInProgress")):
            blocked(f"Editor is not ready ({value['status']}); wait for compilation/import/play mode to finish.")
        return value
