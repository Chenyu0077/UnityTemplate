using GameScripts.Core;
using NUnit.Framework;

namespace GameScripts.Tests.Framework
{
    /// <summary>PlayMode 冒烟测试：确认模块注册表在运行时可装配、更新并释放。</summary>
    public sealed class ModuleLifecyclePlayModeTests
    {
        [Test]
        public void RegistryInitializesUpdatesAndDisposesModules()
        {
            var registry = new GameModuleRegistry();
            var probe = new ProbeModule();
            registry.Register(probe);

            registry.InitializeAll();
            Assert.IsTrue(probe.Initialized);
            Assert.AreEqual(0, probe.Updates);

            registry.UpdateAll();
            Assert.AreEqual(1, probe.Updates);

            registry.DisposeAll();
            Assert.IsTrue(probe.Disposed);
        }

        private sealed class ProbeModule : GameModule, IUpdateModule
        {
            public bool Initialized { get; private set; }
            public bool Disposed { get; private set; }
            public int Updates { get; private set; }

            public override void Initialize() => Initialized = true;
            public void Update() => Updates++;
            public override void Dispose() => Disposed = true;
        }
    }
}
