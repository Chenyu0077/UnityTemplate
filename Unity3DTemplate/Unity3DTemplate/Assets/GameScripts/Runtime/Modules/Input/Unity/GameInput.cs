using System;
using GameScripts.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameScripts.Modules.Input
{
    /// <summary>业务侧唯一输入入口：读取操作、申请界面屏蔽、调整按键设置。
    /// 采样与路由留在内部，角色和 UI 不需要手动驱动输入更新。</summary>
    public sealed class GameInput : IDisposable
    {
        public static GameInput Current { get; internal set; }
        /// <summary>自动化测试/后台试玩期间忽略窗口焦点检查；正式运行默认为 false。</summary>
        public static bool IgnoreApplicationFocus { get; set; }

        private readonly UnityInputSource _source;
        private readonly InputRouter _router = new InputRouter();
        private readonly InputUiBridge _ui = new InputUiBridge();
        private int _sampleFrame = -1;
        private bool _disposed, _paused;

        public InputBindingService Bindings { get; }
        public bool IsComposingText => _source.IsComposingText;
        public InputVector Navigation { get { Update(); return _router.Navigation; } }
        /// <summary>鼠标屏幕坐标（像素）；不消费镜头增量，供地面瞄准等世界交互使用。</summary>
        public InputVector PointerScreen
        {
            get
            {
                Update();
                var mouse = Mouse.current;
                if (mouse == null) return default;
                var position = mouse.position.ReadValue();
                return new InputVector(position.x, position.y);
            }
        }
        /// <summary>指针是否被 UI 遮挡；技能瞄准、世界交互应先检查。</summary>
        public bool PointerBlocked { get { Update(); return _router.PointerBlocked; } }
        public event Action<InputButtons> ActionsCanceled
        {
            add => _router.ActionsCanceled += value;
            remove => _router.ActionsCanceled -= value;
        }

        public GameInput(InputActionAsset template, IInputBindingStore store = null)
        {
            _source = new UnityInputSource(template);
            Bindings = new InputBindingService(_source.Asset, _router, store ?? new PlayerPrefsInputBindingStore());
            if (!Bindings.Load()) GameLog.Warning("按键配置读取失败，保留默认绑定：" + Bindings.LastError);
            Bindings.Changed += _source.Reset;
            _source.Enable();
            _router.SetFocus(IgnoreApplicationFocus || Application.isFocused);
        }

        /// <summary>角色每个模拟 Tick 读取一次。按下、松开和取消只消费一次，移动和长按保持当前值。</summary>
        public PlayerInput ReadPlayer() { Update(); return _router.ConsumePlayerInput(); }

        /// <summary>活动镜头每帧读取一次。鼠标增量与缩放读取后清空。</summary>
        public CameraInput ReadCamera() { Update(); return _router.ConsumeCameraInput(); }

        public bool IsHeld(InputActionId action) { Update(); return _router.IsHeld(action); }

        /// <summary>读取一次快捷操作，例如打开聊天或背包。已被界面占用的按键不会传到这里。</summary>
        public bool ConsumePress(InputActionId action) { Update(); return _router.ConsumePress(action); }

        /// <summary>世界交互临时接管与角色共用的按钮；用完释放，期间仍由 ConsumePress 消费且遵守 UI 屏蔽。</summary>
        public IDisposable ReservePlayerButtons(InputButtons buttons) => _router.ReservePlayerButtons(buttons);

        /// <summary>界面打开时调用，关闭时 Dispose 返回的令牌。只有最上层回调接收确认/取消。</summary>
        public IDisposable Block(InputContext context, Action<InputActionId> onAction = null) => _router.Block(context, onAction);

        public void SetMode(InputMode mode) => _router.SetMode(mode);
        public void Reset() => _router.Reset();

        /// <summary>在测试框架重建 InputSystem 后重新启用动作表，确保绑定到当前虚拟设备。</summary>
        public void RefreshInputSystem()
        {
            if (_disposed) return;
            _source.Asset.Disable();
            _source.Enable();
            _source.Reset();
            _router.Reset();
        }

        // 模块和读取接口共用这一入口，每个渲染帧最多采样一次。
        internal void Update()
        {
            if (_disposed || _sampleFrame == Time.frameCount) return;
            _sampleFrame = Time.frameCount;
            bool focused = (IgnoreApplicationFocus || Application.isFocused) && !_paused;
            _router.SetFocus(focused);
            if (!focused) Bindings.CancelRebind();
            // 先处理 UI 焦点，再派发当前样本，防止输入穿透。
            _ui.Update(_router);
            _router.Pump(_source.Read());
        }

        internal void SetFocus(bool focus)
        {
            if (_disposed) return;
            bool effective = (IgnoreApplicationFocus || focus) && !_paused;
            _router.SetFocus(effective);
            if (!effective) { Bindings.CancelRebind(); _source.Reset(); }
        }

        internal void SetPaused(bool paused)
        {
            if (_disposed) return;
            _paused = paused;
            SetFocus(Application.isFocused);
            if (paused) { Bindings.CancelRebind(); _source.Reset(); }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Bindings.Changed -= _source.Reset;
            Bindings.Dispose();
            _ui.Dispose();
            _router.Dispose();
            _source.Dispose();
        }
    }
}
