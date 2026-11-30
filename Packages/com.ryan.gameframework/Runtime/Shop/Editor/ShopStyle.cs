using UnityEngine;

namespace RyanAssets.Shop.Editor {
    /// <summary>
    /// One game's look for the shared shop panel, passed to <see cref="ShopPanelAuthoring.AddTo(Transform, ShopCatalog, ShopStyle)"/>.
    /// Every field is optional: a null keeps the shared theme's value.
    /// </summary>
    public sealed class ShopStyle {
        /// <summary>The selected and unselected tab backgrounds.</summary>
        public Color? tabOn, tabOff;
        /// <summary>The "Equip" button, and the button of an item already equipped.</summary>
        public Color? equip, worn;
        /// <summary>The word beside the tick on an equipped item (null keeps the tick alone).</summary>
        public string wornLabel;
        /// <summary>Centre a short row of cards in the window instead of starting it at the left edge.</summary>
        public bool centreGrid;
    }
}
