//------------------------------
// ZEngine
// 作者: Chenyu
//------------------------------

using UnityEngine;
using ZEngine.Core;
using FairyGUI;
using System.Collections.Generic;
using System;
using ZEngine.Extension;
using ZEngine.Reference;
using Cysharp.Threading.Tasks;
using System.Linq;
using ZEngine.Manager.Log;

namespace ZEngine.Manager.UI
{
    public class UIManager : ManagerSingleton<UIManager>, IManager
    {

        //存储当前打开的View, 每个层级有多个View实例，用View.ID作为唯一Key
        //注意：必须用 List 保证"插入顺序=显示顺序"——Dictionary 的 Remove+Add 会复用被删槽位，顺序不变，不能用作排序依据
        private Dictionary<EUILayer, List<BaseView>> _viewDic = new Dictionary<EUILayer, List<BaseView>>();
        private Dictionary<string, BaseController> _controllerDic = new Dictionary<string, BaseController>();
        private List<string> _removedViewIds = new List<string>();  // 存储本帧需要关闭的View ID
        private List<KeyValuePair<string, BaseController>> _controllerUpdateBuffer = new List<KeyValuePair<string, BaseController>>();
        private HashSet<string> _windowSuppressors = new HashSet<string>();      // 抑制者：打开了高于 Window_Layer 界面的 View.ID
        private HashSet<string> _suppressedWindowIds = new HashSet<string>();    // 休眠快照：抑制期间被隐藏的窗口 View.ID

        #region 生命周期
        public void OnInit(object param)
        {
            //检测依赖模块
            if (ZEngineMain.Contains(typeof(LogManager)) == false)
                throw new Exception($"{nameof(UIManager)}依赖于{nameof(LogManager)}");

            _root = new GameObject("[Z][UIManager]");
            GameObject.DontDestroyOnLoad(_root);

            //初始化各层级UI容器
            UILayer.Initialize();

            var layerTypes = EnumExtension.GetValues<EUILayer>();
            foreach (var layerType in layerTypes)
            {
                _viewDic.Add(layerType, new List<BaseView>());
            }

            GRoot.inst.SetContentScaleFactor(1920, 1080, UIContentScaler.ScreenMatchMode.MatchWidthOrHeight);
            GRoot.inst.pivotAsAnchor = true;
            StageCamera.main.orthographicSize = 5f;

            // 设置FGUI相机深度高于UGUI，确保FGUI显示在最上层
            // UGUI Canvas默认sortOrder为0，我们将FGUI Camera depth设为100确保显示在上层
            StageCamera.main.depth = 100;
        }

        public void OnUpdate()
        {
            _controllerUpdateBuffer.Clear();
            foreach (var pair in _controllerDic)
            {
                _controllerUpdateBuffer.Add(pair);
            }
            for (int i = 0; i < _controllerUpdateBuffer.Count; i++)
            {
                var pair = _controllerUpdateBuffer[i];
                if (pair.Value != null && _controllerDic.ContainsKey(pair.Key))
                {
                    pair.Value.OnUpdate();
                }
            }

            //由UI内部逻辑决定是否需要关闭View
            foreach (var layer in _viewDic.Keys)
            {
                var views = _viewDic[layer].ToList();
                foreach (var view in views)
                {
                    if (view != null && view.CanRemoved)
                    {
                        _removedViewIds.Add(view.ID);
                    }
                }
            }

            foreach(var id in _removedViewIds)
            {
                CloseView(id, null);
            }
            _removedViewIds.Clear();
        }

        public void OnGUI()
        {

        }

        public void OnDestroy()
        {
            CloseAll();
            DestroySingleton();
        }

        #endregion


        #region 公共方法
        /// <summary>
        /// 获取对应层级的父容器
        /// </summary>
        public GComponent GetLayer(EUILayer layer)
        {
            if (UILayer.LayerDic.TryGetValue(layer, out var gCompt))
                return gCompt;
            else
                throw new System.Exception($"未找到层级为[{layer}]的父容器");
        }

        /// <summary>
        /// 获取View对应的层级数
        /// </summary>
        public int GetLayerOrder(BaseView view)
        {
            var list = _viewDic[view.LayerType];
            int index = list.IndexOf(view);
            if (index < 0)
            {
                throw new System.Exception($"未找到[{view.GetType()}]对应的层级");
            }
            return index;
        }

