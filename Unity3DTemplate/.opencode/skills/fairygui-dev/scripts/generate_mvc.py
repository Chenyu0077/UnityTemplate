"""根据真实组件绑定规格生成项目 MVC 骨架；默认预览，写入拒绝覆盖。

支持两种绑定方式：

* ``path``（默认，兼容旧面板）：按节点路径 ``GetChild``，不依赖生成代码；
* ``typed``（新面板推荐）：读取 FairyGUI 生成的 ``UI*.cs``，生成强类型成员链。

生成器只创建 View / Controller / Model 三个文件，不修改业务逻辑，也不覆盖已有实现。
"""

import argparse
from html import escape
import json
from pathlib import Path
import re
import sys

from project_check import project_root


TYPES = {'GComponent', 'GButton', 'GList', 'GLoader', 'GTextField', 'GRichTextField',
         'GTextInput', 'GSlider', 'GProgressBar', 'GComboBox', 'GImage', 'GGraph'}
TYPED_TYPES = TYPES | {'Controller', 'Transition'}
LAYERS = {'Background_Layer', 'Bottom_Layer', 'Middle_Layer', 'Top_Layer',
          'Window_Layer', 'Guide_Layer', 'Max_Layer'}
RESERVED = {'Initialize', 'OnComplete', 'OnRelease', 'Refresh', 'GetView', 'GetWindow',
            'Data', 'OnChanged', 'ID', 'ModelType', 'ControllerType', 'LayerType', 'LayerOrder',
            'IsSingleton', 'CanRemoved', 'Show', 'FindComponent', 'DisplayObject', 'IsModal',
            'CenterOnCreate', 'CloseOtherWindowsOnOpen', 'DragAreaName', 'BringToFront',
            'Typed'}
MEMBER_RE = re.compile(r'^\s*public\s+([A-Za-z_][\w.]*)\s+(m_[A-Za-z_]\w*)\s*;', re.MULTILINE)
CLASS_RE = re.compile(r'\bclass\s+([A-Za-z_]\w*)\s*:\s*[A-Za-z_][\w.]*')


def identifier(value, label):
    """限定生成的类名和属性名为大写开头的安全 C# 标识符。"""
    if not isinstance(value, str) or not re.fullmatch(r'[A-Z][A-Za-z0-9_]*', value):
        raise ValueError(label + ' 必须为大写英文字母开头的标识符')
    return value


def summary(text, indent=8):
    """生成多行中文 XML 文档注释，转义调用方提供的特殊字符。"""
    text = escape(' '.join(str(text).split()), quote=False)
    prefix = ' ' * indent
    return '\n'.join(prefix + line for line in ['/// <summary>', '/// ' + text, '/// </summary>'])


def generated_settings(project):
    """读取源工程发布配置，返回生成代码根目录、命名空间、成员前缀和类名前缀。"""
    project = Path(project).resolve()
    ui_project = project.parent / 'UIProject'
    settings_file = ui_project / 'settings/Publish.json'
    code_root = project / 'Assets/GameScripts/Runtime/AutoGenerate/FGUI'
    namespace = 'GameScripts.Generate.FGUI'
    member_prefix = 'm_'
    class_prefix = 'UI'
    if settings_file.is_file():
        try:
            settings = json.loads(settings_file.read_text(encoding='utf-8-sig'))
        except ValueError:
            settings = {}
        code = settings.get('codeGeneration') or {}
        raw_root = code.get('codePath')
        if raw_root:
            candidate = (ui_project / raw_root).resolve()
            if candidate.is_relative_to(project):
                code_root = candidate
        namespace = code.get('packageName') or namespace
        member_prefix = code.get('memberNamePrefix') or member_prefix
        class_prefix = code.get('classNamePrefix') or class_prefix
    return code_root, namespace, member_prefix, class_prefix


