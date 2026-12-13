using UnityEngine;
#if !UNITY_SERVER
using System;
using System.Collections;
using System.Collections.Generic;
using RyanAssets.GameFeel;
#endif

namespace Universes.UniverseData.dot_invaders.Client {
    /// <summary>
    /// Sounds and effects for what happens on the board: the order blip (lower for bigger waves),
    /// capture ring bursts, lost-base and clash sounds, clash sparks, a punch on the base a troop
    /// lands on, elimination shockwaves, confetti on a win and a dimmed DEFEAT on a loss. Client-side reactions
    /// to consecutive server snapshots (<see cref="DI_SnapshotEvents"/>); nothing here changes the
    /// game. Sounds are game-specific clips wired by DI_Authoring, plus the kit's Win/Lose cues.
    /// </summary>
    public sealed class DI_BoardFx : MonoBehaviour {
#if !UNITY_SERVER
        [Header("Sounds")]
        [Tooltip("Played when you order troops out; pitched by the size of the wave.")]
        [SerializeField] SfxSound sendSound = new();
        [Tooltip("Your team took a base.")]
        [SerializeField] SfxSound captureSound = new();
        [Tooltip("Your team lost a base.")]
        [SerializeField] SfxSound baseLostSound = new();
        [Tooltip("Troops destroyed each other on a road.")]
        [SerializeField] SfxSound clashSound = new();
        [Tooltip("A team was wiped off the board.")]
        [SerializeField] SfxSound eliminationSound = new();

        [Header("Order blip")]
        [Tooltip("Pitch for a one-troop order.")]
        [SerializeField, Range(0.25f, 3f)] float smallWavePitch = 1.4f;
        [Tooltip("Pitch for an order of Large Wave troops or more.")]
        [SerializeField, Range(0.25f, 3f)] float largeWavePitch = 0.7f;
        [SerializeField, Min(2)] int largeWave = 120;

        [Header("Volumes")]
        [Tooltip("Captures between other teams, so the board sounds alive without drowning your own.")]
        [SerializeField, Range(0f, 1f)] float otherCaptureVolume = 0.25f;
        [Tooltip("A clash your own troops took part in.")]
        [SerializeField, Range(0f, 1f)] float clashVolume = 0.45f;
        [Tooltip("A clash between other teams: a brawl across the board stays in the background.")]
        [SerializeField, Range(0f, 1f)] float otherClashVolume = 0.12f;
        [Tooltip("Board units from a clash within which one of your troops counts as taking part.")]
        [SerializeField, Min(0f)] float clashInvolvementRadius = 3f;
        [SerializeField, Range(0f, 1f)] float otherEliminationVolume = 0.6f;

        // Effect scales are in board units and sized for the board camera, which frames about 180 units top to bottom.
        [Header("Captures")]
        [SerializeField, Min(0f)] float captureRingScale = 5f;
        [Tooltip("How far the capture ring is lightened toward white, so a capture reads as a crisp flash, not a dull band.")]
        [SerializeField, Range(0f, 1f)] float captureRingWhiten = 0.55f;
        [SerializeField, Min(0f)] float capturePunch = 0.25f;
        [SerializeField, Min(0.01f)] float capturePunchSeconds = 0.35f;
        [Tooltip("Camera kick when your base falls.")]
        [SerializeField, Range(0f, 1f)] float baseLostShake = 0.15f;
        [SerializeField, Min(0.01f)] float baseLostShakeSeconds = 0.2f;

        [Header("Clashes")]
        [SerializeField, Min(0f)] float clashSparkScale = 6f;
        [Tooltip("A small flat ring under the sparks: sparks fly toward the top-down camera and read as a dot on their own.")]
        [SerializeField, Min(0f)] float clashRingScale = 3f;
        [SerializeField] Color clashSparkColor = new(1f, 0.92f, 0.7f);
        [SerializeField, Min(0)] int maxClashSparksPerSnapshot = 12;
        [Tooltip("Seconds during which a new clash ring is skipped if one already went off within Clash Ring Scale of it, so a brawl on one road does not stack rings.")]
        [SerializeField, Min(0f)] float clashRingCooldown = 0.3f;

