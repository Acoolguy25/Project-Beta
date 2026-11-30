using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Universes.UniverseData.classic_horror.Client;

namespace Universes.UniverseData.classic_horror.Tests {
    /// <summary>
    /// The minigame card's keys, pressed on a virtual keyboard through the Input System: G H J K sing, A and D turn the dial.
    /// The card is the real one from the generated HUD prefab.
    /// </summary>
    public sealed class CH_PuzzleKeyTests : InputTestFixture {
        const string HudPath = "Assets/Universes/UniverseData/classic_horror/Prefabs/InvestigationHUD.prefab";

        GameObject hud;
        Keyboard keyboard;
        CH_PuzzlePanel panel;
        readonly List<(CH_PuzzleAction action, float value)> sent = new();

        public override void Setup() {
            base.Setup(); // a fresh, isolated Input System for each test
            keyboard = InputSystem.AddDevice<Keyboard>();
            hud = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(HudPath));
            panel = hud.GetComponentInChildren<CH_PuzzlePanel>(true);
            panel.gameObject.SetActive(true);
            panel.Initialise(); // Awake does not run in edit mode
            sent.Clear();
            held.Clear();
            panel.Bind((action, station, value) => { sent.Add((action, value)); return true; });
        }

        public override void TearDown() {
            if (hud != null) Object.DestroyImmediate(hud); // disposes the card's actions before the fixture restores the Input System
            base.TearDown();
        }

        void Open(CH_PuzzleKind kind) => panel.OnBroadcast(new CH_PuzzleBroadcast {
            seed = 1, stationId = 4, kind = kind, evt = CH_PuzzleEvent.Opened, total = 4, sequence = new int[0]
        });

        readonly HashSet<Key> held = new();

        /// <summary>Holds exactly <paramref name="keys"/> down: presses the new ones and lets go of the rest.</summary>
        void Hold(params Key[] keys) {
            foreach (Key key in new List<Key>(held)) if (System.Array.IndexOf(keys, key) < 0) { Release(keyboard[key]); held.Remove(key); }
            foreach (Key key in keys) if (held.Add(key)) Press(keyboard[key]);
        }

        void Frame() => panel.Update();

        [Test] public void TheCardKeepsOnlyTheRowsItsGameUses() {
            Open(CH_PuzzleKind.Hymn);
            Assert.IsTrue(panel.controlRows[(int)CH_PuzzleKind.Hymn].activeInHierarchy, "The hymn's tiles carry their own keys; its row only says how to leave.");
            Assert.IsFalse(panel.controlRows[(int)CH_PuzzleKind.Engine].activeInHierarchy, "and no other game's row shows.");
            Assert.IsFalse(panel.readout.gameObject.activeSelf, "and no readout.");
            Assert.IsFalse(panel.heatRoot.activeSelf);
            Open(CH_PuzzleKind.BellLock);
            Assert.IsTrue(panel.controlRows[(int)CH_PuzzleKind.BellLock].activeInHierarchy, "The locks show A D Turn E Set.");
            Assert.IsTrue(panel.heatRoot.activeSelf && panel.readout.gameObject.activeSelf);
            Open(CH_PuzzleKind.Engine);
            Assert.IsTrue(panel.controlRows[(int)CH_PuzzleKind.Engine].activeInHierarchy, "The engine shows E Pull.");
            Assert.IsFalse(panel.readout.gameObject.activeSelf, "The engine's gauge says it all: no readout.");
            Assert.IsFalse(panel.heatRoot.activeSelf);
            panel.status.text = "";
            panel.LateUpdate();
            Assert.IsFalse(panel.status.gameObject.activeSelf, "An empty status line folds away.");
        }

        [Test] public void TheHymnKeysSingTheirTilesInOrder() {
            Open(CH_PuzzleKind.Hymn);
            Key[] hymn = { Key.G, Key.H, Key.J, Key.K };
            Assert.AreEqual(hymn.Length, CH_Story.HymnKeys.Length);
            for (int i = 0; i < hymn.Length; i++) {
                Assert.AreEqual(hymn[i].ToString(), CH_Story.HymnKeys[i], "The card shows the key that is bound.");
                Hold(hymn[i]);
                Frame();
                Hold();
                Frame();
            }
            Assert.AreEqual(4, sent.Count, "One note per key press, none on release.");
            for (int i = 0; i < sent.Count; i++) {
                Assert.AreEqual(CH_PuzzleAction.Press, sent[i].action);
                Assert.AreEqual(i, Mathf.RoundToInt(sent[i].value), $"{hymn[i]} sings tile {i + 1}.");
            }
        }

        [Test] public void TheNumberKeysStayWithTheHotbar() {
            Open(CH_PuzzleKind.Hymn);
            Hold(Key.Digit1);
            Frame();
            Assert.IsEmpty(sent, "1 to 4 pick hotbar slots, so they never sing.");
        }

        [Test] public void AAndDTurnTheDialBothWays() {
            Open(CH_PuzzleKind.BellLock);
            InputAction left = panel.turnLeft;
            InputAction right = panel.turnRight;
            Hold(Key.D);
            Assert.AreEqual(1f, right.ReadValue<float>(), "D turns right.");
            Assert.AreEqual(0f, left.ReadValue<float>());
            Hold(Key.A);
            Assert.AreEqual(1f, left.ReadValue<float>(), "A turns left.");
            Assert.AreEqual(0f, right.ReadValue<float>());
            Hold();
            Assert.AreEqual(0f, left.ReadValue<float>() + right.ReadValue<float>(), "Let go, the dial stops.");
        }
    }
}
