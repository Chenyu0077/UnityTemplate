using System;
using System.Collections.Generic;
using FairyGUI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameScripts.Modules.Input
{
    /// <summary>UI 框架适配层：检测 IMGUI、uGUI/TMP、FairyGUI 当前是否正在输入文本或遮挡指针，
    /// 并据此向输入路由申请文本上下文、屏蔽鼠标操作。对 UI 框架的依赖都集中在这里，路由本身不感知 UI 实现。</summary>
    internal sealed class InputUiBridge : IDisposable
    {
        private IDisposable _typing;
        private readonly List<RaycastResult> _hits = new List<RaycastResult>();
        private EventSystem _eventSystem;
        private PointerEventData _pointer;

        public void Update(InputRouter router)
        {
            bool typing = false;
#if !UNITY_EDITOR
            typing = GUIUtility.keyboardControl != 0;
#endif
            // Editor 中此值也包含 Inspector/编辑器窗口的焦点，不能用于判定游戏文本输入。
            // 游戏内 uGUI/TMP/FairyGUI 仍在下方检测；Editor 中的运行时 IMGUI 使用显式 TextEntry 上下文。
            var events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject != null)
            {
                var tmp = events.currentSelectedGameObject.GetComponent<TMP_InputField>();
                var legacy = events.currentSelectedGameObject.GetComponent<InputField>();
                typing |= (tmp != null && tmp.isFocused) || (legacy != null && legacy.isFocused);
            }
            // 输入检测不能启动 UI 框架：Stage.inst 会创建舞台相机，在仅使用 uGUI 的 URP 场景中覆盖游戏画面。
            // 已存在 FairyGUI 舞台相机时才读取舞台，界面的创建和渲染配置仍由 UI 流程负责。
            var stage = StageCamera.main != null ? Stage.inst : null;
            typing |= stage != null && stage.focus is InputTextField;
            // 这里申请的 TextEntry 只是兜底：如果聊天等界面已经自己申请了 TextEntry，就以界面自己的为准，
            // 由它处理确认/取消，避免兜底令牌抢走按键；上下文变多时也释放兜底令牌。
            if (_typing != null && (!typing || router.ContextCount > 1)) { _typing.Dispose(); _typing = null; }
            if (typing && _typing == null && !router.HasContext(InputContext.TextEntry))
                _typing = router.Block(InputContext.TextEntry);

            bool pointerBlocked = false;
            var mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 position = mouse.position.ReadValue();
                if (events != null)
                {
                    if (_eventSystem != events) { _eventSystem = events; _pointer = new PointerEventData(events); }
                    _pointer.position = position;
                    _hits.Clear();
                    // 用本帧的指针位置重新做一次射线检测，不依赖 EventSystem 记录的上一帧悬停结果。
                    events.RaycastAll(_pointer, _hits);
                    foreach (var hit in _hits)
                        if (hit.module is GraphicRaycaster) { pointerBlocked = true; break; }
                }
                // FairyGUI 的坐标原点在左上角，而鼠标位置的原点在左下角，需要翻转 Y。
                // 舞台本身和根节点 GRoot 不算 UI 遮挡，只有具体控件才算。
                if (stage != null)
                {
                    var hitObject = stage.HitTest(new Vector2(position.x, Screen.height - position.y), true);
                    pointerBlocked |= hitObject != null && hitObject != stage && !(hitObject.gOwner is GRoot);
                }
            }
            router.SetPointerBlocked(pointerBlocked);
        }

        public void Dispose() { _typing?.Dispose(); _typing = null; }
    }
}
