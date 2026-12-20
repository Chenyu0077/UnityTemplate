using System.Collections;
using GameScripts.Core;
using GameScripts.Demo;
using GameScripts.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using ZEngine.Manager.UI;

namespace GameScripts.Tests.Framework
{
    /// <summary>
    /// 模板竖切冒烟与虚拟输入玩法测试：
    /// 覆盖 Boot → 主菜单 → 示例场景 → 虚拟键鼠控制相机 → FairyGUI 模板面板 → 返回主菜单。
    /// </summary>
    public sealed class DemoSmokePlayModeTests : PlayModeTestBase
    {
        [UnityTest]
        public IEnumerator BootMenuDemoAndPanel()
        {
            yield return BootToMainMenu();

            DemoModule demo = null;
            Assert.That(GameLauncher.Instance.Modules.TryGet(out demo), Is.True, "DemoModule 未注册");
            Assert.That(demo.Items.Count, Is.EqualTo(2), "Luban 示例表应导出 2 行（demo_tbitem.json）");

            yield return EnterDemoScene();

            Assert.That(Camera.main, Is.Not.Null, "示例场景需要主相机（Boot 场景提供）。");
            Assert.That(GameObject.Find("DemoScene"), Is.Not.Null, "示例场景缺少 DemoScene 组件对象。");

            var view = TemplateDemo.Open();
            Assert.That(view, Is.Not.Null, "模板面板未打开");
            Assert.That(view.Data, Is.TypeOf<TemplateModel>());
            var model = (TemplateModel)view.Data;
            Assert.That(model.Items.Count, Is.GreaterThan(0));

            UIManager.Instance.CloseView(view.ID);
            yield return ReturnToMainMenu();
        }

        [UnityTest]
        public IEnumerator DemoCameraRespondsToVirtualKeyboardAndScroll()
        {
            yield return BootToMainMenu();
            yield return EnterDemoScene();

            Camera mainCamera = Camera.main;
            Assert.That(mainCamera, Is.Not.Null);
            float startX = mainCamera.transform.position.x;
            float startSize = mainCamera.orthographicSize;

            // 模拟按住 D 键推进若干帧，验证正交相机向右平移。
            Press(Keyboard.dKey);
            for (int i = 0; i < 6; i++) yield return null;
            Release(Keyboard.dKey);
            yield return null;

            Assert.That(mainCamera.transform.position.x, Is.GreaterThan(startX),
                "按下虚拟 D 键后 2D 主相机应向右平移。");

            // 模拟鼠标滚轮向上滚动，验证正交相机视野缩小（放大画面）。
            Set(Mouse.scroll, new Vector2(0f, 120f));
            yield return null;
            yield return null;
            Set(Mouse.scroll, Vector2.zero);

            Assert.That(mainCamera.orthographicSize, Is.LessThan(startSize),
                "向上滚动虚拟滚轮后 2D 主相机 orthographicSize 应减小。");

            yield return ReturnToMainMenu();
        }
    }
}
