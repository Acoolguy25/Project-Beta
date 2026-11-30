using RyanAssets.UI;
using RyanAssets.UI.Editor;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Universes.UniverseData.classic_horror.Client;

namespace Universes.UniverseData.classic_horror.Editor {
    public static partial class CH_Authoring {
        // The minigame card is a column that hugs what the game in hand shows: rows that game does not use are switched
        // off by CH_PuzzlePanel and take no room, and the status line folds away while it is empty.
        const float PuzzleTitleHeight = 40f, PuzzleControlsHeight = 36f, PuzzleStageHeight = 150f, PuzzleHeatHeight = 14f,
            PuzzleReadoutHeight = 34f, PuzzlePipsHeight = 18f, PuzzleStatusHeight = 34f, PuzzleRowSpacing = 16f, PuzzlePipSpacing = 40f;
        const float PuzzlePipWidth = 30f, PuzzlePipHeight = 10f, PuzzleNeedleWidth = 8f, PuzzleZoneEdgeWidth = 2f, PuzzleTickWidth = 2f, PuzzleTickHeight = 0.22f;
        static readonly RectOffset PuzzlePadding = new(42, 42, 18, 22);
        // The card hangs from a fixed line under the reticle and grows downwards, so its top edge does not jump between
        // games and the world above it stays clear (you can look up and see him coming); the dial is round.
        static readonly Vector2 PuzzleCardAnchor = new(0.5f, 0.42f);
        const float PuzzleCardWidth = 700f, PuzzleLockCardWidth = 480f;
        const float PuzzleZoneInset = 0.22f, PuzzleDialHub = 12f, PuzzleInsetRadius = 10f, PuzzleBarRadius = 4f;
        const int DiscTextureSize = 256;
        const string DiscSpritePath = Root + "/Data/UiDisc.png";

        /// <summary>The theme's rounded corners on a plain panel, <paramref name="radius"/> canvas units round.</summary>
        static Image Round(Image image, float radius) {
            image.sprite = UIKit.Theme.roundedSprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = UIThemeAssets.RoundedSpriteRadius / Mathf.Max(0.5f, radius);
            return image;
        }

        /// <summary>Makes a square image (a round button's face) a true disc at its own size.</summary>
        static void Circle(Image image) {
            image.sprite = DiscSprite();
            image.type = Image.Type.Simple;
        }

        /// <summary>A true disc of <paramref name="diameter"/>: an anti-aliased circle sprite, generated once.</summary>
        static void Disc(Image image, float diameter) {
            image.sprite = DiscSprite();
            image.type = Image.Type.Simple;
            image.rectTransform.sizeDelta = new Vector2(diameter, diameter);
        }

