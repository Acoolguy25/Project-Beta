using UnityEngine;

namespace Universes.UniverseData.tower_defense {
    /// <summary>Lives in tower_defense_start: prefabs clients draw towers and enemies from, plus the player spawn.</summary>
    public sealed class TD_Map : MonoBehaviour {
        [Header("Battlefields")]
        [Tooltip("Index-aligned with TD_MapId: each map's own road, tunnel, base and scenery. Only the current one is active.")]
        public GameObject[] mapRoots;
        public Transform[] mapSpawns;
        public Transform[] mapBases;
        [Tooltip("Index-aligned with TD_MapId: the picture on each map's vote card (Ryan > Tower Defense > Render Map Previews).")]
        public Sprite[] mapPreviews;
        [Header("Current battlefield (set by ShowMap)")]
        public Transform playerSpawn;
        [Min(0f)] public float spawnRadius = 6f;
        [Header("Prefabs (client presentation)")]
        [Tooltip("Index-aligned with TD_TowerKind.")]
        public GameObject[] towerPrefabs;
        [Tooltip("Index-aligned with TD_EnemyKind.")]
        public GameObject[] enemyPrefabs;
        public GameObject slotPrefab;
        [Tooltip("See-through tower models previewed on a pad before building. Index-aligned with TD_TowerKind.")]
        public GameObject[] ghostPrefabs;
        [Tooltip("The defended base model: flashes when enemies get through.")]
        public Transform baseModel;
        public TD_EffectSet effects = new();
        [Tooltip("Client-only HUD.")]
        public GameObject clientPrefab;

        public bool IsConfigured => playerSpawn != null && towerPrefabs != null && towerPrefabs.Length == TD_Rules.Towers.Length
            && enemyPrefabs != null && enemyPrefabs.Length == TD_Rules.Enemies.Length;

        void Start() {
#if !UNITY_SERVER
            if (clientPrefab != null) Instantiate(clientPrefab, transform);
#endif
        }

        /// <summary>Makes <paramref name="id"/> the battlefield: the rules' road and cells, and the scene's matching roots, spawn and base.</summary>
        public void ShowMap(TD_MapId id) {
            TD_Rules.UseMap(id);
            int index = (int)TD_Rules.Map;
            if (mapRoots == null || mapRoots.Length == 0) return;
            for (int i = 0; i < mapRoots.Length; i++)
                if (mapRoots[i] != null) mapRoots[i].SetActive(i == index);
            index = Mathf.Min(index, mapRoots.Length - 1);
            if (mapSpawns != null && index < mapSpawns.Length) playerSpawn = mapSpawns[index];
            if (mapBases != null && index < mapBases.Length) baseModel = mapBases[index];
        }

        public Vector3 SpawnPoint() {
            Vector2 s = Random.insideUnitCircle * spawnRadius;
            return playerSpawn.position + new Vector3(s.x, 0f, s.y);
        }
    }
}