def load_generated_classes(project, package, class_prefix='UI'):
    """解析一个包的生成代码，返回 {类名: {成员名: 成员类型}}。"""
    code_root, namespace, member_prefix, _ = generated_settings(project)
    package_dir = code_root / package
    if not package_dir.is_dir():
        return {}, namespace, member_prefix
    classes = {}
    for path in sorted(package_dir.glob(class_prefix + '*.cs')):
        text = path.read_text(encoding='utf-8-sig')
        match = CLASS_RE.search(text)
        if not match:
            continue
        classes[match.group(1)] = {member: kind for kind, member in MEMBER_RE.findall(text)}
    return classes, namespace, member_prefix


def resolve_typed_path(classes, entry, path, member_prefix):
    """把节点路径解析成生成代码中的成员链，返回 (访问链, 最终类型)。"""
    if entry not in classes:
        raise ValueError('生成代码中找不到入口类 ' + entry + '；请先启用代码生成并发布该包')
    current = entry
    chain = []
    kind = 'GComponent'
    for part in path.split('/'):
        member = member_prefix + part
        members = classes.get(current, {})
        if member not in members:
            raise ValueError('生成代码中找不到 ' + current + '.' + member + '；绑定路径：' + path)
        kind = members[member]
        chain.append(member)
        current = kind
    return chain, kind


PLACEHOLDER_RE = re.compile(r'@@([A-Z_]+)@@')
TEMPLATE_DIR = Path(__file__).resolve().parent.parent / 'templates/mvc'


def render_template(template_dir, filename, values):
    """读取 C# 模板并替换 @@KEY@@ 占位符；缺失或残留时拒绝生成。"""
    path = Path(template_dir) / filename
    try:
        text = path.read_text(encoding='utf-8-sig')
    except OSError as error:
        raise ValueError('缺少 MVC 模板：' + str(path)) from error

    def replace(match):
        key = match.group(1)
        if key not in values:
            raise ValueError('模板占位符未提供：' + key + '（' + filename + '）')
        return str(values[key])

    result = PLACEHOLDER_RE.sub(replace, text)
    leftover = PLACEHOLDER_RE.findall(result)
    if leftover:
        raise ValueError('模板存在未替换占位符：' + ', '.join(leftover))
    return result


