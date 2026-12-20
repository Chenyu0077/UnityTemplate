using System;
using GameScripts.UI;
using ZEngine.Manager.UI;

namespace GameScripts.Core
{
    /// <summary>
    /// 游戏模块入口：持有 <see cref="GameModuleRegistry"/>，把启动、逐帧、重置、释放转发给它。
    /// 模块清单在 <see cref="GameModules"/> 里显式登记，不再反射扫描程序集。
    /// </summary>
    public sealed class GameMain
    {
        private readonly GameModuleRegistry registry;
        private readonly GameFlow flow;
        private bool running;

        public GameMain() : this(GameModules.CreateRegistry()) { }

        /// <param name="registry">已登记好模块的注册表。</param>
        public GameMain(GameModuleRegistry registry)
        {
            this.registry = registry ?? throw new ArgumentNullException(nameof(registry));
            flow = GameFlow.Instance;
        }

        public GameModuleRegistry Modules => registry;

        public bool IsRunning => running;
        public GameFlow Flow => flow;

        public void Run()
        {
            if (running) throw new InvalidOperationException("模块入口已经启动。");

            try
            {
                registry.InitializeAll();
                flow.Start();
                running = true;
            }
            catch
            {
                registry.DisposeAll();
                throw;
            }
        }

        /// <summary>重置全部模块到“尚未开局”状态（新游戏、读档、回大厅）；返回失败模块数。</summary>
        public int Reset() => registry.ResetAll();

        public void Update()
        {
            if (!running) return;
            registry.UpdateAll();
            flow.Update();
        }

        public void LateUpdate()
        {
            if (running) registry.LateUpdateAll();
        }

        public void FixedUpdate()
        {
            if (!running) return;
            registry.FixedUpdateAll();
            flow.FixedUpdate();
        }

        public void Destroy()
        {
            running = false;
            // 节点退出可能仍需访问模块和 UIManager，必须先停止流程。
            try { flow.Stop(); }
            finally { registry.DisposeAll(); }
        }
    }
}
