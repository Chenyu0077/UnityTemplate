using System;
using System.Collections;
using System.Collections.Generic;
using GameScripts.Core;
using GameScripts.Modules.Input;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GameScripts.Tests.Framework
{
    /// <summary>
    /// PlayMode 玩法测试基类：封装虚拟键鼠隔离（<see cref="InputTestFixture"/>）、
    /// 未预期错误日志拦截，以及 Boot / Demo 场景切换与超时等待辅助方法。
    /// <para>新增玩法的 <c>[UnityTest]</c> 可直接继承本类，避免重复编写启动、日志拦截和清理样板。</para>
    /// </summary>
    public abstract class PlayModeTestBase : InputTestFixture
    {
        protected const float DefaultTimeoutSeconds = 90f;
        private const string KnownEditorRenderAssert = "GetTransformInfoExpectUpToDate";

        private readonly List<string> _unexpectedLogs = new List<string>();
        private bool _previousIgnoreFailingMessages;
        private bool _previousIgnoreApplicationFocus;

        /// <summary>
        /// 本次测试隔离环境下的虚拟键盘设备。
        /// </summary>
        protected Keyboard Keyboard { get; private set; }

        /// <summary>
        /// 本次测试隔离环境下的虚拟鼠标设备。
        /// </summary>
        protected Mouse Mouse { get; private set; }

        [SetUp]
        public override void Setup()
        {
            base.Setup();
            _unexpectedLogs.Clear();
            _previousIgnoreFailingMessages = LogAssert.ignoreFailingMessages;
            _previousIgnoreApplicationFocus = GameInput.IgnoreApplicationFocus;
            LogAssert.ignoreFailingMessages = true;
            GameInput.IgnoreApplicationFocus = true;
            Application.logMessageReceived += CollectUnexpectedLog;

            Keyboard = InputSystem.AddDevice<Keyboard>();
            Mouse = InputSystem.AddDevice<Mouse>();
            GameInput.Current?.RefreshInputSystem();
        }

        [TearDown]
        public override void TearDown()
        {
            Application.logMessageReceived -= CollectUnexpectedLog;
            LogAssert.ignoreFailingMessages = _previousIgnoreFailingMessages;
            GameInput.IgnoreApplicationFocus = _previousIgnoreApplicationFocus;
            if (Mouse != null) Set(Mouse.scroll, Vector2.zero);
            GameInput.Current?.Reset();
            Keyboard = null;
            Mouse = null;
            base.TearDown();

            Assert.That(_unexpectedLogs, Is.Empty,
                "测试期间出现未预期的错误日志：\n" + string.Join("\n", _unexpectedLogs));
        }

        /// <summary>
        /// 确保常驻启动场景 <c>Boot</c> 与 <see cref="GameLauncher"/> 就绪并停留在主菜单。
        /// <para>同一 PlayMode 会话内多个测试复用常驻 <see cref="GameLauncher"/>，避免重复初始化 ZEngine/YooAsset。</para>
        /// </summary>
        protected IEnumerator BootToMainMenu(float timeoutSeconds = DefaultTimeoutSeconds)
        {
            if (GameLauncher.Instance == null)
                yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);

            yield return WaitUntil(
                () => GameLauncher.Instance != null && GameLauncher.Instance.IsReady,
                "GameLauncher 未在超时前就绪。",
                timeoutSeconds);

            if (GameFlow.Instance.CurrentNodeName != nameof(MainMenuNode))
                yield return ReturnToMainMenu(timeoutSeconds);

            GameInput.Current?.RefreshInputSystem();
            Assert.That(GameFlow.Instance.CurrentNodeName, Is.EqualTo(nameof(MainMenuNode)));
        }

        /// <summary>
        /// 从当前流程进入示例场景 <see cref="DemoNode"/> 并等待场景加载与首帧初始化完成。
        /// </summary>
        protected IEnumerator EnterDemoScene(float timeoutSeconds = DefaultTimeoutSeconds)
        {
            Assert.IsTrue(GameFlow.Instance.ChangeNode<DemoNode>(), "无法进入示例场景");
            yield return WaitUntil(
                () => SceneManager.GetSceneByName(DemoNode.SceneName).isLoaded,
                "示例场景未在超时前加载。",
                timeoutSeconds);
            yield return null; // 让 DemoScene.Start 跑完
        }

        /// <summary>
        /// 返回主菜单并等待示例场景卸载完成。
        /// </summary>
        protected IEnumerator ReturnToMainMenu(float timeoutSeconds = DefaultTimeoutSeconds)
        {
            Assert.IsTrue(GameFlow.Instance.ChangeNode<MainMenuNode>(), "无法返回主菜单");
            yield return WaitUntil(
                () => !SceneManager.GetSceneByName(DemoNode.SceneName).isLoaded,
                "示例场景未在超时前卸载。",
                timeoutSeconds);
        }

        /// <summary>
        /// 带超时保护的逐帧等待辅助方法，避免条件永不满足导致测试挂死。
        /// </summary>
        protected static IEnumerator WaitUntil(
            Func<bool> predicate,
            string timeoutMessage,
            float timeoutSeconds = DefaultTimeoutSeconds)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!predicate())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail(timeoutMessage);
                yield return null;
            }
        }

        private void CollectUnexpectedLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Assert && type != LogType.Exception) return;
            if (condition.IndexOf(KnownEditorRenderAssert, StringComparison.Ordinal) >= 0) return;
            _unexpectedLogs.Add($"[{type}] {condition}");
        }
    }
}