        /// <summary>
        /// 打开View（同步）
        /// </summary>
        public T OpenViewSync<T>(BaseModel model = null, Action<BaseView> onViewOpend = null) where T : BaseView, new()
        {
            Type type = typeof(T);
            var view = (T)ReferencePool.Spawn(type);
            view.Initialize();
            var layerType = view.LayerType;

            if (view.IsSingleton)
            {
                var existedView = _viewDic[layerType].Find(v => v.GetType() == typeof(T));
                // 如果窗口已经存在
                if (existedView != null)
                {
                    ReferencePool.Release(view);
                    // 重新赋值Model，刷新面板
                    if (model != null)
                    {
                        ReferencePool.Release(existedView.Data);
                        existedView.Data = model;
                    }
                    //如果已存在，将其置顶
                    BringToFront(existedView);
                    return (T)existedView;
                }
            }

            CloseOtherWindowsIfRequired(view);
            view.InternalLoadSync();
            view.Show();
            _viewDic[layerType].Add(view);
            SortLayer(layerType);
            RegisterWindowSuppressor(view);

            //创建Controller实例
            var controller = (BaseController)ReferencePool.Spawn(view.ControllerType);
            _controllerDic.Add(view.ID, controller);
            view.Data = model ?? (BaseModel)ReferencePool.Spawn(view.ModelType);
            view.Data.Initialize();
            controller.SetView(view);
            controller.Initialize();
            //如果有回调函数，则执行
            onViewOpend?.Invoke(view);
            return view;
        }

        /// <summary>
        /// 打开View（异步）
        /// </summary>
        public async UniTask<T> OpenViewAsync<T>(BaseModel model = null, Action<BaseView> onViewOpend = null) where T : BaseView, new()
        {
            Type type = typeof(T);
            var view = (T)ReferencePool.Spawn(type);
            view.Initialize();
            var layerType = view.LayerType;

            if (view.IsSingleton)
            {
                var existedView = _viewDic[layerType].Find(v => v.GetType() == typeof(T));
                // 如果窗口已经存在
                if (existedView != null)
                {
                    ReferencePool.Release(view);
                    if (model != null)
                    {
                        ReferencePool.Release(existedView.Data);
                        existedView.Data = model;
                    }
                    //如果已存在，将其置顶
                    BringToFront(existedView);
                    return (T)existedView;
                }
            }

            CloseOtherWindowsIfRequired(view);
            await view.InternalLoadAsync();
            view.Show();
            _viewDic[layerType].Add(view);
            SortLayer(layerType);
            RegisterWindowSuppressor(view);

            //创建Controller实例
            var controller = (BaseController)ReferencePool.Spawn(view.ControllerType);
            _controllerDic.Add(view.ID, controller);
            view.Data = model ?? (BaseModel)ReferencePool.Spawn(view.ModelType);
            view.Data.Initialize();
            controller.SetView(view);
            controller.Initialize();
            
            //如果有回调函数，则执行
            onViewOpend?.Invoke(view);
            return view;
        }

        /// <summary>
        /// 关闭View
        /// </summary>
        public void CloseView<T>(string viewID = "", Action onViewClosed = null) where T : BaseView
        {
            var layerTypes = EnumExtension.GetValues<EUILayer>();
            foreach (var layer in layerTypes)
            {
                BaseView targetView = null;

                // 1. 如果提供了 viewID，优先精确查找
                if (!string.IsNullOrEmpty(viewID))
                {
                    targetView = _viewDic[layer].Find(v => v.ID == viewID);
                }

                // 2. 如果没有传 viewID 或 viewID 未找到，按类型查找
                if (targetView == null)
                {
                    // 找到最上层的符合类型的窗口（也是该类型最后一个打开的窗口）
                    targetView = _viewDic[layer].FindLast(v => v.GetType() == typeof(T));
                }

                if (targetView != null)
                {
                    InternalCloseView(layer, targetView, onViewClosed);
                    return;
                }
            }
        }

        /// <summary>
        /// 根据View的ID关闭UI
        /// </summary>
        /// <param name="viewID"></param>
        /// <param name="onViewClosed"></param>
        public void CloseView(string viewID = "", Action onViewClosed = null)
        {
            var layerTypes = EnumExtension.GetValues<EUILayer>();
            foreach (var layer in layerTypes)
            {
                BaseView targetView = null;

                if (!string.IsNullOrEmpty(viewID))
                {
                    targetView = _viewDic[layer].Find(v => v.ID == viewID);
                }

                if (targetView != null)
                {
                    InternalCloseView(layer, targetView, onViewClosed);
                    return;
                }
            }

            Debug.LogError($"试图关闭一个ID为[{viewID}]的View，View不存在");
        }

