using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameScripts.Modules.Input
{
    /// <summary>按键覆盖配置的存储接口。默认通过项目 Archive 落盘，测试时可注入内存实现。</summary>
    public interface IInputBindingStore
    {
        string Load();
        void Save(string json);
    }

    /// <summary>管理运行时改键。覆盖数据只写入运行时副本，原始资源中的默认绑定保持不变；
    /// 校验或保存失败时回滚到修改前的状态，保证界面显示与存档一致。</summary>
    public sealed class InputBindingService : IDisposable
    {
        [Serializable] private sealed class SavedBindings { public int Version; public string Overrides; }
        private readonly InputActionAsset _asset;
        private readonly InputRouter _router;
        private readonly IInputBindingStore _store;
        private InputActionRebindingExtensions.RebindingOperation _operation;
        private IDisposable _scope;
        private InputAction _rebindingAction;
        private bool _restoreEnabled, _disposed;
        public string LastError { get; private set; }
        public bool IsRebinding => _operation != null;
        public event Action Changed;

        internal InputBindingService(InputActionAsset asset, InputRouter router, IInputBindingStore store)
        {
            _asset = asset ?? throw new ArgumentNullException(nameof(asset));
            _router = router ?? throw new ArgumentNullException(nameof(router));
            _store = store ?? throw new ArgumentNullException(nameof(store));
        }

        public InputAction GetAction(InputActionId id) => _asset.FindAction(id.ToString(), true);
        /// <summary>取某个操作当前生效绑定的显示名称（如 “Space”）。提示文案统一从这里生成，
        /// 界面订阅 Changed 后刷新，避免在代码里写死键名。</summary>
        public string GetDisplayString(InputActionId id, int bindingIndex = 0) => GetAction(id).GetBindingDisplayString(bindingIndex);

        public bool Load()
        {
            string backup = _asset.SaveBindingOverridesAsJson();
            try
            {
                string json = _store.Load();
                if (string.IsNullOrEmpty(json)) return true;
                var data = JsonUtility.FromJson<SavedBindings>(json);
                // 空字符串是 Input System 表示“无覆盖、使用默认”的合法结果；缺失字段才是错误配置。
                if (data == null || data.Version != 1 || data.Overrides == null)
                    throw new ArgumentException("不支持的按键配置版本或格式。");
                _asset.LoadBindingOverridesFromJson(data.Overrides);
                // 载入配置后仍要求菜单和取消都绑定着 Esc，避免坏配置导致玩家无法退出模态界面。
                if (!HasEscape(InputActionId.Cancel) || !HasEscape(InputActionId.OpenMenu))
                    throw new ArgumentException("按键配置缺少保留的 Esc 绑定。");
                _router.Reset();
                Changed?.Invoke();
                LastError = null;
                return true;
            }
            catch (Exception error) when (error is ArgumentException || error is InvalidOperationException)
            {
                _asset.LoadBindingOverridesFromJson(backup);
                LastError = error.Message;
                return false;
            }
        }

        public bool TryApply(InputActionId id, int bindingIndex, string path)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(InputBindingService));
            LastError = null;
            var action = GetAction(id);
            if (bindingIndex < 0 || bindingIndex >= action.bindings.Count || action.bindings[bindingIndex].isComposite)
                return Fail("请选择单个按键或移动方向。");
            string previous = action.bindings[bindingIndex].effectivePath;
            if (IsEscape(previous)) return Fail("Esc 固定用于菜单和取消。");
            if (string.IsNullOrWhiteSpace(path) || path[0] != '<' || path.IndexOf("/", StringComparison.Ordinal) < 0)
                return Fail("无效的按键。");
            if (IsEscape(path)) return Fail("Esc 固定用于菜单和取消。");
            string layout = InputControlPath.TryGetControlLayout(path);
            bool button = action.type == InputActionType.Button || action.bindings[bindingIndex].isPartOfComposite;
            string expected = button ? "Button" : action.expectedControlType;
            if (string.IsNullOrEmpty(layout) || (!string.IsNullOrEmpty(expected) && !InputSystem.IsFirstLayoutBasedOnSecond(layout, expected)))
                return Fail("该输入类型不适用于此操作。");
            // 只在“可能同时生效”的操作之间检查按键冲突；游玩和界面中分别生效的操作允许共用一个键。
            foreach (var other in _asset)
            {
                if (!Enum.TryParse(other.name, out InputActionId otherId) || !InputActions.CanRunTogether(id, otherId)) continue;
                for (int b = 0; b < other.bindings.Count; b++)
                {
                    if (ReferenceEquals(other, action) && b == bindingIndex) continue;
                    if (other.bindings[b].isComposite || !string.Equals(other.bindings[b].effectivePath, path, StringComparison.OrdinalIgnoreCase)) continue;
                    return Fail("此按键已被同时可用的操作占用：" + other.name);
                }
            }
            // 先备份当前覆盖；应用或保存失败时恢复，避免界面显示与实际存档不一致。
            string backup = _asset.SaveBindingOverridesAsJson();
            try
            {
                action.ApplyBindingOverride(bindingIndex, path);
                Save();
            }
            catch (Exception error)
            {
                _asset.LoadBindingOverridesFromJson(backup);
                return Fail(error.Message);
            }
            _router.Reset();
            Changed?.Invoke();
            return true;
        }

        public void RestoreDefaults()
        {
            CancelRebind();
            string backup = _asset.SaveBindingOverridesAsJson();
            try { _asset.RemoveAllBindingOverrides(); Save(); }
            catch { _asset.LoadBindingOverridesFromJson(backup); throw; }
            _router.Reset();
            LastError = null;
            Changed?.Invoke();
        }

        /// <summary>进入交互式改键：监听玩家按下的下一个键，用于单个按钮或 WASD 复合绑定中的单个方向。
        /// 录入期间屏蔽玩法输入，Esc 只用于取消本次录入；结束时通过 completed 回调报告是否成功。</summary>
        public void BeginRebind(InputActionId id, int bindingIndex, Action<bool> completed = null)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(InputBindingService));
            CancelRebind();
            LastError = null;
            var action = GetAction(id);
            if (bindingIndex < 0 || bindingIndex >= action.bindings.Count || action.bindings[bindingIndex].isComposite
                || IsEscape(action.bindings[bindingIndex].effectivePath)
                || (action.type != InputActionType.Button && !action.bindings[bindingIndex].isPartOfComposite))
                throw new ArgumentException("Interactive rebinding requires a non-reserved button binding.");
            _scope = _router.Block(InputContext.Rebinding);
            _rebindingAction = action;
            _restoreEnabled = action.enabled;
            // Input System 要求录入前先禁用目标操作，因此先记下原启用状态，结束时恢复。
            action.Disable();
            string candidate = null;
            try
            {
                _operation = action.PerformInteractiveRebinding(bindingIndex)
                    .WithCancelingThrough("<Keyboard>/escape")
                    .WithControlsExcluding("<Mouse>/position")
                    .WithControlsExcluding("<Mouse>/delta")
                    .WithControlsExcluding("<Mouse>/scroll")
                    // 只把录入到的按键路径暂存到 candidate，结束后再走 TryApply 统一校验（类型、冲突、保留键）并保存，
                    // 避免未经校验的绑定直接生效。
                    .OnApplyBinding((_, path) => candidate = path)
                    .OnComplete(_ =>
                    {
                        bool success;
                        try { success = TryApply(id, bindingIndex, candidate); }
                        finally { FinishRebind(); }
                        completed?.Invoke(success);
                    })
                    .OnCancel(_ => { FinishRebind(); completed?.Invoke(false); });
                _operation.Start();
            }
            catch { FinishRebind(); throw; }
        }

        public void CancelRebind() { if (_operation != null) _operation.Cancel(); }
        // 成功、取消、异常都走这里：释放录入对象、恢复操作启用状态、注销 Rebinding 上下文，
        // 并重置路由，清掉可能误触发新绑定的残留输入。
        private void FinishRebind()
        {
            var operation = _operation;
            _operation = null;
            operation?.Dispose();
            if (_restoreEnabled) _rebindingAction?.Enable();
            _rebindingAction = null;
            _restoreEnabled = false;
            _scope?.Dispose();
            _scope = null;
            _router.Reset();
        }
        private bool HasEscape(InputActionId id)
        { foreach (var binding in GetAction(id).bindings) if (IsEscape(binding.effectivePath)) return true; return false; }
        private static bool IsEscape(string path) => string.Equals(path, "<Keyboard>/escape", StringComparison.OrdinalIgnoreCase);
        private bool Fail(string message) { LastError = message; return false; }
        private void Save() => _store.Save(JsonUtility.ToJson(new SavedBindings { Version = 1, Overrides = _asset.SaveBindingOverridesAsJson() }));
        public void Dispose() { if (_disposed) return; CancelRebind(); _disposed = true; Changed = null; }
    }
}
