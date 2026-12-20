#!/usr/bin/env python3
"""Copy-ready project rename: Unity folder, workflow config, agents, skills, docs and player identifiers.

Run from the repository root after copying the template:

    python .opencode/scripts/rename_project.py --name MyGame --company MyCompany

The script only touches maintained files (never Plugins, Packages, Library, Tools or .git),
keeps file encodings/line endings intact, regenerates the agent mirrors and runs `workflow.py check`.
"""

from __future__ import annotations

import argparse
import json
import re
import subprocess
import sys
from pathlib import Path

sys.dont_write_bytecode = True

RENAME_RE = re.compile(r"^[A-Za-z][A-Za-z0-9_-]{0,63}$")
SIBLINGS = {"Unity2DTemplate": "Unity3DTemplate", "Unity3DTemplate": "Unity2DTemplate"}


def parser():
    root = argparse.ArgumentParser(description=__doc__)
    root.add_argument("--name", required=True, help="New project name, used for the Unity folder and solution.")
    root.add_argument("--company", help="playerSettings.companyName; unchanged when omitted.")
    root.add_argument("--bundle-id", help="Application identifier for all platforms; derived from name when omitted.")
    root.add_argument("--root", type=Path, help="Repository root; defaults to this script's repository.")
    root.add_argument("--dry-run", action="store_true", help="List planned changes without writing.")
    root.add_argument("--skip-check", action="store_true", help="Do not run sync_agents.py/workflow.py check.")
    return root


def maintained_files(root: Path, unity_dir: str, script_path: Path):
    """Return the files this rename is allowed to touch (relative to root)."""
    unity = unity_dir
    patterns = [
        ".opencode/workflow.json",
        ".opencode/opencode.jsonc",
        ".opencode/agents/*.md",
        ".opencode/skills/**/*.md",
        ".opencode/skills/**/*.yaml",
        ".opencode/skills/**/*.py",
        ".opencode/scripts/*.py",
        ".opencode/scripts/workflow_lib/*.py",
        ".opencode/tests/*.py",
        "AGENTS.md",
        "README.md",
        "Docs/**/*.md",
        "UIProject/settings/Publish.json",
        "UIProject/plugins/fgui-automation/package.json",
        "UIProject/plugins/fgui-automation/main.js",
        ".gitignore",
        ".vscode/**/*",
        f"{unity}/.vscode/**/*",
        f"{unity}/ProjectSettings/ProjectSettings.asset",
        f"{unity}/Assets/GameScripts/Editor/Setup/TemplateBootstrap.cs",
        f"{unity}/Assets/GameScripts/Runtime/UI/Template/README.md",
        f"{unity}/Tools/README.md",
    ]
    excluded = {script_path.resolve(), (root / ".opencode/tests/test_rename_project.py").resolve()}
    files = set()
    for pattern in patterns:
        for path in root.glob(pattern):
            if not path.is_file():
                continue
            if path.resolve() in excluded:
                continue
            if "/runs/" in path.as_posix() or "__pycache__" in path.as_posix():
                continue
            files.add(path)
    return sorted(files)


def replace_bytes(path: Path, old: str, new: str) -> int:
    data = path.read_bytes()
    updated = data.replace(old.encode("utf-8"), new.encode("utf-8"))
    if updated == data:
        return 0
    path.write_bytes(updated)
    return data.count(old.encode("utf-8"))


def update_project_settings(path: Path, old: str, new: str, company: str | None, bundle_id: str | None) -> None:
    """Adjust company/product/bundle identifiers without disturbing the rest of the YAML asset."""
    raw = path.read_bytes()
    bom = raw.startswith(b"\xef\xbb\xbf")
    text = raw[3:].decode("utf-8") if bom else raw.decode("utf-8")

    if company:
        text = re.sub(r"(?m)^  companyName: [^\r\n]*", f"  companyName: {company}", text)
    text = re.sub(r"(?m)^  productName: [^\r\n]*", f"  productName: {new}", text)

    # Only the applicationIdentifier block carries bundle ids; platform maps elsewhere
    # (mobileMTRendering, scriptingDefineSymbols...) also have an "Android:" key and must stay untouched.
    identifier = bundle_id or f"com.template.{new.lower()}"
    lines = text.splitlines(keepends=True)
    in_block = False
    for index, line in enumerate(lines):
        body = line.rstrip("\r\n")
        ending = line[len(body):]
        if re.match(r"^  applicationIdentifier:\s*$", body):
            in_block = True
            continue
        if in_block:
            if re.match(r"^  \S", body):
                in_block = False
                continue
            match = re.match(r"^    (Android|Standalone|iPhone|VisionOS|tvOS): [^\r\n]*", body)
            if match:
                lines[index] = f"    {match.group(1)}: {identifier}" + ending
    text = "".join(lines)

    path.write_bytes((b"\xef\xbb\xbf" if bom else b"") + text.encode("utf-8"))


