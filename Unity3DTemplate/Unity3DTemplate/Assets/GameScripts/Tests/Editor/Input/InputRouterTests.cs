using System;
using GameScripts.Modules.Input;
using NUnit.Framework;

namespace GameScripts.Tests.Input
{
    public sealed class InputRouterTests
    {
        private static InputSample Buttons(InputButtons held = 0, InputButtons pressed = 0, InputButtons released = 0)
            => new InputSample { Held = held, Pressed = pressed, Released = released };

        [Test] public void ReservedWorldClickSurvivesEarlierPlayerTicksAndMultipleSamples()
        {
            using (var router = new InputRouter())
            using (router.ReservePlayerButtons(InputButtons.UseItem))
            {
                router.Pump(Buttons(pressed: InputButtons.UseItem | InputButtons.Jump, released: InputButtons.UseItem));
                var player = router.ConsumePlayerInput();
                Assert.IsTrue(player.JumpPressed);
                Assert.AreEqual(InputButtons.None, player.Pressed & InputButtons.UseItem);
                router.Pump(default);
                router.ConsumePlayerInput();
                Assert.IsTrue(router.ConsumePress(InputActionId.UseItem));
                Assert.IsFalse(router.ConsumePress(InputActionId.UseItem), "同一次放置仍只能消费一次。");
            }
        }

        [Test] public void ClosingNestedReservationsDoesNotReplayClicksOrHeldItemUse()
        {
            using (var router = new InputRouter())
            {
                var first = router.ReservePlayerButtons(InputButtons.UseItem);
                var second = router.ReservePlayerButtons(InputButtons.UseItem);
                router.Pump(Buttons(InputButtons.UseItem, InputButtons.UseItem));
                first.Dispose();
                Assert.AreEqual(InputButtons.None, router.ConsumePlayerInput().Pressed & InputButtons.UseItem);
                Assert.IsTrue(router.ConsumePress(InputActionId.UseItem));
                second.Dispose(); second.Dispose();
                router.Pump(Buttons(InputButtons.UseItem));
                Assert.AreEqual(InputButtons.None, router.ConsumePlayerInput().Held & InputButtons.UseItem);
                router.Pump(Buttons(released: InputButtons.UseItem));
                router.Pump(Buttons(InputButtons.UseItem, InputButtons.UseItem));
                Assert.AreEqual(InputButtons.UseItem, router.ConsumePlayerInput().Pressed & InputButtons.UseItem);
            }
        }

        [Test] public void ReservationsRespectUiBlockingAndDoNotBlockMovement()
        {
            using (var router = new InputRouter())
            using (router.ReservePlayerButtons(InputButtons.UseItem | InputButtons.Slot1))
            {
                router.Pump(new InputSample { Move = new InputVector(0, 1), Pressed = InputButtons.Slot1 });
                Assert.AreEqual(1, router.ConsumePlayerInput().Move.Y);
                Assert.IsTrue(router.ConsumePress(InputActionId.Slot1));
                router.SetPointerBlocked(true);
                router.Pump(Buttons(InputButtons.UseItem, InputButtons.UseItem));
                Assert.IsFalse(router.ConsumePress(InputActionId.UseItem));
                router.SetPointerBlocked(false);
                router.Pump(Buttons(InputButtons.UseItem));
                Assert.IsFalse(router.ConsumePress(InputActionId.UseItem));
                router.Pump(Buttons(released: InputButtons.UseItem));
                router.Pump(Buttons(InputButtons.UseItem, InputButtons.UseItem));
                Assert.IsTrue(router.ConsumePress(InputActionId.UseItem));
                using (router.Block(InputContext.Inventory))
                {
                    router.Pump(Buttons(InputButtons.UseItem, InputButtons.UseItem));
                    Assert.IsFalse(router.ConsumePress(InputActionId.UseItem));
                }
            }
        }

        [Test] public void DiagonalMoveIsNormalizedAndInvalidValuesAreNeutral()
        {
            using (var router = new InputRouter())
            {
                router.Pump(new InputSample { Move = new InputVector(1, 1) });
                var move = router.ConsumePlayerInput().Move;
                Assert.That(move.X * move.X + move.Y * move.Y, Is.EqualTo(1).Within(.0001));
                router.Pump(new InputSample { Move = new InputVector(float.NaN, float.PositiveInfinity), Zoom = float.NaN });
                Assert.AreEqual(0, router.ConsumePlayerInput().Move.X);
                Assert.AreEqual(0, router.ConsumeCameraInput().Zoom);
            }
        }

