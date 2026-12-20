using System;
using GameScripts.Modules.Input;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace GameScripts.Tests.Input
{
    public sealed class InputSystemIntegrationTests : InputTestFixture
    {
        private sealed class Store : IInputBindingStore
        {
            public string Json;
            public bool FailWrites;
            public string Load() => Json;
            public void Save(string json) { if (FailWrites) throw new InvalidOperationException("storage unavailable"); Json = json; }
        }

        private UnityInputSource _source;
        private InputRouter _router;
        private InputBindingService _bindings;
        private Store _store;
        private Keyboard _keyboard;

        public override void Setup()
        {
            base.Setup();
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/GameScripts/Runtime/Modules/Input/Resources/GameInput.inputactions");
            Assert.IsNotNull(asset);
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _source = new UnityInputSource(asset);
            _router = new InputRouter();
            _store = new Store();
            _bindings = new InputBindingService(_source.Asset, _router, _store);
            _source.Enable();
        }

        public override void TearDown()
        {
            _bindings?.Dispose(); _router?.Dispose(); _source?.Dispose();
            base.TearDown();
        }

        [Test] public void DefaultAssetDefinesEveryContractActionAndHasUniqueIds()
        {
            var ids = new System.Collections.Generic.HashSet<Guid>();
            foreach (InputActionId id in Enum.GetValues(typeof(InputActionId)))
                Assert.IsTrue(ids.Add(_bindings.GetAction(id).id));
            Assert.AreEqual("<Keyboard>/e", _bindings.GetAction(InputActionId.Interact).bindings[0].effectivePath);
        }

        [TestCase(InputActionId.Slot1, Key.Digit1)]
        [TestCase(InputActionId.Slot2, Key.Digit2)]
        [TestCase(InputActionId.Slot3, Key.Digit3)]
        [TestCase(InputActionId.Slot4, Key.Digit4)]
        [TestCase(InputActionId.Crouch, Key.C)]
        public void NumberKeysResolveToRealKeyboardControls(InputActionId action, Key key)
        {
            Assert.That(_bindings.GetAction(action).controls, Does.Contain(_keyboard[key]));
            Press(_keyboard[key]);
            _router.Pump(_source.Read());
            Assert.That(_router.ConsumePress(action), Is.True);
        }

        [TestCase(InputActionId.Architect, Key.B)]
        [TestCase(InputActionId.WorkPanel, Key.J)]
        [TestCase(InputActionId.Inspect, Key.I)]
        [TestCase(InputActionId.Bills, Key.O)]
        [TestCase(InputActionId.Tech, Key.T)]
        [TestCase(InputActionId.Team, Key.G)]
        [TestCase(InputActionId.Inventory, Key.P)]
        [TestCase(InputActionId.WorldMap, Key.M)]
        [TestCase(InputActionId.Log, Key.N)]
        [TestCase(InputActionId.PerfOverlay, Key.F12)]
        [TestCase(InputActionId.Draft, Key.R)]
        [TestCase(InputActionId.AttackMove, Key.A)]
        [TestCase(InputActionId.Stop, Key.S)]
        [TestCase(InputActionId.Hold, Key.H)]
        [TestCase(InputActionId.Stockpile, Key.L)]
        public void WorldShortcutsResolveToRealKeyboardControls(InputActionId action, Key key)
        {
            Assert.That(_bindings.GetAction(action).controls, Does.Contain(_keyboard[key]));
            Press(_keyboard[key]);
            _router.Pump(_source.Read());
            Assert.That(_router.ConsumePress(action), Is.True);
        }

        [Test] public void PrototypeWallShortcutMovedOffBAndChatShortcutOffT()
        {
            Assert.AreEqual("<Keyboard>/f6", _bindings.GetAction(InputActionId.PlaceWall).bindings[0].effectivePath);
            Assert.AreEqual("<Keyboard>/b", _bindings.GetAction(InputActionId.Architect).bindings[1].effectivePath);
            Assert.AreEqual("<Keyboard>/y", _bindings.GetAction(InputActionId.OpenChat).bindings[0].effectivePath);
            Assert.AreEqual("<Keyboard>/t", _bindings.GetAction(InputActionId.Tech).bindings[0].effectivePath);
        }

        [Test] public void InputSourceKeepsAPressAndReleaseBetweenSamples()
        {
            Press(_keyboard.spaceKey); Release(_keyboard.spaceKey);
            var sample = _source.Read();
            Assert.That(sample.Pressed.HasFlag(InputButtons.Jump));
            Assert.That(sample.Released.HasFlag(InputButtons.Jump));
            Assert.IsFalse(sample.Held.HasFlag(InputButtons.Jump));
            Assert.AreEqual(InputButtons.None, _source.Read().Pressed);
        }

        [Test] public void PollingOpenChatThenBlockingKeepsTypingOutOfGameplay()
        {
            Press(_keyboard.yKey);
            _router.Pump(_source.Read());
            Assert.IsTrue(_router.ConsumePress(InputActionId.OpenChat));
            InputActionId? received = null;
            using (_router.Block(InputContext.TextEntry, action => received = action))
            {
                Press(_keyboard.spaceKey);
                _router.Pump(_source.Read());
                Assert.IsFalse(_router.ConsumePlayerInput().JumpPressed);
                Assert.IsFalse(_router.ConsumePress(InputActionId.OpenChat));
                Press(_keyboard.enterKey);
                _router.Pump(_source.Read());
                Assert.AreEqual(InputActionId.Confirm, received);
                Assert.IsFalse(_router.ConsumePress(InputActionId.Confirm));
            }
        }

        [Test] public void ImeCommitRemainsGuardedForItsInputSample()
        {
            var composition = IMECompositionEvent.Create(_keyboard.deviceId, "拼音", currentTime);
            InputSystem.QueueEvent(ref composition); InputSystem.Update();
            _source.Read();
            Assert.IsTrue(_source.IsComposingText);
            Press(_keyboard.enterKey);
            composition = IMECompositionEvent.Create(_keyboard.deviceId, string.Empty, currentTime);
            InputSystem.QueueEvent(ref composition); InputSystem.Update();
            Assert.IsTrue(_source.Read().Pressed.HasFlag(InputButtons.Confirm));
            Assert.IsTrue(_source.IsComposingText, "Committing a candidate must not also send chat.");
            _source.Read();
            Assert.IsFalse(_source.IsComposingText);
        }

        [Test] public void ResetClearsAnInterruptedImeComposition()
        {
            var composition = IMECompositionEvent.Create(_keyboard.deviceId, "拼音", currentTime);
            InputSystem.QueueEvent(ref composition); InputSystem.Update();
            Assert.IsTrue(_source.IsComposingText);
            _source.Reset(); _source.Read();
            Assert.IsFalse(_source.IsComposingText);
        }

        [Test] public void RebindingChangesActualInputAndPersistsOverrides()
        {
            Assert.IsTrue(_bindings.TryApply(InputActionId.Interact, 0, "<Keyboard>/k"), _bindings.LastError);
            Press(_keyboard.eKey); Release(_keyboard.eKey);
            Assert.IsFalse(_source.Read().Pressed.HasFlag(InputButtons.Interact));
            Press(_keyboard.kKey);
            Assert.That(_source.Read().Pressed.HasFlag(InputButtons.Interact));
            Assert.IsNotEmpty(_store.Json);
            _source.Asset.RemoveAllBindingOverrides();
            Assert.IsTrue(_bindings.Load(), _bindings.LastError);
            Assert.AreEqual("<Keyboard>/k", _bindings.GetAction(InputActionId.Interact).bindings[0].effectivePath);
        }

        [Test] public void ConflictsAreCheckedOnlyForActionsThatCanRunTogether()
        {
            Assert.IsFalse(_bindings.TryApply(InputActionId.Interact, 0, "<Keyboard>/space"));
            StringAssert.Contains("Jump", _bindings.LastError);
            Assert.IsTrue(_bindings.TryApply(InputActionId.Confirm, 0, "<Keyboard>/space"), _bindings.LastError);
        }

        [Test] public void EscapeAndInvalidControlTypesCannotReplaceBindings()
        {
            Assert.IsFalse(_bindings.TryApply(InputActionId.Cancel, 0, "<Keyboard>/k"));
            Assert.IsFalse(_bindings.TryApply(InputActionId.Interact, 0, "<Keyboard>/escape"));
            Assert.IsFalse(_bindings.TryApply(InputActionId.Interact, 0, "<Mouse>/position"));
            Assert.AreEqual("<Keyboard>/e", _bindings.GetAction(InputActionId.Interact).bindings[0].effectivePath);
        }

        [TestCase(InputActionId.Move, "<Keyboard>/k")]
        [TestCase(InputActionId.LookRate, "<Keyboard>/k")]
        [TestCase(InputActionId.Zoom, "<Gamepad>/leftStick")]
        public void AxisBindingsRejectIncompatibleControlTypes(InputActionId id, string path)
        {
            string previous = _bindings.GetAction(id).bindings[0].effectivePath;
            Assert.IsFalse(_bindings.TryApply(id, 0, path));
            Assert.AreEqual(previous, _bindings.GetAction(id).bindings[0].effectivePath);
        }

        [TestCase("invalid-json")]
        [TestCase("{}")]
        [TestCase("{\"Version\":1}")]
        [TestCase("{\"Version\":99,\"Overrides\":\"{}\"}")]
        public void InvalidSavesLeaveTheWorkingBindingsIntact(string json)
        {
            _bindings.TryApply(InputActionId.Interact, 0, "<Keyboard>/k");
            _store.Json = json;
            Assert.IsFalse(_bindings.Load());
            Assert.AreEqual("<Keyboard>/k", _bindings.GetAction(InputActionId.Interact).bindings[0].effectivePath);
        }

        [Test] public void StorageFailureRollsBackTheRuntimeBinding()
        {
            _store.FailWrites = true;
            Assert.IsFalse(_bindings.TryApply(InputActionId.Interact, 0, "<Keyboard>/k"));
            Assert.AreEqual("<Keyboard>/e", _bindings.GetAction(InputActionId.Interact).bindings[0].effectivePath);
        }

        [Test] public void InteractiveRebindingCapturesAButtonAndReleasesItsContext()
        {
            bool completed = false;
            _bindings.BeginRebind(InputActionId.Interact, 0, success => completed = success);
            Assert.IsTrue(_router.HasContext(InputContext.Rebinding));
            Press(_keyboard.kKey);
            // Rebinding waits briefly for a possible matching control.
            currentTime += 1;
            InputSystem.Update();
            Assert.IsTrue(completed, _bindings.LastError);
            Assert.IsFalse(_bindings.IsRebinding);
            Assert.AreEqual(0, _router.ContextCount);
            Assert.IsTrue(_bindings.GetAction(InputActionId.Interact).enabled);
        }

        [Test] public void CancelingRebindingRestoresInputWithoutChangingTheBinding()
        {
            bool? success = null;
            _bindings.BeginRebind(InputActionId.Interact, 0, result => success = result);
            Press(_keyboard.escapeKey);
            Assert.AreEqual(false, success);
            Assert.AreEqual(0, _router.ContextCount);
            Assert.AreEqual("<Keyboard>/e", _bindings.GetAction(InputActionId.Interact).bindings[0].effectivePath);
            Assert.IsTrue(_bindings.GetAction(InputActionId.Interact).enabled);
        }

        [Test] public void MovementPartsCanShareUiArrowsButCannotShareJump()
        {
            int up = -1;
            var move = _bindings.GetAction(InputActionId.Move);
            for (int i = 0; i < move.bindings.Count; i++) if (move.bindings[i].isPartOfComposite && move.bindings[i].name == "up") up = i;
            Assert.IsTrue(_bindings.TryApply(InputActionId.Move, up, "<Keyboard>/upArrow"), _bindings.LastError);
            Assert.IsFalse(_bindings.TryApply(InputActionId.Move, up, "<Keyboard>/space"));
            bool completed = false;
            _bindings.BeginRebind(InputActionId.Move, up, success => completed = success);
            Press(_keyboard.kKey); currentTime += 1; InputSystem.Update();
            Assert.IsTrue(completed, _bindings.LastError);
            Assert.AreEqual("<Keyboard>/k", move.bindings[up].effectivePath);
        }

        [Test] public void CapturingARebindDoesNotExecuteTheNewGameplayAction()
        {
            _bindings.BeginRebind(InputActionId.Interact, 0);
            Press(_keyboard.kKey); currentTime += 1; InputSystem.Update();
            Assert.IsFalse(_source.Read().Pressed.HasFlag(InputButtons.Interact));
            Release(_keyboard.kKey); Press(_keyboard.kKey);
            Assert.IsTrue(_source.Read().Pressed.HasFlag(InputButtons.Interact));
        }

        [Test] public void RestoringDefaultsUpdatesHintsAndRemovesSavedOverrides()
        {
            int changes = 0;
            _bindings.Changed += () => changes++;
            _bindings.TryApply(InputActionId.Interact, 0, "<Keyboard>/k");
            _bindings.RestoreDefaults();
            Assert.AreEqual(2, changes);
            Assert.AreEqual("<Keyboard>/e", _bindings.GetAction(InputActionId.Interact).bindings[0].effectivePath);
            _bindings.GetAction(InputActionId.Interact).ApplyBindingOverride(0, "<Keyboard>/k");
            Assert.IsTrue(_bindings.Load(), _bindings.LastError);
            Assert.AreEqual("<Keyboard>/e", _bindings.GetAction(InputActionId.Interact).bindings[0].effectivePath);
        }
    }
}