        [Header("Arrivals")]
        [Tooltip("A troop that vanishes within this many board units of a base landed on it.")]
        [SerializeField, Min(0f)] float arrivalRadius = 5f;
        [Tooltip("A vanished troop this close to a clash or a turret hit died there; it did not land.")]
        [SerializeField, Min(0f)] float combatLossRadius = 2.5f;
        [Tooltip("Extra scale a base swells by when troops land on it.")]
        [SerializeField, Min(0f)] float arrivalPunch = 0.3f;
        [SerializeField, Min(0.01f)] float arrivalPunchSeconds = 0.25f;
        [Tooltip("Seconds before the same base punches again, so a steady stream reads as beats, not jitter.")]
        [SerializeField, Min(0f)] float arrivalPunchCooldown = 0.3f;

        [Header("Eliminations")]
        [SerializeField, Min(0f)] float eliminationRingScale = 13f;
        [Tooltip("Brightness of the outer ring: below 1 so a saturated team colour stays a ring instead of blooming into a haze.")]
        [SerializeField, Range(0f, 1f)] float eliminationRingGlow = 0.5f;
        [Tooltip("A thinner second ring inside the first, in the eliminated team's colour.")]
        [SerializeField, Min(0f)] float eliminationInnerRingScale = 7f;
        [Tooltip("How far the inner ring is lightened toward white, so the two rings read apart.")]
        [SerializeField, Range(0f, 1f)] float eliminationInnerWhiten = 0.5f;
        [SerializeField, Min(0f)] float eliminationSparkScale = 6f;
        [SerializeField, Min(0f)] float eliminationShakeRadius = 120f;
        [SerializeField, Range(0f, 1f)] float eliminationShake = 0.35f;
        [SerializeField] Color localEliminationFlash = new(1f, 0.2f, 0.25f, 0.35f);
        [SerializeField, Min(0.01f)] float localEliminationFlashSeconds = 0.5f;
        [SerializeField] string localEliminationText = "ELIMINATED";
        [Tooltip("Caption size as a share of the countdown font: small enough to leave the board readable.")]
        [SerializeField, Range(0.1f, 1f)] float localEliminationTextSize = 0.33f;
        [Tooltip("How far the caption is lightened from the team colour toward white, so it reads over the red flash.")]
        [SerializeField, Range(0f, 1f)] float localEliminationTextWhiten = 0.65f;
        [Tooltip("How long the ELIMINATED caption stays on screen.")]
        [SerializeField, Min(0.1f)] float localEliminationTextSeconds = 2.2f;

        [Header("Match end")]
        [SerializeField, Min(0f)] float confettiScale = 8f;
        [SerializeField, Min(0)] int maxConfettiBursts = 8;
        [Tooltip("Viewport area the match-over panel covers; confetti bursts go off outside it.")]
        [SerializeField] Rect confettiKeepOut = new(0.3f, 0.3f, 0.4f, 0.45f);
        [Tooltip("Viewport area bursts may start in: clear of the HUD strip at the top and the chat on the left, since bursts rise.")]
        [SerializeField] Rect confettiArea = new(0.25f, 0.05f, 0.55f, 0.62f);
        [SerializeField] Color victoryFlash = new(1f, 1f, 1f, 0.25f);
        [SerializeField, Min(0.01f)] float victoryFlashSeconds = 0.4f;
        [SerializeField] Color defeatFlash = new(0.05f, 0.02f, 0.08f, 0.45f);
        [Tooltip("A loss gets a dark flash and the lose cue only; the match-over panel is the caption.")]
        [SerializeField, Min(0.01f)] float defeatFlashSeconds = 0.8f;

        [Header("Overdrive")]
        [Tooltip("A ring on each base of a team that fires Overdrive.")]
        [SerializeField, Min(0f)] float overdriveRingScale = 7f;
        [SerializeField, Range(0f, 1f)] float overdriveRingWhiten = 0.35f;
        [SerializeField, Min(0)] int maxOverdriveRings = 12;
        [SerializeField, Range(0f, 1f)] float otherOverdriveVolume = 0.35f;
        [SerializeField] Color overdriveFlash = new(1f, 0.75f, 0.2f, 0.18f);
        [SerializeField, Min(0.01f)] float overdriveFlashSeconds = 0.35f;
        [SerializeField] string overdriveText = "OVERDRIVE!";
        [SerializeField, Range(0.1f, 1f)] float overdriveTextSize = 0.2f;
        [SerializeField, Min(0.1f)] float overdriveTextSeconds = 1.4f;
        [SerializeField] Color overdriveTextColor = new(1f, 0.82f, 0.3f);
        [Header("Rally Cry, Bulwark and Blitz")]
        [SerializeField] string rallyText = "RALLY!";
        [SerializeField] Color rallyColor = new(0.55f, 0.9f, 1f);
        [SerializeField] Color rallyFlash = new(0.5f, 0.85f, 1f, 0.16f);
        [SerializeField] string bulwarkText = "BULWARK!";
        [SerializeField] Color bulwarkColor = new(0.6f, 0.75f, 1f);
        [SerializeField] Color bulwarkFlash = new(0.55f, 0.7f, 1f, 0.16f);
        [SerializeField] string blitzText = "BLITZ!";
        [SerializeField] Color blitzColor = new(0.45f, 0.95f, 1f);
        [SerializeField] Color blitzFlash = new(0.45f, 0.9f, 1f, 0.14f);

