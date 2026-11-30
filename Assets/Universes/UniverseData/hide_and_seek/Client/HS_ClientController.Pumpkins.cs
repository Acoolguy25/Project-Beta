using System.Collections.Generic;
using FishNet.Transporting;
using RyanAssets.Characters.Client;
using RyanAssets.GameFeel;
using UnityEngine;

namespace Universes.UniverseData.hide_and_seek.Client {
    /// <summary>
    /// HUD controller, the pumpkin hunt (<see cref="HS_Pumpkins"/>): a glowing jack-o'-lantern
    /// (<see cref="HS_PumpkinView"/>) for every pumpkin out, the toast when the first ones light up, and every
    /// client's side of a take: the grabber's chime and bag count, the crunch everyone hears where it happened,
    /// and for the seekers a ring and a "!" over the spot. The live pumpkins also ride on the round state, so a
    /// late joiner (or a missed message) sees the same ones as everybody else.
    /// The Gold Rush's gold pumpkin is a bigger, gold view that chimes every few seconds so players can hunt it by
    /// ear, and the event chip plays hot and cold with it (<see cref="GoldWarmth"/>).
    /// </summary>
    public sealed partial class HS_ClientController {
        [Header("Pumpkin hunt")]
        public Sprite pumpkinIcon;
        [Tooltip("The grabber hears this in 2D; everyone else hears it in 3D where it happened (give it a long Max Distance: the risk is that seekers hear it).")]
        public SfxSound pumpkinCollectSound = new();
        [Tooltip("A seeker snuffs a pumpkin out (3D).")]
        public SfxSound pumpkinSnuffSound = new();
        [Tooltip("A pumpkin lights up (3D, quiet: it carries a room or so).")]
        public SfxSound pumpkinAppearSound = new();
        public Color pumpkinColor = new(1f, 0.55f, 0.12f, 1f);
        [Tooltip("Height of the take burst above the pumpkin's feet point (world units).")]
        public float pumpkinBurstHeight = 1.4f;
        [Min(0.1f)] public float pumpkinBurstScale = 1f;
        [Tooltip("What the seekers see where a hider grabbed one: a ring on the floor and a '!' above it, like a taunt.")]
        [Min(0.1f)] public float pumpkinRingScale = 2f;
        [Min(0.1f)] public float pumpkinMarkSeconds = 2.5f;

        [Header("Gold Rush")]
        public Color goldenColor = new(1f, 0.82f, 0.25f, 1f);
        [Tooltip("The gold pumpkin's chime, played in 3D at it every Golden Chime Seconds (give it a long Max Distance: it is how players find it).")]
        public SfxSound goldenChime = new();
        [Min(0.5f)] public float goldenChimeSeconds = 3f;
        [Tooltip("The grabber's (or snuffer's) own sound.")]
        public SfxSound goldenGrabSound = new();
        [Tooltip("Hot and cold on the event chip: within Hot Range (world units) it says HOT, within Warm Range WARM, else COLD.")]
        [Min(0f)] public float goldenHotRange = 25f;
        [Min(0f)] public float goldenWarmRange = 60f;
        [Tooltip("COLD on the chip, and the Freeze event's colour.")]
        public Color coldColor = new(0.55f, 0.8f, 1f, 1f);
        [Tooltip("The gold take's burst, relative to an ordinary pumpkin's, as others see it; the taker stands in it, so theirs is smaller.")]
        [Min(0.1f)] public float goldenBurstScale = 1.8f;
        [Min(0.1f)] public float goldenTakerBurstScale = 0.7f;
        [Tooltip("The taker's screen flash (alpha is its strength), shake and the big word over the view.")]
        public Color goldenTakerFlash = new(1f, 0.82f, 0.25f, 0.35f);
        [Range(0f, 1f)] public float goldenTakerShake = 0.22f;
        [Min(0.05f)] public float goldenTakerShakeSeconds = 0.3f;
        [Tooltip("The big word the taker sees: their grab as a hider, their snuff as a seeker.")]
        public string goldenGrabWord = "GOLD";
        public string goldenSnuffWord = "SNUFFED";
        [Min(0.1f)] public float goldenGrabWordSeconds = 1.4f;
        [Tooltip("The seekers' ring and '!' where another player grabbed the gold, relative to an ordinary pumpkin's.")]
        [Min(0.1f)] public float goldenMarkScale = 1.5f;

        readonly Dictionary<int, HS_PumpkinView> pumpkinViews = new();
        readonly List<int> pumpkinScratch = new();
        bool pumpkinsAnnounced;

        void OnPumpkin(HS_PumpkinBroadcast message, Channel channel) {
            if (message.take == HS_PumpkinTake.None) {
                if (ShowPumpkin(message.id, message.position, message.golden)) {
                    GameSfx.PlayAt(message.golden ? goldenChime : pumpkinAppearSound, message.position);
                    if (!message.golden) AnnouncePumpkins();
                }
                return;
            }
            RemovePumpkin(message.id);
            // The server puts every pumpkin out at the end of a round with no taker: no fanfare for that.
            if (message.clientId < 0) return;
            if (message.golden) {
                OnGoldenTaken(message);
                return;
            }
            Vector3 burst = message.position + Vector3.up * pumpkinBurstHeight;
            bool mine = message.clientId == MyId;
            if (message.take == HS_PumpkinTake.Snuffed) {
                GameSfx.PlayAt(pumpkinSnuffSound, message.position);
                GameFx.Play(FxKind.Smoke, burst, pumpkinColor, pumpkinBurstScale);
                return;
            }
            GameFx.Play(FxKind.CoinBurst, burst, pumpkinColor, pumpkinBurstScale);
            if (mine) {
                GameSfx.Play(pumpkinCollectSound);
                CameraShake.Kick(0.12f, 0.2f);
                return;
            }
            GameSfx.PlayAt(pumpkinCollectSound, message.position);
            // A grab gives the hider away: the seekers see where, as they would a taunt.
            if (!Seeks(MyRole)) return;
            GameFx.Play(FxKind.ShockwaveRing, message.position, pumpkinColor, pumpkinRingScale);
            FloatingText.Callout(message.position + Vector3.up * tauntMarkHeight, "!", pumpkinColor, 1f, pumpkinMarkSeconds);
        }