        [Test] public void CompleteTapBetweenTicksKeepsBothEdgesAndIsConsumedOnce()
        {
            using (var router = new InputRouter())
            {
                router.Pump(Buttons(pressed: InputButtons.Jump, released: InputButtons.Jump));
                router.Pump(default);
                var input = router.ConsumePlayerInput();
                Assert.IsTrue(input.JumpPressed);
                Assert.AreEqual(InputButtons.Jump, input.Released);
                Assert.AreEqual(InputButtons.None, input.Held);
                Assert.IsFalse(router.ConsumePlayerInput().JumpPressed);
            }
        }

        [Test] public void HeldValuesCanBeReadByMultipleTicksWithoutReplayingEdges()
        {
            using (var router = new InputRouter())
            {
                router.Pump(Buttons(InputButtons.Sprint | InputButtons.Jump, InputButtons.Jump));
                Assert.IsTrue(router.ConsumePlayerInput().JumpPressed);
                var next = router.ConsumePlayerInput();
                Assert.IsFalse(next.JumpPressed);
                Assert.IsTrue(next.SprintHeld);
            }
        }

        [Test] public void TextEntryClearsPendingJumpAndImmediatelyCancelsHeldActions()
        {
            using (var router = new InputRouter())
            {
                router.Pump(Buttons(InputButtons.Interact | InputButtons.PushToTalk, InputButtons.Jump));
                InputButtons canceled = 0;
                router.ActionsCanceled += value => canceled |= value;
                using (router.Block(InputContext.TextEntry))
                {
                    var input = router.ConsumePlayerInput();
                    Assert.IsFalse(input.JumpPressed);
                    Assert.IsFalse(router.IsHeld(InputActionId.PushToTalk));
                    Assert.That(canceled.HasFlag(InputButtons.Interact));
                    Assert.That(canceled.HasFlag(InputButtons.PushToTalk));
                    Assert.That(input.Canceled.HasFlag(InputButtons.Jump));
                }
            }
        }

        [Test] public void NestedContextsCanCloseOutOfOrderWithoutUnblockingMovement()
        {
            using (var router = new InputRouter())
            {
                var reading = router.Block(InputContext.Reading);
                var menu = router.Block(InputContext.Menu);
                reading.Dispose();
                router.Pump(new InputSample { Move = new InputVector(0, 1) });
                Assert.AreEqual(0, router.ConsumePlayerInput().Move.Y);
                menu.Dispose(); menu.Dispose();
                router.Pump(new InputSample { Move = new InputVector(0, 1) });
                Assert.AreEqual(1, router.ConsumePlayerInput().Move.Y);
            }
        }

        [Test] public void ButtonsHeldAcrossAContextMustReleaseBeforeTheyCanResume()
        {
            using (var router = new InputRouter())
            {
                router.Pump(Buttons(InputButtons.UseItem, InputButtons.UseItem));
                var scope = router.Block(InputContext.Reading);
                scope.Dispose();
                router.Pump(Buttons(InputButtons.UseItem));
                Assert.AreEqual(InputButtons.None, router.ConsumePlayerInput().Held);
                router.Pump(Buttons(released: InputButtons.UseItem));
                router.Pump(Buttons(InputButtons.UseItem, InputButtons.UseItem));
                Assert.AreEqual(InputButtons.UseItem, router.ConsumePlayerInput().Held);
            }
        }

        [Test] public void PressesMadeWhileTypingAreNotReplayedWhenTypingEnds()
        {
            using (var router = new InputRouter())
            {
                var scope = router.Block(InputContext.TextEntry);
                router.Pump(Buttons(InputButtons.Jump, InputButtons.Jump));
                scope.Dispose();
                router.Pump(Buttons(InputButtons.Jump));
                Assert.IsFalse(router.ConsumePlayerInput().JumpPressed);
                Assert.IsFalse(router.IsHeld(InputActionId.Jump));
            }
        }

        [Test] public void LosingFocusStopsVoiceAndMovementAndRequiresAFreshAction()
        {
            using (var router = new InputRouter())
            {
                router.Pump(new InputSample { Move = new InputVector(1, 0), Held = InputButtons.PushToTalk });
                router.SetFocus(false);
                Assert.AreEqual(0, router.ConsumePlayerInput().Move.X);
                Assert.IsFalse(router.IsHeld(InputActionId.PushToTalk));
                router.SetFocus(true);
                router.Pump(Buttons(InputButtons.PushToTalk));
                Assert.IsFalse(router.IsHeld(InputActionId.PushToTalk));
                router.Pump(default);
                router.Pump(Buttons(InputButtons.PushToTalk, InputButtons.PushToTalk));
                Assert.IsTrue(router.IsHeld(InputActionId.PushToTalk));
            }
        }

