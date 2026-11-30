using System;
using System.Collections.Generic;
using RyanAssets.UI;
using UnityEngine;
using UnityEngine.UI;

namespace RyanAssets.Client.ClientUI.Topbar {
    /// <summary>
    /// A top bar button that opens and closes one <see cref="HudPanel"/> and lights up while that
    /// panel is open and in use. A panel can stay open but dormant (the chat fades out while idle);
    /// its owner reports that with <see cref="SetDormant"/> so the button does not stay lit.
    /// Colours come from the active <see cref="UITheme"/>.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class TopbarPanelButton : MonoBehaviour {
        [SerializeField] HudPanelId panel;
        [SerializeField] Image background;
        [SerializeField] Image icon;
        [Tooltip("Optional bar under the button shown while the panel is open.")]
        [SerializeField] Graphic activeIndicator;

        static readonly HashSet<HudPanelId> dormantPanels = new();
        static event Action<HudPanelId> DormancyChanged;

        Button button;

        /// <summary>Marks an open panel as idle (shown unlit) or in use (shown lit).</summary>
        public static void SetDormant(HudPanelId panel, bool dormant) {
            bool changed = dormant ? dormantPanels.Add(panel) : dormantPanels.Remove(panel);
            if (changed)
                DormancyChanged?.Invoke(panel);
        }

        bool Lit => HudPanel.IsVisible(panel) && !dormantPanels.Contains(panel);

        void Awake() {
            button = GetComponent<Button>();
            button.onClick.AddListener(OnClicked);
        }

        void OnEnable() {
            HudPanel.VisibilityChanged += OnPanelVisibilityChanged;
            UITheme.Changed += OnThemeChanged;
            DormancyChanged += OnDormancyChanged;
            Refresh(Lit);
        }

        void Start() => Refresh(Lit);

        void OnDisable() {
            HudPanel.VisibilityChanged -= OnPanelVisibilityChanged;
            UITheme.Changed -= OnThemeChanged;
            DormancyChanged -= OnDormancyChanged;
        }

        void OnClicked() => HudPanel.Toggle(panel);

        void OnPanelVisibilityChanged(HudPanelId changed, bool visible) {
            if (changed == panel)
                Refresh(Lit);
        }

        void OnDormancyChanged(HudPanelId changed) {
            if (changed == panel)
                Refresh(Lit);
        }

        void OnThemeChanged(UITheme _) => Refresh(Lit);

        void Refresh(bool open) {
            UITheme theme = UITheme.Active;
            if (background != null)
                background.color = open ? theme.surfaceRaised : theme.surface;
            if (icon != null)
                icon.color = open ? theme.accent : theme.textPrimary;
            if (activeIndicator != null) {
                activeIndicator.color = theme.accent;
                activeIndicator.enabled = open;
            }
        }
    }
}