def render(spec, project, templates=None):
    """校验绑定契约并生成三个脚本内容，不触碰磁盘。"""
    template_dir = Path(templates).resolve() if templates else TEMPLATE_DIR
    if not isinstance(spec, dict):
        raise ValueError('绑定规格须为 JSON 对象')
    module = identifier(spec.get('module'), 'module')
    name = identifier(spec.get('name'), 'name')
    package = identifier(spec.get('package'), 'package')
    component = identifier(spec.get('component'), 'component')
    base = spec.get('base', 'view')
    if base not in {'view', 'window'}:
        raise ValueError('base 只能为 view 或 window')
    layer = spec.get('layer', 'Window_Layer' if base == 'window' else None)
    if layer not in LAYERS or base == 'window' and layer != 'Window_Layer':
        raise ValueError('layer 不合法；window 须使用 Window_Layer')
    mode = spec.get('bindingMode', 'path')
    if mode not in {'path', 'typed'}:
        raise ValueError('bindingMode 只能为 path 或 typed')

    bindings = spec.get('bindings', [])
    if not isinstance(bindings, list):
        raise ValueError('bindings 须为数组')

    classes, namespace, member_prefix = ({}, 'GameScripts.Generate.FGUI', 'm_')
    class_prefix = 'UI'
    if mode == 'typed':
        _, namespace, member_prefix, class_prefix = generated_settings(project)
        classes = load_generated_classes(project, package, class_prefix)[0]
        entry_class = class_prefix + component
        if entry_class not in classes:
            raise ValueError('缺少生成类 ' + entry_class + '；请先发布该包并开启代码生成，或改用 bindingMode=path')
    else:
        entry_class = class_prefix + component

    reserved = RESERVED | {name + 'View'}
    properties, assignments, clear = [], [], []
    typed_chain = []
    close = None
    for item in bindings:
        if not isinstance(item, dict):
            raise ValueError('每个 binding 须为对象')
        prop = identifier(item.get('property'), 'property')
        if prop in reserved:
            raise ValueError('重复或与基类冲突的属性：' + prop)
        reserved.add(prop)
        kind = item.get('type')
        path = item.get('path')
        allowed = TYPES if mode == 'path' else TYPED_TYPES
        if kind is not None and kind not in allowed:
            raise ValueError('不支持的组件类型：' + str(kind))
        if not isinstance(path, str) or any(not part or part in {'.', '..'} for part in path.split('/')) or '\\' in path:
            raise ValueError('path 须为入口下的非空子节点路径')
        if not isinstance(item.get('close', False), bool):
            raise ValueError('close 须为布尔值')

        if mode == 'typed':
            chain, resolved = resolve_typed_path(classes, entry_class, path, member_prefix)
            property_type = kind or resolved
            if not re.fullmatch(r'[A-Za-z_][\w.]*', property_type):
                raise ValueError('生成类型不合法：' + property_type)
            typed_chain.append('.'.join(['Typed'] + chain))
            assignments.append(f'            {prop} = {typed_chain[-1]}\n'
                               f'                ?? throw new InvalidOperationException("缺少组件：{path}");')
        else:
            if not kind:
                raise ValueError('path 模式必须提供 type')
            property_type = kind
            literal = json.dumps(path, ensure_ascii=False)
            assignments.append(f'            {prop} = FindComponent({literal}) as {kind}\n'
                               f'                ?? throw new InvalidOperationException("组件类型不匹配：" + {literal});')

        if item.get('close'):
            if property_type != 'GButton' and not property_type.startswith('UI'):
                raise ValueError('close 只适用于 GButton 或导出的按钮组件')
            if close is not None:
                raise ValueError('只允许一个按钮声明 close')
            close = prop

        properties.append(summary(item.get('summary') or ('界面组件：' + path + '。')) +
                          f'\n        public {property_type} {prop} {{ get; private set; }}')
        clear.append(f'            {prop} = null;')

    parent = {'view': 'BaseView', 'window': 'BaseWindow'}[base]
    layer_code = f'            LayerType = EUILayer.{layer};\n' if base == 'view' else ''
    typed_property = (f'\n        /// <summary>生成的入口组件；未调用 Binder.BindAll() 时为 null。</summary>\n'
                      f'        private {entry_class} Typed => _view as {entry_class};\n') if mode == 'typed' else ''
    typed_guard = (f'            if (Typed == null)\n'
                   f'                throw new InvalidOperationException(\n'
                   f'                    "{entry_class} 未注册；请在启动时调用 FGUIBinder.BindAll()。");\n\n') if mode == 'typed' else ''
    generated_using = f'using {namespace}.{package};\n' if mode == 'typed' else ''
    find_code = '''
        /// <summary>按入口组件下的节点路径查找子组件。</summary>
        private GObject FindComponent(string path)
        {
            GObject current = _view;
            foreach (string part in path.Split('/'))
            {
                var parent = current as GComponent;
                current = parent?.GetChild(part);
                if (current == null) throw new InvalidOperationException("缺少组件：" + path);
            }
            return current;
        }
''' if mode == 'path' and bindings else ''

    view_values = {
        'GENERATED_USING': generated_using,
        'VIEW_SUMMARY': summary(name + ' 面板的组件绑定与视觉刷新；交互由对应 Controller 处理。', 4),
        'NAME': name,
        'PARENT': parent,
        'TYPED_PROPERTY': typed_property,
        'PROPERTIES': chr(10).join(properties),
        'PACKAGE': package,
        'COMPONENT': component,
        'VIEW_INIT_SUMMARY': summary('配置包、入口组件和 MVC 类型；不在此阶段访问 UI 节点。'),
        'LAYER_CODE': layer_code,
        'VIEW_ONCOMPLETE_SUMMARY': summary('在源组件创建后绑定节点；此时不假定业务 Model 已初始化。'),
        'TYPED_GUARD': typed_guard,
        'ASSIGNMENTS': chr(10).join(assignments),
        'VIEW_REFRESH_SUMMARY': summary('根据当前界面数据更新表现；具体字段与视觉状态按面板需求补齐。'),
        'FIND_CODE': find_code,
        'VIEW_RELEASE_SUMMARY': summary('清理绑定引用和数据回调，再由基类释放显示对象与包资源。'),
        'CLEAR': chr(10).join(clear),
    }
    view = render_template(template_dir, 'View.cs.tmpl', view_values)

    model_values = {
        'MODEL_SUMMARY': summary(name + ' 面板的界面状态；只保存展示数据，不持有 FGUI 对象。', 4),
        'NAME': name,
        'MODEL_INIT_SUMMARY': summary('初始化本次界面数据；新增字段时在此设置默认值。'),
        'MODEL_RELEASE_SUMMARY': summary('回收时重置临时状态并清空事件，避免引用池复用旧数据。'),
    }
    model = render_template(template_dir, 'Model.cs.tmpl', model_values)

    bind = f'            _panel.{close}.onClick.Add(OnClose);\n' if close else ''
    unbind = f'                _panel.{close}.onClick.Remove(OnClose);\n' if close else ''
    close_method = '''
        private void OnClose(EventContext context)
        {
            UIManager.Instance.CloseView(_view.ID);
        }
''' if close else ''

    controller_values = {
        'CONTROLLER_SUMMARY': summary(name + ' 面板的事件绑定与数据刷新；具体操作接入既有业务系统。', 4),
        'NAME': name,
        'CONTROLLER_INIT_SUMMARY': summary('绑定界面事件并主动完成首次刷新，支持后续替换 Model。'),
        'BIND': bind,
        'CLOSE_METHOD': close_method,
        'CONTROLLER_RELEASE_SUMMARY': summary('对称解除事件，清理引用后归还控制器。'),
        'UNBIND': unbind,
    }
    controller = render_template(template_dir, 'Controller.cs.tmpl', controller_values)

    return module, {f'View/{name}View.cs': view, f'Controller/{name}Controller.cs': controller,
                    f'Model/{name}Model.cs': model}


