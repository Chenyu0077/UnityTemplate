# Workflow scripts

The workflow and regression tests use the Python 3.11+ standard library only;
there is nothing to install for `.opencode/scripts/`.

- `workflow.py` — project entry point (`doctor`, `check`, `verify`, `unity`, ...).
- `unity screenshot` — capture runtime evidence: composed camera render (scene + FairyGUI UI),
  offscreen so the window need not be focused; `--world` enters the `Demo` scene and
  `--panel <Name>` opens registered or auto-discovered `BaseView` panels first.
- `unity playtest` — optional on-demand PlayMode interaction primitive (`click_ui`, `key`,
  `mouse_click`, `mouse_scroll`, `time_scale`, `open_panel`) paired with `unity query get_game_state`.
- `chat_visual.py` — turn a screenshot PNG into an inline Orca chat visual (data: URL page) and
  print the `::orca-visual{...}` reply tag. JPEG re-encoding needs Windows PowerShell;
  other systems fall back to the PNG when it fits.
- `sync_agents.py` — regenerate Codex mirrors (`.codex/agents`, `.codex/config.toml`) and
  Antigravity mirrors (`.agents/agents`, `.agents/skills`, `.agents/mcp_config.json`) from
  `.opencode/agents`, `.opencode/skills` and `.opencode/opencode.jsonc`; `--check` detects drift.
- `sync_zengine_skill.py` — split `Docs/05-参考/ZEngine/zengine-api.md` into per-module
  `zengine-dev/references/*.md` files; `--check` detects drift.
- `rename_project.py` — derive a new project from this template (renames Unity folder/`.sln`,
  updates configs/docs/Publish.json/ProjectSettings, and re-runs `sync_agents.py` + `workflow.py check`).
- `workflow_lib/` — transport, Unity policies, approvals, evidence and checks:
  `pipeline.py` (response contracts), `unity.py` (command facade), `screenshots.py`
  (capture + PNG checks), `playmode.py` (play-mode transitions), `scenario.py`
  (validation-driver handshake).

PyYAML is optional and only used by the external skill-creator `quick_validate.py`
utility, not by this project's workflow.
