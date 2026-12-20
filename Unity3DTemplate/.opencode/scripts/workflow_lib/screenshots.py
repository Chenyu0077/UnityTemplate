"""Screenshot capture and PNG evidence checks.

Cameras render offscreen, so the Unity window does not need to be focused. The project's
`capture_game_screen` command is preferred for the game view because it composes every
enabled camera (world + FairyGUI UI) exactly like the screen.
"""

from __future__ import annotations

import base64
from pathlib import Path
import struct
import time
import zlib

from .core import WorkflowError, blocked


PNG_SIGNATURE = b"\x89PNG\r\n\x1a\n"
PNG_CHANNELS = {0: 1, 2: 3, 6: 4}


def unfilter(kind, line, previous, channels):
    """Reverse one PNG scanline filter in place; previous is the prior unfiltered row."""
    if kind == 0:
        return
    if kind == 1:
        for index in range(channels, len(line)):
            line[index] = (line[index] + line[index - channels]) & 0xFF
    elif kind == 2:
        for index in range(len(line)):
            line[index] = (line[index] + previous[index]) & 0xFF
    elif kind == 3:
        for index in range(len(line)):
            left = line[index - channels] if index >= channels else 0
            line[index] = (line[index] + ((left + previous[index]) >> 1)) & 0xFF
    elif kind == 4:
        for index in range(len(line)):
            left = line[index - channels] if index >= channels else 0
            up_left = previous[index - channels] if index >= channels else 0
            up = previous[index]
            estimate = left + up - up_left
            distance_left, distance_up = abs(estimate - left), abs(estimate - up)
            distance_corner = abs(estimate - up_left)
            predictor = left if distance_left <= distance_up and distance_left <= distance_corner \
                else (up if distance_up <= distance_corner else up_left)
            line[index] = (line[index] + predictor) & 0xFF
    else:
        raise WorkflowError("Unsupported PNG scanline filter.")


def png_summary(path, sample_limit=2048):
    """Read dimensions and sampled colors from a captured PNG.

    A capture that renders a single flat color is not usable visual evidence, so the
    sample count is reported to the caller instead of trusting the file's existence.
    """
    data = Path(path).read_bytes()
    if not data.startswith(PNG_SIGNATURE):
        raise WorkflowError(f"Unity did not write a PNG: {path}")
    header, compressed, offset = None, bytearray(), len(PNG_SIGNATURE)
    while offset + 8 <= len(data):
        length = struct.unpack(">I", data[offset:offset + 4])[0]
        kind = data[offset + 4:offset + 8]
        body = data[offset + 8:offset + 8 + length]
        offset += 12 + length
        if kind == b"IHDR":
            header = struct.unpack(">IIBBBBB", body)
        elif kind == b"IDAT":
            compressed += body
        elif kind == b"IEND":
            break
    if header is None:
        raise WorkflowError(f"PNG header is missing: {path}")
    width, height, depth, color, _, _, interlace = header
    if width < 1 or height < 1:
        raise WorkflowError(f"PNG declares an empty capture: {path}")
    summary = {"width": width, "height": height, "colors": None, "uniform": None}
    channels = PNG_CHANNELS.get(color)
    if depth != 8 or interlace != 0 or channels is None:
        return summary
    stride = width * channels
    raw = zlib.decompress(bytes(compressed))
    if len(raw) != (stride + 1) * height:
        raise WorkflowError("PNG pixel data does not match its declared size.")
    step = max(1, (width * height) // sample_limit)
    colors, previous = set(), bytearray(stride)
    for row in range(height):
        start = row * (stride + 1)
        line = bytearray(raw[start + 1:start + 1 + stride])
        unfilter(raw[start], line, previous, channels)
        first = (-row * width) % step
        for column in range(first, width, step):
            begin = column * channels
            colors.add(bytes(line[begin:begin + channels]))
        previous = line
    summary["colors"] = len(colors)
    summary["uniform"] = len(colors) <= 1
    return summary


def capture(unity, view="game", output=None, width=0, height=0, camera=None,
            allow_uniform=False, compose=True, timeout=60):
    """Capture the Game/Scene view to a PNG and return its verified summary."""
    if view not in ("game", "scene"):
        blocked(f"Unknown screenshot view: {view}")
    if camera and view != "game":
        blocked("An explicit camera only applies to the game view.")
    if width < 0 or height < 0:
        blocked("Screenshot width and height must be >= 0.")
    target = Path(output).resolve() if output else (
        unity.run.path / "screenshots" / f"{view}-{time.strftime('%Y%m%d-%H%M%S')}.png")
    target.parent.mkdir(parents=True, exist_ok=True)
    target.unlink(missing_ok=True)
    # Play mode is legitimate evidence (and the usual target); do not demand an idle Editor.
    unity.ready(require_ready=False)
    if unity.capabilities is None:
        unity.discover(require_ready=False)
    if camera:
        parameters = {"camera": camera, "width": width or 1280, "height": height or 720}
        value = unity.call("capture_game_view", parameters, timeout=timeout)
        encoded = value.get("base64") if isinstance(value, dict) else None
        if not encoded:
            raise WorkflowError("Capture returned no image data.")
        try:
            target.write_bytes(base64.b64decode(encoded))
        except (ValueError, TypeError) as exc:
            raise WorkflowError("Capture returned invalid base64 image data.") from exc
    elif view == "game" and compose and "capture_game_screen" in (unity.capabilities or ()):
        parameters = {"width": width, "height": height, "output": str(target)}
        value = unity.call("capture_game_screen", parameters, timeout=timeout)
        if not isinstance(value, dict) or Path(value.get("path", "")).resolve() != target:
            raise WorkflowError("Composed screenshot did not report the requested output path.")
    else:
        parameters = {"view": view, "output": str(target), "width": width, "height": height}
        value = unity.call("screenshot", parameters, timeout=timeout)
        if not isinstance(value, dict) or Path(value.get("path", "")).resolve() != target:
            raise WorkflowError("Screenshot did not report the requested output path.")
    if not target.is_file() or target.stat().st_size == 0:
        raise WorkflowError("Unity reported a capture but no PNG was written.")
    summary = png_summary(target)
    if summary["uniform"] and not allow_uniform:
        raise WorkflowError("Screenshot is a single flat color, so it cannot verify the change; "
                            "enter play mode (--play), point --camera at the camera that draws it, "
                            "or pass --allow-uniform for a deliberate blank.")
    return {"view": view, "camera": camera or "composed", "path": str(target),
            "bytes": target.stat().st_size, **summary}
