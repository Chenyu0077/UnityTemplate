"""Unity2DTemplate layout checks and explicit verification profiles."""

import ast
import json
import re
import shutil
import sys
import xml.etree.ElementTree as ET
from urllib.parse import unquote, urlsplit

from . import agents
from . import zengine
from .core import WorkflowError, blocked, project_lock, require_success, within
from .unity import Unity


SCRIPT_FILES = ("workflow.py", "chat_visual.py", "sync_agents.py", "sync_zengine_skill.py",
                "rename_project.py",
                "workflow_lib/__init__.py", "workflow_lib/core.py", "workflow_lib/checks.py",
                "workflow_lib/agents.py", "workflow_lib/zengine.py", "workflow_lib/pipeline.py",
                "workflow_lib/playmode.py", "workflow_lib/scenario.py", "workflow_lib/screenshots.py",
                "workflow_lib/unity.py", "workflow_lib/transport.py")
OPTIONAL_SKILL_DEPENDENCIES = {"luban-dev": "openpyxl"}


def document_links(text):
    """Return link destinations, ignoring fenced blocks and inline code."""
    text = re.sub(r"```.*?```", "", text, flags=re.S)
    text = re.sub(r"`[^`\n]*`", "", text)
    return re.findall(r"\[[^\]]*\]\(([^)]+)\)", text)


def broken_links(source):
    """Return broken relative Markdown links in one maintained document."""
    text = source.read_text(encoding="utf-8-sig")
    broken = []
    for target in document_links(text):
        parts = urlsplit(target)
        if not parts.scheme and parts.path and not (source.parent / unquote(parts.path)).exists():
            broken.append(f"Broken reference: {source} -> {target}")
    return broken


def skill_directories(context):
    folder = context.root / ".opencode/skills"
    if not folder.is_dir():
        return []
    return sorted(path for path in folder.iterdir() if path.is_dir())


def frontmatter(text):
    """Parse the top-level scalar fields of a YAML frontmatter block."""
    match = re.match(r"\A---\n(.*?)\n---\n", text, re.S)
    if match is None:
        return None
    fields = {}
    for line in match.group(1).splitlines():
        if not line.strip() or line[0].isspace():
            continue
        key, separator, value = line.partition(":")
        if separator:
            fields[key.strip()] = value.strip()
    return fields


def skill_errors(folder):
    errors = []
    entry = folder / "SKILL.md"
    if not entry.is_file():
        errors.append(f"Missing skill entry: {folder.name}/SKILL.md")
    else:
        fields = frontmatter(entry.read_text(encoding="utf-8-sig"))
        if fields is None:
            errors.append(f"{folder.name}: SKILL.md must start with YAML frontmatter")
        else:
            if fields.get("name") != folder.name:
                errors.append(f"{folder.name}: frontmatter name must match the directory")
            if not fields.get("description"):
                errors.append(f"{folder.name}: frontmatter must declare description")
    if not (folder / "agents/openai.yaml").is_file():
        errors.append(f"Missing Codex skill metadata: {folder.name}/agents/openai.yaml")
    for document in sorted(folder.rglob("*.md")):
        errors.extend(broken_links(document))
    return errors


