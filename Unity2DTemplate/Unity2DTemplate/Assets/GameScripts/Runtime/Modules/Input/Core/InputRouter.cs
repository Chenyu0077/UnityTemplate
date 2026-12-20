using System;
using System.Collections.Generic;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("GameScripts.Input.Tests")]

namespace GameScripts.Modules.Input
{
    /// <summary>
    /// 输入路由：决定每一帧的输入“谁能用、什么时候用”。
    /// 角色按钮的按下/松开会缓存到被消费为止；界面按键和镜头增量只保留到下一个样本，避免重复触发。
    /// 不依赖具体设备、角色状态或界面框架。
    /// </summary>
    internal sealed class InputRouter : IDisposable
    {
        private sealed class ContextLease : IDisposable
        {
            public InputRouter Router;
            public InputContext Context;
            public Action<InputActionId> Handler;
            public void Dispose()
            {
                var router = Router;
                Router = null;
                router?.Remove(this);
            }
        }

        private sealed class ButtonLease : IDisposable
        {
            public InputRouter Router;
            public InputButtons Buttons;
            public void Dispose()
            {
                var router = Router;
                Router = null;
                router?.Release(this);
            }
        }

        private readonly List<ContextLease> _contexts = new List<ContextLease>();
        private readonly List<ButtonLease> _buttonLeases = new List<ButtonLease>();
        private InputButtons _reservedPlayerButtons;
        private InputMode _mode;
        private bool _focused = true, _pointerBlocked, _disposed;
        private InputSample _sample;
        private InputButtons _allowed, _held, _pressed, _released, _canceled, _waitingRelease;
        private InputVector _move, _look, _lookRate, _navigate;
        private float _zoom;
        /// <summary>有操作被屏蔽（界面占用、失焦等）或因重置而中断时立即触发，参数是被中断的按钮。
        /// 用于让蓄力、按住说话等“按住期间持续”的动作马上停止。</summary>
        public event Action<InputButtons> ActionsCanceled;
        public InputMode Mode => _mode;
        public int ContextCount => _contexts.Count;
        public InputVector Navigation => CanNavigate ? _navigate : default;
        public bool Focused => _focused;
        /// <summary>指针当前是否被 UI 遮挡；技能瞄准和世界交互应据此跳过。</summary>
        public bool PointerBlocked => _pointerBlocked;

        public InputRouter() { Recompute(); }

        /// <summary>登记一个输入上下文（例如打开某个界面），返回的令牌在 Dispose 时注销。
        /// 多个界面可任意顺序关闭；只有最上层界面接收确认和取消。</summary>
        public IDisposable Block(InputContext context, Action<InputActionId> handler = null)
        {
            ThrowIfDisposed();
            var item = new ContextLease { Router = this, Context = context, Handler = handler };
            _contexts.Add(item);
            // 打开界面的按键不能再次传给刚打开的界面。
            _pressed &= ~InputButtons.Interface;
            Recompute();
            return item;
        }

        public bool HasContext(InputContext context)
        { foreach (var item in _contexts) if (item.Context == context) return true; return false; }

        /// <summary>将共享按钮交给世界交互消费；角色 Tick 不再抢先清除这些按钮的边沿，移动等其他操作保持正常。</summary>
        public IDisposable ReservePlayerButtons(InputButtons buttons)
        {
            ThrowIfDisposed();
            if (buttons == 0 || (buttons & ~InputButtons.Player) != 0)
                throw new ArgumentOutOfRangeException(nameof(buttons));
            var lease = new ButtonLease { Router = this, Buttons = buttons };
            _buttonLeases.Add(lease);
            _reservedPlayerButtons |= buttons;
            Cancel((_held | _pressed) & buttons);
            return lease;
        }

        private void Release(ButtonLease lease)
        {
            if (!_buttonLeases.Remove(lease)) return;
            var previous = _reservedPlayerButtons;
            _reservedPlayerButtons = InputButtons.None;
            foreach (var item in _buttonLeases) _reservedPlayerButtons |= item.Buttons;
            var released = previous & ~_reservedPlayerButtons;
            // 退出建造时，旧点击和仍按住的左键不能转成一次物品使用。
            _waitingRelease |= _sample.Held & released;
            _held &= ~released;
            _pressed &= ~released;
            _released &= ~released;
        }

