using System;
using System.Collections.Generic;
using UnityEngine;
using ZEngine.Manager.Event;
using ZEngine.Manager.Pool;
using ZEngine.Manager.UI.UGUI;

namespace ZEngine.Manager.UI
{
    /// <summary>
    /// UGUI View 基类（MonoBehaviour，挂载到 UI 面板预制体上）
    /// </summary>
    public abstract class UBaseView : MonoBehaviour
    {
        /// <summary>
        /// 唯一 ID（GUID），同类型多实例时用于区分
        /// </summary>
        public string ID { get; internal set; } = Guid.NewGuid().ToString();

        /// <summary>
        /// UI 面板所属层级（由 UIViewAttribute 初始化）
        /// </summary>
        public UUILayer LayerType { get; internal set; }

        /// <summary>
        /// 是否单例（同类型只允许一个实例）
        /// </summary>
        public bool IsSingleton { get; internal set; }

        /// <summary>
        /// 是否全屏窗口（用于全屏遮挡自动隐藏）
        /// </summary>
        public bool IsFullScreen { get; internal set; }

        /// <summary>
        /// 是否可移除（View 自管理生命周期，如 NPC 死亡时标记为 true）
        /// </summary>
        public bool CanRemoved { get; set; }

        /// <summary>
        /// 对象池句柄（异步加载路径使用，关闭时归还对象池）
        /// </summary>
        internal SpawnGameObject PoolHandle { get; set; }

        /// <summary>
        /// 事件组（销毁时自动注销所有监听）
        /// </summary>
        protected EventGroup _eventGroup = new EventGroup();

        /// <summary>
        /// 数据模型
        /// </summary>
        private UBaseModel _data;
        public UBaseModel Data
        {
            get => _data;
            set
            {
                if (_data != value)
                {
                    _data = value;
                    OnDataChanged?.Invoke();
                }
            }
        }
        public Action OnDataChanged { get; set; }

        /// <summary>
        /// Controller 类型（子类覆盖指定具体 Controller）
        /// </summary>
        public virtual Type ControllerType => typeof(UBaseController);

        /// <summary>
        /// Model 类型（子类覆盖指定具体 Model）
        /// </summary>
        public virtual Type ModelType => typeof(UBaseModel);

        // key = 相对于 View 根节点的路径（如 "Header/NameText"），value = 该节点上所有 Component
        private readonly Dictionary<string, Component[]> _childComponents = new Dictionary<string, Component[]>();

        /// <summary>
        /// 遍历所有子节点并缓存 Component，由框架在 Initialize() 前自动调用，无需手动调用
        /// </summary>
        internal void BuildChildCache()
        {
            _childComponents.Clear();
            CollectChildComponents(transform, string.Empty);
        }

        private void CollectChildComponents(Transform node, string parentPath)
        {
            for (int i = 0; i < node.childCount; i++)
            {
                Transform child = node.GetChild(i);
                string path = string.IsNullOrEmpty(parentPath) ? child.name : $"{parentPath}/{child.name}";
                if (!_childComponents.ContainsKey(path))
                    _childComponents[path] = child.GetComponents<Component>();
                CollectChildComponents(child, path);
            }
        }

        /// <summary>
        /// 按相对路径获取子节点上指定类型的组件（路径格式同 Transform.Find，如 "Header/NameText"）
        /// </summary>
        public T GetChild<T>(string relativePath) where T : Component
        {
            if (_childComponents.TryGetValue(relativePath, out var comps))
            {
                for (int i = 0; i < comps.Length; i++)
                {
                    if (comps[i] is T result)
                        return result;
                }
            }
            return null;
        }

        /// <summary>
        /// 按相对路径获取子节点的 GameObject
        /// </summary>
        public GameObject GetChildGO(string relativePath)
        {
            if (_childComponents.TryGetValue(relativePath, out var comps) && comps.Length > 0)
                return comps[0].gameObject;
            return null;
        }

        /// <summary>
        /// 初始化（资源实例化后、OnComplete 前调用，此时子节点缓存已就绪）
        /// </summary>
        public virtual void Initialize() { }

        /// <summary>
        /// 资源加载 / 绑定完成回调
        /// </summary>
        public virtual void OnComplete() { }

        /// <summary>
        /// 释放（销毁或归还对象池）
        /// </summary>
        public virtual void OnRelease()
        {
            _eventGroup.RemoveAllListener();
            OnDataChanged = null;
            _data = null;
            _childComponents.Clear();

            if (PoolHandle != null)
            {
                PoolHandle.Restore();
                PoolHandle = null;
            }
            else
            {
                this.transform.SetParent(null);
                Destroy(this.gameObject);
            }
        }
    }
}
