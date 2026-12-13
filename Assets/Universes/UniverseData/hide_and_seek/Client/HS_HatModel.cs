using System;
using UnityEngine;

namespace Universes.UniverseData.hide_and_seek.Client {
    /// <summary>A shop hat's model (<see cref="HS_Cosmetics.Hats"/>), keyed by item id. Built by HS_HatAuthoring.</summary>
    [Serializable]
    public sealed class HS_HatModel {
        public string id;
        [Tooltip("The hat, sitting on a head bone at the origin, in the character's own units (scaled with it). No colliders.")]
        public GameObject prefab;
    }
}
