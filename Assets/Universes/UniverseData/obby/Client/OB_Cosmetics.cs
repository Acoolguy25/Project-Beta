using System.Collections.Generic;
using RyanAssets.Characters.Shared;
using RyanAssets.Characters.Client;
using RyanAssets.GameFeel;
using RyanAssets.Retention.Client;
using RyanAssets.Shop.Client;
using UnityEngine;

namespace Universes.UniverseData.obby.Client {
    /// <summary>
    /// Shows the local player's level unlocks (<see cref="OB_Retention.Unlocks"/>): a trail behind their
    /// robot, the star radar, gold checkpoint flags and the finish fireworks. The level comes from the
    /// retention HUD's snapshot, so it matches what the server announced. Local presentation only.
    /// </summary>
    public sealed class OB_Cosmetics : MonoBehaviour {
        enum TrailStyle { None, Cloud, Spark, Rainbow, Comet, Champion, Bubble, Leaf, Ember, Neon, Star }

        [Tooltip("The shared retention HUD; its level decides what is unlocked.")]
        public RetentionHud retentionHud;

        [Header("Trails")]
        [Tooltip("Where the trail follows, in the character body's space.")]
        public Vector3 trailOffset = new(0f, 1.4f, 0f);
        public Color cloudTrail = new(1f, 1f, 1f, 0.8f);
        public Color sparkTrail = OB_Palette.Hex(0x9FE6FF);
        public Color cometTrail = OB_Palette.Hex(0xFF8A3D);
        public Color championTrail = OB_Palette.Gold;
        [Header("Shop trails")]
        public Color bubbleTrail = new(0.6f, 0.9f, 1f, 0.7f);
        public Color leafTrail = new(0.45f, 0.85f, 0.35f, 0.9f);
        public Color emberTrail = new(1f, 0.45f, 0.15f, 0.9f);
        public Color neonTrail = new(1f, 0.3f, 0.85f, 0.9f);
        public Color starTrail = new(1f, 0.95f, 0.6f, 0.9f);
        [Min(0f)] public float trailScale = 1.1f;
        [Tooltip("Scale of the comet and champion trails.")]
        [Min(0f)] public float bigTrailScale = 1.6f;
        [Tooltip("Seconds the rainbow trail takes to run through every colour.")]
        [Min(0.1f)] public float rainbowSeconds = 5f;
        [Tooltip("Seconds between the sparks a spark or champion trail throws while moving.")]
        [Min(0.05f)] public float sparkInterval = 0.3f;
        [Tooltip("Slowest speed (m/s) that throws sparks.")]
        [Min(0f)] public float sparkMinimumSpeed = 6f;

        [Header("Star radar")]
        public Color starBeamColor = OB_Palette.Star;
        [Min(0f)] public float starBeamScale = 1f;

        [Header("Gold flags")]
        [Tooltip("Material for the flag cloth of reached checkpoints.")]
        public Material goldFlagMaterial;

        [Header("Finish fireworks")]
        [Min(1)] public int fireworkBursts = 10;
        [Min(0f)] public float fireworkSpread = 6f;
        [Min(0f)] public float fireworkHeight = 4f;
        [Min(0f)] public float fireworkRingScale = 7f;

        TrailStyle shownStyle;
        Transform trailTarget;
        FxHandle trail;
        float nextSpark;
        readonly List<FxHandle> starBeams = new();

        /// <summary>A shop trail drawn behind another racer (their level trail is private to them).</summary>
        struct RemoteTrail {
            public TrailStyle style;
            public Transform body;
            public FxHandle handle;
        }

        readonly Dictionary<int, RemoteTrail> remoteTrails = new();
        readonly List<int> staleTrails = new();

        public int Level => retentionHud != null ? retentionHud.Level : 1;

        bool Owns(string unlockId) => OB_Retention.Owns(Level, unlockId);

        /// <summary>The trail the player wears from the shop, or the level trail when they wear that one.</summary>
        TrailStyle Style {
            get {
                foreach (string id in ShopState.Equipped) {
                    TrailStyle worn = ShopTrail(id);
                    if (worn != TrailStyle.None) return worn;
                }
                return LevelStyle;
            }
        }

        static TrailStyle ShopTrail(string itemId) => itemId switch {
            OB_Shop.BubbleTrail => TrailStyle.Bubble,
            OB_Shop.LeafTrail => TrailStyle.Leaf,
            OB_Shop.EmberTrail => TrailStyle.Ember,
            OB_Shop.NeonTrail => TrailStyle.Neon,
            OB_Shop.StarTrail => TrailStyle.Star,
            _ => TrailStyle.None
        };

        TrailStyle LevelStyle =>
            Owns(OB_Retention.ChampionTrailUnlock) ? TrailStyle.Champion
            : Owns(OB_Retention.CometTrailUnlock) ? TrailStyle.Comet
            : Owns(OB_Retention.RainbowTrailUnlock) ? TrailStyle.Rainbow
            : Owns(OB_Retention.SparkTrailUnlock) ? TrailStyle.Spark
            : Owns(OB_Retention.CloudTrailUnlock) ? TrailStyle.Cloud
            : TrailStyle.None;

        void OnDisable() {
            foreach (var remote in remoteTrails.Values) remote.handle.Stop();
            remoteTrails.Clear();
            trail.Stop();
            shownStyle = TrailStyle.None;
            trailTarget = null;
            StopBeams();
        }

