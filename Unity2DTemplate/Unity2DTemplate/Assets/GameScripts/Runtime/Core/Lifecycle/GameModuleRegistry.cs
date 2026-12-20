using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameScripts.Core
{
    /// <summary>模块生命周期某一阶段失败时抛出，携带模块类型与阶段名。</summary>
    public sealed class GameModuleException : Exception
    {
        public GameModuleException(IGameModule module, string phase, Exception inner)
            : base($"模块 {module?.GetType().Name ?? "<null>"} 在 {phase} 阶段失败：{inner?.Message}", inner)
        {
            ModuleType = module?.GetType();
            Phase = phase;
        }

        public Type ModuleType { get; }
        public string Phase { get; }
    }

    /// <summary>
    /// 模块注册表：登记 + 有序生命周期 + 失败隔离。
    /// <para>初始化按 Priority 升序；Reset / Dispose 逆序执行，保证依赖方先于被依赖方收尾。</para>
    /// <para>Initialize 中途失败会回滚已装配的模块；Reset / Dispose 单个模块异常只记日志，不影响其它模块。</para>
    /// </summary>
    public sealed class GameModuleRegistry
    {
        private readonly List<IGameModule> modules = new List<IGameModule>(16);
        private readonly List<int> order = new List<int>(16);
        private readonly List<IUpdateModule> updateModules = new List<IUpdateModule>(8);
        private readonly List<ILateUpdateModule> lateUpdateModules = new List<ILateUpdateModule>(4);
        private readonly List<IFixedUpdateModule> fixedUpdateModules = new List<IFixedUpdateModule>(4);

        private bool initialized;
        private bool disposed;

        /// <summary>已登记的模块，顺序为初始化顺序。</summary>
        public IReadOnlyList<IGameModule> Modules => modules;

        public bool IsInitialized => initialized;

        /// <summary>最近一次 <see cref="ResetAll"/> 中失败的模块数。</summary>
        public int LastResetFailureCount { get; private set; }

        /// <summary>登记一个模块。重复实例或同类型重复登记都会抛异常。</summary>
        public void Register(IGameModule module)
        {
            if (module == null) throw new ArgumentNullException(nameof(module));
            if (initialized) throw new InvalidOperationException("模块已初始化，不能再登记：" + module.GetType().Name);

            for (int i = 0; i < modules.Count; i++)
            {
                if (ReferenceEquals(modules[i], module)) throw new InvalidOperationException("模块重复登记：" + module.GetType().Name);
                if (modules[i].GetType() == module.GetType()) throw new InvalidOperationException("同类型模块只能登记一次：" + module.GetType().Name);
            }

            modules.Add(module);
            order.Add(order.Count);
        }

        public T Get<T>() where T : class, IGameModule
        {
            if (TryGet(out T module)) return module;
            throw new InvalidOperationException("模块未登记：" + typeof(T).Name);
        }

        public bool TryGet<T>(out T module) where T : class, IGameModule
        {
            for (int i = 0; i < modules.Count; i++)
            {
                if (modules[i] is T typed)
                {
                    module = typed;
                    return true;
                }
            }
            module = null;
            return false;
        }

        /// <summary>按 Priority 升序装配全部模块；重复调用直接返回。</summary>
        public void InitializeAll()
        {
            if (disposed) throw new ObjectDisposedException(nameof(GameModuleRegistry));
            if (initialized) return;

            SortByPriority();

            int initializedCount = 0;
            try
            {
                for (; initializedCount < modules.Count; initializedCount++)
                {
                    IGameModule module = modules[initializedCount];
                    try
                    {
                        module.Initialize();
                    }
                    catch (Exception error)
                    {
                        // 装配失败说明可能有半成品状态，先让它自己释放，再由外层回滚先前成功的模块。
                        SafeDispose(module, "Initialize 失败清理");
                        throw new GameModuleException(module, "Initialize", error);
                    }
                }
            }
            catch
            {
                for (int i = initializedCount - 1; i >= 0; i--) SafeDispose(modules[i], "Initialize 回滚");
                throw;
            }

            CollectTicks();
            initialized = true;
        }

        /// <summary>逆序重置；返回失败模块数。未初始化时什么也不做。</summary>
        public int ResetAll()
        {
            if (!initialized) return 0;

            int failures = 0;
            for (int i = modules.Count - 1; i >= 0; i--)
            {
                try
                {
                    modules[i].Reset();
                }
                catch (Exception error)
                {
                    failures++;
                    GameLog.Exception(new GameModuleException(modules[i], "Reset", error));
                }
            }

            LastResetFailureCount = failures;
            return failures;
        }

        /// <summary>逆序释放；幂等。</summary>
        public void DisposeAll()
        {
            if (disposed) return;

            for (int i = modules.Count - 1; i >= 0; i--) SafeDispose(modules[i], "Dispose");

            updateModules.Clear();
            lateUpdateModules.Clear();
            fixedUpdateModules.Clear();
            initialized = false;
            disposed = true;
        }

        public void UpdateAll()
        {
            if (!initialized) return;
            for (int i = 0; i < updateModules.Count; i++) updateModules[i].Update();
        }

        public void LateUpdateAll()
        {
            if (!initialized) return;
            for (int i = 0; i < lateUpdateModules.Count; i++) lateUpdateModules[i].LateUpdate();
        }

        public void FixedUpdateAll()
        {
            if (!initialized) return;
            for (int i = 0; i < fixedUpdateModules.Count; i++) fixedUpdateModules[i].FixedUpdate();
        }

        private void SafeDispose(IGameModule module, string phase)
        {
            try
            {
                module.Dispose();
            }
            catch (Exception error)
            {
                GameLog.Exception(new GameModuleException(module, phase, error));
            }
        }

        private void CollectTicks()
        {
            updateModules.Clear();
            lateUpdateModules.Clear();
            fixedUpdateModules.Clear();

            for (int i = 0; i < modules.Count; i++)
            {
                if (modules[i] is IUpdateModule update) updateModules.Add(update);
                if (modules[i] is ILateUpdateModule lateUpdate) lateUpdateModules.Add(lateUpdate);
                if (modules[i] is IFixedUpdateModule fixedUpdate) fixedUpdateModules.Add(fixedUpdate);
            }
        }

        /// <summary>按 Priority 升序排序；Priority 相同保持登记顺序（稳定排序）。</summary>
        private void SortByPriority()
        {
            int count = modules.Count;
            var indices = new int[count];
            for (int i = 0; i < count; i++) indices[i] = i;

            Array.Sort(indices, (left, right) =>
            {
                int byPriority = modules[left].Priority.CompareTo(modules[right].Priority);
                return byPriority != 0 ? byPriority : order[left].CompareTo(order[right]);
            });

            var sortedModules = new List<IGameModule>(count);
            var sortedOrder = new List<int>(count);
            for (int i = 0; i < count; i++)
            {
                sortedModules.Add(modules[indices[i]]);
                sortedOrder.Add(i);
            }

            modules.Clear();
            modules.AddRange(sortedModules);
            order.Clear();
            order.AddRange(sortedOrder);
        }
    }
}
