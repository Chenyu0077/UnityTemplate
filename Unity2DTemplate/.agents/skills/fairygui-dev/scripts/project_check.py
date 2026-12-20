"""只读检查项目 FairyGUI 源工程和发布前提，不启动编辑器或写入资源。"""

import argparse
import glob
import json
import os
from pathlib import Path
import re
import shutil
import sys
import xml.etree.ElementTree as ET


EDITOR_PATTERNS = tuple(
    pattern
    for drive in "CDEFGHIJKLMNOPQRSTUVWXYZ"
    for pattern in (
        rf"{drive}:\FairyGUI-Editor*\FairyGUI-Editor\FairyGUI-Editor.exe",
        rf"{drive}:\Program Files\FairyGUI*\FairyGUI-Editor\FairyGUI-Editor.exe",
        rf"{drive}:\Program Files (x86)\FairyGUI*\FairyGUI-Editor\FairyGUI-Editor.exe",
    )
)


def find_editor(explicit=None):
    """按参数、环境变量、PATH 和常见安装目录的顺序定位编辑器。"""
    for candidate in (explicit, os.environ.get('FAIRYGUI_EDITOR_PATH')):
        if candidate and Path(candidate).is_file():
            return Path(candidate).resolve()
    for name in ('FairyGUI-Editor.exe', 'FairyEditor.exe'):
        found = shutil.which(name)
        if found:
            return Path(found).resolve()
    for pattern in EDITOR_PATTERNS:
        for match in glob.glob(pattern):
            if Path(match).is_file():
                return Path(match).resolve()
    return None


def project_root(explicit=None):
    """从显式参数或脚本位置寻找 Unity 工程，避免依赖当前工作目录。"""
    if explicit:
        path = Path(explicit).resolve()
        if not (path / 'ProjectSettings/ProjectVersion.txt').is_file():
            raise ValueError('指定目录不是 Unity 工程：' + str(path))
        return path
    for path in Path(__file__).resolve().parents:
        if (path / 'ProjectSettings/ProjectVersion.txt').is_file():
            return path
        if not (path / '.opencode').is_dir():
            continue
        for child in path.iterdir():
            if child.is_dir() and (child / 'ProjectSettings/ProjectVersion.txt').is_file():
                return child
    raise ValueError('找不到 Unity 工程，请使用 --project')