        /// <summary>Keeps one trail behind every other racer who wears a shop trail, and drops the ones that left or took it off.</summary>
        void UpdateRemoteTrails() {
            staleTrails.Clear();
            foreach (int clientId in remoteTrails.Keys) staleTrails.Add(clientId);
            foreach (var pair in LocalCharacter.Characters) {
                LocalCharacter character = pair.Value;
                if (pair.Key == null || character == null || character.IsDead || pair.Key.IsLocalClient) continue;
                int clientId = pair.Key.ClientId;
                TrailStyle style = ShopTrail(ShopState.EquippedIn(OB_Shop.Catalog, clientId, OB_Shop.TrailSlot));
                if (style == TrailStyle.None) continue;
                staleTrails.Remove(clientId);
                Transform body = character.transform;
                if (remoteTrails.TryGetValue(clientId, out RemoteTrail known) && known.style == style && known.body == body) continue;
                known.handle.Stop();
                remoteTrails[clientId] = new RemoteTrail {
                    style = style, body = body,
                    handle = GameFx.Attach(FxKind.Trail, body, trailOffset, TrailColor(style), TrailScale(style))
                };
            }
            foreach (int clientId in staleTrails) {
                remoteTrails[clientId].handle.Stop();
                remoteTrails.Remove(clientId);
            }
        }

        void Update() {
            UpdateRemoteTrails();
            var player = CharacterMovement.Local;
            Transform body = player != null && player.Body != null ? player.Body.transform : null;
            TrailStyle style = body != null ? Style : TrailStyle.None;
            if (style != shownStyle || body != trailTarget) {
                trail.Stop();
                shownStyle = style;
                trailTarget = body;
                if (style != TrailStyle.None) trail = GameFx.Attach(FxKind.Trail, body, trailOffset, TrailColor(style), TrailScale(style));
            }
            if (style == TrailStyle.None) return;
            if (style == TrailStyle.Rainbow) trail.SetTint(TrailColor(style));
            if ((style is TrailStyle.Spark or TrailStyle.Champion or TrailStyle.Star or TrailStyle.Neon or TrailStyle.Ember) && Time.time >= nextSpark
                && player.Body.linearVelocity.sqrMagnitude >= sparkMinimumSpeed * sparkMinimumSpeed) {
                nextSpark = Time.time + sparkInterval;
                GameFx.Play(FxKind.Sparks, body.TransformPoint(trailOffset), TrailColor(style), 0.6f);
            }
        }

        Color TrailColor(TrailStyle style) => style switch {
            TrailStyle.Cloud => cloudTrail,
            TrailStyle.Spark => sparkTrail,
            TrailStyle.Rainbow => Color.HSVToRGB(Mathf.Repeat(Time.time / rainbowSeconds, 1f), 0.65f, 1f),
            TrailStyle.Comet => cometTrail,
            TrailStyle.Champion => championTrail,
            TrailStyle.Bubble => bubbleTrail,
            TrailStyle.Leaf => leafTrail,
            TrailStyle.Ember => emberTrail,
            TrailStyle.Neon => neonTrail,
            TrailStyle.Star => starTrail,
            _ => Color.clear
        };

        float TrailScale(TrailStyle style) => style is TrailStyle.Comet or TrailStyle.Champion ? bigTrailScale : trailScale;

        // ---------------------------------------------------------------- course hooks (called by the controller)
        /// <summary>With the star radar, every star still to collect shines a beam into the sky.</summary>
        public void ShowStars(OB_CourseLayout layout, ulong collected) {
            StopBeams();
            if (layout == null || !Owns(OB_Retention.StarRadarUnlock)) return;
            for (int s = 0; s < layout.StageCount && s < 64; s++) {
                var stage = layout.stages[s];
                if (!stage.hasStar || (collected & (1UL << s)) != 0) continue;
                starBeams.Add(GameFx.Start(FxKind.BeaconBeam, stage.star, starBeamColor, starBeamScale));
            }
        }

        void StopBeams() {
            foreach (var beam in starBeams) beam.Stop();
            starBeams.Clear();
        }

        /// <summary>
        /// With gold flags, a reached checkpoint's flag cloth turns gold (call after the pad's own marker
        /// has shown it reached). Flags start plain on every new course, so only reached ones are touched.
        /// </summary>
        public void DecorateFlag(OB_CheckpointFlag flag, bool reached) {
            if (!reached || flag == null || flag.flag == null || goldFlagMaterial == null || !Owns(OB_Retention.GoldFlagsUnlock)) return;
            if (flag.flag.TryGetComponent(out Renderer cloth)) cloth.sharedMaterial = goldFlagMaterial;
        }

        /// <summary>With finish fireworks, a ring of confetti bursts in the air and a big shockwave.</summary>
        public void Finish(Vector3 position) {
            if (!Owns(OB_Retention.ConfettiFinishUnlock)) return;
            for (int i = 0; i < fireworkBursts; i++) {
                float angle = i * Mathf.PI * 2f / fireworkBursts;
                var at = position + new Vector3(Mathf.Cos(angle) * fireworkSpread, fireworkHeight, Mathf.Sin(angle) * fireworkSpread);
                GameFx.Play(FxKind.Confetti, at, OB_Palette.Blocks[i % OB_Palette.Blocks.Length]);
            }
            GameFx.Play(FxKind.ShockwaveRing, position, OB_Palette.Gold, fireworkRingScale);
        }
    }
}
