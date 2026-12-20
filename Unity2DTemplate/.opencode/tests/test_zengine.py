"""ZEngine reference generation; uses temporary projects and never the live repository."""

import sys
import tempfile
from pathlib import Path
import unittest

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "scripts"))

from workflow_lib import zengine
from workflow_lib.core import Context, WorkflowError, write_json

DOCUMENT = """# ZEngine API 文档

## 目录

- [核心](#核心)

## 架构概述

架构正文。

## 核心 — ZEngineMain

核心正文。
"""


class ZEngineCase(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.addCleanup(self.temporary.cleanup)
        self.root = (Path(self.temporary.name) / "Unity2DTemplate").resolve()
        for folder in ("Assets", "Packages", "ProjectSettings", ".opencode"):
            (self.root / folder).mkdir(parents=True, exist_ok=True)
        write_json(self.root / ".opencode/workflow.json", {"solution": "Unity2DTemplate.sln", "tests": {}})
        self.context = Context(self.root)
        self.write_doc(DOCUMENT)

    def write_doc(self, text):
        path = self.root / zengine.SOURCE
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8")

    def test_sync_splits_sections_and_skips_toc(self):
        result = zengine.sync(self.context)
        self.assertEqual(result["sections"], 2)
        architecture = (self.root / zengine.TARGET / "architecture.md").read_text(encoding="utf-8")
        self.assertIn("架构正文", architecture)
        self.assertIn("请勿手改", architecture)
        self.assertFalse((self.root / zengine.TARGET / "目录.md").exists())
        self.assertEqual(zengine.check(self.context)["sections"], 2)

    def test_check_reports_missing_and_stale(self):
        with self.assertRaisesRegex(WorkflowError, "Missing generated ZEngine references"):
            zengine.check(self.context)
        zengine.sync(self.context)
        target = self.root / zengine.TARGET / "core.md"
        target.write_text("hand edit\n", encoding="utf-8")
        with self.assertRaisesRegex(WorkflowError, "Stale generated ZEngine reference"):
            zengine.check(self.context)

    def test_unknown_section_requires_mapping(self):
        self.write_doc(DOCUMENT + "\n## 未登记章节\n\n正文。\n")
        with self.assertRaisesRegex(WorkflowError, "Unmapped ZEngine API section"):
            zengine.plan(self.context)

    def test_sync_refuses_unmanaged_directory(self):
        (self.root / zengine.TARGET).mkdir(parents=True)
        (self.root / zengine.TARGET / "notes.md").write_text("hand written", encoding="utf-8")
        with self.assertRaisesRegex(WorkflowError, "Refusing to manage"):
            zengine.sync(self.context)


if __name__ == "__main__":
    unittest.main()