def inspect(project, ui_project=None, editor=None, packages=None):
    """返回真实检查结果；blockers 只阻止依赖它们的发布或加载阶段。"""
    project = Path(project).resolve()
    ui_file = Path(ui_project).resolve() if ui_project else project.parent / 'UIProject/UIProject.fairy'
    expected = project / 'Assets/GameAssets/UI/FGUI'
    result = {'project': str(project), 'ui_project': str(ui_file),
              'expected_output': str(expected), 'packages': [], 'blockers': [], 'warnings': []}
    blocked = result['blockers']
    if not ui_file.is_file():
        blocked.append('找不到 FairyGUI 设计工程')
    else:
        ET.parse(ui_file)
    settings_file = ui_file.parent / 'settings/Publish.json'
    if settings_file.is_file():
        settings = json.loads(settings_file.read_text(encoding='utf-8-sig'))
        raw = settings.get('path', '')
        output = (ui_file.parent / raw).resolve() if raw else None
        result['configured_output'] = str(output) if output else None
        if output != expected.resolve():
            blocked.append('设计工程的发布目录与当前项目发布目录不一致')
        if settings.get('codeGeneration', {}).get('allowGenCode'):
            result['code_generation'] = settings.get('codeGeneration')
        else:
            result['warnings'].append('未启用绑定代码生成；typed MVC 需要 codeGeneration.allowGenCode 与包级 genCode')
    else:
        blocked.append('缺少发布配置 settings/Publish.json')
    package_files = sorted((ui_file.parent / 'assets').glob('*/package.xml'))
    if not package_files:
        blocked.append('源工程中未发现 package.xml')
    selected = set(packages or [])
    found = set()
    for package_file in package_files:
        name = package_file.parent.name
        found.add(name)
        if selected and name not in selected:
            continue
        package = ET.parse(package_file).getroot()
        package_id = package.get('id') or ''
        if len(package_id) != 8:
            result['warnings'].append(name + ' 的包 ID 必须是 8 位：' + package_id)
        items = package.findall('./resources/*')
        missing = []
        ids = set()
        for item in items:
            if item.tag == 'folder':
                continue
            identifier = item.get('id')
            if identifier and identifier in ids:
                blocked.append(name + ' 存在重复资源 ID：' + identifier)
            ids.add(identifier)
            relative = item.get('path', '/').lstrip('/\\')
            source = package_file.parent / relative / item.get('name', '')
            if not source.is_file():
                missing.append(str(source))
        registered = sum(item.tag == 'component' for item in items)
        components = [str(p.relative_to(package_file.parent)) for p in package_file.parent.rglob('*.xml') if p != package_file]
        result['packages'].append({'name': name, 'id': package.get('id'),
                                   'registered_components': registered, 'component_xml': components,
                                   'missing_resources': missing})
        if missing:
            blocked.append(name + ' 存在已登记但缺失的源资源')
        if not registered and not components:
            published = expected / (name + '_fui.bytes')
            message = name + ' 没有组件源文件'
            if published.exists() and not any(item.tag != 'folder' for item in items):
                blocked.append(message + '，但已有发布包；禁止空包覆盖')
            else:
                result['warnings'].append(message + '；资源包可合法地只含图片')
    for name in sorted(selected - found):
        blocked.append('未发现目标源包：' + name)
    constants = [project / 'Assets/Plugins/ZEngine/Runtime/Config/GameAssetPaths.cs',
                 project / 'Assets/GameScripts/Runtime/Core/AssetPaths.cs']
    result['runtime_paths'] = {}
    for path in constants:
        content = path.read_text(encoding='utf-8-sig') if path.is_file() else ''
        match = re.search(r'\bFGUIPath\s*=\s*"([^"]+)"', content)
        value = match.group(1) if match else None
        result['runtime_paths'][str(path.relative_to(project))] = value
        if value != 'UI/FGUI/':
            blocked.append(str(path.relative_to(project)) + ' 的 FGUIPath 与发布目录不一致，需核对实际加载方式')
    collector = project / 'Assets/Settings/AssetBundleCollectorSetting.asset'
    collected = collector.is_file() and 'CollectPath: Assets/GameAssets/UI/FGUI' in collector.read_text(encoding='utf-8-sig')
    result['collector_mentions_output'] = collected
    if not collected:
        blocked.append('未在当前收集配置中发现 UI/FGUI 目录，需检查实际 YooAsset 收集项')
    deps = project / 'Assets/GameAssets/Configs/UI/UIConfig.json'
    if deps.is_file():
        result['dependencies'] = json.loads(deps.read_text(encoding='utf-8-sig'))
    else:
        blocked.append('缺少包依赖配置 UIConfig.json')
    plugin = ui_file.parent / 'plugins/fgui-automation/main.js' if ui_file.is_file() else None
    result['automation_plugin'] = str(plugin) if plugin and plugin.is_file() else None
    if not result['automation_plugin']:
        result['warnings'].append('未发现全自动发布插件 plugins/fgui-automation；需要手写发布请求或改用编辑器界面发布')
    editor_path = find_editor(editor)
    result['editor'] = str(editor_path) if editor_path else None
    if not editor_path:
        blocked.append('未找到编辑器；用 --editor 或 FAIRYGUI_EDITOR_PATH 指定实际可执行文件')
    result['status'] = 'blocked' if blocked else 'ready'
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--project')
    parser.add_argument('--ui-project', help='FairyGUI .fairy 文件')
    parser.add_argument('--editor', help='实际编辑器可执行文件；仅检查存在性，不运行')
    parser.add_argument('--package', action='append', help='仅检查指定源包，可重复；依赖包应一并指定')
    args = parser.parse_args()
    try:
        result = inspect(project_root(args.project), args.ui_project, args.editor, args.package)
        print(json.dumps(result, ensure_ascii=True, indent=2))
        return 2 if result['blockers'] else 0
    except (ValueError, OSError, ET.ParseError) as error:
        print(json.dumps({'status': 'error', 'message': str(error)}, ensure_ascii=True), file=sys.stderr)
        return 1


if __name__ == '__main__':
    sys.exit(main())
