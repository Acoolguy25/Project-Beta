#if !UNITY_SERVER
using RyanAssets.Shop;
using Universes.UniverseData.tycoon.Client;
using RyanAssets.Shop.Client;
using RyanAssets.Shop.Editor;
using UnityEditor;
using UnityEngine;

namespace Universes.UniverseData.tycoon.Editor {
    /// <summary>
    /// Puts the shared shop panel on the tycoon HUD. <see cref="TY_HudAuthoring"/> calls <see cref="AddTo"/> on a rebuild;
    /// the menu entry adds it to the existing prefab in place (a full HUD rebuild rewrites thousands of lines).
    /// </summary>
    public static class TY_ShopAuthoring {
        /// <summary>Where the shop's round button sits (bottom-left corner, above the goal and wallet stack).</summary>
        static readonly Vector2 ButtonAnchor = new(1f, 0f), ButtonOffset = new(-16f, 330f);

        public static ShopPanel AddTo(RectTransform root, TY_Hud hud) {
            ShopPanel panel = ShopPanelAuthoring.AddTo(root, TY_Shop.Catalog);
            panel.SetOpenButtonPlacement(ButtonAnchor, ButtonOffset);
            hud.shopPanel = panel;
            return panel;
        }

        [MenuItem("Ryan/Tycoon/Add Shop To HUD")]
        public static void AddToExistingHud() {
            GameObject root = PrefabUtility.LoadPrefabContents(TY_HudAuthoring.PrefabPath);
            try {
                var hud = root.GetComponent<TY_Hud>();
                if (hud.shopPanel != null) { Debug.Log("[Tycoon] The HUD already has the shop."); return; }
                hud.retentionHud = root.GetComponentInChildren<RyanAssets.Retention.Client.RetentionHud>(true);
                AddTo((RectTransform)root.transform, hud);
                PrefabUtility.SaveAsPrefabAsset(root, TY_HudAuthoring.PrefabPath);
                Debug.Log("[Tycoon] Shop added to the HUD.");
            } finally {
                PrefabUnloadAndDestroy(root);
            }
        }

        static void PrefabUnloadAndDestroy(GameObject root) => PrefabUtility.UnloadPrefabContents(root);

        /// <summary>Batchmode entry (-executeMethod).</summary>
        public static void AddToExistingHudBatch() => AddToExistingHud();
    }
}
#endif