        /// <summary>
        /// 关闭所有窗口
        /// </summary>
        public void CloseAll()
        {
            _windowSuppressors.Clear();
            _suppressedWindowIds.Clear();

            foreach (var layer in _viewDic.Keys)
            {
                foreach (var view in _viewDic[layer].ToList())
                {
                    if (_controllerDic.TryGetValue(view.ID, out var controller))
                    {
                        ReferencePool.Release(controller);
                        ReferencePool.Release(view.Data);
                        ReferencePool.Release(view);
                        _controllerDic.Remove(view.ID);
                    }
                }
                _viewDic[layer].Clear();
            }
        }

        /// <summary>
        /// 获取已打开的View实例，未打开则返回null
        /// </summary>
        public T GetView<T>() where T : BaseView
        {
            foreach (var layer in _viewDic.Values)
            {
                var view = layer.Find(v => v.GetType() == typeof(T));
                if (view != null)
                    return (T)view;
            }
            return null;
        }

        /// <summary>
        /// 关闭指定层级的所有View
        /// </summary>
        /// <param name="layer">目标层级</param>
        /// <param name="onViewClosed">每个View关闭后的回调</param>
        public void CloseViewByLayer(EUILayer layer, Action onViewClosed = null)
        {
            if (!_viewDic.ContainsKey(layer)) return;
            var views = _viewDic[layer].ToList();
            foreach (var view in views)
            {
                InternalCloseView(layer, view, onViewClosed);
            }
        }
        #endregion


        #region 内部方法
        private void CloseOtherWindowsIfRequired(BaseView view)
        {
            var window = view as BaseWindow;
            if (window != null && window.CloseOtherWindowsOnOpen)
            {
                CloseViewByLayer(EUILayer.Window_Layer);
            }
        }

        private void RegisterWindowSuppressor(BaseView view)
        {
            if (view.LayerType <= EUILayer.Window_Layer) return;

            if (_windowSuppressors.Add(view.ID) && _windowSuppressors.Count == 1)
            {
                HideAllWindows();
            }
        }

        private void UnregisterWindowSuppressor(BaseView view)
        {
            if (_windowSuppressors.Remove(view.ID) && _windowSuppressors.Count == 0)
            {
                RestoreAllWindows();
            }
        }

        private void HideAllWindows()
        {
            _suppressedWindowIds.Clear();
            if (!_viewDic.TryGetValue(EUILayer.Window_Layer, out var windows)) return;

            foreach (var view in windows)
            {
                var display = view.DisplayObject;
                if (display != null && display.visible)
                {
                    display.visible = false;
                    _suppressedWindowIds.Add(view.ID);
                }
            }
        }

        private void RestoreAllWindows()
        {
            if (!_viewDic.TryGetValue(EUILayer.Window_Layer, out var windows)) return;

            foreach (var id in _suppressedWindowIds)
            {
                var view = windows.Find(v => v.ID == id);
                if (view != null)
                {
                    var display = view.DisplayObject;
                    if (display != null)
                    {
                        display.visible = true;
                    }
                }
            }
            _suppressedWindowIds.Clear();
        }

        /// <summary>
        /// 窗口点击置顶入口：同步字典序与显示序（UI层级规则.md 第 4 节）。
        /// </summary>
        internal void BringWindowViewToFront(BaseWindow window)
        {
            BringToFront(window);
        }

        /// <summary>
        /// 指定View置顶
        /// </summary>
        /// <param name="view"></param>
        private void BringToFront(BaseView view)
        {
            var layer = view.LayerType;
            var list = _viewDic[layer];
            if (list.Remove(view))
            {
                list.Add(view);
                view.BringToFront();
                SortLayer(layer);
            }
        }

        /// <summary>
        /// 根据View列表刷新该层的显示顺序
        /// </summary>
        /// <param name="layer"></param>
        private void SortLayer(EUILayer layer)
        {
            var parent = GetLayer(layer);
            var list = _viewDic[layer].ToList();
            var childIndex = 0;
            for (int i = 0; i < list.Count; i++)
            {
                var view = list[i];
                var display = view.DisplayObject;
                if (display != null && display.parent == parent)
                {
                    parent.SetChildIndex(display, childIndex++);
                }
            }
        }

        /// <summary>
        /// 关闭指定View并执行回调
        /// </summary>
        private void InternalCloseView(EUILayer layer, BaseView targetView, Action onViewClosed)
        {
            if (_controllerDic.TryGetValue(targetView.ID, out var controller))
            {
                ReferencePool.Release(controller);
                ReferencePool.Release(targetView.Data);
                ReferencePool.Release(targetView);
                _controllerDic.Remove(targetView.ID);
                _viewDic[layer].Remove(targetView);
                UnregisterWindowSuppressor(targetView);
                onViewClosed?.Invoke();
            }
            else
            {
                Debug.LogError($"未找到[{targetView.GetType()}]对应的Controller");
            }
        }

        #endregion
    }
}