        [Header("Capture flairs (shop)")]
        [Tooltip("Size of a flair's burst next to the plain capture ring (captureRingScale).")]
        [SerializeField, Min(0f)] float flairScale = 4f;
        [Tooltip("Nova: the two rings that follow the capture ring, each this share of the one before, so they ripple " +
                 "inside it instead of sweeping over the neighbouring bases.")]
        [SerializeField, Range(0.1f, 1f)] float novaRingShare = 0.62f;
        [SerializeField, Min(0f)] float novaRingDelay = 0.09f;
        [Tooltip("Thunder: the wide outer ring, as a multiple of the capture ring.")]
        [SerializeField, Min(1f)] float thunderRingFactor = 1.3f;

        [Header("Bounties")]
        [SerializeField] Color bountyColor = new(1f, 0.79f, 0.29f);
        [Tooltip("The gold ring that goes off on the base when a bounty is posted.")]
        [SerializeField, Min(0f)] float bountyPostedRingScale = 9f;
        [SerializeField, Range(0f, 1f)] float bountyPostedVolume = 0.7f;
        [SerializeField, Min(0f)] float bountyClaimBurstScale = 6f;
        [SerializeField, Min(0f)] float bountyClaimRingScale = 11f;
        [Tooltip("Size of the floating +troops number over a claimed bounty.")]
        [SerializeField, Min(0.1f)] float bountyTextSize = 1.6f;
        [Tooltip("Board units the floating +troops number starts above the base (toward the top of the screen), so it never sits on the count.")]
        [SerializeField, Min(0f)] float bountyTextLift = 8f;
        [Tooltip("{0} the bonus troops.")]
        [SerializeField] string bountyClaimedFormat = "+{0}";
        [SerializeField, Range(0f, 1f)] float otherBountyVolume = 0.35f;

        [Header("Warp gates")]
        [Tooltip("The ring a gate gives off as troops step in, in the portal colour (DI_WarpStyle).")]
        [SerializeField, Min(0f)] float warpRingScale = 4.5f;
        [Tooltip("The far gate's ring is this much larger, so the exit reads at board zoom.")]
        [SerializeField, Min(1f)] float warpExitRingFactor = 1.5f;
        [SerializeField, Range(0f, 1f)] float warpRingWhiten = 0.3f;
        [SerializeField, Min(0f)] float warpPunch = 0.18f;
        [SerializeField, Min(0.01f)] float warpPunchSeconds = 0.2f;
        [Tooltip("Seconds before the same gate flashes again, so a stream through a warp reads as a beat, not a strobe.")]
        [SerializeField, Min(0f)] float warpFlashCooldown = 0.25f;
        [SerializeField, Range(0f, 1f)] float warpVolume = 0.3f;
        [SerializeField, Range(0f, 1f)] float otherWarpVolume = 0.1f;
        [SerializeField, Range(0.25f, 3f)] float warpPitch = 1.35f;
        [SerializeField, Min(0f)] float warpIntroRingScale = 9f;
        [Tooltip("When a board with warps starts, small portal rings run from both gates of each warp and meet in the " +
                 "middle, so a new player sees which portals are joined without any text over the board.")]
        [SerializeField, Min(1)] int warpIntroPulses = 12;
        [SerializeField, Min(0.05f)] float warpIntroSeconds = 0.9f;
        [SerializeField, Min(0f)] float warpIntroPulseScale = 3f;
        [Tooltip("A player whose first snapshot comes this many seconds or less into a board still gets the warp intro.")]
        [SerializeField, Min(0f)] float warpIntroJoinSeconds = 5f;

        [Header("Placement")]
        [Tooltip("Height above the board effects play at, so they sit over roads and bases.")]
        [SerializeField, Min(0f)] float effectHeight = 0.6f;

