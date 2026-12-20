"""Rename-script regressions: run against a temporary copy, never the live repository."""

import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

SCRIPT = Path(__file__).resolve().parents[1] / "scripts" / "rename_project.py"


def write(path: Path, text: str):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(text, encoding="utf-8")


class RenameProjectTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.addCleanup(self.temporary.cleanup)
        self.root = Path(self.temporary.name) / "repo"
        root = self.root
        write(root / ".opencode/workflow.json",
              json.dumps({"solution": "TemplateFixture.sln", "project": "TemplateFixture", "tests": {}}))
        write(root / ".opencode/opencode.jsonc",
              '{"mcp": {"servers": {"luban": {"command": ["dotnet", "TemplateFixture/Tools/Luban.Mcp/Luban.Mcp.dll"]}}}}')
        write(root / ".opencode/agents/developer.md",
              "---\ndescription: handle TemplateFixture work\n---\nlink [asmdef](../../TemplateFixture/Assets/GameScripts/Runtime/GameLogic.asmdef)\n")
        write(root / ".opencode/skills/demo/SKILL.md",
              "---\nname: demo\ndescription: demo skill for TemplateFixture\n---\n")
        write(root / ".opencode/skills/demo/agents/openai.yaml", 'short_description: "TemplateFixture demo"\n')
        write(root / "AGENTS.md", "# TemplateFixture workspace\n")
        write(root / "README.md", "# TemplateFixture\n")
        write(root / "Docs/README.md", "# TemplateFixture docs\n")
        write(root / "UIProject/settings/Publish.json",
              '{"path": "../TemplateFixture/Assets/GameAssets/UI/FGUI", "codeGeneration": {"codePath": "../TemplateFixture/Assets/GameScripts/Runtime/AutoGenerate/FGUI"}}')
        write(root / "UIProject/plugins/fgui-automation/package.json",
              '{"displayName": "TemplateFixture FairyGUI"}\n')
        write(root / ".gitignore", "/TemplateFixture/Library/\n")
        write(root / "TemplateFixture/Assets/keep.txt", "asset\n")
        write(root / "TemplateFixture/Packages/keep.txt", "package\n")
        write(root / "TemplateFixture/Tools/README.md", "dotnet publish -o <repo>/TemplateFixture/Tools/Luban.Mcp\n")
        write(root / "TemplateFixture/ProjectSettings/ProjectSettings.asset",
              "PlayerSettings:\n  companyName: Template\n  productName: TemplateFixture\n"
              "  applicationIdentifier:\n    Android: com.template.templatefixture\n"
              "    Standalone: com.template.templatefixture\n"
              "    iPhone: com.template.templatefixture\n")
        write(root / "TemplateFixture/Assets/GameScripts/Editor/Setup/TemplateBootstrap.cs",
              'PlayerSettings.productName = "TemplateFixture";\n')
        write(root / "TemplateFixture/TemplateFixture.sln", "solution\n")

    def run_script(self, *arguments):
        return subprocess.run([sys.executable, str(SCRIPT), "--root", str(self.root), *arguments],
                              capture_output=True, text=True)

    def test_renames_folder_configs_and_identifiers(self):
        result = self.run_script("--name", "MyGame", "--company", "Acme", "--bundle-id", "com.acme.mygame",
                                 "--skip-check")
        self.assertEqual(0, result.returncode, result.stderr)

        self.assertFalse((self.root / "TemplateFixture").exists())
        self.assertFalse((self.root / "MyGame/TemplateFixture.sln").exists())
        self.assertTrue((self.root / "MyGame/MyGame.sln").exists())

        config = json.loads((self.root / ".opencode/workflow.json").read_text(encoding="utf-8"))
        self.assertEqual("MyGame.sln", config["solution"])
        self.assertEqual("MyGame", config["project"])

        agent = (self.root / ".opencode/agents/developer.md").read_text(encoding="utf-8")
        self.assertIn("handle MyGame work", agent)
        self.assertIn("../../MyGame/Assets/GameScripts/Runtime/GameLogic.asmdef", agent)

        settings = (self.root / "MyGame/ProjectSettings/ProjectSettings.asset").read_text(encoding="utf-8")
        self.assertIn("companyName: Acme", settings)
        self.assertIn("productName: MyGame", settings)
        self.assertIn("Android: com.acme.mygame", settings)
        self.assertNotIn("TemplateFixture", settings)

        self.assertNotIn("TemplateFixture", (self.root / "README.md").read_text(encoding="utf-8"))
        self.assertNotIn("TemplateFixture", (self.root / ".gitignore").read_text(encoding="utf-8"))
        self.assertIn("MyGame", (self.root / "UIProject/settings/Publish.json").read_text(encoding="utf-8"))
        self.assertIn("MyGame/Tools/Luban.Mcp", (self.root / "MyGame/Tools/README.md").read_text(encoding="utf-8"))

    def test_dry_run_changes_nothing(self):
        result = self.run_script("--name", "MyGame", "--dry-run")
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertIn("rename folder", result.stdout)
        self.assertTrue((self.root / "TemplateFixture").is_dir())
        self.assertIn("TemplateFixture", (self.root / "README.md").read_text(encoding="utf-8"))

    def test_rejects_invalid_name(self):
        result = self.run_script("--name", "../escape", "--skip-check")
        self.assertEqual(2, result.returncode)
        self.assertTrue((self.root / "TemplateFixture").is_dir())


if __name__ == "__main__":
    unittest.main()
