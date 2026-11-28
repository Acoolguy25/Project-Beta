using NUnit.Framework;
using RyanAssets.Retention;
using TMPro;
using UnityEditor;
using UnityEngine;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Tests {
    /// <summary>
    /// Guards the game's short copy. Every line here lands on a card, a banner or a pill where a
    /// second line breaks the layout, so each family of strings has a hard character budget.
    /// Raise a budget only together with the panel that shows it.
    /// </summary>
    public sealed class WV_CopyLengthTests {
        /// <summary>Doctrine card descriptions: one line of 14 px text (about 21 characters).</summary>
        const int DoctrineBudget = 21;
        /// <summary>Doctrine titles: one line of 16 px bold beside the icon, full card width.</summary>
        const int DoctrineTitleBudget = 17;
        /// <summary>Unit and research option cards: one line under the name.</summary>
        const int OptionBudget = 26;
        /// <summary>The briefing banner's single rules line.</summary>
        const int FrontBudget = 44;
        /// <summary>Tier vote cards and level unlock rows.</summary>
        const int CardLineBudget = 28;

        [Test]
        public void DoctrineDescriptions_FitTheCard() {
            foreach (WV_DoctrineDefinition doctrine in WV_DoctrineCatalog.All)
                AssertShort(doctrine.Description, DoctrineBudget, doctrine.Title);
        }

        /// <summary>The HUD prefab whose first doctrine card the measured tests lay text into.</summary>
        const string HudPrefabPath = "Assets/Universes/UniverseData/war_valley/Client/WV_HUD.prefab";
        const string DoctrineCardPath = "DoctrinePanel/Hand/Card0";

        /// <summary>
        /// The character budgets are a guide; this lays every doctrine's title and description into the
        /// real card labels (font, size and width from the HUD prefab) and fails on any line that would wrap.
        /// </summary>
        [Test]
        public void DoctrineCopy_FitsTheCardOnOneLine() {
            var hud = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
            Assert.That(hud, Is.Not.Null, HudPrefabPath);
            Transform card = hud.transform.Find(DoctrineCardPath);
            Assert.That(card, Is.Not.Null, DoctrineCardPath);
            var title = card.Find("Title").GetComponent<TMP_Text>();
            var description = card.Find("Description").GetComponent<TMP_Text>();
            foreach (WV_DoctrineDefinition doctrine in WV_DoctrineCatalog.All) {
                AssertFits(title, doctrine.Title, doctrine.Id.ToString());
                AssertFits(description, doctrine.Description, doctrine.Id.ToString());
            }
        }

        static void AssertFits(TMP_Text label, string text, string owner) {
            float width = label.GetPreferredValues(text).x;
            float room = label.rectTransform.rect.width;
            Assert.That(width, Is.LessThanOrEqualTo(room),
                $"{owner}: \"{text}\" needs {width:0} px on one line, the card's {label.name} has {room:0} px");
        }

        [Test]
        public void DoctrineTitles_FitOneLine() {
            foreach (WV_DoctrineDefinition doctrine in WV_DoctrineCatalog.All)
                AssertShort(doctrine.Title, DoctrineTitleBudget, doctrine.Id.ToString());
        }

        [Test]
        public void TroopAndTechDescriptions_FitOneLine() {
            foreach (WV_TroopKind kind in System.Enum.GetValues(typeof(WV_TroopKind)))
                AssertShort(WV_Rules.GetTroopDescription(kind), OptionBudget, kind.ToString());
            foreach (WV_TechDefinition tech in WV_TechTree.All)
                AssertShort(tech.Description, OptionBudget, tech.DisplayName);
        }

        [Test]
        public void FrontRules_FitTheBriefingLine() {
            var tuning = new WV_FrontTuning();
            foreach (WV_Front front in System.Enum.GetValues(typeof(WV_Front)))
                AssertShort(WV_DailyFront.EffectText(front, tuning), FrontBudget, front.ToString());
        }

        [Test]
        public void TierAndUnlockLines_FitTheirCards() {
            var tiers = new WV_DifficultyTuning();
            foreach (WV_DifficultyTier tier in System.Enum.GetValues(typeof(WV_DifficultyTier)))
                AssertShort(tiers.Get(tier).Description, CardLineBudget, tier.ToString());
            foreach (UnlockDefinition unlock in WV_Retention.Unlocks)
                AssertShort(unlock.description, CardLineBudget, unlock.id);
        }

        static void AssertShort(string text, int budget, string owner) {
            Assert.That(text, Is.Not.Null, owner);
            Assert.That(text.Length, Is.LessThanOrEqualTo(budget), $"{owner}: \"{text}\" is longer than {budget} characters");
        }
    }
}
