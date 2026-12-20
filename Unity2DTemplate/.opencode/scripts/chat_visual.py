#!/usr/bin/env python3
"""Render a screenshot PNG as an inline Orca chat visual.

Orca chat pages cannot load local files, so the image is embedded as a data: URL.
The page is written into ORCA_CHAT_SCRATCH_DIR and the reply tag is printed.

Re-encoding prefers PowerShell + System.Drawing (Windows, downscales to 1280x720);
elsewhere or on failure it falls back to the PNG bytes when they fit the page budget.
"""

import argparse
import base64
import hashlib
import html
import os
from pathlib import Path
import subprocess
import sys
import time

sys.dont_write_bytecode = True

MAX_BASE64 = 360_000  # keeps the whole HTML page inside Orca's 512 KB limit
POWERSHELL = r"""
Add-Type -AssemblyName System.Drawing
$source = [System.Drawing.Image]::FromFile('{path}')
try {{
  $scale = [Math]::Min(1.0, [Math]::Min(1280.0 / $source.Width, 720.0 / $source.Height))
  $width = [Math]::Max(1, [int]($source.Width * $scale))
  $height = [Math]::Max(1, [int]($source.Height * $scale))
  $target = New-Object System.Drawing.Bitmap $width, $height
  $graphics = [System.Drawing.Graphics]::FromImage($target)
  try {{
    $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $graphics.DrawImage($source, 0, 0, $width, $height)
    $stream = New-Object System.IO.MemoryStream
    $encoder = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() |
      Where-Object {{ $_.MimeType -eq 'image/jpeg' }}
    $parameters = New-Object System.Drawing.Imaging.EncoderParameters 1
    $parameters.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter(
      [System.Drawing.Imaging.Encoder]::Quality, [long]82)
    $target.Save($stream, $encoder, $parameters)
    [Convert]::ToBase64String($stream.ToArray())
  }} finally {{ $graphics.Dispose(); $target.Dispose() }}
}} finally {{ $source.Dispose() }}
"""


def jpeg_base64(png):
    """Downscale to at most 1280x720 and re-encode as JPEG through System.Drawing."""
    if sys.platform != "win32":
        return None
    script = POWERSHELL.format(path=str(png).replace("'", "''"))
    try:
        completed = subprocess.run(["powershell", "-NoProfile", "-NonInteractive", "-Command", script],
                                   capture_output=True, timeout=120)
    except (OSError, subprocess.TimeoutExpired):
        return None
    if completed.returncode:
        return None
    return completed.stdout.decode("ascii", "ignore").strip() or None


def data_url(png):
    """Prefer JPEG; fall back to the PNG itself when it already fits the page budget."""
    encoded = jpeg_base64(png)
    if encoded and len(encoded) <= MAX_BASE64:
        return "data:image/jpeg;base64," + encoded
    raw = base64.b64encode(Path(png).read_bytes()).decode("ascii")
    if len(raw) <= MAX_BASE64:
        return "data:image/png;base64," + raw
    raise SystemExit("Screenshot is too large to embed; capture at a smaller --width/--height.")


def page(title, image, caption):
    return f"""<!DOCTYPE html>
<html lang="zh-CN">
<head>
<meta charset="utf-8">
<title>{html.escape(title)}</title>
<style>
  figure {{ margin: 0; }}
  img {{ display: block; width: 100%; height: auto; border-radius: var(--radius, 8px); }}
  figcaption {{ margin-top: 8px; font: 12px/1.5 var(--font-mono, monospace);
                color: var(--muted-foreground, #666); word-break: break-all; }}
</style>
</head>
<body>
<figure>
  <img src="{image}" alt="{html.escape(title)}">
  <figcaption>{html.escape(caption)}</figcaption>
</figure>
</body>
</html>
"""


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("png", type=Path)
    parser.add_argument("--title", default="Unity screenshot")
    parser.add_argument("--caption", default=None)
    parser.add_argument("--source", default=None, help="Original PNG path shown in the caption.")
    args = parser.parse_args(argv)
    if not args.png.is_file():
        raise SystemExit(f"Missing screenshot: {args.png}")
    folder = os.environ.get("ORCA_CHAT_SCRATCH_DIR")
    if not folder or not Path(folder).is_dir():
        raise SystemExit("ORCA_CHAT_SCRATCH_DIR is unavailable; share the PNG path instead.")
    caption = args.caption or f"{args.title} · {args.source or args.png} · {args.png.stat().st_size} bytes"
    digest = hashlib.sha1(str(args.png.resolve()).encode("utf-8")).hexdigest()[:8]
    name = f"unity-screenshot-{digest}-{time.strftime('%H%M%S')}.html"
    target = Path(folder) / name
    target.write_text(page(args.title, data_url(args.png), caption), encoding="utf-8")
    # The file name is ASCII, so a console code page cannot corrupt what has to be pasted.
    print(f"file: {name}")
    print(f'::orca-visual{{file="{name}" title="{args.title}"}}')
    print(f"page: {target} ({target.stat().st_size} bytes)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
