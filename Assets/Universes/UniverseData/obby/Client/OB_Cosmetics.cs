using System.Collections.Generic;
using RyanAssets.Characters.Shared;
using RyanAssets.Characters.Client;
using RyanAssets.GameFeel;
using RyanAssets.Retention.Client;
using RyanAssets.Shop;
using RyanAssets.Shop.Client;
using UnityEngine;

namespace Universes.UniverseData.obby.Client {
    /// <summary>
    /// Shows the local player's level unlocks (<see cref="OB_Retention.Unlocks"/>): a trail behind their
    /// robot, the star radar, gold checkpoint flags and the finish fireworks. The level comes from the
    /// retention HUD's snapshot, so it matches what the server announced. Local presentation only.
    /// </summary>
    public sealed class OB_Cosmetics : MonoBehaviour {
        enum TrailStyle { None, Cloud, Spark, Rainbow, Comet, Champion, Bubble, Leaf, Ember, Neon, Star, Frost, Heart, Gold }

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
        public Color frostTrail = new(0.85f, 0.95f, 1f, 0.9f);
        public Color heartTrail = new(1f, 0.4f, 0.6f, 0.9f);
        public Color goldTrail = OB_Palette.Gold;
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
            OB_Shop.FrostTrail => TrailStyle.Frost,
            OB_Shop.HeartTrail => TrailStyle.Heart,
            OB_Shop.GoldTrail => TrailStyle.Gold,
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
            if (ThrowsSparks(style) && Time.time >= nextSpark
                && player.Body.linearVelocity.sqrMagnitude >= sparkMinimumSpeed * sparkMinimumSpeed) {
                nextSpark = Time.time + sparkInterval;
                var (kind, scale) = Accent(style);
                GameFx.Play(kind, body.TransformPoint(trailOffset), TrailColor(style), scale);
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
            TrailStyle.Frost => frostTrail,
            TrailStyle.Heart => heartTrail,
            TrailStyle.Gold => goldTrail,
            _ => Color.clear
        };

        /// <summary>The little burst a running trail throws now and then: flakes and hearts flutter, gold glints, the rest spark.</summary>
        static (FxKind kind, float scale) Accent(TrailStyle style) => style switch {
            TrailStyle.Frost => (FxKind.DustPuff, 0.5f),
            TrailStyle.Heart => (FxKind.Confetti, 0.3f),
            TrailStyle.Gold => (FxKind.CoinBurst, 0.45f),
            _ => (FxKind.Sparks, 0.6f)
        };

        /// <summary>Trails that also throw an accent burst now and then while running (in the trail's colour).</summary>
        static bool ThrowsSparks(TrailStyle style) => style is TrailStyle.Spark or TrailStyle.Champion or TrailStyle.Star
            or TrailStyle.Neon or TrailStyle.Ember or TrailStyle.Frost or TrailStyle.Heart or TrailStyle.Gold;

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

        // ---------------------------------------------------------------- finish shows
        /// <summary>
        /// The finish show the local player wears: a shop show, or the level fireworks
        /// (<see cref="OB_Retention.ConfettiFinishUnlock"/>) when they wear the free one.
        /// </summary>
        public void Finish(Vector3 position) => PlayShow(ShowOf(ShopState.Equipped), position, true);

        /// <summary>Another racer crossed the line: their shop show plays there too (a level show stays private to its owner).</summary>
        public void RemoteFinish(int clientId, Vector3 position) =>
            PlayShow(ShopState.EquippedIn(OB_Shop.Catalog, clientId, OB_Shop.FinishSlot), position, false);

        static string ShowOf(IReadOnlyList<string> equipped) {
            foreach (string id in equipped)
                if (OB_Shop.Catalog.TryGet(id, out ShopItem item) && item.slot == OB_Shop.FinishSlot) return id;
            return OB_Shop.LevelFinish;
        }

        void PlayShow(string show, Vector3 position, bool mine) {
            switch (show) {
                case OB_Shop.FireworksFinish: StartCoroutine(Fireworks(position)); break;
                case OB_Shop.HeartFinish: Hearts(position); break;
                case OB_Shop.CloudFinish: StartCoroutine(CloudBurst(position)); break;
                case OB_Shop.GoldFinish: StartCoroutine(GoldShower(position)); break;
                case OB_Shop.ThunderFinish: StartCoroutine(Thunder(position, mine)); break;
                default:
                    if (mine && Owns(OB_Retention.ConfettiFinishUnlock)) LevelShow(position);
                    break;
            }
        }

        /// <summary>A point on a ring of <paramref name="radius"/> round <paramref name="centre"/>, <paramref name="height"/> up.</summary>
        static Vector3 OnRing(Vector3 centre, int index, int count, float radius, float height, float turn = 0f) {
            float angle = (index + turn) * Mathf.PI * 2f / count;
            return centre + new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
        }

        /// <summary>The level show: a ring of confetti bursts in the air and a big shockwave.</summary>
        void LevelShow(Vector3 position) {
            for (int i = 0; i < fireworkBursts; i++)
                GameFx.Play(FxKind.Confetti, OnRing(position, i, fireworkBursts, fireworkSpread, fireworkHeight), OB_Palette.Blocks[i % OB_Palette.Blocks.Length]);
            GameFx.Play(FxKind.ShockwaveRing, position, OB_Palette.Gold, fireworkRingScale);
        }

