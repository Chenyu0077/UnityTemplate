"""全自动发布/刷新 FairyGUI 源工程，并校验发布产物。

免费版 FairyGUI-Editor 不支持 -batchmode 发布（需要 Pro 授权），
因此本脚本不启动批处理，而是：

1. 通过 ``UIProject/plugins/fgui-automation`` 插件向已打开的编辑器投递请求；
2. 插件刷新内存中的源包，调用与“发布”按钮相同的 PublishHandler；
3. 脚本读取结果并核对 ``.bytes``、图集和生成代码；
4. 按需把新包的 Binder 注册进 ``FGUIBinder``。

默认发布全部源包并生成绑定代码。脚本不修改业务 View/Controller/Model。
"""

import argparse
import csv
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import time
import uuid
import xml.etree.ElementTree as ET

from project_check import find_editor, inspect, project_root


PLUGIN_FOLDER = "plugins/fgui-automation"
PLUGIN_VERSION = "1.0.0"
AGENT_FOLDER = ".agent"
REQUEST_FILE = "fgui-request.json"
RESULT_FILE = "fgui-result.json"
HEARTBEAT_FILE = "fgui-plugin.json"
EDITOR_PROCESS = "FairyGUI-Editor.exe"
BINDER_FILE = "Assets/GameScripts/Runtime/UI/Common/FGUIBinder.cs"


def running_editor_pids():
    """返回正在运行的 FairyGUI-Editor 进程号；查询失败时返回 None。"""
    try:
        completed = subprocess.run(
            ["tasklist", "/FI", "IMAGENAME eq " + EDITOR_PROCESS, "/FO", "CSV", "/NH"],
            capture_output=True, text=True, timeout=15)
    except (OSError, subprocess.SubprocessError):
        return None
    pids = set()
    for line in completed.stdout.splitlines():
        if EDITOR_PROCESS.lower() not in line.lower():
            continue
        try:
            row = next(csv.reader([line]))
            pids.add(int(row[1]))
        except (StopIteration, IndexError, ValueError):
            continue
    return pids


def read_json(path):
    try:
        return json.loads(Path(path).read_text(encoding="utf-8-sig"))
    except (OSError, ValueError):
        return None


def write_json(path, value):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2), encoding="utf-8")


def package_names(ui_dir):
    return sorted(path.parent.name for path in (ui_dir / "assets").glob("*/package.xml"))


def package_publish_name(ui_dir, name):
    package_file = ui_dir / "assets" / name / "package.xml"
    try:
        root = ET.parse(package_file).getroot()
        node = root.find("publish")
        if node is not None and node.get("name"):
            return node.get("name")
    except (OSError, ET.ParseError):
        pass
    return name


def package_image_count(ui_dir, name):
    package_file = ui_dir / "assets" / name / "package.xml"
    try:
        root = ET.parse(package_file).getroot()
    except (OSError, ET.ParseError):
        return 0
    return sum(1 for item in root.findall("./resources/*") if item.tag == "image")


def wait_for_heartbeat(ui_dir, pids, timeout, proc):
    """等待本次编辑器实例写出心跳；pids 为可接受的进程号集合。"""
    heartbeat = ui_dir / AGENT_FOLDER / HEARTBEAT_FILE
    deadline = time.monotonic() + timeout
    while time.monotonic() < deadline:
        value = read_json(heartbeat)
        if value:
            age = time.time() - heartbeat.stat().st_mtime
            pid = value.get("pid")
            if age < 120 and value.get("version") == PLUGIN_VERSION and (pids is None or pid in pids):
                return value
        if proc is not None and proc.poll() is not None:
            return None
        time.sleep(0.4)
    return None


def wait_for_result(result_file, request_id, timeout, proc):
    deadline = time.monotonic() + timeout
    while time.monotonic() < deadline:
        value = read_json(result_file)
        if value and value.get("id") == request_id:
            return value
        if proc is not None and proc.poll() is not None:
            # 进程已退出；再给文件系统一次机会，避免误判。
            time.sleep(0.5)
            value = read_json(result_file)
            if value and value.get("id") == request_id:
                return value
            return None
        time.sleep(0.4)
    return None


def generated_class_prefix(ui_dir):
    settings = read_json(ui_dir / "settings" / "Publish.json") or {}
    code = settings.get("codeGeneration") or {}
    return code.get("classNamePrefix") or "UI"


