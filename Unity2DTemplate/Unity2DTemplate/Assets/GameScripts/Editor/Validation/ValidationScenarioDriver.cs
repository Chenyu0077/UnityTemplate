using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using GameScripts.Core;
using GameScripts.Demo;
using GameScripts.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using ZEngine.Manager.UI;

namespace GameScripts.Editor.Validation
{
    /// <summary>
    /// 校验截图场景驱动：读取仓库根 <c>.opencode/runs/screenshot-scenario.json</c>，
    /// 进入 PlayMode 后打开示例场景（<see cref="DemoNode"/>），按需打开模板面板，
    /// 然后写回 <c>screenshot-scenario-status.json</c> 供工作流判断“可以截图了”。
    /// <para>只有请求文件存在时才工作，平时手动 Play 不受影响；失败也会写状态，避免工作流干等。</para>
    /// </summary>
    [InitializeOnLoad]
    public static class ValidationScenarioDriver
    {
        private const string RequestName = "screenshot-scenario.json";
        private const string StatusName = "screenshot-scenario-status.json";

        private enum Stage
        {
            None,
            WaitFlow,
            WaitScene,
            Settle,
            Done,
            Failed,
        }

        private static ScenarioRequest _request;
        private static ScenarioStatus _status;
        private static Stage _stage = Stage.None;
        private static double _deadline;

        static ValidationScenarioDriver()
        {
            EditorApplication.update += Update;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                _request = null;
                _stage = Stage.None;
                TryLoadRequest();
                if (_request != null)
                {
                    _stage = Stage.WaitFlow;
                    WriteStatus("running", "wait-flow");
                }
            }
            else if (change == PlayModeStateChange.ExitingPlayMode)
            {
                _stage = Stage.None;
                _request = null;
                _status = null;
            }
        }

        private static void Update()
        {
            if (_stage == Stage.None || _stage == Stage.Done || _stage == Stage.Failed) return;
            if (!Application.isPlaying || _request == null) return;

            try
            {
                switch (_stage)
                {
                    case Stage.WaitFlow:
                        if (GameFlow.Instance == null || !GameFlow.Instance.IsRunning) return;
                        EnterDemo();
                        break;
                    case Stage.WaitScene:
                        if (!SceneManager.GetSceneByName(DemoNode.SceneName).isLoaded)
                        {
                            if (Now > _deadline) Fail("等待示例场景加载超时。");
                            return;
                        }
                        // 等一帧，确保场景内 MonoBehaviour.Start 已执行。
                        _stage = Stage.Settle;
                        _deadline = Now + 0.3;
                        break;
                    case Stage.Settle:
                        if (Now < _deadline) return;
                        ApplyActions();
                        break;
                }
            }
            catch (Exception error)
            {
                Fail(error.ToString());
            }
        }

        private static void EnterDemo()
        {
            if (SceneManager.GetSceneByName(DemoNode.SceneName).isLoaded)
            {
                _stage = Stage.Settle;
                _deadline = Now + 0.3;
                return;
            }

            if (!GameFlow.Instance.ChangeNode<DemoNode>())
            {
                Fail("无法进入示例场景（DemoNode 转换被拒绝）。");
                return;
            }

            WriteStatus("running", "entering-demo");
            _stage = Stage.WaitScene;
            _deadline = Now + 60;
        }

        private static readonly Dictionary<string, Func<bool>> CustomOpeners =
            new Dictionary<string, Func<bool>>(StringComparer.OrdinalIgnoreCase)
            {
                ["Template"] = OpenTemplate,
                ["Demo"] = OpenTemplate,
            };

        private static void ApplyActions()
        {
            if (!string.IsNullOrEmpty(_request.panel)
                && !string.Equals(_request.panel, "none", StringComparison.OrdinalIgnoreCase))
            {
                if (!OpenPanel(_request.panel.Trim(), out string error))
                {
                    Fail(error);
                    return;
                }
            }

            WriteStatus("running", "settle");
            // 直接进入 Done：模板场景没有需要等待的业务初始化。
            WriteReady();
        }

        /// <summary>
        /// 打开目标面板：优先走 <see cref="CustomOpeners"/>（适合需要注入示例数据的面板），
        /// 未登记时自动在已加载程序集中查找 <see cref="BaseView"/> 子类（匹配 <c>名称</c>、<c>名称View</c> 或完整类名）并调用 <c>UIManager.OpenViewSync</c>。
        /// </summary>
        internal static bool OpenPanel(string panelName, out string error)
        {
            if (CustomOpeners.TryGetValue(panelName, out Func<bool> opener))
            {
                if (opener())
                {
                    error = null;
                    return true;
                }

                error = $"自定义面板打开失败：{panelName}";
                return false;
            }

            if (UIManager.Instance == null)
            {
                error = "UIManager 尚未初始化，无法打开面板：" + panelName;
                return false;
            }

            List<Type> candidates = FindViewTypes(panelName);
            if (candidates.Count == 0)
            {
                error = $"找不到可打开的面板：{panelName}（请确认已继承 BaseView 具备无参构造，或在 ValidationScenarioDriver.CustomOpeners 中登记）";
                return false;
            }

            if (candidates.Count > 1)
            {
                error = $"面板名存在多个匹配：{panelName} -> {string.Join(", ", candidates.Select(t => t.FullName))}，请改用完整类名。";
                return false;
            }

            return OpenViewReflectively(candidates[0], out error);
        }

