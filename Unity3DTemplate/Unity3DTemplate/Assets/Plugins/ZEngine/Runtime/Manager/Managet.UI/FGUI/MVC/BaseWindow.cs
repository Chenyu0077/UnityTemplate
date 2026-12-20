//------------------------------
// ZEngine
//------------------------------

using System;
using FairyGUI;
using UnityEngine;
using ZEngine.Core;

namespace ZEngine.Manager.UI
{
    /// <summary>
    /// 基于 FairyGUI.Window 的 View。自动生成的组件仍可通过
    /// <see cref="BaseView.GetView"/> 获取；本类负责管理用于
    /// 拖拽、模态显示以及层内窗口排序的 Window 外壳。
    /// </summary>
    public abstract class BaseWindow : BaseView
    {
        private sealed class ManagedWindow : Window
        {
            private readonly Action _onCloseRequested;
            private readonly Action _onBringToFrontRequested;

            public ManagedWindow(Action onCloseRequested, Action onBringToFrontRequested)
            {
                _onCloseRequested = onCloseRequested;
                _onBringToFrontRequested = onBringToFrontRequested;
                // 原生点击置顶内部走 GRoot.BringToFront，对挂载在 Window_Compt 内的窗口无效（UI层级规则.md 第 3 节），
                // 由 onTouchBegin 捕获转交 UIManager 同步字典序与显示序（第 4 节）
                bringToFontOnClick = false;
                displayObject.onTouchBegin.AddCapture(__touchBeginBringToFront);
            }

            private void __touchBeginBringToFront(EventContext context)
            {
                _onBringToFrontRequested?.Invoke();
            }

            protected override void closeEventHandler(EventContext context)
            {
                _onCloseRequested?.Invoke();
            }
        }

        /// <summary>
        /// FairyGUI 的窗口外壳。Controller 应通过 <see cref="BaseView.GetView"/>
        /// 获取自动生成的内容组件。
        /// </summary>
        protected Window _window;

        /// <summary>
        /// 窗口物理挂载于 Window_Layer 容器（Window_Compt），不可改层（UI层级规则.md 第 2 节）。
        /// </summary>
        public override EUILayer LayerType { get; protected set; } = EUILayer.Window_Layer;

        /// <summary>
        /// 窗口显示期间是否创建 FairyGUI 的模态遮罩层。
        /// </summary>
        public virtual bool IsModal => false;

        /// <summary>
        /// 打开此窗口前是否先关闭 Window_Layer 中的所有受管理 View。
        /// 可并存的可拖拽工具窗口应保持为 false。
        /// </summary>
        public virtual bool CloseOtherWindowsOnOpen => false;

        /// <summary>
        /// 首次创建时是否将窗口居中。若需在角落显示或恢复已保存的位置，
        /// 可重写此属性。
        /// </summary>
        public virtual bool CenterOnCreate => true;

        /// <summary>
        /// 首选拖拽手柄组件的名称。若未使用 FairyGUI 标准的
        /// frame/dragArea 结构，则使用此名称作为回退查找。
        /// </summary>
        protected virtual string DragAreaName => "dragArea";

        public Window GetWindow()
        {
            return _window;
        }

        /// <summary>
        /// 窗口的显示对象是 Window 外壳本身，内容组件（GetView）是它的子节点。
        /// </summary>
        internal override GObject DisplayObject => _window;

        public override void OnComplete()
        {
            base.OnComplete();

            _window = new ManagedWindow(RequestClose, BringWindowToFront)
            {
                contentPane = _view,
                modal = IsModal
            };

            if (_window.dragArea == null)
            {
                var dragArea = ResolveDragArea();
                if (dragArea != null)
                {
                    _window.dragArea = dragArea;
                }
                else
                {
                    ZEngineLog.Warning($"[{GetType().Name}] 未找到拖拽区域。请在 FairyGUI 组件中配置 frame/dragArea，或重写 {nameof(DragAreaName)}。");
                }
            }

            if (CenterOnCreate)
            {
                _window.CenterOn(GRoot.inst, true);
            }
        }