def generate(spec, project, write=False, templates=None):
    """检查全部目标后再写入；失败只清理本次新建文件，不覆盖任何已有实现。"""
    module, contents = render(spec, project, templates)
    root = Path(project).resolve()
    expected = root / 'Assets/GameScripts/Runtime/UI'
    ui_root = expected.resolve()
    files = {ui_root / module / name: content for name, content in contents.items()}
    for path in files:
        if not path.resolve().is_relative_to(ui_root):
            raise ValueError('输出路径越出 Runtime/UI')
        if path.exists() or path.is_symlink():
            raise FileExistsError('目标已存在，拒绝覆盖：' + str(path))
    created = []
    if write:
        try:
            for path, content in files.items():
                path.parent.mkdir(parents=True, exist_ok=True)
                with path.open('x', encoding='utf-8', newline='\n') as stream:
                    created.append(path)
                    stream.write(content)
        except OSError:
            for path in created:
                path.unlink()
            raise
    return {'mode': 'written' if write else 'preview', 'files': [str(path) for path in files]}


def main():
    parser = argparse.ArgumentParser(description=__doc__,
                                     epilog='基础组件：' + ', '.join(sorted(TYPES)))
    parser.add_argument('--spec', required=True, help='UTF-8 JSON 绑定规格')
    parser.add_argument('--project', help='目标 Unity 工程，默认从脚本位置定位')
    parser.add_argument('--templates', help='MVC 模板目录，默认使用 skill 的 templates/mvc')
    parser.add_argument('--write', action='store_true', help='创建三个新文件；已有目标拒绝覆盖')
    args = parser.parse_args()
    try:
        spec = json.loads(Path(args.spec).read_text(encoding='utf-8-sig'))
        result = generate(spec, project_root(args.project), args.write, args.templates)
        print(json.dumps(result, ensure_ascii=True, indent=2))
        return 0
    except (ValueError, OSError) as error:
        print(json.dumps({'status': 'error', 'message': str(error)}, ensure_ascii=True), file=sys.stderr)
        return 1


if __name__ == '__main__':
    sys.exit(main())