        readonly List<DI_Capture> captures = new();
        readonly List<int> eliminated = new();
        readonly List<int> vanished = new();
        readonly HashSet<int> scratch = new();
        float[] nextPunchTime = Array.Empty<float>();
        float[] nextWarpFlashTime = Array.Empty<float>();
        // Troops inside a warp right now, by dot id, and the gate each one stepped into.
        readonly Dictionary<int, (int gate, bool yours)> warpEntries = new();
        readonly List<Coroutine> warpIntroPulseRuns = new();
        readonly List<int> warpExits = new();
        // Recent clash rings (position, unscaled time) in a small ring buffer; see clashRingCooldown.
        const int RecentClashRings = 16;
        readonly Vector2[] recentClashPositions = new Vector2[RecentClashRings];
        readonly float[] recentClashTimes = new float[RecentClashRings];
        int nextClashSlot;

        /// <summary>The order blip for a wave of <paramref name="troops"/>: bigger waves sound lower.</summary>
        public void PlayOrder(int troops) {
            if (troops <= 0)
                return;
            float size = Mathf.Clamp01(Mathf.Log(troops) / Mathf.Log(largeWave));
            GameSfx.Play(sendSound, 1f, Mathf.Lerp(smallWavePitch, largeWavePitch, size));
        }

        /// <summary>Reacts to everything that changed from <paramref name="previous"/> to <paramref name="next"/>.</summary>
        public void Present(in DI_StateBroadcast previous, in DI_StateBroadcast next,
            IReadOnlyList<DI_BaseView> views, Func<int, Color> teamColor) {
            if (DI_SnapshotEvents.SameBoard(previous, next)) {
                PresentClashes(next);
                PresentArrivals(previous, next, views);
                PresentCaptures(previous, next, views, teamColor);
                PresentEliminations(previous, next, teamColor);
                PresentAbility(previous.overdriveTeams, next.overdriveTeams, DI_AbilityKind.Overdrive, next, teamColor);
                PresentAbility(previous.rallyTeams, next.rallyTeams, DI_AbilityKind.RallyCry, next, teamColor);
                PresentAbility(previous.bulwarkTeams, next.bulwarkTeams, DI_AbilityKind.Bulwark, next, teamColor);
                PresentAbility(previous.blitzTeams, next.blitzTeams, DI_AbilityKind.Blitz, next, teamColor);
                PresentBounty(previous, next, views);
                PresentWarps(next, views);
            } else {
                warpEntries.Clear();
                if (BoardJustStarted(previous, next))
                    IntroduceWarps(next);
            }
            if (previous.basePositions != null && !previous.matchEnded && next.matchEnded)
                PresentMatchEnd(next);
        }

        void PresentClashes(in DI_StateBroadcast next) {
            if (next.clashPositions == null || next.clashPositions.Length == 0)
                return;
            int sparks = Mathf.Min(maxClashSparksPerSnapshot, next.clashPositions.Length);
            bool involved = false;
            for (int i = 0; i < sparks; i++) {
                Vector2 point = next.clashPositions[i];
                Vector3 position = World(point);
                GameFx.Play(FxKind.Sparks, position, Vector3.up, clashSparkColor, clashSparkScale);
                if (TryClaimClashRing(point))
                    GameFx.Play(FxKind.ShockwaveRing, position, clashSparkColor, clashRingScale);
                involved |= HasTeamDotNear(next, next.yourTeamId, point, clashInvolvementRadius);
            }
            // The sound's own minimum interval (DI_Authoring) keeps a brawl from machine-gunning.
            GameSfx.Play(clashSound, involved ? clashVolume : otherClashVolume);
        }

        /// <summary>False when a ring already went off near <paramref name="point"/> within the cooldown.</summary>
        bool TryClaimClashRing(Vector2 point) {
            float now = Time.unscaledTime, squared = clashRingScale * clashRingScale;
            for (int i = 0; i < RecentClashRings; i++)
                if (now - recentClashTimes[i] < clashRingCooldown && (recentClashPositions[i] - point).sqrMagnitude <= squared)
                    return false;
            recentClashPositions[nextClashSlot] = point;
            recentClashTimes[nextClashSlot] = now;
            nextClashSlot = (nextClashSlot + 1) % RecentClashRings;
            return true;
        }