        public override void SetToCorner(ScreenCorner corner, float marginX, float marginY)
        {
            if (_window == null)
            {
                base.SetToCorner(corner, marginX, marginY);
                return;
            }

            float screenWidth = GRoot.inst.width;
            float screenHeight = GRoot.inst.height;
            float x;
            float y;

            // Window 的坐标原点位于左上角，因此应直接使用边距和窗口宽高计算位置。
            switch (corner)
            {
                case ScreenCorner.TopLeft:
                    x = marginX;
                    y = marginY;
                    break;
                case ScreenCorner.TopRight:
                    x = screenWidth - _window.width - marginX;
                    y = marginY;
                    break;
                case ScreenCorner.BottomLeft:
                    x = marginX;
                    y = screenHeight - _window.height - marginY;
                    break;
                case ScreenCorner.BottomRight:
                    x = screenWidth - _window.width - marginX;
                    y = screenHeight - _window.height - marginY;
                    break;
                default:
                    x = 0;
                    y = 0;
                    break;
            }

            _window.SetXY(x, y);
        }

        public override void SetToCenter()
        {
            if (_window == null)
            {
                base.SetToCenter();
                return;
            }

            _window.CenterOn(GRoot.inst, true);
        }

        public override void SetToEdgeCenter(ScreenEdge edge, float offset = 0f)
        {
            if (_window == null)
            {
                base.SetToEdgeCenter(edge, offset);
                return;
            }

            float screenWidth = GRoot.inst.width;
            float screenHeight = GRoot.inst.height;
            float x;
            float y;

            // Window 的坐标原点位于左上角，因此居中时需要扣除窗口自身的一半宽高。
            switch (edge)
            {
                case ScreenEdge.TopCenter:
                    x = (screenWidth - _window.width) * 0.5f;
                    y = offset;
                    break;
                case ScreenEdge.BottomCenter:
                    x = (screenWidth - _window.width) * 0.5f;
                    y = screenHeight - _window.height - offset;
                    break;
                case ScreenEdge.LeftCenter:
                    x = offset;
                    y = (screenHeight - _window.height) * 0.5f;
                    break;
                case ScreenEdge.RightCenter:
                    x = screenWidth - _window.width - offset;
                    y = (screenHeight - _window.height) * 0.5f;
                    break;
                default:
                    x = (screenWidth - _window.width) * 0.5f;
                    y = (screenHeight - _window.height) * 0.5f;
                    break;
            }

            _window.SetXY(x, y);
        }

        internal override void Show()
        {
            if (_window == null)
            {
                throw new InvalidOperationException($"[{GetType().Name}] Window 尚未初始化。");
            }

            UIManager.Instance.GetLayer(LayerType).AddChild(_window);
        }

        internal override void BringToFront()
        {
            if (_window?.parent != null)
            {
                _window.parent.SetChildIndex(_window, _window.parent.numChildren - 1);
            }
        }

        protected override void DisposeDisplayObject()
        {
            if (_window == null)
            {
                base.DisposeDisplayObject();
                return;
            }

            if (_window.isShowing && _window.parent != null)
            {
                _window.parent.RemoveChild(_window);
            }

            _window.Dispose();
            _window = null;
            _view = null;
        }

        /// <summary>
        /// 解析获取拖拽区域
        /// </summary>
        private GObject ResolveDragArea()
        {
            if (_view == null || string.IsNullOrEmpty(DragAreaName))
            {
                return null;
            }

            return _view.GetChild(DragAreaName)
                ?? (_view.GetChild("frame") as GComponent)?.GetChild(DragAreaName);
        }

        private void RequestClose()
        {
            UIManager.Instance.CloseView(ID);
        }

        private void BringWindowToFront()
        {
            UIManager.Instance.BringWindowViewToFront(this);
        }
    }
}