def verify_outputs(ui_dir, packages, result, started_at):
    """核对 .bytes、图集和生成代码；返回问题列表与明细。"""
    problems = []
    details = []
    prefix = generated_class_prefix(ui_dir)
    published = {item.get("name"): item for item in result.get("packages", [])}
    for name in packages:
        item = published.get(name)
        if not item:
            problems.append(name + "：结果中没有该包")
            continue
        if not item.get("isSuccess"):
            problems.append(name + "：发布失败 " + str(item.get("error") or ""))
            continue

        output = Path(item.get("output") or "")
        publish_name = item.get("fileName") or package_publish_name(ui_dir, name)
        bytes_file = output / (publish_name + "_fui.bytes")
        entry = {"name": name, "bytes": str(bytes_file), "atlas": [], "code": []}
        if not bytes_file.is_file():
            problems.append(name + "：缺少 " + bytes_file.name)
        else:
            if bytes_file.stat().st_mtime + 5 < started_at:
                problems.append(name + "：描述文件时间早于本次发布，可能是旧产物")
            with bytes_file.open("rb") as stream:
                if stream.read(4) != b"FGUI":
                    problems.append(name + "：描述文件不是 FairyGUI 二进制格式")
            entry["bytesSize"] = bytes_file.stat().st_size

        image_count = package_image_count(ui_dir, name)
        if item.get("useAtlas") and image_count > 0:
            atlases = sorted(output.glob(publish_name + "_atlas*.png"))
            entry["atlas"] = [str(path) for path in atlases]
            fresh = [path for path in atlases if path.stat().st_mtime + 5 >= started_at]
            if not fresh:
                problems.append(name + "：声明使用图集且包含图片，但未发现本次发布的图集")

        if item.get("genCode"):
            code_dir = Path(item.get("codePath") or "") / name
            binders = sorted(code_dir.glob("*Binder.cs")) if code_dir.is_dir() else []
            classes = sorted(code_dir.glob(prefix + "*.cs")) if code_dir.is_dir() else []
            entry["code"] = [str(path) for path in binders + classes]
            if not binders or not classes:
                problems.append(name + "：启用了代码生成，但缺少 *Binder.cs 或 UI*.cs")
            else:
                stale = [path for path in binders + classes if path.stat().st_mtime + 5 < started_at]
                if stale:
                    problems.append(name + "：生成代码时间早于本次发布，可能未刷新")

        details.append(entry)
    return problems, details


