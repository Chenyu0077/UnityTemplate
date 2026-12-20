using System;
using System.Collections.Generic;
using GameScripts.Core;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace GameScripts.Tests.Core
{
    /// <summary>模块注册表契约：有序装配、逆序收尾、失败隔离、幂等释放。</summary>
    public sealed class GameModuleRegistryTests
    {
        private readonly List<string> log = new List<string>();

        [TearDown]
        public void TearDown()
        {
            LogAssert.ignoreFailingMessages = false;
            log.Clear();
        }

        private class FakeModule : GameModule
        {
            public FakeModule(string name, int priority, List<string> log)
            {
                Name = name;
                PriorityValue = priority;
                Log = log;
            }

            public string Name { get; }
            public List<string> Log { get; }
            public int PriorityValue { get; }
            public int InitializeCount { get; private set; }
            public int ResetCount { get; private set; }
            public int DisposeCount { get; private set; }
            public bool ThrowOnInitialize { get; set; }
            public bool ThrowOnReset { get; set; }

            public override int Priority => PriorityValue;

            public override void Initialize()
            {
                InitializeCount++;
                Log.Add("init:" + Name);
                if (ThrowOnInitialize) throw new InvalidOperationException(Name + " initialize failed");
            }

            public override void Reset()
            {
                ResetCount++;
                Log.Add("reset:" + Name);
                if (ThrowOnReset) throw new InvalidOperationException(Name + " reset failed");
            }

            public override void Dispose()
            {
                DisposeCount++;
                Log.Add("dispose:" + Name);
            }
        }

        // 注册表按类型去重，因此需要不同子类代表不同模块实例。
        private sealed class FakeModuleA : FakeModule
        {
            public FakeModuleA(string name, int priority, List<string> log) : base(name, priority, log) { }
        }

        private sealed class FakeModuleB : FakeModule
        {
            public FakeModuleB(string name, int priority, List<string> log) : base(name, priority, log) { }
        }

        private sealed class FakeModuleC : FakeModule
        {
            public FakeModuleC(string name, int priority, List<string> log) : base(name, priority, log) { }
        }
        private sealed class TickModule : FakeModule, IUpdateModule, ILateUpdateModule, IFixedUpdateModule
        {
            public TickModule(string name, int priority, List<string> log) : base(name, priority, log) { }

            public int UpdateCount { get; private set; }
            public int LateUpdateCount { get; private set; }
            public int FixedUpdateCount { get; private set; }

            public void Update() { UpdateCount++; Log.Add("update:" + Name); }
            public void LateUpdate() { LateUpdateCount++; }
            public void FixedUpdate() { FixedUpdateCount++; }
        }

        private GameModuleRegistry CreateRegistry(params IGameModule[] modules)
        {
            var registry = new GameModuleRegistry();
            foreach (var module in modules) registry.Register(module);
            return registry;
        }

        [Test]
        public void InitializeRunsInPriorityOrder()
        {
            var late = new FakeModuleC("late", 100, log);
            var early = new FakeModuleA("early", -1000, log);
            var middle = new FakeModuleB("middle", 0, log);

            CreateRegistry(late, early, middle).InitializeAll();

            Assert.That(log, Is.EqualTo(new[] { "init:early", "init:middle", "init:late" }));
        }

        [Test]
        public void SamepriorityKeepsRegistrationOrder()
        {
            var first = new FakeModuleA("first", 10, log);
            var second = new FakeModuleB("second", 10, log);

            CreateRegistry(first, second).InitializeAll();

            Assert.That(log, Is.EqualTo(new[] { "init:first", "init:second" }));
        }

        [Test]
        public void ResetAndDisposeRunInReverseOrder()
        {
            var registry = CreateRegistry(
                new FakeModuleA("a", -100, log),
                new FakeModuleB("b", 0, log),
                new FakeModuleC("c", 100, log));
            registry.InitializeAll();
            log.Clear();

            registry.ResetAll();
            Assert.That(log, Is.EqualTo(new[] { "reset:c", "reset:b", "reset:a" }));

            log.Clear();
            registry.DisposeAll();
            Assert.That(log, Is.EqualTo(new[] { "dispose:c", "dispose:b", "dispose:a" }));
        }

        [Test]
        public void InitializeFailureRollsBackAlreadyInitializedModules()
        {
            var first = new FakeModuleA("first", -100, log);
            var broken = new FakeModuleB("broken", 0, log) { ThrowOnInitialize = true };
            var never = new FakeModuleC("never", 100, log);
            var registry = CreateRegistry(first, broken, never);

            Assert.Throws<GameModuleException>(() => registry.InitializeAll());

            Assert.That(first.InitializeCount, Is.EqualTo(1));
            Assert.That(first.DisposeCount, Is.EqualTo(1), "已装配的模块必须回滚释放");
            Assert.That(broken.DisposeCount, Is.EqualTo(1), "装配失败的模块也要释放");
            Assert.That(never.InitializeCount, Is.EqualTo(0));
            Assert.That(registry.IsInitialized, Is.False);
        }

        [Test]
        public void ResetFailureDoesNotStopOtherModules()
        {
            LogAssert.ignoreFailingMessages = true;

            var a = new FakeModuleA("a", -100, log);
            var broken = new FakeModuleB("broken", 0, log) { ThrowOnReset = true };
            var c = new FakeModuleC("c", 100, log);
            var registry = CreateRegistry(a, broken, c);
            registry.InitializeAll();
            log.Clear();

            int failures = registry.ResetAll();

            Assert.That(failures, Is.EqualTo(1));
            Assert.That(registry.LastResetFailureCount, Is.EqualTo(1));
            Assert.That(a.ResetCount, Is.EqualTo(1));
            Assert.That(c.ResetCount, Is.EqualTo(1));
        }

        [Test]
        public void DisposeIsIdempotent()
        {
            var module = new FakeModule("only", 0, log);
            var registry = CreateRegistry(module);
            registry.InitializeAll();

            registry.DisposeAll();
            registry.DisposeAll();

            Assert.That(module.DisposeCount, Is.EqualTo(1));
        }

        [Test]
        public void RejectsDuplicateType()
        {
            var registry = CreateRegistry(new FakeModule("a", 0, log));
            Assert.Throws<InvalidOperationException>(() => registry.Register(new FakeModule("b", 0, log)));
        }

        [Test]
        public void RegisterAfterInitializeThrows()
        {
            var registry = CreateRegistry(new FakeModule("a", 0, log));
            registry.InitializeAll();

            Assert.Throws<InvalidOperationException>(() => registry.Register(new TickModule("b", 0, log)));
        }

        [Test]
        public void OnlyTickModulesReceiveFrameCallbacks()
        {
            var plain = new FakeModuleA("plain", 0, log);
            var ticking = new TickModule("ticking", 10, log);
            var registry = CreateRegistry(plain, ticking);
            registry.InitializeAll();

            registry.UpdateAll();
            registry.LateUpdateAll();
            registry.FixedUpdateAll();

            Assert.That(ticking.UpdateCount, Is.EqualTo(1));
            Assert.That(ticking.LateUpdateCount, Is.EqualTo(1));
            Assert.That(ticking.FixedUpdateCount, Is.EqualTo(1));
            Assert.That(log, Does.Not.Contain("update:plain"));
        }

        [Test]
        public void TryGetFindsRegisteredModule()
        {
            var module = new TickModule("ticking", 0, log);
            var registry = CreateRegistry(module);

            Assert.That(registry.TryGet<TickModule>(out var found), Is.True);
            Assert.That(found, Is.SameAs(module));
            Assert.That(registry.TryGet<FakeModule>(out _), Is.True);
        }
    }
}