        static bool HasTeamDotNear(in DI_StateBroadcast state, int team, Vector2 point, float radius) {
            if (team < 0 || state.dotTeams == null || state.dotPositions == null)
                return false;
            float squared = radius * radius;
            int count = Mathf.Min(state.dotTeams.Length, state.dotPositions.Length);
            for (int i = 0; i < count; i++)
                if (state.dotTeams[i] == team && (state.dotPositions[i] - point).sqrMagnitude <= squared)
                    return true;
            return false;
        }

        void PresentArrivals(in DI_StateBroadcast previous, in DI_StateBroadcast next, IReadOnlyList<DI_BaseView> views) {
            DI_SnapshotEvents.FindVanishedDots(previous, next, scratch, vanished);
            if (nextPunchTime.Length < views.Count)
                Array.Resize(ref nextPunchTime, views.Count);
            float now = Time.unscaledTime;
            foreach (int index in vanished) {
                if (previous.dotPositions == null || index >= previous.dotPositions.Length)
                    continue;
                Vector2 last = previous.dotPositions[index];
                if (DiedInCombat(previous, next, last))
                    continue;
                int baseId = DI_SnapshotEvents.NearestBase(next, last, arrivalRadius);
                if (baseId < 0 || baseId >= views.Count || now < nextPunchTime[baseId])
                    continue;
                nextPunchTime[baseId] = now + arrivalPunchCooldown;
                views[baseId].PlayPunch(arrivalPunch, arrivalPunchSeconds);
            }
        }

        /// <summary>A troop last seen next to a clash or a fresh turret hit was destroyed there, not landed.</summary>
        bool DiedInCombat(in DI_StateBroadcast previous, in DI_StateBroadcast next, Vector2 position) {
            float squared = combatLossRadius * combatLossRadius;
            if (next.clashPositions != null)
                foreach (Vector2 clash in next.clashPositions)
                    if ((clash - position).sqrMagnitude <= squared)
                        return true;
            if (next.turretShotSequences == null || next.turretShotPositions == null || previous.turretShotSequences == null)
                return false;
            int turrets = Mathf.Min(next.turretShotSequences.Length,
                Mathf.Min(next.turretShotPositions.Length, previous.turretShotSequences.Length));
            for (int i = 0; i < turrets; i++)
                if (next.turretShotSequences[i] != previous.turretShotSequences[i] &&
                    (next.turretShotPositions[i] - position).sqrMagnitude <= squared)
                    return true;
            return false;
        }

        void PresentCaptures(in DI_StateBroadcast previous, in DI_StateBroadcast next,
            IReadOnlyList<DI_BaseView> views, Func<int, Color> teamColor) {
            DI_SnapshotEvents.FindCaptures(previous, next, captures);
            int you = next.yourTeamId;
            foreach (DI_Capture capture in captures) {
                Vector3 position = World(next.basePositions[capture.baseId]);
                Color ring = Color.Lerp(teamColor(capture.teamId), Color.white, captureRingWhiten);
                GameFx.Play(FxKind.ShockwaveRing, position, ring, captureRingScale);
                PlayFlair(DI_Skins.OfTeam(next.skinTeams, next.skinFlairs, capture.teamId, DI_SkinSlot.Flair), position, ring);
                if (capture.baseId < views.Count)
                    views[capture.baseId].PlayPunch(capturePunch, capturePunchSeconds);
                if (you >= 0 && capture.teamId == you) {
                    GameSfx.Play(captureSound);
                } else if (you >= 0 && capture.previousTeamId == you) {
                    GameSfx.Play(baseLostSound);
                    CameraShake.Kick(baseLostShake, baseLostShakeSeconds);
                } else {
                    GameSfx.Play(captureSound, otherCaptureVolume);
                }
            }
        }

        /// <summary>The capture flair the capturing team bought, on top of the plain ring (nothing for the default look).</summary>
        void PlayFlair(DI_SkinDefinition flair, Vector3 position, Color ring) {
            if (flair == null)
                return;
            switch (flair.Flair) {
                case DI_FlairStyle.Fireworks:
                    GameFx.Play(FxKind.Confetti, position, flairScale);
                    break;
                case DI_FlairStyle.Thunder:
                    GameFx.Play(FxKind.Sparks, position, Vector3.up, ring, flairScale);
                    GameFx.Play(FxKind.ShockwaveRing, position, ring, captureRingScale * thunderRingFactor);
                    break;
                case DI_FlairStyle.GoldRush:
                    GameFx.Play(FxKind.CoinBurst, position, flairScale);
                    break;
                case DI_FlairStyle.Inferno:
                    GameFx.Play(FxKind.ExplosionSmall, position, flairScale);
                    break;
                case DI_FlairStyle.Nova:
                    StartCoroutine(NovaRings(position, ring));
                    break;
            }
        }