        [Test] public void EscapeCannotOpenAndCloseAMenuInTheSameSample()
        {
            using (var router = new InputRouter())
            {
                int closes = 0;
                IDisposable menu = null;
                router.Pump(Buttons(InputButtons.OpenMenu | InputButtons.Cancel, InputButtons.OpenMenu | InputButtons.Cancel));
                Assert.IsTrue(router.ConsumePress(InputActionId.OpenMenu));
                menu = router.Block(InputContext.Menu, action => { closes++; menu.Dispose(); });
                Assert.AreEqual(0, closes);
                router.Pump(default);
                router.Pump(Buttons(InputButtons.OpenMenu | InputButtons.Cancel, InputButtons.OpenMenu | InputButtons.Cancel));
                Assert.AreEqual(1, closes);
                Assert.IsFalse(router.ConsumePress(InputActionId.OpenMenu));
                Assert.AreEqual(0, router.ContextCount);
            }
        }

        [Test] public void OnlyTheTopContextReceivesCancel()
        {
            using (var router = new InputRouter())
            {
                int reading = 0, menu = 0;
                router.Block(InputContext.Reading, _ => reading++);
                var top = router.Block(InputContext.Menu, _ => menu++);
                router.Pump(Buttons(pressed: InputButtons.Cancel));
                Assert.AreEqual(1, menu);
                Assert.AreEqual(0, reading);
                Assert.IsFalse(router.ConsumePress(InputActionId.Cancel));
                top.Dispose();
                router.Pump(Buttons(pressed: InputButtons.Cancel));
                Assert.AreEqual(1, reading);
            }
        }

        [Test] public void AShortcutPressCannotAlsoOpenAnotherInterface()
        {
            using (var router = new InputRouter())
            {
                router.Pump(Buttons(pressed: InputButtons.OpenChat | InputButtons.OpenInventory));
                Assert.IsTrue(router.ConsumePress(InputActionId.OpenChat));
                Assert.IsFalse(router.ConsumePress(InputActionId.OpenChat));
                Assert.IsFalse(router.ConsumePress(InputActionId.OpenInventory));
            }
        }

        [Test] public void AContextWithoutAHandlerStillOwnsInterfaceInput()
        {
            using (var router = new InputRouter())
            {
                int lowerWindow = 0;
                router.Block(InputContext.Menu, _ => lowerWindow++);
                var typing = router.Block(InputContext.TextEntry);
                router.Pump(Buttons(pressed: InputButtons.Cancel));
                Assert.AreEqual(0, lowerWindow);
                Assert.IsFalse(router.ConsumePress(InputActionId.Cancel));
                typing.Dispose();
                Assert.IsFalse(router.ConsumePress(InputActionId.Cancel));
            }
        }

        [Test] public void InterfaceEdgesExpireInsteadOfWaitingForAFutureWindow()
        {
            using (var router = new InputRouter())
            {
                router.Pump(Buttons(pressed: InputButtons.OpenInventory));
                router.Pump(default);
                Assert.IsFalse(router.ConsumePress(InputActionId.OpenInventory));
            }
        }

        [Test] public void PerfOverlayShortcutStaysAvailableWhileAMenuOwnsInput()
        {
            using (var router = new InputRouter())
            {
                int menu = 0;
                router.Block(InputContext.Menu, _ => menu++);
                router.Pump(Buttons(pressed: InputButtons.PerfOverlay));
                Assert.IsTrue(router.ConsumePress(InputActionId.PerfOverlay));
                Assert.AreEqual(0, menu, "F12 不应被当成界面确认/取消键派发");
            }
        }

        [Test] public void PointerOnUiBlocksWorldInteractionAndCameraButAllowsMovement()
        {
            using (var router = new InputRouter())
            {
                router.SetPointerBlocked(true);
                router.Pump(new InputSample { Move = new InputVector(1, 0), Look = new InputVector(5, 5), Zoom = 120,
                    Held = InputButtons.Orbit, Pressed = InputButtons.Interact | InputButtons.UseItem });
                Assert.AreEqual(1, router.ConsumePlayerInput().Move.X);
                Assert.AreEqual(0, router.ConsumeCameraInput().Zoom);
                Assert.IsFalse(router.IsHeld(InputActionId.Orbit));
                Assert.AreEqual(InputButtons.None, router.ConsumePlayerInput().Pressed);
            }
        }

        [Test] public void CameraDeltasHaveOneConsumerAndNeverAccumulateAcrossFrames()
        {
            using (var router = new InputRouter())
            {
                router.Pump(new InputSample { Look = new InputVector(10, 3), Zoom = 120, Held = InputButtons.Orbit });
                Assert.AreEqual(10, router.ConsumeCameraInput().Look.X);
                Assert.AreEqual(0, router.ConsumeCameraInput().Look.X);
                router.Pump(new InputSample { Look = new InputVector(2, 0) });
                router.Pump(default);
                Assert.AreEqual(0, router.ConsumeCameraInput().Look.X);
            }
        }