def sibling_notes(root: Path, old: str):
    sibling = SIBLINGS.get(old)
    if not sibling:
        return []
    hits = []
    candidates = [root / "AGENTS.md", root / "README.md"]
    candidates += list((root / "Docs").rglob("*.md"))
    candidates += list((root / ".opencode/agents").glob("*.md"))
    candidates += list((root / ".opencode/skills").rglob("*.md"))
    for path in candidates:
        if not path.is_file():
            continue
        try:
            text = path.read_text(encoding="utf-8-sig")
        except (OSError, UnicodeDecodeError):
            continue
        if sibling in text:
            hits.append(path.relative_to(root).as_posix())
    return hits


def run(args):
    script_root = Path(__file__).resolve().parents[2]
    root = (args.root or script_root).resolve()
    if not (root / ".opencode/workflow.json").is_file():
        print(f"Not a template repository: {root}", file=sys.stderr)
        return 2

    config = json.loads((root / ".opencode/workflow.json").read_text(encoding="utf-8-sig"))
    old = config.get("project")
    new = args.name
    if not old or not isinstance(old, str):
        print("workflow.json has no project name.", file=sys.stderr)
        return 2
    if old == new:
        print("New name equals the current project name.", file=sys.stderr)
        return 2
    if not RENAME_RE.match(new):
        print("Name must start with a letter and contain only letters, digits, '_' or '-'.", file=sys.stderr)
        return 2
    if not (root / old).is_dir():
        print(f"Unity project folder is missing: {root / old}", file=sys.stderr)
        return 2
    if (root / new).exists():
        print(f"Target folder already exists: {root / new}", file=sys.stderr)
        return 2

    files = maintained_files(root, old, Path(__file__))
    planned = []
    for path in files:
        count = path.read_bytes().count(old.encode("utf-8"))
        if count:
            planned.append((path.relative_to(root).as_posix(), count))

    if args.dry_run:
        print(f"rename folder: {old}/ -> {new}/")
        for name, count in planned:
            target = new + name[len(old):] if name.startswith(old + "/") else name
            print(f"  {target}: {count} occurrence(s)")
        print(f"would update {len(planned)} file(s)")
        return 0

    (root / old).rename(root / new)

    # Keep the generated solution usable until Unity regenerates it.
    for ext in (".sln", ".slnx"):
        for solution in (root / new).glob("*" + ext):
            if solution.stem == old:
                solution.rename(solution.with_name(new + ext))

    replaced_files = 0
    occurrences = 0
    for name, _ in planned:
        target = new + name[len(old):] if name.startswith(old + "/") else name
        path = root / target
        if not path.is_file():
            continue
        replaced_files += 1
        occurrences += replace_bytes(path, old, new)

    update_project_settings(root / new / "ProjectSettings/ProjectSettings.asset",
                            old, new, args.company, args.bundle_id)

    print(f"renamed {old} -> {new}: {replaced_files} files, {occurrences} occurrences")

    notes = sibling_notes(root, old)
    if notes:
        print("note: these files still mention the sibling template; update the cross-project wording manually:")
        for name in notes:
            print("  " + name)

    if not args.skip_check:
        sync = root / ".opencode/scripts/sync_agents.py"
        if sync.is_file():
            completed = subprocess.run([sys.executable, str(sync)], cwd=root, check=False)
            if completed.returncode:
                return completed.returncode
        check = root / ".opencode/scripts/workflow.py"
        if check.is_file() and any((root / new / (new + ext)).is_file() for ext in (".sln", ".slnx")):
            completed = subprocess.run([sys.executable, str(check), "check"], cwd=root, check=False)
            if completed.returncode:
                return completed.returncode
        else:
            print("Open Unity once to regenerate the solution, then run: python .opencode/scripts/workflow.py check")
    return 0


def main(argv=None):
    args = parser().parse_args(argv)
    if sys.version_info < (3, 11):
        print("Python 3.11 or newer is required.", file=sys.stderr)
        return 2
    try:
        return run(args)
    except OSError as error:
        print(f"rename failed: {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
