using System;
using GameScripts.Modules.Input;
using GameScripts.UI;
using NUnit.Framework;

namespace GameScripts.Tests.Input
{
    /// <summary>验证世界内继续操作不重新进入旅程，以及 Esc 的单层消费。</summary>
    public sealed class MainMenuInputTests
    {
        [Test]
        public void InGameContinueResumesWithoutRequestingJourneyAndReleaseClearsCallbacks()
        {
            var model = new MainModel { IsInGame = true, CanContinue = true };
            int resumed = 0, journeys = 0;
            model.ResumeRequested += () => resumed++;
            model.NewJourneyRequested += () => journeys++;
            model.ContinueJourneyRequested += () => journeys++;
            model.RequestContinue();
            Assert.AreEqual(1, resumed);
            Assert.AreEqual(0, journeys);
            model.IsBusy = true;
            model.RequestContinue();
            Assert.AreEqual(1, resumed);
            model.IsBusy = false; model.IsInGame = false;
            model.RequestContinue();
            Assert.AreEqual(1, journeys);
            model.OnRelease();
            model.RequestContinue();
            Assert.AreEqual(1, resumed);
            Assert.AreEqual(1, journeys);
            Assert.IsFalse(model.IsInGame);
        }

        [Test]
        public void EscapeOpensOnceThenClosesTopSubmenuBeforeMainMenuWithoutReopening()
        {
            using (var router = new InputRouter())
            {
                var escape = InputButtons.OpenMenu | InputButtons.Cancel;
                router.Pump(new InputSample { Held = escape, Pressed = escape });
                Assert.IsTrue(router.ConsumePress(InputActionId.OpenMenu));
                int mainClosed = 0, subClosed = 0;
                IDisposable main = null, sub = null;
                main = router.Block(InputContext.Menu, action =>
                {
                    if (action != InputActionId.Cancel) return;
                    mainClosed++; main.Dispose();
                });
                router.Pump(new InputSample { Held = escape });
                Assert.AreEqual(0, mainClosed, "打开菜单时仍按住的 Esc 不得立即关闭菜单");
                sub = router.Block(InputContext.Menu, action =>
                {
                    if (action != InputActionId.Cancel) return;
                    subClosed++; sub.Dispose();
                });
                router.Pump(default);
                router.Pump(new InputSample { Held = escape, Pressed = escape });
                Assert.AreEqual(1, subClosed);
                Assert.AreEqual(0, mainClosed);
                Assert.IsFalse(router.ConsumePress(InputActionId.OpenMenu));
                router.Pump(default);
                router.Pump(new InputSample { Held = escape, Pressed = escape });
                Assert.AreEqual(1, mainClosed);
                Assert.IsFalse(router.ConsumePress(InputActionId.OpenMenu), "关闭按键不得穿透后重新打开主菜单");
            }
        }
    }
}
