using System;
using GameScripts.Demo;
using GameScripts.Modules.Input;
using GameScripts.Modules.Mod;

namespace GameScripts.Core
{
    /// <summary>
    /// 唯一的模块登记处。
    /// <para>新增功能模块：实现 <see cref="IGameModule"/>（或继承 <see cref="GameModule"/>），
    /// 然后在这里加一行 <c>registry.Register(new XxxModule());</c>。</para>
    /// <para>实际装配顺序由 <see cref="IGameModule.Priority"/> 决定，与登记顺序无关；登记顺序只用于同 Priority 时的稳定排序。</para>
    /// <para>Priority 约定：负数 = 基础设施；0~99 = 玩法与表现；100 以上 = 会话/联机。</para>
    /// </summary>
    public static class GameModules
    {
        public static GameModuleRegistry CreateRegistry()
        {
            var registry = new GameModuleRegistry();
            RegisterAll(registry);
            return registry;
        }

        public static void RegisterAll(GameModuleRegistry registry)
        {
            if (registry == null) throw new ArgumentNullException(nameof(registry));

            // ---- 基础设施：负数 ----
            registry.Register(new InputModule());   // -1000 输入采样，必须早于其它模块
            registry.Register(new ModModule());     // -800  MOD 日志与调试按钮等静态状态

            // ---- 玩法与表现：0~99 ----
            registry.Register(new DemoModule());    // 10    示例内容：Luban 表加载与示例数据
        }
    }
}