        [Header("Shop finish shows")]
        [Tooltip("Colours of the Fireworks show's rockets, in launch order.")]
        public Color[] fireworkColours = { OB_Palette.Hex(0xFF5A5A), OB_Palette.Hex(0xFFD23F), OB_Palette.Hex(0x4FC3FF), OB_Palette.Hex(0x7CFF6B), OB_Palette.Hex(0xFF7BEA) };
        [Min(1)] public int fireworkWaves = 3;
        [Min(0f)] public float fireworkWaveSeconds = 0.45f;
        public Color heartPink = OB_Palette.Hex(0xFF5C93), heartRed = OB_Palette.Hex(0xE8304F);
        public Color cloudWhite = OB_Palette.Hex(0xEAF6FF), cloudBlue = OB_Palette.Hex(0x9FD8FF);
        public Color thunderBlue = OB_Palette.Hex(0x6FB7FF), thunderCore = OB_Palette.Hex(0xF2FAFF);

        // The kit's particles are multiplied by their tint: paper confetti keeps its own colours, coins stay gold, sparks
        // stay warm, while puffs, rings and beams take the tint as it is. Each show picks the kinds that carry its colours.

        /// <summary>Fireworks: waves of rockets bursting high over the line, sparks inside a puff of coloured paper.</summary>
        System.Collections.IEnumerator Fireworks(Vector3 position) {
            int colour = 0;
            for (int wave = 0; wave < fireworkWaves; wave++) {
                int rockets = 3 + wave;
                for (int i = 0; i < rockets; i++) {
                    Color c = fireworkColours[colour++ % fireworkColours.Length];
                    Vector3 at = OnRing(position, i, rockets, fireworkSpread * (0.6f + 0.25f * wave), fireworkHeight * (1.6f + 0.5f * wave), wave * 0.5f);
                    GameFx.Play(FxKind.DustPuff, at, c, 2.4f);
                    GameFx.Play(FxKind.Sparks, at, Color.white, 2.6f);
                    GameFx.Play(FxKind.Confetti, at, Color.white, 0.9f);
                }
                yield return new WaitForSeconds(fireworkWaveSeconds);
            }
        }

        /// <summary>Heart Burst: a fountain of pink paper and pink puffs, and a soft pink ring.</summary>
        void Hearts(Vector3 position) {
            for (int i = 0; i < 8; i++) {
                Vector3 at = OnRing(position, i, 8, fireworkSpread * 0.6f, fireworkHeight);
                GameFx.Play(FxKind.Confetti, at, heartPink, 1.1f);
                GameFx.Play(FxKind.DustPuff, at, i % 2 == 0 ? heartPink : heartRed, 1.8f);
            }
            GameFx.Play(FxKind.ShockwaveRing, position, heartPink, fireworkRingScale * 0.8f);
        }

        /// <summary>Cloud Burst: three rings of cloud puffs billowing round the line, and two pale rings.</summary>
        System.Collections.IEnumerator CloudBurst(Vector3 position) {
            GameFx.Play(FxKind.ShockwaveRing, position, cloudBlue, fireworkRingScale);
            for (int ring = 0; ring < 3; ring++) {
                for (int i = 0; i < 8; i++)
                    GameFx.Play(FxKind.DustPuff, OnRing(position, i, 8, fireworkSpread * (0.5f + 0.3f * ring), fireworkHeight * (1.6f - 0.4f * ring), ring * 0.33f),
                        i % 3 == 0 ? cloudBlue : cloudWhite, 2.2f);
                yield return new WaitForSeconds(0.35f);
            }
            GameFx.Play(FxKind.ShockwaveRing, position, cloudWhite, fireworkRingScale * 1.3f);
        }

        /// <summary>Gold Shower: coins bursting from above in a widening spiral, then a gold shockwave.</summary>
        System.Collections.IEnumerator GoldShower(Vector3 position) {
            const int Bursts = 16;
            for (int i = 0; i < Bursts; i++) {
                GameFx.Play(FxKind.CoinBurst, OnRing(position, i, 6, fireworkSpread * (0.3f + 0.05f * i), fireworkHeight * (1.6f - 0.04f * i)), Color.white, 2f);
                if (i % 4 == 3) yield return new WaitForSeconds(0.15f);
            }
            GameFx.Play(FxKind.DustPuff, position + Vector3.up * 0.5f, OB_Palette.Gold, 3f);
            GameFx.Play(FxKind.ShockwaveRing, position, OB_Palette.Gold, fireworkRingScale);
        }

        [Tooltip("Seconds the Thunderclap's bolt of light stands over the line.")]
        [Min(0.05f)] public float thunderBoltSeconds = 0.35f;
        [Tooltip("Scale of the Thunderclap's bolt (the kit's beacon beam).")]
        [Min(0.1f)] public float thunderBoltScale = 4f;

        /// <summary>Thunderclap: a bolt of light onto the line, a flash, sparks, two blue shockwaves (and a shake for the winner).</summary>
        System.Collections.IEnumerator Thunder(Vector3 position, bool mine) {
            FxHandle bolt = GameFx.Start(FxKind.BeaconBeam, position, thunderCore, thunderBoltScale);
            GameFx.Play(FxKind.DustPuff, position + Vector3.up, thunderBlue, 3.2f);
            for (int i = 0; i < 3; i++) GameFx.Play(FxKind.Sparks, position + Vector3.up * (1f + i * fireworkHeight * 0.6f), Color.white, 3f);
            GameFx.Play(FxKind.ShockwaveRing, position, thunderBlue, fireworkRingScale);
            if (mine) CameraShake.Explosion(position, 30f, 0.5f);
            yield return new WaitForSeconds(thunderBoltSeconds);
            bolt.Stop();
            GameFx.Play(FxKind.ShockwaveRing, position, thunderCore, fireworkRingScale * 1.4f);
            GameFx.Play(FxKind.DustPuff, position, thunderCore, 2.4f);
        }
    }
}