def register_binders(project, packages):
    """把新包的 Binder 幂等注册到 FGUIBinder.cs；返回实际新增的包。"""
    binder_file = project / BINDER_FILE
    if not binder_file.is_file():
        return [], "未找到 " + BINDER_FILE
    settings = read_json(project.parent / "UIProject" / "settings" / "Publish.json") or {}
    namespace = (settings.get("codeGeneration") or {}).get("packageName") or "GameScripts.Generate.FGUI"
    text = binder_file.read_text(encoding="utf-8-sig")
    added = []
    missing_usings = []
    for name in packages:
        using = "using " + namespace + "." + name + ";"
        if using not in text:
            missing_usings.append(using)
        call = name + "Binder.BindAll();"
        if call not in text:
            added.append(name)

    if not missing_usings and not added:
        return [], None

    if missing_usings:
        # 插在文件末尾的最后一个 using 之后，保持现有 using 顺序。
        matches = list(re.finditer(r"^using [^\r\n]+;\s*$", text, re.MULTILINE))
        insert_at = matches[-1].end() if matches else 0
        text = text[:insert_at] + "\n" + "\n".join(missing_usings) + text[insert_at:]

    if added:
        pattern = re.compile(r"(public\s+static\s+void\s+BindAll\s*\(\)\s*\{(?P<body>[^}]*)\})")
        match = pattern.search(text)
        if not match:
            return [], "无法在 FGUIBinder.cs 中定位 BindAll()"
        body = match.group("body")
        indent_match = re.search(r"\n([ \t]+)\S", body)
        indent = indent_match.group(1) if indent_match else "            "
        calls = "".join("\n" + indent + name + "Binder.BindAll();" for name in added)
        new_body = body.rstrip() + calls + "\n        "
        text = text[:match.start("body")] + new_body + text[match.end("body"):]

    binder_file.write_text(text, encoding="utf-8", newline="\n")
    return added, None


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--project", help="Unity 工程目录，默认从脚本位置定位")
    parser.add_argument("--ui-project", help="FairyGUI 的 .fairy 文件，默认取 Unity 工程同级的 UIProject")
    parser.add_argument("--editor", help="FairyGUI-Editor.exe；也可用 FAIRYGUI_EDITOR_PATH")
    parser.add_argument("--package", action="append", help="只发布指定包，可重复；默认全部")
    parser.add_argument("--refresh-only", action="store_true", help="只刷新源包，不发布")
    parser.add_argument("--no-refresh", action="store_true", help="发布前不刷新源包（默认会刷新）")
    parser.add_argument("--no-codegen", action="store_true", help="本次不生成 C# 绑定代码")
    parser.add_argument("--desc-only", action="store_true", help="只发布定义，不重新导出图集")
    parser.add_argument("--no-register-binders", action="store_true", help="不自动维护 FGUIBinder.cs")
    parser.add_argument("--keep-editor", action="store_true", help="脚本启动的编辑器在完成后保持打开")
    parser.add_argument("--timeout", type=int, default=180, help="等待编辑器完成发布的秒数")
    args = parser.parse_args()

    try:
        project = project_root(args.project)
    except ValueError as error:
        print(json.dumps({"status": "blocked", "message": str(error)}, ensure_ascii=True))
        return 2

    ui_file = Path(args.ui_project).resolve() if args.ui_project else project.parent / "UIProject/UIProject.fairy"
    ui_dir = ui_file.parent
    if not ui_file.is_file():
        print(json.dumps({"status": "blocked", "message": "找不到 FairyGUI 设计工程：" + str(ui_file)}, ensure_ascii=True))
        return 2

    editor = find_editor(args.editor)
    if not editor:
        print(json.dumps({"status": "blocked", "message": "未找到 FairyGUI-Editor.exe"}, ensure_ascii=True))
        return 2

    plugin_file = ui_dir / PLUGIN_FOLDER / "main.js"
    if not plugin_file.is_file():
        print(json.dumps({"status": "blocked", "message": "缺少自动化插件：" + str(plugin_file)}, ensure_ascii=True))
        return 2

    packages = args.package or package_names(ui_dir)
    if not packages:
        print(json.dumps({"status": "blocked", "message": "源工程中未发现 package.xml"}, ensure_ascii=True))
        return 2

    if not args.refresh_only:
        check = inspect(project, ui_file, editor, packages)
        if check["blockers"]:
            print(json.dumps({"status": "blocked", "blockers": check["blockers"]}, ensure_ascii=True, indent=2))
            return 2

    agent_dir = ui_dir / AGENT_FOLDER
    agent_dir.mkdir(exist_ok=True)
    request_path = agent_dir / REQUEST_FILE
    result_path = agent_dir / RESULT_FILE
    heartbeat_path = agent_dir / HEARTBEAT_FILE

    # 旧结果只保留为排查线索，不能匹配本次请求 ID。
    if result_path.exists():
        previous = agent_dir / (RESULT_FILE + ".previous")
        if previous.exists():
            previous.unlink()
        result_path.replace(previous)

    request_id = uuid.uuid4().hex
    pids = running_editor_pids()
    proc = None
    launched = False

    if pids:
        heartbeat = read_json(heartbeat_path)
        age = time.time() - heartbeat_path.stat().st_mtime if heartbeat_path.exists() else 10 ** 9
        if (not heartbeat or age > 120 or heartbeat.get("version") != PLUGIN_VERSION
                or (pids is not None and heartbeat.get("pid") not in pids)):
            print(json.dumps({
                "status": "blocked",
                "message": "检测到 FairyGUI 编辑器正在运行，但自动化插件未加载或版本不匹配。请重启一次编辑器；插件只在打开工程时加载。"
            }, ensure_ascii=True))
            return 2
    else:
        proc = subprocess.Popen([str(editor), str(ui_file)], cwd=str(editor.parent))
        launched = True
        if wait_for_heartbeat(ui_dir, None, min(args.timeout, 90), proc) is None:
            if proc.poll() is None:
                proc.terminate()
            print(json.dumps({
                "status": "blocked",
                "message": "编辑器已启动但自动化插件没有写出心跳。请确认工程已打开，插件目录未被禁用。",
                "editor": str(editor)
            }, ensure_ascii=True))
            return 2

    request = {
        "id": request_id,
        "createdUtc": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()),
        "action": "refresh" if args.refresh_only else "publish",
        "packages": packages,
        "refreshBefore": not args.no_refresh,
        "descOnly": args.desc_only,
        "quit": launched and not args.keep_editor,
    }
    if args.no_codegen:
        request["genCode"] = False
    write_json(request_path, request)

    started_at = time.time()
    result = wait_for_result(result_path, request_id, args.timeout, proc)

    if launched and proc is not None and proc.poll() is None and not args.keep_editor:
        try:
            proc.wait(timeout=10)
        except subprocess.TimeoutExpired:
            proc.terminate()

    if result is None:
        print(json.dumps({
            "status": "blocked",
            "message": "等待编辑器结果超时；检查编辑器控制台、.agent/fgui-result.json 和是否仍开着未保存文档。",
            "request": request,
            "editor": str(editor)
        }, ensure_ascii=True))
        return 2

    if args.refresh_only:
        refreshed = next((step.get("packages", []) for step in result.get("steps", [])
                          if step.get("step") == "refresh"), [])
        print(json.dumps({
            "status": "refreshed" if result.get("ok") else "failed",
            "editor": str(editor),
            "launched": launched,
            "refreshed": refreshed,
            "result": result,
        }, ensure_ascii=True, indent=2))
        return 0 if result.get("ok") else 1

    problems, details = verify_outputs(ui_dir, packages, result, started_at)
    registered = []
    register_warning = None
    if result.get("ok") and not args.no_register_binders and not args.no_codegen:
        generated = [item["name"] for item in result.get("packages", [])
                     if item.get("isSuccess") and item.get("genCode")]
        registered, register_warning = register_binders(project, generated)

    report = {
        "status": "published" if result.get("ok") and not problems else "failed",
        "editor": str(editor),
        "launched": launched,
        "packages": packages,
        "refreshed": next((step.get("packages", []) for step in result.get("steps", [])
                           if step.get("step") == "refresh"), []),
        "verification": {"problems": problems, "files": details},
        "registeredBinders": registered,
        "request": request,
        "result": result,
    }
    if register_warning:
        report["registerWarning"] = register_warning
    print(json.dumps(report, ensure_ascii=True, indent=2))
    return 0 if report["status"] == "published" else 1


if __name__ == "__main__":
    sys.exit(main())
