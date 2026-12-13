using System;
using RyanAssets.GameFeel;

namespace Universes.UniverseData.hide_and_seek.Client {
    /// <summary>One shop taunt's sound (<see cref="HS_Cosmetics.Taunts"/>), keyed by its item id. Filled by HS_HudAuthoring.</summary>
    [Serializable]
    public sealed class HS_TauntSound {
        public string id;
        public SfxSound sound = new();
    }
}
