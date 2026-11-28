using System.Collections.Generic;
using System.Reflection;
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
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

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
            typeof(CH_PuzzlePanel).GetMethod("Initialise", Private).Invoke(panel, null); // Awake does not run in edit mode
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

        void Frame() => typeof(CH_PuzzlePanel).GetMethod("Update", Private).Invoke(panel, null);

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
            var left = (InputAction)typeof(CH_PuzzlePanel).GetField("turnLeft", Private).GetValue(panel);
            var right = (InputAction)typeof(CH_PuzzlePanel).GetField("turnRight", Private).GetValue(panel);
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
