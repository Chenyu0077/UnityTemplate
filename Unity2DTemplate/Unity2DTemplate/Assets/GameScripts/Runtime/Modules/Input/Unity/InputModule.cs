using System;
using GameScripts.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameScripts.Modules.Input
{
    /// <summary>输入模块：装配 InputActionAsset、驱动采样并持有生命周期 GameObject。
    /// Priority 取很小的值，保证其它模块更新前输入已经完成采样。</summary>
    public sealed class InputModule : GameModule, IUpdateModule
    {
        private GameInput _input;
        private GameObject _events;

        public override int Priority => -1000;

        public override void Initialize()
        {
            if (GameInput.Current != null) throw new InvalidOperationException("Input module is already initialized.");
            var template = Resources.Load<InputActionAsset>("GameInput");
            if (template == null) throw new InvalidOperationException("Missing Resources/GameInput.inputactions.");
            _input = new GameInput(template);
            GameInput.Current = _input;
            _events = new GameObject("Input Lifecycle");
            UnityEngine.Object.DontDestroyOnLoad(_events);
            _events.AddComponent<InputApplicationEvents>().Service = _input;
        }

        public void Update() => _input?.Update();

        /// <summary>清掉本局按键与路由状态，设备与绑定保留。</summary>
        public override void Reset() => _input?.Reset();

        public override void Dispose()
        {
            if (ReferenceEquals(GameInput.Current, _input)) GameInput.Current = null;
            if (_events != null) UnityEngine.Object.Destroy(_events);
            _events = null;
            _input?.Dispose();
            _input = null;
        }
    }
}