        IEnumerator NovaRings(Vector3 position, Color ring) {
            float scale = captureRingScale;
            for (int i = 0; i < 2; i++) {
                yield return new WaitForSecondsRealtime(novaRingDelay);
                scale *= novaRingShare;
                GameFx.Play(FxKind.ShockwaveRing, position, ring, scale);
            }
        }

        void PresentEliminations(in DI_StateBroadcast previous, in DI_StateBroadcast next, Func<int, Color> teamColor) {
            DI_SnapshotEvents.FindEliminatedTeams(previous, next, scratch, eliminated);
            foreach (int team in eliminated) {
                Color color = teamColor(team);
                // The shockwave goes off where the team made its last stand.
                if (TryLastPosition(previous, team, out Vector3 position)) {
                    GameFx.Play(FxKind.ShockwaveRing, position, Dim(color, eliminationRingGlow), eliminationRingScale);
                    GameFx.Play(FxKind.ShockwaveRing, position, Color.Lerp(color, Color.white, eliminationInnerWhiten), eliminationInnerRingScale);
                    GameFx.Play(FxKind.Sparks, position, Vector3.up, color, eliminationSparkScale);
                    CameraShake.Explosion(position, eliminationShakeRadius, eliminationShake);
                }
                if (team == next.yourTeamId) {
                    GameSfx.Play(eliminationSound);
                    ScreenFx.Flash(localEliminationFlash, localEliminationFlashSeconds);
                    ScreenFx.ShowText(localEliminationText, Color.Lerp(color, Color.white, localEliminationTextWhiten),
                        localEliminationTextSeconds, localEliminationTextSize);
                } else {
                    GameSfx.Play(eliminationSound, otherEliminationVolume);
                }
            }
        }

        /// <summary>A team that just fired an ability: rings on its bases and a horn; your own also gets a caption.</summary>
        void PresentAbility(int[] before, int[] after, DI_AbilityKind kind, in DI_StateBroadcast next, Func<int, Color> teamColor) {
            if (after == null)
                return;
            (string text, Color textColor, Color flash) = kind switch {
                DI_AbilityKind.RallyCry => (rallyText, rallyColor, rallyFlash),
                DI_AbilityKind.Bulwark => (bulwarkText, bulwarkColor, bulwarkFlash),
                DI_AbilityKind.Blitz => (blitzText, blitzColor, blitzFlash),
                _ => (overdriveText, overdriveTextColor, overdriveFlash),
            };
            foreach (int team in after) {
                if (before != null && Array.IndexOf(before, team) >= 0)
                    continue;
                Color ring = Color.Lerp(teamColor(team), Color.white, overdriveRingWhiten);
                for (int i = 0, rings = 0; i < next.baseTeams.Length && rings < maxOverdriveRings; i++) {
                    if (next.baseTeams[i] != team)
                        continue;
                    GameFx.Play(FxKind.ShockwaveRing, World(next.basePositions[i]), ring, overdriveRingScale);
                    rings++;
                }
                if (team == next.yourTeamId) {
                    GameSfx.Play(SfxCue.Horn);
                    ScreenFx.Flash(flash, overdriveFlashSeconds);
                    ScreenFx.ShowText(text, textColor, overdriveTextSeconds, overdriveTextSize);
                } else {
                    GameSfx.Play(SfxCue.Horn, otherOverdriveVolume);
                }
            }
        }

        /// <summary>
        /// A newly posted bounty rings its base with gold; a claimed one bursts with coins and the bonus
        /// troops float up (your own claim also gets a caption). An expired one simply goes away.
        /// </summary>
        void PresentBounty(in DI_StateBroadcast previous, in DI_StateBroadcast next, IReadOnlyList<DI_BaseView> views) {
            bool wasUp = previous.bountyActive, isUp = next.bountyActive;
            if (wasUp && (!isUp || next.bountyBaseId != previous.bountyBaseId)) {
                int baseId = previous.bountyBaseId;
                if (baseId >= 0 && baseId < next.baseTeams.Length && next.baseTeams[baseId] != previous.baseTeams[baseId] &&
                    next.baseTeams[baseId] >= 0)
                    PlayBountyClaim(next, baseId, previous.bountyTroops, views);
            }
            if (isUp && (!wasUp || next.bountyBaseId != previous.bountyBaseId) && next.bountyBaseId < next.basePositions.Length) {
                GameFx.Play(FxKind.ShockwaveRing, World(next.basePositions[next.bountyBaseId]), bountyColor, bountyPostedRingScale);
                GameSfx.Play(SfxCue.Alarm, bountyPostedVolume);
            }
        }