def structure(context):
    """Check maintained entrypoints, local links, mirrors and configured test assemblies."""
    errors = []
    for filename in SCRIPT_FILES:
        source = context.scripts / filename
        if not source.is_file():
            errors.append(f"Missing workflow entry: {filename}")
            continue
        try:
            ast.parse(source.read_text(encoding="utf-8-sig"), filename=str(source))
        except SyntaxError as exc:
            errors.append(str(exc))
    for skill in skill_directories(context):
        errors.extend(skill_errors(skill))
    for source in sorted((context.root / ".opencode/agents").glob("*.md")):
        errors.extend(broken_links(source))
    for document in (context.root / "AGENTS.md", context.root / "README.md"):
        if document.is_file():
            errors.extend(broken_links(document))
    docs_folder = context.root / "Docs"
    if docs_folder.is_dir():
        for document in sorted(docs_folder.rglob("*.md")):
            errors.extend(broken_links(document))
    try:
        mirrors = agents.check(context)
    except WorkflowError as exc:
        errors.append(str(exc))
        mirrors = {"definitions": 0, "mirrors": 0}
    try:
        zengine.check(context)
    except WorkflowError as exc:
        errors.append(str(exc))
    assemblies = [json.loads(p.read_text(encoding="utf-8-sig")) for p in
                  (context.project / "Assets/GameScripts/Tests").rglob("*.asmdef")]
    for mode in ("editor", "playmode"):
        selection = context.test_selections.get(mode, {})
        query = selection.get("filter", "")
        if not query or selection.get("filterType") != "assembly":
            errors.append(f"Configure a nonempty assembly smoke-test filter for {mode}")
            continue
        matching = [a for a in assemblies if query.lower() in a["name"].lower()]
        matching = [a for a in matching if (("Editor" in a.get("includePlatforms", [])) == (mode == "editor"))]
        if not matching:
            errors.append(f"No project {mode} test assembly matches {query}")
    if not context.solution.is_file():
        errors.append(f"Generated solution missing: {context.solution.name}")
    if not list((context.root / ".opencode/tests").glob("test_*.py")):
        errors.append("Workflow regression tests are missing")
    if errors:
        raise WorkflowError("\n".join(errors))
    return {"scripts": len(SCRIPT_FILES), "skills": len(skill_directories(context)),
            "agentMirrors": mirrors["mirrors"], "solution": context.solution.name,
            "testSelections": context.test_selections}


def skill_tests(run):
    """Run each skill's own regression suite; optional dependencies are reported, not faked."""
    executed, skipped = [], []
    for folder in skill_directories(run.context):
        tests = folder / "scripts/tests"
        if not tests.is_dir() or not list(tests.glob("test_*.py")):
            continue
        dependency = OPTIONAL_SKILL_DEPENDENCIES.get(folder.name)
        if dependency and run.execute([sys.executable, "-c", f"import {dependency}"],
                                      cwd=run.context.root, timeout=60).returncode:
            skipped.append({"skill": folder.name, "reason": f"optional dependency missing: {dependency}"})
            continue
        result = run.execute([sys.executable, "-B", "-m", "unittest", "discover", "-s", tests,
                              "-p", "test_*.py", "-v"], cwd=run.context.root, timeout=180)
        require_success(result, f"{folder.name} skill tests")
        match = re.search(r"Ran (\d+) tests?", result.stdout + result.stderr)
        if not match or int(match[1]) == 0:
            raise WorkflowError(f"{folder.name} skill tests executed no cases.")
        executed.append({"skill": folder.name, "tests": int(match[1])})
    if not executed and not skipped:
        raise WorkflowError("No skill regression suites were found.")
    return {"executed": executed, "skipped": skipped}


def unit_tests(run):
    result = run.execute([sys.executable, "-B", "-m", "unittest", "discover", "-s",
                          run.context.root / ".opencode/tests", "-p", "test_*.py", "-v"], timeout=120)
    require_success(result, "Workflow regression tests")
    match = re.search(r"Ran (\d+) tests?", result.stdout + result.stderr)
    if not match or int(match[1]) == 0 or "skipped=" in result.stdout + result.stderr:
        raise WorkflowError("Regression suite executed no tests or skipped coverage.")
    return {"tests": int(match[1]), "runner": "unittest"}


def parse_csproj(path):
    """Parse a Unity .csproj; Unity 2022.3 may emit UTF-8 bytes with an encoding='utf-16' XML header."""
    text = path.read_text(encoding="utf-8-sig")
    text = re.sub(r"<\?xml\b[^?]*\?>", "", text, count=1)
    return ET.fromstring(text)


def solution_projects(solution):
    text = solution.read_text(encoding="utf-8-sig")
    if solution.suffix.lower() == ".slnx":
        root = ET.fromstring(re.sub(r"<\?xml\b[^?]*\?>", "", text, count=1))
        return [item.get("Path") for item in root.iter()
                if item.tag.rsplit("}", 1)[-1] == "Project"
                and item.get("Path", "").lower().endswith(".csproj")]
    return re.findall(r'Project\("[^"]+"\)\s*=\s*"[^"]+",\s*"([^\"]+\.csproj)"', text)