        /// <summary>
        /// Someone took the gold pumpkin: a big gold burst where it stood. The taker gets a flash and their own sound;
        /// everyone else hears it there and is told it is gone, and the seekers see where a hider grabbed it.
        /// </summary>
        void OnGoldenTaken(HS_PumpkinBroadcast message) {
            Vector3 burst = message.position + Vector3.up * pumpkinBurstHeight;
            bool grabbed = message.take == HS_PumpkinTake.Collected;
            bool mine = message.clientId == MyId;
            GameFx.Play(grabbed ? FxKind.CoinBurst : FxKind.Smoke, burst, goldenColor, pumpkinBurstScale * (mine ? goldenTakerBurstScale : goldenBurstScale));
            if (mine) {
                // The round's biggest single payout: a word across the view as well as the points popup.
                GameSfx.Play(grabbed ? goldenGrabSound : pumpkinSnuffSound);
                ScreenFx.Flash(goldenTakerFlash, flashSeconds);
                CameraShake.Kick(goldenTakerShake, goldenTakerShakeSeconds);
                ScreenFx.ShowText(grabbed ? goldenGrabWord : goldenSnuffWord, goldenColor, goldenGrabWordSeconds);
                return;
            }
            GameSfx.PlayAt(grabbed ? pumpkinCollectSound : pumpkinSnuffSound, message.position);
            Toast(grabbed ? "Gold pumpkin taken" : "Gold pumpkin snuffed", goldenIcon, null, ToastMedium, iconColor: goldenColor);
            if (!grabbed || !Seeks(MyRole)) return;
            GameFx.Play(FxKind.ShockwaveRing, message.position, goldenColor, pumpkinRingScale * goldenMarkScale);
            FloatingText.Callout(message.position + Vector3.up * tauntMarkHeight, "!", goldenColor, goldenMarkScale, pumpkinMarkSeconds);
        }

        /// <summary>Hot and cold for the gold pumpkin, from where the local player stands (None when there is none to find).</summary>
        HS_Warmth GoldWarmth() {
            var me = LocalPlayer.Character;
            if (me == null) return HS_Warmth.None;
            foreach (HS_PumpkinView view in pumpkinViews.Values)
                if (view != null && view.Golden && !view.Ending)
                    return HS_Pumpkins.WarmthAt(Vector3.Distance(me.transform.position, view.transform.position), goldenHotRange, goldenWarmRange);
            return HS_Warmth.None;
        }

        /// <summary>
        /// The first pumpkins of a round: one toast saying what they are for your side. It waits out a running map
        /// event, whose chip is already telling you what to do: one instruction at a time.
        /// </summary>
        void AnnouncePumpkins() {
            if (pumpkinsAnnounced || !hasState || state.phase != HS_Phase.Seeking || activeEvent != HS_RoundEvent.None) return;
            pumpkinsAnnounced = true;
            HS_Role me = MyRole;
            if (me == HS_Role.None) return;
            Toast(me == HS_Role.Hider
                    ? "Grab the lit pumpkins"
                    : "Snuff the lit pumpkins",
                pumpkinIcon, null, ToastLong);
        }

        /// <summary>Adds a view for pumpkin <paramref name="id"/>; false when it is already shown (or there is no prefab).</summary>
        bool ShowPumpkin(int id, Vector3 position, bool golden) {
            if (pumpkinViews.ContainsKey(id) || map == null || map.pumpkinPrefab == null) return false;
            var view = Instantiate(map.pumpkinPrefab, position, Quaternion.identity, map.transform).GetComponent<HS_PumpkinView>();
            if (view == null) {
                Debug.LogError("[HideAndSeek] The map's pumpkin prefab has no HS_PumpkinView; rebuild the client assets.");
                return false;
            }
            view.Place(id, position);
            if (golden) view.MakeGolden(goldenColor, goldenChime, goldenChimeSeconds);
            pumpkinViews[id] = view;
            return true;
        }

        void RemovePumpkin(int id) {
            if (!pumpkinViews.Remove(id, out HS_PumpkinView view)) return;
            if (view != null) view.End();
        }

        /// <summary>Matches the views to the round state's live pumpkins.</summary>
        void SyncPumpkins(HS_Pumpkin[] live) {
            pumpkinScratch.Clear();
            foreach (int id in pumpkinViews.Keys) {
                bool found = false;
                if (live != null) foreach (HS_Pumpkin p in live) if (p.id == id) { found = true; break; }
                if (!found) pumpkinScratch.Add(id);
            }
            foreach (int id in pumpkinScratch) RemovePumpkin(id);
            if (live == null) return;
            foreach (HS_Pumpkin p in live) ShowPumpkin(p.id, p.position, p.golden);
        }

        void ClearPumpkins() {
            foreach (HS_PumpkinView view in pumpkinViews.Values) if (view != null) Destroy(view.gameObject);
            pumpkinViews.Clear();
            pumpkinsAnnounced = false;
        }
    }
}