        void PlayBountyClaim(in DI_StateBroadcast next, int baseId, int troops, IReadOnlyList<DI_BaseView> views) {
            Vector3 position = World(next.basePositions[baseId]);
            GameFx.Play(FxKind.CoinBurst, position, bountyClaimBurstScale);
            GameFx.Play(FxKind.ShockwaveRing, position, bountyColor, bountyClaimRingScale);
            FloatingText.Spawn(position + Vector3.forward * bountyTextLift, string.Format(bountyClaimedFormat, troops), bountyColor, bountyTextSize);
            if (baseId < views.Count)
                views[baseId].PlayPunch(capturePunch * 1.6f, capturePunchSeconds);
            // The floating "+15" over the base is the caption: no screen-centre text on top of the board.
            if (next.yourTeamId >= 0 && next.baseTeams[baseId] == next.yourTeamId) {
                GameSfx.Play(SfxCue.Coin);
            } else {
                GameSfx.Play(SfxCue.Coin, otherBountyVolume);
            }
        }

        void PresentMatchEnd(in DI_StateBroadcast next) {
            int you = next.yourTeamId;
            if (you < 0)
                return;
            if (next.winningTeamId != you) {
                GameSfx.Play(SfxCue.Lose);
                ScreenFx.Flash(defeatFlash, defeatFlashSeconds);
                return;
            }
            GameSfx.Play(SfxCue.Win);
            ScreenFx.Flash(victoryFlash, victoryFlashSeconds);
            PlayConfetti(next, you);
        }

        /// <summary>Bursts spread across your bases, skipping those behind the match-over panel.</summary>
        void PlayConfetti(in DI_StateBroadcast next, int you) {
            Camera view = Camera.main;
            int held = 0;
            for (int i = 0; i < next.baseTeams.Length; i++)
                if (next.baseTeams[i] == you && InConfettiArea(view, next.basePositions[i]))
                    held++;
            if (held == 0 || maxConfettiBursts == 0)
                return;
            // Every stride-th visible base, so bursts spread over the board rather than bunching at low ids.
            int stride = Mathf.Max(1, held / maxConfettiBursts);
            for (int i = 0, seen = 0, bursts = 0; i < next.baseTeams.Length && bursts < maxConfettiBursts; i++) {
                if (next.baseTeams[i] != you || !InConfettiArea(view, next.basePositions[i]))
                    continue;
                if (seen++ % stride != 0)
                    continue;
                GameFx.Play(FxKind.Confetti, World(next.basePositions[i]), confettiScale);
                bursts++;
            }
        }

        bool InConfettiArea(Camera view, Vector2 point) {
            if (view == null)
                return true;
            Vector3 viewport = view.WorldToViewportPoint(World(point));
            return viewport.z > 0f && confettiArea.Contains(viewport) && !confettiKeepOut.Contains(viewport);
        }

        bool TryLastPosition(in DI_StateBroadcast state, int team, out Vector3 position) {
            if (state.baseTeams != null)
                for (int i = 0; i < state.baseTeams.Length; i++)
                    if (state.baseTeams[i] == team) {
                        position = World(state.basePositions[i]);
                        return true;
                    }
            if (state.dotTeams != null && state.dotPositions != null)
                for (int i = 0; i < Mathf.Min(state.dotTeams.Length, state.dotPositions.Length); i++)
                    if (state.dotTeams[i] == team) {
                        position = World(state.dotPositions[i]);
                        return true;
                    }
            position = default;
            return false;
        }

        Vector3 World(Vector2 point) => new(point.x, effectHeight, point.y);

