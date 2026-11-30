using System;
using System.Collections.Generic;
using RyanAssets.Characters.Shared;
using RyanAssets.Shared.Component;
using RyanAssets.Shared.Declarations;
using UnityEngine;
using UnityEngine.Rendering;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Client {
    /// <summary>Tuning for <see cref="WV_UnitMarkers"/>, serialized on the client controller.</summary>
    [Serializable]
    public sealed class WV_UnitMarkerTuning {
        [Tooltip("Draw a coloured ring under every soldier and vehicle, so who is where reads from the commander's height.")]
        public bool show = true;
        [Tooltip("Ring diameter as a share of the camera's distance, so it keeps about the same size on screen at any zoom.")]
        [Range(0.005f, 0.1f)] public float screenShare = 0.05f;
        [Tooltip("Smallest ring, in metres: never smaller than a soldier's footprint.")]
        [Min(0.1f)] public float minDiameter = 4f;
        [Tooltip("Largest ring, in metres, so a close-up camera is not floored in discs.")]
        [Min(0.1f)] public float maxDiameter = 9f;
        [Tooltip("Height of the ring above the unit's feet (m), so it is not lost in the ground.")]
        [Min(0f)] public float lift = 0.35f;
        [Tooltip("The wave's rings within this distance of the flag shrink, so a swarm on it stays a crowd " +
                 "of rings around a visible flag instead of one disc over it (m). Own rings keep one size.")]
        [Min(0f)] public float flagCrowdRadius = 14f;
        [Tooltip("Size of a ring inside the flag crowd radius, as a share of its normal size.")]
        [Range(0.2f, 1f)] public float flagCrowdScale = 0.55f;
        [Tooltip("Units further than this from the camera get no ring (m).")]
        [Min(10f)] public float maxDistance = 320f;
        [Tooltip("The wave's soldiers: the colour the eye should find first.")]
        public Color enemyColor = new(1f, 0.24f, 0.2f, 0.95f);
        [Tooltip("The commander's own troops and vehicles.")]
        public Color ownColor = new(0.32f, 0.86f, 1f, 0.85f);
        [Tooltip("Every other commander's.")]
        public Color allyColor = new(0.9f, 0.93f, 1f, 0.6f);
    }

    /// <summary>
    /// Rings on the ground under every soldier and vehicle, red for the wave and the commander's own
    /// colour for their army. From the commander camera a 5 m robot is a few pixels tall, so a swarm
    /// on the flag and the troops meeting it read as coloured rings first and models second.
    /// <para>
    /// Drawn with three instanced calls a frame (one per side), from lists kept between frames, so a
    /// full wave costs no allocations and no GameObjects.
    /// </para>
    /// </summary>
    public sealed class WV_UnitMarkers : IDisposable {
        const int TextureSize = 64;

        readonly WV_UnitMarkerTuning tuning;
        readonly Func<EntityBase, bool> isOwn;
        readonly Mesh quad;
        readonly Texture2D ring;
        readonly Material material;
        readonly Side enemies, own, allies;
        Vector3 flag;

        sealed class Side {
            public readonly List<Matrix4x4> matrices = new();
            public RenderParams renderParams;
        }

        public WV_UnitMarkers(WV_UnitMarkerTuning tuning, Func<EntityBase, bool> isOwn) {
            this.tuning = tuning;
            this.isOwn = isOwn;
            quad = BuildQuad();
            ring = BuildRingTexture();
            // Sprites/Default ships with every build and is unlit, transparent and instanced.
            material = new Material(Shader.Find("Sprites/Default")) {
                name = "WV Unit Marker", mainTexture = ring, enableInstancing = true,
                renderQueue = (int)RenderQueue.Transparent - 10
            };
            enemies = NewSide(tuning.enemyColor);
            own = NewSide(tuning.ownColor);
            allies = NewSide(tuning.allyColor);
        }

        Side NewSide(Color color) {
            var block = new MaterialPropertyBlock();
            block.SetColor("_Color", color);
            return new Side {
                renderParams = new RenderParams(material) {
                    matProps = block, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false,
                    layer = 0
                }
            };
        }

        /// <summary>Called every frame by the client controller.</summary>
        public void Draw(Camera camera) {
            if (!tuning.show || camera == null)
                return;
            enemies.matrices.Clear();
            own.matrices.Clear();
            allies.matrices.Clear();
            Vector3 eye = camera.transform.position;
            TeamColor waveSide = WV_Alliances.GetWaveSide();
            WV_Battlefield battlefield = WV_Battlefield.Active;
            flag = battlefield != null ? battlefield.FlagPosition : new Vector3(float.NaN, 0f, 0f);

            foreach (List<GameCharacter> team in GameCharacter.TeamToCharacter.Values) {
                for (int i = 0; i < team.Count; i++) {
                    // A commander's own body (a client-owned character) is not a unit on the field.
                    if (team[i] != null && !team[i].Owner.IsValid)
                        Add(team[i], eye, waveSide);
                }
            }
            IReadOnlyList<WV_Unit> units = WV_Unit.All;
            for (int i = 0; i < units.Count; i++)
                Add(units[i], eye, waveSide);

            Flush(allies);
            Flush(own);
            // The wave last, so where rings overlap the enemy's shows on top.
            Flush(enemies);
        }

        void Add(EntityBase entity, Vector3 eye, TeamColor waveSide) {
            if (entity == null || !entity.isActiveAndEnabled || entity.Health == null || entity.Health.Value <= 0)
                return;
            Vector3 feet = entity.transform.position;
            float distance = Vector3.Distance(eye, feet);
            if (distance > tuning.maxDistance)
                return;
            Side side = entity.Team != null && entity.Team.realTeam == waveSide ? enemies
                : isOwn != null && isOwn(entity) ? own
                : allies;
            float diameter = Mathf.Clamp(distance * tuning.screenShare, tuning.minDiameter, tuning.maxDiameter);
            if (side == own) {
                // One size for the whole squad, capped so neighbours in a formation never touch.
                diameter = Mathf.Min(diameter, WV_Rules.OwnMarkerMaxDiameter);
            } else if (side == enemies && FlatDistanceSquared(feet, flag) < tuning.flagCrowdRadius * tuning.flagCrowdRadius) {
                // A swarm on the flag shrinks so the flag stays visible through it.
                diameter *= tuning.flagCrowdScale;
            }
            feet.y += tuning.lift;
            side.matrices.Add(Matrix4x4.TRS(feet, Quaternion.identity, new Vector3(diameter, 1f, diameter)));
        }

        static float FlatDistanceSquared(Vector3 a, Vector3 b) {
            float x = a.x - b.x, z = a.z - b.z;
            return x * x + z * z;
        }

        void Flush(Side side) {
            if (side.matrices.Count > 0)
                Graphics.RenderMeshInstanced(side.renderParams, quad, 0, side.matrices);
        }

        public void Dispose() {
            UnityEngine.Object.Destroy(material);
            UnityEngine.Object.Destroy(ring);
            UnityEngine.Object.Destroy(quad);
        }

        /// <summary>A unit square lying flat, facing up, centred on its origin.</summary>
        static Mesh BuildQuad() {
            var mesh = new Mesh { name = "WV Unit Marker" };
            mesh.SetVertices(new[] {
                new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f),
                new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f)
            });
            mesh.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(1f, 0.1f, 1f));
            return mesh;
        }

        /// <summary>
        /// A white ring with a barely-there fill and a dark outer edge: the tint shows on the ring, the fill
        /// marks the footprint without hiding the ground, and the edge keeps it apart from grass and dirt.
        /// </summary>
        static Texture2D BuildRingTexture() {
            var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false) {
                name = "WV Unit Marker", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[TextureSize * TextureSize];
            float half = TextureSize * 0.5f;
            for (int y = 0; y < TextureSize; y++) {
                for (int x = 0; x < TextureSize; x++) {
                    float r = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude / half;
                    Color color = r switch {
                        < 0.66f => new Color(1f, 1f, 1f, 0.1f),
                        < 0.84f => Color.white,
                        < 0.96f => new Color(0.1f, 0.1f, 0.1f, 0.85f),
                        _ => Color.clear
                    };
                    pixels[y * TextureSize + x] = color;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