        [Test]
        public void CameraPanMirrorsMovementWithoutConsumingIt()
        {
            using (var router = new InputRouter())
            {
                router.Pump(new InputSample { Move = new InputVector(0.5f, 0f) });
                Assert.That(router.ConsumeCameraInput().Pan.X, Is.EqualTo(0.5f).Within(0.0001f));
                // 镜头读取平移不应清空角色移动：同一份移动轴仍可被角色 Tick 读取。
                Assert.That(router.ConsumePlayerInput().Move.X, Is.EqualTo(0.5f).Within(0.0001f));
            }
        }

        [Test] public void ReadingAllowsVoiceButTextEntryAddsAVoiceRestriction()
        {
            using (var router = new InputRouter())
            {
                router.Block(InputContext.Reading);
                router.Pump(Buttons(InputButtons.PushToTalk));
                Assert.IsTrue(router.IsHeld(InputActionId.PushToTalk));
                router.Block(InputContext.TextEntry);
                Assert.IsFalse(router.IsHeld(InputActionId.PushToTalk));
            }
        }

        [Test] public void SpectatingBlocksPlayerActionsAndEnablesTargetSwitches()
        {
            using (var router = new InputRouter())
            {
                router.SetMode(InputMode.Spectating);
                router.Pump(new InputSample { Move = new InputVector(1, 0), Pressed = InputButtons.Jump | InputButtons.NextTarget });
                Assert.AreEqual(0, router.ConsumePlayerInput().Move.X);
                Assert.IsFalse(router.ConsumePlayerInput().JumpPressed);
                Assert.IsTrue(router.ConsumePress(InputActionId.NextTarget));
            }
        }

        [Test] public void RebindingScopeSuppressesAllActionsEvenUnderAnotherModal()
        {
            using (var router = new InputRouter())
            {
                router.Block(InputContext.Rebinding);
                router.Block(InputContext.Menu);
                router.Pump(new InputSample { Pressed = InputButtons.Cancel | InputButtons.Jump, Held = InputButtons.PushToTalk,
                    Navigate = new InputVector(1, 0) });
                Assert.IsFalse(router.ConsumePress(InputActionId.Cancel));
                Assert.IsFalse(router.IsHeld(InputActionId.PushToTalk));
                Assert.AreEqual(0, router.Navigation.X);
            }
        }

        [Test] public void RepeatedPressesBeforeATickHaveABoundedSinglePendingAction()
        {
            using (var router = new InputRouter())
            {
                for (int i = 0; i < 100; i++) router.Pump(Buttons(pressed: InputButtons.Jump));
                Assert.IsTrue(router.ConsumePlayerInput().JumpPressed);
                Assert.IsFalse(router.ConsumePlayerInput().JumpPressed);
            }
        }

        [Test] public void DisposingARouterLeavesOutstandingLeasesSafeToRelease()
        {
            var router = new InputRouter();
            var lease = router.Block(InputContext.Menu);
            router.Dispose(); router.Dispose(); lease.Dispose();
            Assert.Throws<ObjectDisposedException>(() => router.Pump(default));
        }

        [Test] public void BindingConflictsIncludeMoveButRespectUiOnlyNavigation()
        {
            Assert.IsTrue(InputActions.CanRunTogether(InputActionId.Move, InputActionId.Jump));
            Assert.IsFalse(InputActions.CanRunTogether(InputActionId.Move, InputActionId.Navigate));
            Assert.IsFalse(InputActions.CanRunTogether(InputActionId.Jump, InputActionId.Confirm));
            Assert.IsTrue(InputActions.CanRunTogether(InputActionId.Cancel, InputActionId.PushToTalk));
        }
        [Test] public void ConstructionActionsUseGameplayRoutingAndAreBlockedByMenus()
        {
            using(var router=new InputRouter())
            {
                router.Pump(Buttons(pressed:InputButtons.BuildToggle|InputButtons.BuildRotate));
                Assert.IsTrue(router.ConsumePress(InputActionId.BuildToggle));
                Assert.IsTrue(router.ConsumePress(InputActionId.BuildRotate));
                Assert.IsFalse(router.ConsumePress(InputActionId.BuildRotate));
                using(router.Block(InputContext.Menu))
                {
                    router.Pump(Buttons(pressed:InputButtons.BuildRemove|InputButtons.BuildCancel));
                    Assert.IsFalse(router.ConsumePress(InputActionId.BuildRemove));
                    Assert.IsFalse(router.ConsumePress(InputActionId.BuildCancel));
                }
            }
        }
    }
}