        /// <summary>
        /// A ring, a punch and a soft whoosh on the gate a troop steps into, and a larger ring on the far gate
        /// when it steps out (or lands there). The server names the entry gate of every troop inside a warp.
        /// </summary>
        void PresentWarps(in DI_StateBroadcast next, IReadOnlyList<DI_BaseView> views) {
            int[] partners = next.baseWarpPartners;
            if (partners == null || next.dotIds == null || next.dotWarpGates == null) {
                warpEntries.Clear();
                return;
            }
            if (nextWarpFlashTime.Length < partners.Length)
                Array.Resize(ref nextWarpFlashTime, partners.Length);
            int count = Mathf.Min(next.dotIds.Length, next.dotWarpGates.Length);
            int teams = next.dotTeams?.Length ?? 0;
            for (int i = 0; i < count; i++) {
                int gate = next.dotWarpGates[i];
                if (gate < 0 || gate >= partners.Length || warpEntries.ContainsKey(next.dotIds[i]))
                    continue;
                bool yours = i < teams && next.dotTeams[i] == next.yourTeamId;
                warpEntries[next.dotIds[i]] = (gate, yours);
                FlashGate(next, views, gate, yours, warpRingScale);
            }

            warpExits.Clear();
            foreach (KeyValuePair<int, (int gate, bool yours)> entry in warpEntries) {
                int index = Array.IndexOf(next.dotIds, entry.Key);
                if (index < 0 || index >= count || next.dotWarpGates[index] < 0)
                    warpExits.Add(entry.Key);
            }
            foreach (int id in warpExits) {
                (int gate, bool yours) = warpEntries[id];
                warpEntries.Remove(id);
                if (partners[gate] >= 0)
                    FlashGate(next, views, partners[gate], yours, warpRingScale * warpExitRingFactor);
            }
        }

        /// <summary>
        /// A ring at each gate as a board with warps starts, then small portal rings running from both gates of each
        /// warp to meet in the middle. Pulses still running from the previous board stop.
        /// </summary>
        void IntroduceWarps(in DI_StateBroadcast next) {
            foreach (Coroutine pulse in warpIntroPulseRuns)
                if (pulse != null)
                    StopCoroutine(pulse);
            warpIntroPulseRuns.Clear();
            int[] partners = next.baseWarpPartners;
            if (partners == null)
                return;
            for (int i = 0; i < Mathf.Min(partners.Length, next.basePositions.Length); i++) {
                if (partners[i] < 0)
                    continue;
                Vector2 board = next.basePositions[i];
                Vector3 position = World(board);
                Color ring = Color.Lerp(DI_WarpStyle.PortalColor, Color.white, warpRingWhiten);
                GameFx.Play(FxKind.ShockwaveRing, position, ring, warpIntroRingScale);
                Vector2 middle = (board + next.basePositions[partners[i]]) * 0.5f;
                warpIntroPulseRuns.Add(StartCoroutine(PulseAlong(board, middle)));
            }
        }

        /// <summary>Small rings running from <paramref name="from"/> to <paramref name="to"/> over the intro's time.</summary>
        IEnumerator PulseAlong(Vector2 from, Vector2 to) {
            var wait = new WaitForSeconds(warpIntroSeconds / warpIntroPulses);
            for (int step = 1; step <= warpIntroPulses; step++) {
                GameFx.Play(FxKind.ShockwaveRing, World(Vector2.Lerp(from, to, step / (float)warpIntroPulses)),
                    DI_WarpStyle.PortalColor, warpIntroPulseScale);
                yield return wait;
            }
        }

        /// <summary>
        /// True when this snapshot starts a board the player watches from its first seconds: a new board after
        /// one they watched, or the first snapshot of a board that has only just begun. Joining a match already
        /// under way gets no intro.
        /// </summary>
        bool BoardJustStarted(in DI_StateBroadcast previous, in DI_StateBroadcast next) {
            if (next.basePositions == null || next.matchEnded)
                return false;
            if (previous.basePositions != null)
                return true;
            return next.matchElapsed <= warpIntroJoinSeconds;
        }

        void FlashGate(in DI_StateBroadcast next, IReadOnlyList<DI_BaseView> views, int gate, bool yours, float scale) {
            float now = Time.unscaledTime;
            if (gate >= nextWarpFlashTime.Length || now < nextWarpFlashTime[gate] || next.basePositions == null ||
                gate >= next.basePositions.Length)
                return;
            nextWarpFlashTime[gate] = now + warpFlashCooldown;
            GameFx.Play(FxKind.ShockwaveRing, World(next.basePositions[gate]),
                Color.Lerp(DI_WarpStyle.PortalColor, Color.white, warpRingWhiten), scale);
            if (gate < views.Count)
                views[gate].PlayPunch(warpPunch, warpPunchSeconds);
            GameSfx.Play(SfxCue.Whoosh, yours ? warpVolume : otherWarpVolume, warpPitch);
        }

        static Color Dim(Color color, float brightness) => new(color.r * brightness, color.g * brightness, color.b * brightness, color.a);
#endif
    }
}
