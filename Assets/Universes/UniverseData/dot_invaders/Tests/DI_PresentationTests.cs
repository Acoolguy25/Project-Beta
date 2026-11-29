using NUnit.Framework;
using UnityEditor;
using RyanAssets.Shared.Declarations;
using UnityEngine;

namespace Universes.UniverseData.dot_invaders.Tests {
    /// <summary>Authored assets and colour rules the board's look depends on.</summary>
    public class DI_PresentationTests {
        const string BaseMaterialPath = "Assets/Universes/UniverseData/dot_invaders/Client/Prefabs/DI_Base.mat";
        const string HudPrefabPath = "Assets/Universes/UniverseData/dot_invaders/Client/Prefabs/DI_HUD.prefab";
        const string BasePrefabPath = "Assets/Universes/UniverseData/dot_invaders/Client/Prefabs/DI_Base.prefab";

        static float Luminance(Color color) => 0.2126f * color.r + 0.7152f * color.g + 0.0722f * color.b;

        [Test]
        public void BaseMaterialKeepsEmissionOn() {
            // Bases, troops, marks and the border are coloured through _EmissionColor in property blocks;
            // URP Lit ignores it without the keyword, and the board renders flat with no bloom.
            var material = AssetDatabase.LoadAssetAtPath<Material>(BaseMaterialPath);
            Assert.That(material, Is.Not.Null, BaseMaterialPath);
            Assert.That(material.IsKeywordEnabled("_EMISSION"), Is.True, "DI_Base.mat lost _EMISSION; run Ryan/Dot Invaders/Rebuild HUD and Board.");
            // URP strips _EMISSION on its next validation unless a GI emissive flag is set.
            Assert.That(material.globalIlluminationFlags & MaterialGlobalIlluminationFlags.AnyEmissive, Is.Not.EqualTo(MaterialGlobalIlluminationFlags.None));
            Assert.That(material.globalIlluminationFlags & MaterialGlobalIlluminationFlags.EmissiveIsBlack, Is.EqualTo(MaterialGlobalIlluminationFlags.None));
            // An exactly black emission is flagged EmissiveIsBlack.
            Assert.That(material.GetColor("_EmissionColor").maxColorComponent, Is.GreaterThan(1f / 255f));
        }

        [Test]
        public void NpcTeamsNeverShareAColourWithAPlayer([NUnit.Framework.Range(1, DI_Rules.PlayersWithOwnColour)] int players) {
            const int npcTeams = 4;
            for (int npc = 0; npc < npcTeams; npc++) {
                TeamColor npcColor = DI_Rules.GetTeamColor(DI_Rules.NpcTeamIdStart + npc);
                Assert.That(npcColor, Is.Not.EqualTo(TeamColor.Grey), "Grey reads as a neutral base.");
                for (int player = 0; player < players; player++)
                    Assert.That(DI_Rules.GetTeamColor(player), Is.Not.EqualTo(npcColor),
                        $"Player {player + 1} and NPC team {npc + 1} are both {npcColor} with {players} players.");
            }
        }

        [Test]
        public void DarkTeamColoursAreLiftedToTheMinimumLuminance() {
            Color lifted = DI_Rules.Readable(Color.blue, DI_Rules.DefaultMinTeamLuminance);
            Assert.That(Luminance(lifted), Is.EqualTo(DI_Rules.DefaultMinTeamLuminance).Within(0.001f));
            Assert.That(lifted.b, Is.GreaterThan(lifted.r), "The hue must stay blue.");
        }

#if !UNITY_SERVER // the client views compile out of the server Editor
        [Test]
        public void OverdriveCapShowsItsChargeAsARadialSweep() {
            var hud = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
            Assert.That(hud, Is.Not.Null, HudPrefabPath);
            var fields = new SerializedObject(hud.GetComponent("DI_HUD"));
            var sweep = fields.FindProperty("abilitySweep").objectReferenceValue as UnityEngine.UI.Image;
            Assert.That(sweep, Is.Not.Null, "No Overdrive sweep; run Ryan/Dot Invaders/Rebuild HUD and Board.");
            Assert.That(sweep.type, Is.EqualTo(UnityEngine.UI.Image.Type.Filled));
            Assert.That(sweep.fillMethod, Is.EqualTo(UnityEngine.UI.Image.FillMethod.Radial360));
            Assert.That(sweep.sprite, Is.Not.Null, "A Filled image without a sprite ignores its fill amount.");
            Assert.That(sweep.transform.parent.GetComponent<UnityEngine.UI.Mask>(), Is.Not.Null, "The sweep must be clipped to the key cap.");
            Assert.That(fields.FindProperty("abilityIcon").objectReferenceValue, Is.Not.Null);
            Assert.That(fields.FindProperty("abilityKeyLetter").objectReferenceValue, Is.Not.Null);
            Assert.That(fields.FindProperty("summaryCard").objectReferenceValue, Is.Not.Null, "The next board must be able to close the summary card.");
        }

        [Test]
        public void BountyLabelFormatTakesOnlyTheClock() {
            var basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BasePrefabPath);
            Assert.That(basePrefab, Is.Not.Null, BasePrefabPath);
            string format = new SerializedObject(basePrefab.GetComponent("DI_BaseView")).FindProperty("bountyLabelFormat").stringValue;
            Assert.That(() => string.Format(format, DI_Rules.FormatClock(42)), Throws.Nothing, $"'{format}' needs more than the clock.");
        }
#endif

        [Test]
        public void LightTeamColoursAreUnchanged() {
            Color cyan = new(0.1f, 0.9f, 0.88f);
            Assert.That(DI_Rules.Readable(cyan, DI_Rules.DefaultMinTeamLuminance), Is.EqualTo(cyan));
        }
    }
}