        private static List<Type> FindViewTypes(string panelName)
        {
            string withSuffix = panelName.EndsWith("View", StringComparison.OrdinalIgnoreCase)
                ? panelName
                : panelName + "View";

            var matches = new List<Type>();
            foreach (Type type in TypeCache.GetTypesDerivedFrom<BaseView>())
            {
                if (type.IsAbstract || type.IsGenericTypeDefinition) continue;
                if (type.GetConstructor(Type.EmptyTypes) == null) continue;

                if (string.Equals(type.FullName, panelName, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(type.Name, panelName, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(type.Name, withSuffix, StringComparison.OrdinalIgnoreCase))
                {
                    matches.Add(type);
                }
            }

            return matches;
        }

        private static bool OpenViewReflectively(Type viewType, out string error)
        {
            MethodInfo openMethod = typeof(UIManager)
                .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .FirstOrDefault(m => m.Name == nameof(UIManager.OpenViewSync)
                                     && m.IsGenericMethodDefinition
                                     && m.GetParameters().Length == 2);
            if (openMethod == null)
            {
                error = "未找到 UIManager.OpenViewSync<T>(BaseModel, Action<BaseView>)。";
                return false;
            }

            try
            {
                object opened = openMethod
                    .MakeGenericMethod(viewType)
                    .Invoke(UIManager.Instance, new object[] { null, null });
                if (opened == null)
                {
                    error = $"打开面板返回空实例：{viewType.Name}";
                    return false;
                }

                error = null;
                return true;
            }
            catch (TargetInvocationException invocationError)
            {
                Exception inner = invocationError.InnerException ?? invocationError;
                error = $"打开面板 {viewType.Name} 异常：{inner.Message}";
                return false;
            }
            catch (Exception exception)
            {
                error = $"打开面板 {viewType.Name} 异常：{exception.Message}";
                return false;
            }
        }

        private static bool OpenTemplate()
        {
            if (UIManager.Instance != null && UIManager.Instance.GetView<TemplateView>() != null)
                return true;

            try
            {
                var items = new List<TemplateItemData>
                {
                    new TemplateItemData("模板面板", "由 FGUI 包 Template 生成，示例数据来自 Luban 表。")
                };
                var launcher = GameLauncher.Instance;
                if (launcher?.Modules != null && launcher.Modules.TryGet(out DemoModule demo))
                {
                    foreach (var row in demo.Items)
                        items.Add(new TemplateItemData($"#{row.Id} {row.Name} ×{row.Count}", row.Desc));
                }

                TemplateDemo.Open(items);
                return true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("[ValidationScenario] 打开模板面板失败：" + error.Message);
                return false;
            }
        }

        private static void WriteReady()
        {
            _status.panel = _request.panel;
            WriteStatus("ready", "captured-ready");
            _stage = Stage.Done;
        }

        private static void Fail(string error)
        {
            _status.error = error;
            WriteStatus("failed", "failed");
            _stage = Stage.Failed;
            Debug.LogError("[ValidationScenario] " + error);
        }

        private static void WriteStatus(string state, string step)
        {
            if (_status == null) return;
            _status.state = state;
            _status.step = step;
            _status.updatedAt = DateTime.UtcNow.ToString("o");
            try
            {
                File.WriteAllText(StatusPath(), JsonUtility.ToJson(_status, true));
            }
            catch (Exception error)
            {
                Debug.LogWarning("[ValidationScenario] 状态写入失败：" + error.Message);
            }
        }

        private static void TryLoadRequest()
        {
            _status = new ScenarioStatus();
            string requestPath = RequestPath();
            if (requestPath == null || !File.Exists(requestPath)) return;
            string body;
            try
            {
                body = File.ReadAllText(requestPath);
                // 请求只消费一次：避免下一次手动 Play 又自动跳场景。
                File.Delete(requestPath);
                _request = JsonUtility.FromJson<ScenarioRequest>(body);
            }
            catch (Exception error)
            {
                Debug.LogWarning("[ValidationScenario] 请求解析失败：" + error.Message);
                _request = null;
                return;
            }

            if (_request == null) return;
            _status = new ScenarioStatus { nonce = _request.nonce, seed = _request.seed, panel = _request.panel };
        }

        private static double Now => EditorApplication.timeSinceStartup;

        private static string RequestPath() => ScenarioPath(RequestName);

        private static string StatusPath() => ScenarioPath(StatusName);

        /// <summary>从工程目录向上找到含 <c>.opencode</c> 的仓库根；找不到时返回 null。</summary>
        private static string ScenarioPath(string fileName)
        {
            DirectoryInfo folder = new DirectoryInfo(Application.dataPath).Parent;
            while (folder != null)
            {
                if (Directory.Exists(Path.Combine(folder.FullName, ".opencode")))
                    return Path.Combine(folder.FullName, ".opencode", "runs", fileName);
                folder = folder.Parent;
            }

            return null;
        }
    }

    [Serializable]
    public sealed class ScenarioRequest
    {
        public int schemaVersion;
        public string nonce;
        public int seed;
        public string panel;
    }

    [Serializable]
    public sealed class ScenarioStatus
    {
        public int schemaVersion = 1;
        public string nonce;
        public string state;
        public string step;
        public string error;
        public int seed;
        public string panel;
        public string updatedAt;
    }
}
