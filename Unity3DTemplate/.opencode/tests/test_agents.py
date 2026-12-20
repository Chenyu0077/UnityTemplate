"""Cross-tool mirror generation; uses temporary projects and never the live repository."""

import json
import sys
import tempfile
import tomllib
from pathlib import Path
import unittest

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "scripts"))

from workflow_lib import agents
from workflow_lib.core import Context, WorkflowError, write_json


class AgentCase(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.addCleanup(self.temporary.cleanup)
        self.root = (Path(self.temporary.name) / "Unity3DTemplate").resolve()
        for folder in ("Assets", "Packages", "ProjectSettings", ".opencode/agents", ".opencode/skills/demo/scripts"):
            (self.root / folder).mkdir(parents=True, exist_ok=True)
        write_json(self.root / ".opencode/workflow.json", {"solution": "Unity3DTemplate.sln", "tests": {}})
        write_json(self.root / ".opencode/opencode.jsonc", {
            "mcp": {"servers": {"luban": {
                "type": "local",
                "command": ["dotnet", "Unity3DTemplate/Tools/Luban.Mcp/Luban.Mcp.dll"],
                "cwd": ".",
                "environment": {"LUBAN_DLL": "Unity3DTemplate/Tools/Luban/Luban.dll"},
            }}}})
        self.write_skill("demo", "# Demo\n\nFollow the demo workflow.\n")
        self.context = Context(self.root)
        self.write("developer", "处理示例任务，保持现有行为。")

    def write(self, name, description, mode="subagent", body="# 示例\n\n遵守仓库约定。\n"):
        (self.root / ".opencode/agents" / (name + ".md")).write_text(
            f"---\ndescription: {description}\nmode: {mode}\n---\n\n{body}", encoding="utf-8")

    def write_skill(self, name, text, extra=None):
        folder = self.root / ".opencode/skills" / name
        (folder / "SKILL.md").parent.mkdir(parents=True, exist_ok=True)
        (folder / "SKILL.md").write_text(f"---\nname: {name}\ndescription: demo skill\n---\n\n{text}",
                                         encoding="utf-8")
        for relative, content in (extra or {}).items():
            path = folder / relative
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text(content, encoding="utf-8")

    def test_sync_generates_codex_antigravity_skills_and_mcp(self):
        self.write_skill("demo", "# Demo\n", {"scripts/tool.py": "print('ok')\n"})
        (self.root / ".opencode/skills/demo/scripts/__pycache__").mkdir()
        (self.root / ".opencode/skills/demo/scripts/__pycache__/tool.cpython-314.pyc").write_bytes(b"pyc")

        result = agents.sync(self.context)
        self.assertEqual(result["definitions"], 1)
        self.assertEqual(result["mirrors"], 2)
        self.assertEqual(result["skills"], 1)
        self.assertEqual(result["mcpServers"], 1)
        self.assertFalse((self.root / ".claude").exists())

        codex = tomllib.loads((self.root / ".codex/agents/developer.toml").read_text(encoding="utf-8"))
        self.assertEqual(codex["name"], "developer")
        self.assertEqual(codex["description"], "处理示例任务，保持现有行为。")
        self.assertIn("# 示例", codex["developer_instructions"])

        antigravity = (self.root / ".agents/agents/developer.md").read_text(encoding="utf-8")
        self.assertTrue(antigravity.startswith('---\nname: "developer"\n'))
        self.assertIn("subagent: true\nmainAgent: false", antigravity)
        self.assertIn("处理示例任务", antigravity)
        self.assertIn("# 示例", antigravity)

        self.assertEqual("# Demo\n",
                         (self.root / ".agents/skills/demo/SKILL.md").read_text(encoding="utf-8").split("---\n\n")[-1])
        self.assertTrue((self.root / ".agents/skills/demo/scripts/tool.py").is_file())
        self.assertTrue((self.root / ".agents/skills/.sync-agents").is_file())
        self.assertFalse(list((self.root / ".agents/skills").rglob("*.pyc")))

        codex_config = tomllib.loads((self.root / ".codex/config.toml").read_text(encoding="utf-8"))
        server = codex_config["mcp_servers"]["luban"]
        self.assertEqual(server["command"], "dotnet")
        self.assertEqual(server["args"], ["Unity3DTemplate/Tools/Luban.Mcp/Luban.Mcp.dll"])
        self.assertEqual(server["env"]["LUBAN_DLL"], "Unity3DTemplate/Tools/Luban/Luban.dll")

        mcp = json.loads((self.root / ".agents/mcp_config.json").read_text(encoding="utf-8"))
        self.assertEqual(mcp["mcpServers"]["luban"]["command"], "dotnet")
        self.assertEqual(mcp["mcpServers"]["luban"]["cwd"], ".")

    def test_check_reports_missing_then_stale(self):
        with self.assertRaisesRegex(WorkflowError, "Missing generated mirror"):
            agents.check(self.context)
        agents.sync(self.context)
        self.assertEqual(agents.check(self.context)["definitions"], 1)
        target = self.root / ".agents/agents/developer.md"
        target.write_text(target.read_text(encoding="utf-8") + "hand edit\n", encoding="utf-8")
        with self.assertRaisesRegex(WorkflowError, "Stale generated mirror"):
            agents.check(self.context)

    def test_sync_refuses_to_overwrite_unmanaged_file(self):
        target = self.root / ".codex/agents/developer.toml"
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_text('name = "developer"\n', encoding="utf-8")
        with self.assertRaisesRegex(WorkflowError, "unmanaged file"):
            agents.sync(self.context)

    def test_sync_refuses_unmanaged_skills_directory(self):
        custom = self.root / ".agents/skills/custom/SKILL.md"
        custom.parent.mkdir(parents=True)
        custom.write_text("---\nname: custom\ndescription: mine\n---\n", encoding="utf-8")
        with self.assertRaisesRegex(WorkflowError, "unmanaged directory"):
            agents.sync(self.context)

    def test_sync_removes_mirrors_and_skill_files_after_rename(self):
        self.write("reviewer", "审查改动。")
        self.write_skill("extra", "# Extra\n", {"notes.md": "note\n"})
        agents.sync(self.context)
        (self.root / ".opencode/agents/reviewer.md").unlink()
        for path in sorted((self.root / ".opencode/skills/extra").rglob("*"), reverse=True):
            if path.is_file():
                path.unlink()
            else:
                path.rmdir()
        (self.root / ".opencode/skills/extra").rmdir()
        result = agents.sync(self.context)
        self.assertIn(".codex/agents/reviewer.toml", result["removed"])
        self.assertIn(".agents/agents/reviewer.md", result["removed"])
        self.assertIn(".agents/skills/extra/SKILL.md", result["removed"])
        self.assertFalse((self.root / ".agents/skills/extra").exists())
        self.assertFalse((self.root / ".codex/agents/reviewer.toml").exists())

    def test_non_subagent_or_missing_description_is_rejected(self):
        self.write("primary-agent", "主代理。", mode="primary")
        with self.assertRaisesRegex(WorkflowError, "only mode: subagent"):
            agents.renders(self.context)
        (self.root / ".opencode/agents/primary-agent.md").unlink()
        (self.root / ".opencode/agents/developer.md").write_text("---\nmode: subagent\n---\n\n正文\n",
                                                                 encoding="utf-8")
        with self.assertRaisesRegex(WorkflowError, "declare description"):
            agents.renders(self.context)

    def test_toml_delimiter_in_body_is_rejected(self):
        self.write("developer", "示例。", body="# 示例\n\n'''\n")
        with self.assertRaisesRegex(WorkflowError, "cannot contain"):
            agents.renders(self.context)


if __name__ == "__main__":
    unittest.main()