def solution_inputs(context):
    projects = solution_projects(context.solution)
    if not projects:
        blocked("Solution contains no C# projects.")
    sources = set()
    for name in projects:
        path = context.solution.parent / name.replace("\\", "/")
        if not path.is_file():
            blocked(f"Generated project missing: {name}")
        for item in parse_csproj(path).iter():
            if item.tag.rsplit("}", 1)[-1] == "Compile" and item.get("Include"):
                sources.add((path.parent / item.get("Include").replace("\\", "/")).resolve())
    missing = [str(p.relative_to(context.project)) for p in (context.project / "Assets").rglob("*.cs")
               if p.resolve() not in sources]
    if missing:
        blocked("Sources absent from the generated solution; regenerate project files in Unity: " + ", ".join(missing[:30]))
    return {"projects": len(projects), "sources": len(sources)}


def build(run):
    if not shutil.which("dotnet"):
        blocked(".NET SDK is missing.")
    if not run.context.solution.is_file():
        blocked(f"{run.context.solution.name} is missing; regenerate project files in this Editor.")
    inputs = solution_inputs(run.context)
    result = run.execute(["dotnet", "build", run.context.solution, "--nologo", "-v:q", "-clp:ErrorsOnly"], timeout=300)
    require_success(result, "Solution build")
    return {"solution": str(run.context.solution), "inputs": inputs, "output": result.stdout}


def doctor(run):
    context = run.context

    def environment():
        package = json.loads((context.project / "Packages/com.unity.pipeline/package.json").read_text(encoding="utf-8"))
        if not context.solution.is_file():
            blocked(f"Generated solution missing: {context.solution.name}")
        return {"python": sys.version, "transport": "pipeline-http (stdlib)", "pipeline": package["version"],
                "unity": (context.project / "ProjectSettings/ProjectVersion.txt").read_text().strip(),
                "solution": str(context.solution), "repository": str(context.repo),
                "optionalBuildTool": shutil.which("dotnet"), "optionalApprovalTool": shutil.which("git"),
                "testSelections": context.test_selections}

    run.step("environment", environment)
    with project_lock(context):
        run.step("editor-connection", Unity(run).ready)


def asset_import_metadata(run, unity, assets):
    results = []
    for asset in assets:
        path = within(run.context.project / asset, run.context.project / "Assets")
        if not path.exists():
            blocked(f"Asset does not exist: {asset}")
        relative = path.relative_to(run.context.project).as_posix()
        result = unity.query("get_import_settings", {"asset": {"path": relative}})
        results.append({"asset": relative, "importSettings": result})
    return {"scope": "Importer metadata only; no visual or gameplay validation.", "assets": results}


def verify(run, profile, query, filter_type, timeout, assets, test_mode="all"):
    if profile in ("docs", "code", "full"):
        run.step("project-layout", lambda: structure(run.context))
        run.step("skill-regression-tests", lambda: skill_tests(run))
        run.step("workflow-regression-tests", lambda: unit_tests(run))
    if profile in ("code", "full"):
        run.step("solution-build", lambda: build(run))
    if profile not in ("unity", "full"):
        return
    with project_lock(run.context):
        unity = Unity(run)
        connection = run.step("editor-capabilities", unity.discover)
        compilation = (run.step("editor-compilation", lambda: unity.recompile(timeout))
                       if connection["status"] == "passed" else None)
        modes = ("editor", "playmode") if test_mode == "all" else (test_mode,)
        if compilation is None or compilation["status"] != "passed":
            for mode in modes:
                run.skip(mode + "-tests", "Requires a ready Editor and successful compilation.", required=True)
            if compilation is None:
                run.skip("editor-compilation", "Requires the project Editor connection.", required=True)
            return
        if assets:
            run.step("asset-import-metadata", lambda: asset_import_metadata(run, unity, assets))
        else:
            run.skip("asset-import-metadata", "No asset targets supplied.")
        for mode in modes:
            selection = run.context.test_selections.get(mode, {})
            selected_query = query or selection.get("filter")
            selected_type = filter_type or selection.get("filterType", "assembly")
            if not selected_query:
                run.step(mode + "-tests", lambda: blocked(f"No test selection configured for {mode}."))
                continue
            run.step(mode + "-tests", lambda mode=mode, q=selected_query, ft=selected_type:
                     unity.tests(mode, q, ft, timeout))
