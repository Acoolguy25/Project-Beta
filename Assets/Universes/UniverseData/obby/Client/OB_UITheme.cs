using RyanAssets.UI;
using TMPro;
using UnityEngine;

namespace Universes.UniverseData.obby.Client {
    /// <summary>
    /// The shared interface (player list, chat, top bar, reward cards, shop) restyled in the obby's own colours:
    /// navy ink panels and gold accents, like the stage card and the clock, instead of the default grey and blue.
    /// </summary>
    public static class OB_UITheme {
        /// <summary>
        /// Alpha of every floating panel, the obby HUD's own (OB_Authoring) and the shared ones. With linear-space blending a
        /// bright sky through even 15% turns the ink a flat grey and lets the scenery show through, so panels stay near solid.
        /// </summary>
        public const float PanelAlpha = 0.95f;

        /// <summary>
        /// A copy of the shared theme (sprites, sounds, sizes) with the obby's colours and its display face: bold text in
        /// <paramref name="bold"/>, the rest in <paramref name="semiBold"/>, so the shared panels match the obby's HUD.
        /// </summary>
        public static UITheme Create(UITheme shared, TMP_FontAsset bold, TMP_FontAsset semiBold) {
            var theme = Object.Instantiate(shared);
            theme.name = "Obby UI Theme";
            theme.hideFlags = HideFlags.DontSave;

            if (bold != null) theme.boldFont = bold;
            if (semiBold != null) theme.semiBoldFont = theme.regularFont = semiBold;

            Color ink = OB_Palette.Ink, paper = OB_Palette.Paper;
            theme.surface = ink.WithAlpha(PanelAlpha);
            theme.overlay = ink.WithAlpha(PanelAlpha);
            theme.surfaceRaised = Color.Lerp(ink, Color.black, 0.18f).WithAlpha(0.98f);
            // Rows and cards are lighter ink, not white at low alpha: that read as slate grey on the navy panels.
            theme.surfaceInset = OB_Palette.InkSoft.WithAlpha(PanelAlpha);
            theme.surfaceHover = Color.Lerp(OB_Palette.InkSoft, paper, 0.12f).WithAlpha(0.95f);
            theme.stroke = paper.WithAlpha(0.12f);
            theme.scrim = Color.Lerp(ink, Color.black, 0.5f).WithAlpha(0.55f);

            theme.textPrimary = paper;
            theme.textSecondary = UITheme.Hex(0xC5CEE8);
            theme.textMuted = UITheme.Hex(0x97A3C6);
            theme.systemText = OB_Palette.Gravity;

            theme.accent = OB_Palette.Gold;
            theme.onAccent = ink;
            theme.success = OB_Palette.Go;
            theme.danger = OB_Palette.Lava;
            theme.currency = OB_Palette.Gold;
            return theme;
        }
    }
}
