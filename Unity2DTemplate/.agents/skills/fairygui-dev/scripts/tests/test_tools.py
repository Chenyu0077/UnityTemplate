"""验证生成器的非覆盖行为及发布前检对真实文件状态的判断。"""

import copy
import json
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from generate_mvc import generate
from project_check import inspect, project_root


class SkillToolsTests(unittest.TestCase):
    def setUp(self):
        # 在工程 Temp 内隔离测试，兼容桌面沙箱对系统临时目录的访问限制。
        scratch = project_root() / 'Temp'
        scratch.mkdir(exist_ok=True)
        self.temporary = tempfile.TemporaryDirectory(prefix='FairyGuiSkillTest-', dir=scratch)
        if not Path(self.temporary.name).resolve().is_relative_to(scratch.resolve()):
            raise ValueError('测试临时目录越出工程 Temp')
        self.root = Path(self.temporary.name) / 'Unity2DTemplate'
        self.put(self.root / 'ProjectSettings/ProjectVersion.txt', 'm_EditorVersion: 2022.3.62f3')
        self.spec = {'module': 'Crafting', 'name': 'Crafting', 'package': 'Crafting',
                     'component': 'CraftingView', 'base': 'view', 'layer': 'Middle_Layer',
                     'bindings': [{'property': 'CloseButton', 'type': 'GButton',
                                   'path': 'layout/closeButton', 'close': True}]}

    def tearDown(self):
        self.temporary.cleanup()

    @staticmethod
    def put(path, text):
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding='utf-8')

    def test_preview_does_not_create_script_directories(self):
        result = generate(self.spec, self.root)
        self.assertEqual(len(result['files']), 3)
        self.assertFalse((self.root / 'Assets').exists())

    def test_write_creates_three_files_and_preserves_existing_meta(self):
        meta = self.root / 'Assets/GameScripts/Runtime/UI/Crafting/View/CraftingView.cs.meta'
        self.put(meta, 'guid: stable-guid')
        result = generate(self.spec, self.root, True)
        self.assertEqual(len(list(self.root.rglob('*.cs'))), 3)
        self.assertTrue(all(Path(p).is_file() for p in result['files']))
        self.assertEqual(meta.read_text(encoding='utf-8'), 'guid: stable-guid')

    def test_existing_later_target_prevents_all_writes(self):
        existing = self.root / 'Assets/GameScripts/Runtime/UI/Crafting/Model/CraftingModel.cs'
        self.put(existing, 'user implementation')
        with self.assertRaises(FileExistsError):
            generate(self.spec, self.root, True)
        self.assertEqual(list(self.root.rglob('*.cs')), [existing])
        self.assertEqual(existing.read_text(encoding='utf-8'), 'user implementation')

    def test_directory_traversal_and_source_injection_are_rejected(self):
        for field, value in [('module', '../Outside'), ('name', 'class'), ('package', 'X"; injected'),
                             ('component', 'X\nOther'), ('layer', 'InvalidLayer')]:
            with self.subTest(field=field):
                spec = copy.deepcopy(self.spec)
                spec[field] = value
                with self.assertRaises(ValueError):
                    generate(spec, self.root, True)
        self.assertFalse((self.root / 'Assets').exists())

    def test_bad_bindings_fail_before_creating_any_files(self):
        for update in [{'property': 'Initialize'}, {'path': 'layout//button'}, {'path': '../button'},
                       {'type': 'Unsupported'}, {'close': 'true'}, {'type': 'GList'}]:
            with self.subTest(update=update):
                spec = copy.deepcopy(self.spec)
                spec['bindings'][0].update(update)
                with self.assertRaises(ValueError):
                    generate(spec, self.root, True)
        self.assertFalse((self.root / 'Assets').exists())

    def test_unsupported_base_is_rejected_before_writing(self):
        for base in ['menu', 'unknown']:
            with self.subTest(base=base):
                spec = dict(self.spec, base=base, layer='Window_Layer')
                with self.assertRaises(ValueError):
                    generate(spec, self.root, True)
        self.assertFalse((self.root / 'Assets').exists())

    def test_window_accepts_explicit_close_binding_and_requires_window_layer(self):
        spec = dict(self.spec, base='window', layer='Middle_Layer')
        with self.assertRaises(ValueError):
            generate(spec, self.root, True)
        spec['layer'] = 'Window_Layer'
        result = generate(spec, self.root, True)
        self.assertEqual(len(result['files']), 3)

    def test_duplicate_binding_is_rejected(self):
        self.spec['bindings'].append(dict(self.spec['bindings'][0], close=False))
        with self.assertRaises(ValueError):
            generate(self.spec, self.root, True)

    def write_generated_fixture(self):
        folder = self.root / 'Assets/GameScripts/Runtime/AutoGenerate/FGUI/Crafting'
        self.put(folder / 'UICraftingView.cs',
                 'namespace GameScripts.Generate.FGUI.Crafting {\n'
                 '  public partial class UICraftingView : GComponent {\n'
                 '    public UICraftingPanel m_layout;\n'
                 '  }\n}\n')
        self.put(folder / 'UICraftingPanel.cs',
                 'namespace GameScripts.Generate.FGUI.Crafting {\n'
                 '  public partial class UICraftingPanel : GComponent {\n'
                 '    public GButton m_closeButton;\n'
                 '  }\n}\n')
        return folder

    def test_typed_mode_uses_generated_member_chain(self):
        self.write_generated_fixture()
        spec = copy.deepcopy(self.spec)
        spec['bindingMode'] = 'typed'
        spec['bindings'][0].pop('type')
        generate(spec, self.root, True)
        view = self.root / 'Assets/GameScripts/Runtime/UI/Crafting/View/CraftingView.cs'
        text = view.read_text(encoding='utf-8')
        self.assertIn('using GameScripts.Generate.FGUI.Crafting;', text)
        self.assertIn('private UICraftingView Typed => _view as UICraftingView;', text)
        self.assertIn('Typed.m_layout.m_closeButton', text)
        self.assertIn('public GButton CloseButton { get; private set; }', text)

    def test_typed_mode_requires_generated_entry_class(self):
        spec = copy.deepcopy(self.spec)
        spec['bindingMode'] = 'typed'
        with self.assertRaises(ValueError):
            generate(spec, self.root, True)
        self.assertFalse((self.root / 'Assets/GameScripts/Runtime/UI/Crafting').exists())

    def test_generated_model_and_controller_wire_changed_event(self):
        generate(self.spec, self.root, True)
        model = self.root / 'Assets/GameScripts/Runtime/UI/Crafting/Model/CraftingModel.cs'
        controller = self.root / 'Assets/GameScripts/Runtime/UI/Crafting/Controller/CraftingController.cs'
        self.assertIn('public event Action Changed;', model.read_text(encoding='utf-8'))
        controller_text = controller.read_text(encoding='utf-8')
        self.assertIn('_data.Changed += Refresh;', controller_text)
        self.assertIn('_data.Changed -= Refresh;', controller_text)

    def test_generated_files_contain_no_unreplaced_placeholders(self):
        generate(self.spec, self.root, True)
        for path in (self.root / 'Assets/GameScripts/Runtime/UI/Crafting').rglob('*.cs'):
            self.assertNotIn('@@', path.read_text(encoding='utf-8'), str(path))

    def test_missing_template_directory_fails_before_writing(self):
        with self.assertRaises(ValueError):
            generate(self.spec, self.root, True, self.root / 'missing-templates')
        self.assertFalse((self.root / 'Assets/GameScripts/Runtime/UI/Crafting').exists())

    def test_publish_verification_rejects_stale_or_invalid_bytes(self):
        from publish_fgui import verify_outputs
        ui = self.root.parent / 'UIProject'
        self.put(ui / 'assets/Main/package.xml', '<packageDescription><resources>'
                 '<image id="img" name="Bg.png" path="/Res/"/>'
                 '</resources></packageDescription>')
        output = self.root / 'out'
        self.put(output / 'Main_fui.bytes', 'FGUI')
        self.put(output / 'Main_atlas0.png', 'png')
        old = output / 'Main_fui.bytes'
        old.touch()
        import os
        os.utime(old, (1, 1))
        result = {'packages': [{'name': 'Main', 'isSuccess': True, 'useAtlas': True,
                                'output': str(output), 'genCode': False}]}
        problems, details = verify_outputs(ui, ['Main'], result, 1000)
        self.assertTrue(any('时间早于' in item for item in problems))
        self.assertEqual(details[0]['name'], 'Main')

        self.put(output / 'Main_fui.bytes', 'NOPE')
        os.utime(output / 'Main_fui.bytes', None)
        problems, _ = verify_outputs(ui, ['Main'], result, 0)
        self.assertTrue(any('二进制格式' in item for item in problems))

    def test_register_binders_is_idempotent(self):
        from publish_fgui import register_binders
        binder = self.root / 'Assets/GameScripts/Runtime/UI/Common/FGUIBinder.cs'
        self.put(binder, 'using GameScripts.Generate.FGUI.Common;\n\n'
                         'namespace GameScripts.UI\n{\n    public static class FGUIBinder\n    {\n'
                         '        public static void BindAll()\n        {\n'
                         '            CommonBinder.BindAll();\n        }\n    }\n}\n')
        added, warning = register_binders(self.root, ['Common', 'Crafting'])
        self.assertEqual(added, ['Crafting'])
        self.assertIsNone(warning)
        text = binder.read_text(encoding='utf-8')
        self.assertEqual(text.count('CraftingBinder.BindAll();'), 1)
        self.assertEqual(text.count('using GameScripts.Generate.FGUI.Crafting;'), 1)
        added, _ = register_binders(self.root, ['Common', 'Crafting'])
        self.assertEqual(added, [])
        self.assertEqual(binder.read_text(encoding='utf-8').count('CraftingBinder.BindAll();'), 1)

    def setup_publish_fixture(self):
        ui = self.root.parent / 'UIProject/UIProject.fairy'
        self.put(ui, '<projectDescription type="Unity"/>')
        output = self.root / 'Assets/GameAssets/UI/FGUI'
        self.put(ui.parent / 'settings/Publish.json', json.dumps({'path': str(output)}))
        source = ui.parent / 'assets/Main'
        self.put(source / 'package.xml', '<packageDescription id="main"><resources>'
                 '<component id="mainview" name="MainView.xml" path="/View/"/>'
                 '</resources></packageDescription>')
        self.put(source / 'View/MainView.xml', '<component size="1920,1080"/>')
        self.put(self.root / 'Assets/Plugins/ZEngine/Runtime/Config/GameAssetPaths.cs',
                 'public const string FGUIPath = "UI/FGUI/";')
        self.put(self.root / 'Assets/GameScripts/Runtime/Core/AssetPaths.cs',
                 'public const string FGUIPath = "UI/FGUI/";')
        self.put(self.root / 'Assets/Settings/AssetBundleCollectorSetting.asset',
                 'CollectPath: Assets/GameAssets/UI/FGUI')
        self.put(self.root / 'Assets/GameAssets/Configs/UI/UIConfig.json', '{"Main": []}')
        editor = self.root.parent / 'FairyEditor.exe'
        self.put(editor, 'fixture file; never executed')
        return ui, editor, source

    def test_preflight_reports_ready_without_writing_or_running_editor(self):
        ui, editor, _ = self.setup_publish_fixture()
        before = {str(p): p.read_bytes() for p in self.root.parent.rglob('*') if p.is_file()}
        result = inspect(project_root(self.root), ui, editor)
        self.assertEqual(result['status'], 'ready')
        after = {str(p): p.read_bytes() for p in self.root.parent.rglob('*') if p.is_file()}
        self.assertEqual(before, after)

    def test_preflight_detects_missing_registered_source(self):
        ui, editor, source = self.setup_publish_fixture()
        (source / 'View/MainView.xml').unlink()
        result = inspect(self.root, ui, editor)
        self.assertEqual(result['status'], 'blocked')
        self.assertEqual(len(result['packages'][0]['missing_resources']), 1)

    def test_selected_package_does_not_inspect_unrelated_empty_package(self):
        ui, editor, _ = self.setup_publish_fixture()
        self.put(ui.parent / 'assets/Unrelated/package.xml', '<packageDescription><resources/></packageDescription>')
        self.put(self.root / 'Assets/GameAssets/UI/FGUI/Unrelated_fui.bytes', 'old publish')
        self.assertEqual(inspect(self.root, ui, editor)['status'], 'blocked')
        self.assertEqual(inspect(self.root, ui, editor, ['Main'])['status'], 'ready')
        self.assertEqual(inspect(self.root, ui, editor, ['Absent'])['status'], 'blocked')

    def test_preflight_detects_publish_and_runtime_path_mismatch(self):
        ui, editor, _ = self.setup_publish_fixture()
        self.put(ui.parent / 'settings/Publish.json', '{"path": "old-output"}')
        self.put(self.root / 'Assets/Plugins/ZEngine/Runtime/Config/GameAssetPaths.cs',
                 'public const string FGUIPath = "FGUI/";')
        result = inspect(self.root, ui, editor)
        self.assertEqual(result['status'], 'blocked')
        self.assertGreaterEqual(len(result['blockers']), 2)

    def test_image_only_shared_package_can_be_published(self):
        ui, editor, _ = self.setup_publish_fixture()
        common = ui.parent / 'assets/Common'
        self.put(common / 'package.xml', '<packageDescription><resources>'
                 '<image id="button" name="Button.png" path="/Res/"/>'
                 '</resources></packageDescription>')
        self.put(common / 'Res/Button.png', 'fixture texture; never decoded')
        self.put(self.root / 'Assets/GameAssets/UI/FGUI/Common_fui.bytes', 'old publish')
        self.assertEqual(inspect(self.root, ui, editor)['status'], 'ready')


if __name__ == '__main__':
    unittest.main()
