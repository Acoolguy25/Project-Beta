using System;
using System.Collections.Generic;
using UnityEngine;

namespace Universes.UniverseData.war_valley.Shared {
    /// <summary>The War Valley maps, in rotation order. Values go over the wire: append, never reorder.</summary>
    public enum WV_BattlefieldId : byte {
        Valley = 0,
        Redrock = 1
    }

    /// <summary>
    /// How a battlefield looks beyond its terrain: the fog, the ambient light and the sun. The client applies the active
    /// battlefield's mood, so one scene can hold maps with different weather. Values are authored by
    /// the map generator (Ryan/War Valley/Rebuild Map).
    /// </summary>
    [Serializable]
    public sealed class WV_BattlefieldMood {
        [Header("Fog (linear)")]
        public Color fogColor = new(0.79f, 0.79f, 0.74f, 1f);
        [Min(0f)] public float fogStart = 160f;
        [Min(1f)] public float fogEnd = 1400f;

        [Header("Ambient (trilight)")]
        public Color ambientSky = new(0.6f, 0.68f, 0.78f, 1f);
        public Color ambientEquator = new(0.6f, 0.58f, 0.5f, 1f);
        public Color ambientGround = new(0.4f, 0.4f, 0.34f, 1f);

        [Header("Sun")]
        public Color sunColor = new(1f, 0.9f, 0.74f, 1f);
        [Min(0f)] public float sunIntensity = 1.65f;
        [Tooltip("Sun elevation and heading as Euler angles.")]
        public Vector3 sunEuler = new(40f, -38f, 0f);
    }

    /// <summary>
    /// One War Valley map: its name, where the flag and the commanders start, and where each
    /// approach enters it. Lives on the map's root next to its <see cref="WV_PlayArea"/>; positions are
    /// local to the root, whose origin is the terrain's corner, so a map can sit anywhere in the scene.
    /// <para>
    /// Every map is loaded at once, far apart, each with its own navmesh. The server picks one per
    /// round (<see cref="Activate"/>) and tells the clients, and everything that asks where the flag,
    /// the spawns or the build area are reads the <see cref="Active"/> one.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(WV_PlayArea))]
    public sealed class WV_Battlefield : MonoBehaviour {
        [SerializeField] WV_BattlefieldId id;
        [SerializeField] string displayName = "War Valley";
        [SerializeField, Tooltip("One short line for the round banner.")]
        string tagline = "";
        [SerializeField, Tooltip("Where the flag stands, local to this root.")]
        Vector3 flagPoint = new(750f, 51.60288f, 750f);
        [SerializeField, Tooltip("Middle of the circle commanders spawn on, local to this root. Kept above the ground so a body never starts inside it.")]
        Vector3 commanderSpawn = new(750f, 75f, 750f);
        [SerializeField, Tooltip("Where each approach enters the map on the valley floor, local to this root, in WV_Approach order (West, North, South, East).")]
        Vector3[] entrances = new Vector3[WV_WavePlan.ApproachCount];
        [SerializeField] WV_BattlefieldMood mood = new();

        static readonly List<WV_Battlefield> loaded = new();
        static WV_BattlefieldId activeId;

        /// <summary>Every battlefield in the loaded scenes.</summary>
        public static IReadOnlyList<WV_Battlefield> Loaded => loaded;

        /// <summary>The map the round is fought on, or null when no War Valley map is loaded.</summary>
        public static WV_Battlefield Active => Find(activeId) ?? (loaded.Count > 0 ? loaded[0] : null);

        /// <summary>Raised on both sides when <see cref="Activate"/> switches the map.</summary>
        public static event Action<WV_Battlefield> ActiveChanged;

        public WV_BattlefieldId Id => id;
        public string DisplayName => displayName;
        public string Tagline => tagline;
        public WV_BattlefieldMood Mood => mood;
        public WV_PlayArea PlayArea { get; private set; }

        public Vector3 FlagPosition => transform.TransformPoint(flagPoint);
        public Vector3 CommanderSpawn => transform.TransformPoint(commanderSpawn);

        /// <summary>Where <paramref name="approach"/> enters this map, in world space.</summary>
        public Vector3 GetEntrance(WV_Approach approach) {
            if (entrances == null || entrances.Length == 0)
                return FlagPosition;
            return transform.TransformPoint(entrances[Mathf.Clamp((int)approach, 0, entrances.Length - 1)]);
        }

        public static WV_Battlefield Find(WV_BattlefieldId battlefield) {
            foreach (WV_Battlefield candidate in loaded) {
                if (candidate.id == battlefield)
                    return candidate;
            }
            return null;
        }

        /// <summary>
        /// Makes <paramref name="battlefield"/> the one the round is fought on. Unknown or unloaded maps
        /// are refused (false) so a stale message can never leave the game without a map.
        /// </summary>
        public static bool Activate(WV_BattlefieldId battlefield) {
            WV_Battlefield next = Find(battlefield);
            if (next == null)
                return false;
            WV_Battlefield previous = Active;
            activeId = battlefield;
            WV_PlayArea.SetCurrent(next.PlayArea);
            if (previous != next)
                ActiveChanged?.Invoke(next);
            return true;
        }

        /// <summary>The map after <paramref name="battlefield"/> in rotation order, among the loaded ones.</summary>
        public static WV_BattlefieldId Next(WV_BattlefieldId battlefield) {
            if (loaded.Count == 0)
                return battlefield;
            var ids = new List<WV_BattlefieldId>(loaded.Count);
            foreach (WV_Battlefield map in loaded)
                ids.Add(map.id);
            ids.Sort();
            int index = ids.IndexOf(battlefield);
            return ids[(index + 1) % ids.Count];
        }

        void Awake() => PlayArea = GetComponent<WV_PlayArea>();

        void OnEnable() {
            PlayArea = GetComponent<WV_PlayArea>();
            if (Find(id) is { } duplicate && duplicate != this)
                Debug.LogWarning($"Two War Valley battlefields share the id {id}: {name} and {duplicate.name}.", this);
            loaded.Add(this);
            // Whichever map is active now (the first one loaded stands in until the chosen one is).
            WV_PlayArea.SetCurrent(Active.PlayArea);
        }

        void OnDisable() {
            loaded.Remove(this);
            // With the scene gone, the next one starts on its first map until the server says otherwise.
            if (loaded.Count == 0)
                activeId = default;
            WV_PlayArea.SetCurrent(Active != null ? Active.PlayArea : null);
        }

        void OnDrawGizmosSelected() {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(FlagPosition, 6f);
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(CommanderSpawn, 25f);
            Gizmos.color = Color.red;
            for (int i = 0; i < WV_WavePlan.ApproachCount; i++)
                Gizmos.DrawWireSphere(GetEntrance((WV_Approach)i), 12f);
        }
    }
}