        static Sprite DiscSprite() {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(DiscSpritePath);
            if (sprite != null) return sprite;
            int size = DiscTextureSize;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float radius = size * 0.5f - 1f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++) {
                    float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size * 0.5f, size * 0.5f));
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(radius - distance + 0.5f)));
                }
            System.IO.File.WriteAllBytes(DiscSpritePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(DiscSpritePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(DiscSpritePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(DiscSpritePath);
        }

        const float PuzzleDialSize = 148f, PuzzleDialRim = 3f, PuzzleDialTickRadius = 63f, PuzzleDialNeedleLength = 60f;
        const int PuzzleDialTicks = 12;
        const float PuzzleKeyCapHeight = 30f, PuzzleControlSpacing = 8f, PuzzleControlGap = 10f, KeyCapLetter = 0.6f;
        const int PuzzleTiles = 4, PuzzlePips = 5;
        // The gauge's well is the card's own inset colour (not a warm brown against a cool card); its mark is brass, as on
        // an old outboard's dial, not a UI green.
        // The wells are clearly darker than the card (a card is about 0.09), so the gauge and heat bar read as slots.
        static readonly Color PuzzleTrack = new(0.035f, 0.035f, 0.045f, 1f), PuzzleZone = new(0.78f, 0.55f, 0.28f, 0.03f), PuzzleZoneEdge = new(0.86f, 0.62f, 0.32f), PuzzleNeedle = new(0.98f, 0.8f, 0.45f);
        static readonly Color PuzzleTick = new(1f, 1f, 1f, 0.14f), PuzzleDialTick = new(1f, 1f, 1f, 0.3f);
        // The hymn's stave: five lines this far apart above the key letters, inset from the well's ends; oval note-heads.
        const int StaveLines = 5;
        const float StaveGap = 18f, StaveBottom = 42f, StaveLineWidth = 1.5f, StaveInset = 0.06f, StaveKeyHeight = 24f, StaveKeyFoot = 8f, StaveKeyText = 18f;
        const float NoteHeadWidth = 30f, NoteHeadHeight = 22f, NoteHeadTilt = 20f;
        static readonly Color StaveLine = new(1f, 1f, 1f, 0.22f), StaveNote = new(0.82f, 0.77f, 0.66f);

        /// <summary>
        /// The minigame card: in the lower third of the screen so the world stays visible above it.
        /// One layout serves all three games (a gauge, four keys, or a dial with a heat bar); <see cref="CH_PuzzlePanel"/>
        /// shows what each needs.
        /// </summary>
        static void BuildPuzzle(RectTransform gameplay, CH_ClientController client) {
            RectTransform card = HudKit.Card(gameplay, "Minigame", PuzzleCardAnchor, Vector2.zero, new Vector2(PuzzleCardWidth, 0f), popup: false);
            card.pivot = new Vector2(0.5f, 1f);
            SolidBody(card);
            HudKit.AccentStripe(card, Amber, 4f);
            var panel = card.gameObject.AddComponent<CH_PuzzlePanel>();
            panel.group = card.gameObject.AddComponent<CanvasGroup>();
            panel.group.blocksRaycasts = false;
            panel.group.alpha = 0f; // shown by fading, never by deactivating, so the panel's timeouts keep running
            client.puzzle = panel;
            panel.cardWidths = new[] { PuzzleCardWidth, PuzzleCardWidth, PuzzleLockCardWidth };
            var column = card.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = PuzzlePadding;
            column.spacing = PuzzleRowSpacing;
            column.childAlignment = TextAnchor.UpperCenter;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = column.childForceExpandHeight = false;
            card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Ignore(card.Find("Accent"));

            panel.title = PuzzleText(card, "Title", PuzzleTitleHeight, UIText.Title, UIColorRole.TextPrimary);
            BuildPuzzleControls(card, panel);

            // The gauge: the engine's needle over its brass mark, and the lock's dial marker.
            RectTransform gauge = Row("Gauge", card, PuzzleStageHeight);
            panel.gaugeRoot = gauge.gameObject;
            panel.gauge = gauge;
            Round(Panel("Track", gauge, Vector2.zero, Vector2.one, PuzzleTrack), PuzzleInsetRadius);
            // The mark is a band through the needle's middle, not a block filling the well: a faint brass wash between two
            // brass edges. The panel owns its colour and height at runtime, so they are written into it from here.
            panel.zoneImage = Round(Panel("Zone", gauge, new Vector2(0.4f, PuzzleZoneInset), new Vector2(0.6f, 1f - PuzzleZoneInset), PuzzleZone), PuzzleBarRadius);
            panel.zone = panel.zoneImage.rectTransform;
            foreach (float edge in new[] { 0f, 1f })
                Panel(edge == 0f ? "Left edge" : "Right edge", panel.zone, new Vector2(edge, 0f), new Vector2(edge, 1f), PuzzleZoneEdge)
                    .rectTransform.sizeDelta = new Vector2(PuzzleZoneEdgeWidth, 0f);
            var tuning = new SerializedObject(panel);
            tuning.FindProperty("zoneInset").floatValue = PuzzleZoneInset;
            tuning.FindProperty("zoneColour").colorValue = PuzzleZone;
            tuning.ApplyModifiedPropertiesWithoutUndo();
            for (int tick = 1; tick < 10; tick++)
                Panel($"Tick {tick}", gauge, new Vector2(tick / 10f, 0f), new Vector2(tick / 10f, PuzzleTickHeight), PuzzleTick).rectTransform.sizeDelta = new Vector2(PuzzleTickWidth, 0f);
            panel.zoneImage.transform.SetAsLastSibling(); // the mark over the ticks, not cut by them
            // The needle spans exactly the band's height, so their tops and feet line up.
            panel.needleImage = Panel("Needle", gauge, new Vector2(0.5f, PuzzleZoneInset), new Vector2(0.5f, 1f - PuzzleZoneInset), PuzzleNeedle);
            panel.needle = panel.needleImage.rectTransform;
            panel.needle.sizeDelta = new Vector2(PuzzleNeedleWidth, 0f);
            panel.needleImage.transform.SetAsLastSibling();

            // The lock's dial: a round face, a ring of ticks and a needle that turns on it.
            RectTransform dial = Row("Dial", card, PuzzleStageHeight);
            panel.dialRoot = dial.gameObject;
            // A brass rim and the dark face inside it: true discs (a rounded rectangle at half its size still has flats).
            Image rim = Panel("Rim", dial, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Amber);
            Disc(rim, PuzzleDialSize + PuzzleDialRim * 2f);
            Image face = Panel("Face", dial, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), PuzzleTrack);
            Disc(face, PuzzleDialSize);
            for (int tick = 0; tick < PuzzleDialTicks; tick++) {
                RectTransform spoke = Rect($"Tick {tick}", face.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                spoke.localEulerAngles = new Vector3(0f, 0f, -tick * 360f / PuzzleDialTicks);
                Image mark = Panel("Mark", spoke, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), tick == 0 ? PuzzleNeedle : PuzzleDialTick);
                mark.rectTransform.sizeDelta = new Vector2(tick == 0 ? 5f : 3f, tick == 0 ? 11f : 8f);
                mark.rectTransform.anchoredPosition = new Vector2(0f, PuzzleDialTickRadius);
            }
            panel.dialNeedleImage = Panel("Needle", face.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), PuzzleNeedle);
            panel.dialNeedle = panel.dialNeedleImage.rectTransform;
            panel.dialNeedle.pivot = new Vector2(0.5f, 0f);
            panel.dialNeedle.sizeDelta = new Vector2(6f, PuzzleDialNeedleLength);
            panel.dialNeedle.anchoredPosition = Vector2.zero;
            Disc(Panel("Hub", face.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), PuzzleNeedle), PuzzleDialHub);

            // The lock's heat bar.
            RectTransform heat = Row("Heat", card, PuzzleHeatHeight);
            panel.heatRoot = heat.gameObject;
            Round(Panel("Track", heat, Vector2.zero, Vector2.one, PuzzleTrack), PuzzleHeatHeight * 0.5f);
            panel.heatImage = Round(Panel("Fill", heat, Vector2.zero, new Vector2(0f, 1f), Amber), PuzzleHeatHeight * 0.5f);
            panel.heatFill = panel.heatImage.rectTransform;

            // The hymn on a stave: five lines across a dark well, one note-head per key rising in pitch from G to K, the
            // key's letter under its note. The note-heads are what the panel lights as the phrase plays and as you sing it.
            RectTransform tiles = Row("Stave", card, PuzzleStageHeight);
            panel.tilesRoot = tiles.gameObject;
            Round(Panel("Well", tiles, Vector2.zero, Vector2.one, PuzzleTrack), PuzzleInsetRadius);
            for (int line = 0; line < StaveLines; line++) {
                Image rule = Panel($"Line {line + 1}", tiles, new Vector2(StaveInset, 0f), new Vector2(1f - StaveInset, 0f), StaveLine);
                rule.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                rule.rectTransform.sizeDelta = new Vector2(0f, StaveLineWidth);
                rule.rectTransform.anchoredPosition = new Vector2(0f, StaveBottom + line * StaveGap);
            }
            panel.tiles = new Image[PuzzleTiles];
            panel.tileKeys = new TMP_Text[PuzzleTiles];
            for (int i = 0; i < PuzzleTiles; i++) {
                float noteAt = StaveInset + (1f - 2f * StaveInset) * (i + 0.5f) / PuzzleTiles;
                Image head = Panel($"Note {i + 1}", tiles, new Vector2(noteAt, 0f), new Vector2(noteAt, 0f), StaveNote);
                head.sprite = DiscSprite();
                head.rectTransform.sizeDelta = new Vector2(NoteHeadWidth, NoteHeadHeight);
                head.rectTransform.localEulerAngles = new Vector3(0f, 0f, NoteHeadTilt);
                // Each note a whole line or space above the last: G sits in the lowest space, K on the fourth line.
                head.rectTransform.anchoredPosition = new Vector2(0f, StaveBottom + StaveGap * 0.5f + i * StaveGap);
                panel.tiles[i] = head;
                TMP_Text label = UIKit.Text(tiles, $"Key {i + 1}", (i + 1).ToString(), UIText.Strong, UIColorRole.TextSecondary, TextAlignmentOptions.Center);
                Object.DestroyImmediate(label.GetComponent<LayoutElement>());
                label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(noteAt, 0f);
                label.rectTransform.sizeDelta = new Vector2(NoteHeadWidth * 2f, StaveKeyHeight);
                label.rectTransform.anchoredPosition = new Vector2(0f, StaveKeyHeight * 0.5f + StaveKeyFoot);
                label.fontSize = StaveKeyText;
                panel.tileKeys[i] = label;
            }
            var stave = new SerializedObject(panel);
            stave.FindProperty("idle").colorValue = StaveNote;
            stave.ApplyModifiedPropertiesWithoutUndo();

            // One pip per step.
            panel.readout = PuzzleText(card, "Readout", PuzzleReadoutHeight, UIText.Strong, UIColorRole.TextPrimary);
            Paint(panel.readout, Amber);
            RectTransform pips = Row("Pips", card, PuzzlePipsHeight);
            panel.pips = new Image[PuzzlePips];
            for (int i = 0; i < PuzzlePips; i++) {
                RectTransform pipRect = UIKit.Pinned(pips, $"Pip {i + 1}", new Vector2(0.5f, 0.5f),
                    new Vector2((i - (PuzzlePips - 1) * 0.5f) * PuzzlePipSpacing, 0f), new Vector2(PuzzlePipWidth, PuzzlePipHeight));
                Image pip = UIKit.Rounded(pipRect, UIColorRole.SurfaceInset, PuzzlePipHeight * 0.5f, raycast: false);
                Paint(pip, Amber);
                panel.pips[i] = pip;
            }
            panel.status = PuzzleText(card, "Status", PuzzleStatusHeight, UIText.Strong, UIColorRole.TextSecondary);
            panel.status.gameObject.SetActive(false);
        }

        /// <summary>A row of the minigame card's column, <paramref name="height"/> tall and as wide as the card's padding allows.</summary>
        static RectTransform Row(string name, RectTransform card, float height) {
            RectTransform row = UIKit.Node(card, name);
            LayoutElement element = Element(row);
            element.minHeight = element.preferredHeight = height;
            element.flexibleWidth = 1f;
            return row;
        }

        static void Ignore(Transform child) {
            if (child == null) return;
            Element(child).ignoreLayout = true;
        }

        static LayoutElement Element(Transform target) =>
            target.TryGetComponent(out LayoutElement element) ? element : target.gameObject.AddComponent<LayoutElement>();

        /// <summary>An amber key cap, the same as the world prompt's (<c>HudKit.KeyPrompt</c>).</summary>
        static RectTransform KeyCap(Transform parent, string key, float size) => HudKit.KeyCap(parent, key, size, Amber, out _);

        /// <summary>One row of key caps per minigame (the shared HudKit cap, as the world prompt uses), shown by the panel for its kind.</summary>
        static void BuildPuzzleControls(RectTransform card, CH_PuzzlePanel panel) {
            RectTransform band = Row("Controls", card, PuzzleControlsHeight);
            var kinds = (CH_PuzzleKind[])System.Enum.GetValues(typeof(CH_PuzzleKind));
            panel.controlRows = new GameObject[kinds.Length];
            foreach (CH_PuzzleKind kind in kinds) {
                RectTransform row = UIKit.Node(band, kind.ToString());
                UIKit.Stretch(row);
                UIKit.Row(row.gameObject, PuzzleControlSpacing, null, TextAnchor.MiddleCenter);
                foreach ((string key, string label) in CH_Story.StationControls(kind)) {
                    KeyCap(row, key, PuzzleKeyCapHeight);
                    if (string.IsNullOrEmpty(label)) continue;
                    TMP_Text word = UIKit.Text(row, label, label, UIText.Strong, UIColorRole.TextPrimary, TextAlignmentOptions.Left);
                    word.fontSize = PuzzleKeyCapHeight * KeyCapLetter;
                    word.textWrappingMode = TextWrappingModes.NoWrap;
                    UIKit.Size(word, word.preferredWidth + PuzzleControlGap, PuzzleKeyCapHeight);
                }
                row.gameObject.SetActive(false);
                panel.controlRows[(int)kind] = row.gameObject;
            }
        }

        static TMP_Text PuzzleText(RectTransform card, string name, float height, UIText style, UIColorRole role) {
            TMP_Text text = UIKit.Text(card, name, string.Empty, style, role, TextAlignmentOptions.Center);
            text.overflowMode = TextOverflowModes.Overflow; // the theme's font has no ellipsis glyph
            text.textWrappingMode = TextWrappingModes.NoWrap;
            LayoutElement element = Element(text.rectTransform);
            element.minHeight = element.preferredHeight = height;
            element.flexibleWidth = 1f;
            return text;
        }
    }
}
