using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace GameScripts.Modules.Input
{
    /// <summary>基于 Unity Input System 的采集实现。上层只拿到 InputSample，不直接接触设备或 InputAction。</summary>
    internal sealed class UnityInputSource : IDisposable
    {
        private readonly Dictionary<InputActionId, InputAction> _actions = new Dictionary<InputActionId, InputAction>();
        private InputButtons _pressed, _released;
        private bool _disposed;
        private Keyboard _keyboard;
        private bool _composing, _compositionSinceRead;
        public InputActionAsset Asset { get; }
        public bool IsComposingText { get; private set; }

        public UnityInputSource(InputActionAsset template)
        {
            if (template == null) throw new ArgumentNullException(nameof(template));
            // 实例化一份运行时副本：改键只写副本上的覆盖值，Resources 里的原始资源保持不变，默认绑定和绑定顺序都不会被破坏。
            Asset = UnityEngine.Object.Instantiate(template);
            foreach (InputActionId id in Enum.GetValues(typeof(InputActionId)))
            {
                var action = Asset.FindAction(id.ToString(), true);
                _actions.Add(id, action);
            }
            foreach (var map in Asset.actionMaps) map.actionTriggered += OnAction;
            BindKeyboard();
        }

        public void Enable() => Asset.Enable();

        private void OnAction(InputAction.CallbackContext context)
        {
            if (!Enum.TryParse(context.action.name, out InputActionId id)) return;
            var button = InputActions.Button(id);
            // Input System 的回调可能在一帧内触发多次，这里先把边沿累积起来，确保两次 Read 之间按下又松开的短按不会丢失。
            if (context.performed) _pressed |= button;
            if (context.canceled) _released |= button;
        }

        public InputSample Read()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(UnityInputSource));
            BindKeyboard();
            // 输入法组词可能和 Enter/Esc 在同一次更新里结束。本帧样本仍标记为“正在组词”，
            // 让上层忽略这次按键：用 Enter 选词不会同时发出聊天消息，用 Esc 取消候选词也不会关闭聊天框。
            IsComposingText = _composing || _compositionSinceRead;
            _compositionSinceRead = false;
            var sample = new InputSample
            {
                Move = Vector(InputActionId.Move), Look = Vector(InputActionId.Look),
                LookRate = Vector(InputActionId.LookRate), Navigate = Vector(InputActionId.Navigate),
                Zoom = _actions[InputActionId.Zoom].ReadValue<float>(), Pressed = _pressed, Released = _released
            };
            foreach (var pair in _actions)
                if (InputActions.Button(pair.Key) != 0 && pair.Value.IsPressed()) sample.Held |= InputActions.Button(pair.Key);
            // 边沿交给路由后立即清空；缓存多久、由谁消费都由 InputRouter 决定。
            _pressed = _released = InputButtons.None;
            return sample;
        }

        private InputVector Vector(InputActionId id)
        { var value = _actions[id].ReadValue<Vector2>(); return new InputVector(value.x, value.y); }
        private void BindKeyboard()
        {
            // 支持运行中切换键盘设备：先退订旧设备的事件再订阅新设备，避免重复回调或残留旧的组词状态。
            if (ReferenceEquals(_keyboard, Keyboard.current)) return;
            if (_keyboard != null) _keyboard.onIMECompositionChange -= OnComposition;
            _keyboard = Keyboard.current;
            if (_keyboard != null) _keyboard.onIMECompositionChange += OnComposition;
            _composing = _compositionSinceRead = IsComposingText = false;
        }
        private void OnComposition(IMECompositionString text)
        {
            _compositionSinceRead |= _composing || text.Count > 0;
            _composing = text.Count > 0;
            IsComposingText = _composing || _compositionSinceRead;
        }
        public void Reset()
        {
            _pressed = _released = InputButtons.None;
            _composing = _compositionSinceRead = IsComposingText = false;
        }
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_keyboard != null) _keyboard.onIMECompositionChange -= OnComposition;
            foreach (var map in Asset.actionMaps) map.actionTriggered -= OnAction;
            Asset.Disable();
            if (Application.isPlaying) UnityEngine.Object.Destroy(Asset);
            else UnityEngine.Object.DestroyImmediate(Asset);
        }
    }
}