        public void SetMode(InputMode mode)
        {
            ThrowIfDisposed();
            if (_mode == mode) return;
            Reset();
            _mode = mode;
            Recompute();
        }

        public void SetFocus(bool focused)
        {
            if (_disposed || _focused == focused) return;
            _focused = focused;
            Reset();
            Recompute();
        }

        public void SetPointerBlocked(bool blocked)
        {
            if (_disposed || _pointerBlocked == blocked) return;
            _pointerBlocked = blocked;
            Recompute();
        }

        public void Pump(InputSample sample)
        {
            ThrowIfDisposed();
            _sample = sample;
            // 被屏蔽（界面占用、失焦等）期间仍按住的按钮，必须松开后才会重新生效，
            // 否则恢复时会把一直按着的键误判成一次新的按下。
            _waitingRelease &= sample.Held;
            _waitingRelease |= sample.Held & ~_allowed;
            var usable = _allowed & ~_waitingRelease;
            var nextHeld = sample.Held & usable;
            _released |= sample.Released & _held;
            _held = nextHeld;
            // 角色按钮的边沿缓存到下一次模拟 Tick 消费为止；界面按下只在本次采样周期内有效，下个样本就丢弃。
            _pressed &= InputButtons.Player;
            _pressed |= sample.Pressed & usable;
            // Pressed 和 Released 都保留：短按即使完整发生在两次模拟 Tick 之间，也会作为按下+松开一起交给 Tick，
            // 低帧率下不会漏掉跳跃这类操作。
            _released |= sample.Released & usable;
            _move = CanMove ? sample.Move.Clamped() : default;
            _look = CanLook ? sample.Look : default;
            _lookRate = CanLook ? sample.LookRate.Clamped() : default;
            _zoom = CanLook && InputVector.Finite(sample.Zoom) ? sample.Zoom : 0;
            _navigate = CanNavigate ? sample.Navigate.Clamped() : default;
            DispatchInterface();
        }

        /// <summary>每次模拟 Tick 由本地受控角色的命令生成器调用一次。读取后清空按下/松开/取消边沿，
        /// 移动轴和长按状态保留，下一个 Tick 继续可用。</summary>
        public PlayerInput ConsumePlayerInput()
        {
            var buttons = InputButtons.Player & ~_reservedPlayerButtons;
            var input = new PlayerInput(_move, _held & buttons, _pressed & buttons,
                _released & buttons, _canceled & InputButtons.Player);
            _pressed &= ~buttons;
            _released &= ~buttons;
            _canceled &= ~InputButtons.Player;
            return input;
        }

        /// <summary>由当前活动镜头每帧调用一次。读取后清空镜头增量和缩放，防止同一帧内被多次消费导致旋转或缩放翻倍。
        /// Pan 直接引用移动轴，不消费角色输入。</summary>
        public CameraInput ConsumeCameraInput()
        {
            var input = new CameraInput(_look, _lookRate, _move, _zoom, (_held & InputButtons.Orbit) != 0);
            _look = _lookRate = default;
            _zoom = 0;
            return input;
        }

        public bool IsHeld(InputActionId action) => (_held & InputActions.Button(action)) != 0;

        /// <summary>读取并消费一次按下；界面占用期间，界面按键统一交给最上层回调处理。</summary>
        public bool ConsumePress(InputActionId action)
        {
            var button = InputActions.Button(action);
            if ((_pressed & button) == 0) return false;
            bool isInterface = (button & InputButtons.Interface) != 0;
            if (isInterface && _contexts.Count > 0) return false;
            // 同一份样本最多触发一次界面操作，不需要额外注册全局快捷键处理器。
            _pressed &= isInterface ? ~InputButtons.Interface : ~button;
            return true;
        }

