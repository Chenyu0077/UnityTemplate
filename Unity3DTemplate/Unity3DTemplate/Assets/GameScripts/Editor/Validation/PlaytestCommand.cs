using System;
using System.Collections.Generic;
using FairyGUI;
using GameScripts.Core;
using GameScripts.Modules.Input;
using Unity.Pipeline.Commands;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace GameScripts.Editor.Validation
{
    /// <summary>
    /// 按需试玩原语：为 AI 提供只读运行态状态快照（<c>get_game_state</c>）与
    /// PlayMode 交互动作注入（<c>playtest_action</c>）。
    /// <para>仅在 Editor 程序集中编译，不影响正式构建；仅在被显式调用时工作，不改变常规开发流程。</para>
    /// </summary>
    public static class PlaytestCommand
    {
        private const int DefaultMaxUiNodes = 80;

        [CliCommand("get_game_state",
            "Read a structured runtime snapshot (scenes, GameFlow, camera, visible FairyGUI nodes).",
            MainThreadRequired = true)]
        public static GameStateSnapshot GetGameState(
            [CliArg("max_ui_nodes", "Maximum number of visible FairyGUI nodes to include (default 80).")]
            int maxUiNodes = DefaultMaxUiNodes)
        {
            int limit = maxUiNodes > 0 ? maxUiNodes : DefaultMaxUiNodes;
            var scenes = new List<string>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded) scenes.Add(scene.name);
            }

            Camera mainCamera = Camera.main;
            CameraSnapshot cameraSnapshot = mainCamera == null
                ? null
                : new CameraSnapshot
                {
                    name = mainCamera.name,
                    x = mainCamera.transform.position.x,
                    y = mainCamera.transform.position.y,
                    z = mainCamera.transform.position.z,
                    orthographic = mainCamera.orthographic,
                    orthographicSize = mainCamera.orthographicSize,
                    fieldOfView = mainCamera.fieldOfView,
                };

            var uiNodes = new List<UiNodeSnapshot>();
            if (Application.isPlaying && GRoot.inst != null)
                CollectUiNodes(GRoot.inst, string.Empty, uiNodes, limit);

            return new GameStateSnapshot
            {
                playing = Application.isPlaying,
                timeScale = Time.timeScale,
                frameCount = Time.frameCount,
                realtimeSinceStartup = Time.realtimeSinceStartup,
                activeScene = SceneManager.GetActiveScene().name,
                loadedScenes = scenes.ToArray(),
                launcherReady = GameLauncher.Instance != null && GameLauncher.Instance.IsReady,
                flowNode = GameFlow.Instance != null ? GameFlow.Instance.CurrentNodeName : string.Empty,
                camera = cameraSnapshot,
                uiNodes = uiNodes.ToArray(),
            };
        }

        [CliCommand("playtest_action",
            "Inject a PlayMode playtest action (click_ui, key, mouse_click, mouse_scroll, time_scale, open_panel).",
            MainThreadRequired = true)]
        public static PlaytestActionResult ExecuteAction(
            [CliArg("action", "Action kind: click_ui, key, mouse_click, mouse_scroll, time_scale, open_panel.")]
            string action,
            [CliArg("target", "Target FairyGUI node path/name/title (for click_ui) or panel name (for open_panel).")]
            string target = "",
            [CliArg("key", "Unity InputSystem Key name (for action=key, e.g. w, d, space, escape).")]
            string key = "",
            [CliArg("pressed", "Key/button pressed state (true=press, false=release).")]
            bool pressed = true,
            [CliArg("x", "Screen X coordinate in pixels (for mouse_click).")]
            float x = 0f,
            [CliArg("y", "Screen Y coordinate in pixels (for mouse_click).")]
            float y = 0f,
            [CliArg("value", "Numeric value (scroll delta for mouse_scroll, or scale for time_scale).")]
            float value = 0f)
        {
            if (!Application.isPlaying)
                throw new InvalidOperationException("playtest_action 仅可在 PlayMode 运行态调用。");
            if (string.IsNullOrWhiteSpace(action))
                throw new ArgumentException("必须指定 action。");

            string normalized = action.Trim().ToLowerInvariant();
            string detail;
            switch (normalized)
            {
                case "click_ui":
                    detail = ClickUi(target);
                    break;
                case "key":
                    detail = InjectKey(key, pressed);
                    break;
                case "mouse_click":
                    detail = InjectMouseClick(x, y, pressed);
                    break;
                case "mouse_scroll":
                    detail = InjectMouseScroll(value);
                    break;
                case "time_scale":
                    if (value < 0f || value > 20f)
                        throw new ArgumentOutOfRangeException(nameof(value), "time_scale 必须在 [0, 20] 范围内。");
                    Time.timeScale = value;
                    detail = $"Time.timeScale = {value:F2}";
                    break;
                case "open_panel":
                    if (string.IsNullOrWhiteSpace(target))
                        throw new ArgumentException("open_panel 需要提供 target 面板名。");
                    if (!ValidationScenarioDriver.OpenPanel(target.Trim(), out string error))
                        throw new InvalidOperationException(error);
                    detail = "已打开面板：" + target.Trim();
                    break;
                default:
                    throw new ArgumentException("不支持的 playtest action：" + action);
            }

            return new PlaytestActionResult
            {
                success = true,
                action = normalized,
                detail = detail,
                activeScene = SceneManager.GetActiveScene().name,
                flowNode = GameFlow.Instance != null ? GameFlow.Instance.CurrentNodeName : string.Empty,
                timeScale = Time.timeScale,
            };
        }

        private static string ClickUi(string target)
        {
            if (string.IsNullOrWhiteSpace(target))
                throw new ArgumentException("click_ui 需要提供 target（FGUI 节点路径、名称或按钮文字）。");
            if (GRoot.inst == null)
                throw new InvalidOperationException("FairyGUI GRoot 尚未初始化。");

            GObject found = FindUiNode(GRoot.inst, string.Empty, target.Trim());
            if (found == null)
                throw new InvalidOperationException("找不到可见的 FairyGUI 节点：" + target);

            found.onClick.Call();
            return $"已点击 UI：{found.name} ({found.GetType().Name})";
        }

        private static string InjectKey(string keyName, bool pressed)
        {
            if (string.IsNullOrWhiteSpace(keyName))
                throw new ArgumentException("key 动作需要提供 key 名称（如 w、d、space、escape）。");

            string normalized = keyName.Trim();
            if (!Enum.TryParse(normalized, true, out Key key) || key == Key.None)
                throw new ArgumentException("无法识别的按键名称：" + keyName);

            GameInput.IgnoreApplicationFocus = true;
            Keyboard keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            var state = new KeyboardState();
            if (pressed) state.Press(key);
            InputSystem.QueueStateEvent(keyboard, state);
            InputSystem.Update();
            return $"Keyboard.{key} -> {(pressed ? "pressed" : "released")}";
        }

        private static string InjectMouseClick(float x, float y, bool pressed)
        {
            GameInput.IgnoreApplicationFocus = true;
            Mouse mouse = Mouse.current ?? InputSystem.AddDevice<Mouse>();
            var state = new MouseState
            {
                position = new Vector2(x, y),
                buttons = (ushort)(pressed ? 1 : 0),
            };
            InputSystem.QueueStateEvent(mouse, state);
            InputSystem.Update();
            return $"Mouse ({x:F0}, {y:F0}) left={(pressed ? "down" : "up")}";
        }

        private static string InjectMouseScroll(float deltaY)
        {
            GameInput.IgnoreApplicationFocus = true;
            Mouse mouse = Mouse.current ?? InputSystem.AddDevice<Mouse>();
            InputSystem.QueueDeltaStateEvent(mouse.scroll, new Vector2(0f, deltaY));
            InputSystem.Update();
            return $"Mouse scroll deltaY={deltaY:F1}";
        }

        private static void CollectUiNodes(GComponent container, string prefix, List<UiNodeSnapshot> output, int limit)
        {
            if (container == null || !container.visible || output.Count >= limit) return;

            int count = container.numChildren;
            for (int i = 0; i < count && output.Count < limit; i++)
            {
                GObject child = container.GetChildAt(i);
                if (child == null || !child.visible) continue;

                string label = string.IsNullOrEmpty(child.name) ? $"[{i}]" : child.name;
                string path = string.IsNullOrEmpty(prefix) ? label : prefix + "/" + label;

                if (IsInterestingUiNode(child))
                {
                    Vector2 global = child.LocalToGlobal(Vector2.zero);
                    output.Add(new UiNodeSnapshot
                    {
                        path = path,
                        name = child.name ?? string.Empty,
                        type = child.GetType().Name,
                        text = ExtractText(child),
                        touchable = child.touchable,
                        screenX = global.x,
                        screenY = global.y,
                        width = child.width,
                        height = child.height,
                    });
                }

                if (child is GComponent nested)
                    CollectUiNodes(nested, path, output, limit);
            }
        }

        private static GObject FindUiNode(GComponent container, string prefix, string query)
        {
            if (container == null || !container.visible) return null;

            GObject byName = null;
            GObject byText = null;
            SearchUiNode(container, prefix, query, ref byName, ref byText, out GObject byPath);
            return byPath ?? byName ?? byText;
        }

        private static void SearchUiNode(
            GComponent container,
            string prefix,
            string query,
            ref GObject byName,
            ref GObject byText,
            out GObject byPath)
        {
            byPath = null;
            int count = container.numChildren;
            for (int i = 0; i < count; i++)
            {
                GObject child = container.GetChildAt(i);
                if (child == null || !child.visible) continue;

                string label = string.IsNullOrEmpty(child.name) ? $"[{i}]" : child.name;
                string path = string.IsNullOrEmpty(prefix) ? label : prefix + "/" + label;

                if (string.Equals(path, query, StringComparison.OrdinalIgnoreCase))
                {
                    byPath = child;
                    return;
                }

                if (byName == null && string.Equals(child.name, query, StringComparison.OrdinalIgnoreCase))
                    byName = child;

                if (byText == null && child is GButton button
                    && string.Equals(button.title, query, StringComparison.OrdinalIgnoreCase))
                    byText = button;

                if (child is GComponent nested)
                {
                    SearchUiNode(nested, path, query, ref byName, ref byText, out GObject nestedPath);
                    if (nestedPath != null)
                    {
                        byPath = nestedPath;
                        return;
                    }
                }
            }
        }

        private static bool IsInterestingUiNode(GObject obj)
        {
            return obj is GButton || obj is GTextField || obj is GTextInput
                   || obj is GSlider || obj is GComboBox || obj is GList;
        }

        private static string ExtractText(GObject obj)
        {
            if (obj is GButton button) return button.title ?? string.Empty;
            if (obj is GTextField text) return text.text ?? string.Empty;
            if (obj is GComboBox combo) return combo.text ?? string.Empty;
            return string.Empty;
        }
    }

    /// <summary>运行态游戏状态快照，供 AI 试玩时读取当前场景、相机与可见 UI。</summary>
    [Serializable]
    public sealed class GameStateSnapshot
    {
        public bool playing;
        public float timeScale;
        public int frameCount;
        public float realtimeSinceStartup;
        public string activeScene;
        public string[] loadedScenes;
        public bool launcherReady;
        public string flowNode;
        public CameraSnapshot camera;
        public UiNodeSnapshot[] uiNodes;
    }

    /// <summary>主相机位置与投影参数快照。</summary>
    [Serializable]
    public sealed class CameraSnapshot
    {
        public string name;
        public float x;
        public float y;
        public float z;
        public bool orthographic;
        public float orthographicSize;
        public float fieldOfView;
    }

    /// <summary>可见 FairyGUI 节点信息（路径、类型、文字与屏幕位置）。</summary>
    [Serializable]
    public sealed class UiNodeSnapshot
    {
        public string path;
        public string name;
        public string type;
        public string text;
        public bool touchable;
        public float screenX;
        public float screenY;
        public float width;
        public float height;
    }

    /// <summary>试玩动作执行回执。</summary>
    [Serializable]
    public sealed class PlaytestActionResult
    {
        public bool success;
        public string action;
        public string detail;
        public string activeScene;
        public string flowNode;
        public float timeScale;
    }
}
