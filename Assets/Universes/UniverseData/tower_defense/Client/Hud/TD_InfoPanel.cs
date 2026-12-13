using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Universes.UniverseData.tower_defense.Client {
    /// <summary>
    /// Card for the pad or tower the player is looking at: what it is, its stats (and what the next
    /// level adds) and the action E performs.
    /// </summary>
    public sealed class TD_InfoPanel : MonoBehaviour {
        public TD_Fader fader;
        public Image portrait, accentBar, actionBack;
        [Tooltip("The action row's key cap (hidden when the row only states a fact, such as a fully upgraded tower).")]
        public GameObject actionKey;
        [Tooltip("Padlock on the action row, shown instead of the key cap while the tower is still locked.")]
        public GameObject actionLock;
        public TMP_Text title, subtitle, damageValue, rangeValue, rateValue, actionLabel, tagsLabel;
        [Tooltip("The first stat row's icon: damage for guns, a coin for buildings that pay income (the row then shows cash per wave).")]
        public Image damageIcon;
        public Sprite damageSprite, incomeSprite;
        [Tooltip("The first stat row's icon tint for a gun (damage) and for a building that pays (cash).")]
        public Color damageTint = Color.red, incomeTint = new(1f, 0.82f, 0.25f);
        [Tooltip("Range and fire rate rows, hidden on a support building that has no reach or gun.")]
        public GameObject rangeRow, rateRow;
        [Tooltip("What selling the focused tower pays back (hidden on an empty pad).")]
        public TMP_Text sellLabel;
        public TD_KeyCap sellKeyCap;
        [Tooltip("The sell and target lines' rows (key cap and text), shown and hidden as one.")]
        public GameObject sellRow, targetRow;
        [Tooltip("A built tower's targeting mode (and the key that cycles it) and what it has done this game.")]
        public TMP_Text targetLabel, recordLabel;
        [Tooltip("The key that cycles targeting, before the target line (only for the builder).")]
        public TD_KeyCap targetKeyCap;
        public Image[] stars;
        [Tooltip("Level 3 towers: the two elite forms (index 0 = TD_TowerPath.First), shown instead of the action and sell rows.")]
        public GameObject choices;
        public Image[] choiceBack;
        public TMP_Text[] choiceKey, choiceName, choiceBlurb;
        [Tooltip("Padlocks that stand in for the choice key caps until elites are unlocked (index-aligned with choiceKey).")]
        public GameObject[] choiceLock;
        [Tooltip("The choice key caps (hidden while elites are locked).")]
        public GameObject[] choiceChip;
        [Range(0f, 1f)] public float choiceTint = 0.28f, choiceLockedTint = 0.08f;
        public Color starOn = new(1f, 0.8f, 0.24f), starOff = new(1f, 1f, 1f, 0.15f);
        [Tooltip("The card's row column: the card is sized to it, so rows that say nothing leave no gap.")]
        public RectTransform content;
        [Tooltip("Top plus bottom inset of the content inside the card.")]
        [Min(0f)] public float contentInset = 28f;
        [Tooltip("The card never gets shorter than this (an empty pad's card should not jump around).")]
        [Min(0f)] public float minHeight = 220f;
        public Color actionReady = new(0.2f, 0.78f, 0.48f), actionBlocked = new(0.95f, 0.33f, 0.36f), actionDone = new(1f, 1f, 1f, 0.12f);

        const string Up = "<color=#7CFF8A>";
        const string Warn = "<color=#FF9A8A>";

        /// <summary>The day's modifier (range and fire rate shown as the server plays them); set by TD_Hud from the state.</summary>
        [System.NonSerialized] public TD_Modifier modifier;

        /// <summary>Shows an empty pad: building the selected tower (or what unlocks it).</summary>
        /// <param name="unlockLevel">The level that unlocks the tower, or 0 when the player owns it.</param>
        public void ShowBuild(TD_TowerKind kind, Sprite towerPortrait, int cash, int unlockLevel = 0) {
            var t = TD_Rules.Tower(kind);
            Header(kind, towerPortrait, t.name, t.blurb, 0);
            Stats(kind, 1, false);
            if (unlockLevel > 0) Action($"Lv {unlockLevel}", actionDone, locked: true);
            else Action($"Build  ${t.cost}", cash >= t.cost ? actionReady : actionBlocked);
            Show(sellRow, false);
            targetKeyCap.Set("", false);
            ShowChoices(false);
            if (recordLabel != null) recordLabel.text = "";
            ShowRecord(false); // targeting is a built tower's setting: an unbuilt one has none to show
            Fit();
            fader.Set(true);
        }

        /// <summary>
        /// Shows a built tower, its upgrade (at <paramref name="upgradeCost"/>, the viewer's price) and its sale
        /// value. At level 3 the upgrade row becomes the two elite forms (<paramref name="eliteDiscount"/> is the
        /// viewer's price cut; <paramref name="eliteUnlocked"/> whether they may buy one, else the cards say when).
        /// </summary>
        public void ShowTower(TD_TowerSnap tower, Sprite towerPortrait, int cash, string sellKey, string targetKey, bool canSell, int upgradeCost,
            bool eliteUnlocked = false, float eliteDiscount = 0f, string firstKey = "E", string secondKey = "Z") {
            var t = TD_Rules.Tower(tower.kind);
            bool elite = TD_Elites.IsElite(tower.path);
            // The subtitle is just the builder's name (elite towers name their form in the title).
            string owner = string.IsNullOrEmpty(tower.owner) ? "" : $"<color=#B4BCC8>by</color> {tower.owner}";
            if (elite) owner = $"<color=#{ColorUtility.ToHtmlStringRGB(TD_Palette.Elite(tower.path))}>Elite</color>" + (owner.Length > 0 ? $"  {owner}" : "");
            if (tower.veteran && t.Fires) owner += $"  <color=#7CFF8A>+{Mathf.RoundToInt((TD_Retention.VeteranDamage - 1f) * 100f)}%</color>";
            // A Command Post's aura is someone else's building lifting this gun, so it is named, not just a number.
            bool aura = tower.aura > 0 && t.Fires;
            if (aura) owner += $"  <color=#{ColorUtility.ToHtmlStringRGB(TD_Palette.Tower(TD_TowerKind.Depot))}>Aura +{tower.aura}%</color>";
            float damageScale = (tower.veteran ? TD_Retention.VeteranDamage : 1f) * (aura ? 1f + tower.aura * 0.01f : 1f);
            Header(tower.kind, towerPortrait, TD_Elites.Name(tower.kind, tower.path), owner, tower.level, damageScale, tower.path);
            bool max = tower.level >= TD_Rules.MaxLevel;
            bool choosing = max && !elite;
            Stats(tower.kind, tower.level, !max, damageScale, tower.path, 1f + tower.rangeBonus * 0.01f);
            ShowChoices(choosing);
            if (choosing) Choices(tower.kind, cash, eliteUnlocked, eliteDiscount, firstKey, secondKey);
            else if (max) Action(elite ? TD_Elites.Get(tower.kind, tower.path).blurb : "Max", actionDone);
            else Action($"Lv {tower.level + 1}  ${upgradeCost}", cash >= upgradeCost ? actionReady : actionBlocked);
            // Only the builder can sell: everyone else simply sees no sell row.
            Show(sellRow, !choosing && canSell);
            sellKeyCap.Set(sellKey);
            sellLabel.text = $"<color=#B4BCC8>Sell</color>  ${RefundOf(tower)}"; // the confirm toast asks for the second press
            if (targetLabel != null) {
                targetKeyCap.Set(targetKey, canSell);
                // A support building has no gun to aim: no target line.
                targetLabel.text = t.Fires ? $"<color=#B4BCC8>Target</color>  {TD_Targeting.Name(tower.target)}" : "";
            }
            if (recordLabel != null)
                recordLabel.text = tower.kills > 0 || tower.damage > 0
                    ? $"{tower.kills} <color=#B4BCC8>kills</color>  ·  {TD_Targeting.Short(tower.damage)} <color=#B4BCC8>dmg</color>"
                    : "";
            ShowRecord(true);
            Fit();
            fader.Set(true);
        }

        public void Hide() => fader.Set(false);

        /// <summary>Swaps the action row for the two elite cards (or back).</summary>
        void ShowChoices(bool show) {
            if (choices != null) choices.SetActive(show);
            if (actionBack != null) actionBack.gameObject.SetActive(!show);
        }

        void Choices(TD_TowerKind kind, int cash, bool unlocked, float discount, string firstKey, string secondKey) {
            if (choiceName == null) return;
            for (int i = 0; i < choiceName.Length && i < TD_Elites.PathCount; i++) {
                var path = (TD_TowerPath)(i + 1);
                var elite = TD_Elites.Get(kind, path);
                int cost = TD_Elites.Cost(kind, path, discount);
                bool affordable = cash >= cost;
                // Locked: the padlock (and the prompt's "Elite at Lv 8") say it; no price to read yet.
                string price = !unlocked ? "" : affordable ? $"  ${cost}" : $"  {Warn}${cost}</color>";
                choiceName[i].text = elite.name + price;
                choiceBlurb[i].text = elite.blurb;
                if (choiceKey != null && i < choiceKey.Length && choiceKey[i] != null) {
                    choiceKey[i].text = i == 0 ? firstKey : secondKey;
                }
                if (choiceChip != null && i < choiceChip.Length && choiceChip[i] != null) choiceChip[i].SetActive(unlocked); // no key to press while locked
                if (choiceLock != null && i < choiceLock.Length && choiceLock[i] != null) choiceLock[i].SetActive(!unlocked);
                if (choiceBack != null && i < choiceBack.Length && choiceBack[i] != null) {
                    Color c = TD_Palette.Elite(path);
                    c.a = unlocked && affordable ? choiceTint : choiceLockedTint;
                    choiceBack[i].color = c;
                }
            }
        }

        /// <summary>The target and record rows; a row with nothing to say is hidden, not left blank.</summary>
        void ShowRecord(bool show) {
            if (targetLabel != null) Show(targetRow, show && targetLabel.text.Length > 0);
            if (recordLabel != null) recordLabel.gameObject.SetActive(show && recordLabel.text.Length > 0);
        }

        /// <summary>Sizes the card (pinned at its bottom) to its visible rows.</summary>
        void Fit() {
            if (content == null) return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            var rect = (RectTransform)transform;
            float height = Mathf.Max(minHeight, LayoutUtility.GetPreferredHeight(content) + contentInset);
            if (!Mathf.Approximately(rect.sizeDelta.y, height)) rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
        }

        void Header(TD_TowerKind kind, Sprite towerPortrait, string heading, string sub, int level, float damageScale = 1f, TD_TowerPath path = TD_TowerPath.None) {
            bool elite = TD_Elites.IsElite(path);
            portrait.sprite = towerPortrait;
            accentBar.color = elite ? TD_Palette.Elite(path) : TD_Palette.Tower(kind);
            title.text = heading;
            subtitle.text = sub;
            for (int i = 0; i < stars.Length; i++) {
                stars[i].gameObject.SetActive(level > 0);
                stars[i].color = elite ? TD_Palette.Elite(path) : i < level ? starOn : starOff;
            }
            tagsLabel.text = Tags(kind, Mathf.Max(1, level), damageScale, path);
        }

        /// <summary>What selling pays: the server's figure (with the builder's Salvage perk), or the base rate from older servers.</summary>
        public static int RefundOf(in TD_TowerSnap tower) => tower.refund > 0 ? tower.refund : TD_Rules.SellRefund(tower.kind, tower.level);

        void Stats(TD_TowerKind kind, int level, bool showNext, float damageScale = 1f, TD_TowerPath path = TD_TowerPath.None, float rangeScale = 1f) {
            int next = Mathf.Min(level + 1, TD_Rules.MaxLevel);
            bool fires = TD_Rules.Tower(kind).Fires;
            if (damageIcon != null && incomeSprite != null) {
                damageIcon.sprite = fires ? damageSprite : incomeSprite;
                damageIcon.color = fires ? damageTint : incomeTint;
            }
            Show(rateRow, fires);
            // A support building: cash per wave in the first row; its reach only once it is a Command Post.
            if (!fires) {
                int income = TD_Elites.Income(kind, level, path), after = TD_Rules.Income(kind, next);
                damageValue.text = showNext && after != income ? $"${income}  {Up}→ ${after}</color>" : $"${income}";
                bool aura = TD_Elites.Get(kind, path).auraDamage > 0f;
                Show(rangeRow, aura);
                if (aura) rangeValue.text = $"{TD_Elites.Range(kind, level, path, modifier) * rangeScale:0}m";
                return;
            }
            Show(rangeRow, true);
            damageValue.text = Value(TD_Elites.Damage(kind, level, path) * damageScale, TD_Rules.Damage(kind, next) * damageScale, showNext, "0");
            rangeValue.text = Value(TD_Elites.Range(kind, level, path, modifier) * rangeScale, TD_Daily.Range(kind, next, modifier) * rangeScale, showNext, "0", "m");
            rateValue.text = Value(TD_Elites.FireRate(kind, level, path, modifier), TD_Daily.FireRate(kind, next, modifier), showNext, "0.0", "/s");
        }

        /// <summary>"5 → 8"; just "5" when the next level does not change the shown number.</summary>
        static string Value(float now, float next, bool showNext, string format, string unit = "") {
            string shown = now.ToString(format), after = next.ToString(format);
            return showNext && after != shown ? $"{shown}{unit}  {Up}→ {after}{unit}</color>" : $"{shown}{unit}";
        }

        void Action(string text, Color color, bool locked = false) {
            actionLabel.text = text;
            actionBack.color = color;
            if (actionKey != null) actionKey.SetActive(color != actionDone);
            if (actionLock != null) actionLock.SetActive(locked);
        }

        /// <summary>
        /// Short capability list at <paramref name="level"/>, e.g. "Hits air  ·  Slow 45%", with a warning
        /// when its hits (times <paramref name="damageScale"/>, Veteran Crews) bounce off shields.
        /// </summary>
        public static string Tags(TD_TowerKind kind, int level, float damageScale = 1f, TD_TowerPath path = TD_TowerPath.None) {
            var t = TD_Rules.Tower(kind);
            var elite = TD_Elites.Get(kind, path);
            if (!t.Fires) {
                // A support building: what it does, not what it can hit.
                string pays = elite.incomeScale > 1f ? $"Pays x{elite.incomeScale:0.#}" : "Pays after each wave";
                return elite.auraDamage > 0f ? $"{pays}  ·  Aura +{Mathf.RoundToInt(elite.auraDamage * 100f)}% dmg" : $"{pays}  ·  No gun";
            }
            var parts = new System.Collections.Generic.List<string> { t.hitsAir ? "Hits air" : "Ground only" };
            if (TD_Rules.BouncesOffShields(TD_Elites.Damage(kind, level, path) * damageScale)) parts.Add($"{Warn}Can't break shields</color>");
            if (t.splash > 0f) parts.Add("Splash");
            if (elite.airBurst > 0f) parts.Add("Air burst");
            if (elite.stunSeconds > 0f) parts.Add("Stun");
            if (elite.brittle) parts.Add("Brittle");
            if (t.slow > 0f) parts.Add($"Slow {TD_Elites.SlowPercent(kind, level, path)}%"); // the server slows by TD_Elites.SlowFactor too
            if (TD_Rules.Pierces(kind)) parts.Add("Pierce");
            if (t.chain > 0) parts.Add($"Chain {TD_Elites.ChainTargets(kind, level, path)}");
            if (t.minRange > 0f) parts.Add($"Min {t.minRange:0}m");
            return string.Join("  ·  ", parts);
        }

        static void Show(GameObject row, bool show) {
            if (row != null && row.activeSelf != show) row.SetActive(show);
        }
    }
}