        /// <summary>清空所有待消费的输入，并通知正在持续的动作已被中断。
        /// 在切换受控角色、失焦、改键后调用，防止旧角色的输入残留到新角色或新绑定。</summary>
        public void Reset()
        {
            if (_disposed) return;
            var canceled = _held | (_pressed & InputButtons.Player);
            _waitingRelease |= _sample.Held;
            _held = _pressed = _released = InputButtons.None;
            _move = _look = _lookRate = _navigate = default;
            _zoom = 0;
            Cancel(canceled);
        }

        private ContextLease TopContext => _contexts[_contexts.Count - 1];
        private bool CanMove => _focused && _mode == InputMode.Gameplay && _contexts.Count == 0;
        private bool CanLook => _focused && _mode != InputMode.Disabled && _contexts.Count == 0 && !_pointerBlocked;
        private bool CanNavigate => _focused && _contexts.Count > 0 && !HasContext(InputContext.Rebinding) && !HasContext(InputContext.Cinematic);

        private void Recompute()
        {
            var allowed = _mode == InputMode.Spectating ? InputActions.Spectating
                : _mode == InputMode.Disabled ? InputButtons.None : InputActions.Gameplay;
            // 没有受控角色（观战/禁用）时，已打开的界面仍可操作。
            // 多个上下文的限制逐一叠加，释放其中一个不会解除其他上下文仍在施加的限制。
            if (_contexts.Count > 0)
            {
                allowed = InputActions.Modal;
                foreach (var item in _contexts)
                {
                    if (item.Context == InputContext.TextEntry) allowed &= InputButtons.Confirm | InputButtons.Cancel;
                    if (item.Context == InputContext.Rebinding || item.Context == InputContext.Cinematic) allowed = InputButtons.None;
                }
            }
            if (!_focused) allowed = InputButtons.None;
            // 指针被界面遮挡时，所有「指向世界」的点击都不能落到场景里。
            if (_pointerBlocked) allowed &= ~(InputButtons.Interact | InputButtons.UseItem | InputButtons.Orbit | InputButtons.Select);
            var removed = InputButtons.All & ~allowed;
            var canceled = (_held | (_pressed & InputButtons.Player)) & removed;
            _waitingRelease |= _sample.Held & removed;
            _held &= allowed;
            _pressed &= allowed;
            _allowed = allowed;
            if (!CanMove) _move = default;
            if (!CanLook) { _look = _lookRate = default; _zoom = 0; }
            if (!CanNavigate) _navigate = default;
            Cancel(canceled);
        }

        private void Cancel(InputButtons buttons)
        {
            if (buttons == 0) return;
            _canceled |= buttons;
            ActionsCanceled?.Invoke(buttons);
        }

        private void DispatchInterface()
        {
            if (_contexts.Count == 0) return;
            // 每个样本最多处理一次界面操作（按 取消 > 确认 > 聊天 > 背包 > 菜单 的优先级检查），
            // 防止同一次 Esc 既关闭当前窗口又穿透到下层窗口。
            for (int i = (int)InputActionId.Cancel; i >= (int)InputActionId.OpenMenu; i--)
            {
                var action = (InputActionId)i;
                var button = InputActions.Button(action);
                if ((_pressed & button) == 0) continue;
                var top = TopContext;
                _pressed &= ~InputButtons.Interface;
                top.Handler?.Invoke(action);
                return;
            }
        }

        private void Remove(ContextLease item)
        {
            if (_disposed) return;
            _contexts.Remove(item);
            // 关闭窗口的按键不能继续传给刚露出的下层窗口。
            _pressed &= ~InputButtons.Interface;
            Recompute();
        }

        private void ThrowIfDisposed() { if (_disposed) throw new ObjectDisposedException(nameof(InputRouter)); }
        public void Dispose()
        {
            if (_disposed) return;
            Reset();
            _disposed = true;
            foreach (var item in _contexts) item.Router = null;
            _contexts.Clear();
            foreach (var item in _buttonLeases) item.Router = null;
            _buttonLeases.Clear();
            _reservedPlayerButtons = InputButtons.None;
            ActionsCanceled = null;
        }
    }
}
