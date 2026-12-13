using System;
using UnityEngine;

namespace Universes.UniverseData.murder_mystery {
    /// <summary>
    /// Every number that shapes a Classic round, in one serialized block on the server runner so a
    /// designer can tune pacing and balance in the Inspector. Read only by the server.
    /// </summary>
    [Serializable]
    public sealed class MM_ClassicTuning {
        [Header("Phases (seconds)")]
        [Tooltip("Private role card before the round starts. Everyone is invulnerable.")]
        [Min(1)] public int roleRevealSeconds = 6;
        [Tooltip("Length of the round. The innocents win if any of them are still alive when it runs out.")]
        [Min(5)] public int huntSeconds = 180;
        [Tooltip("End-of-round reveal of every role.")]
        [Min(1)] public int resultsSeconds = 12;

        [Header("Movement (players)")]
        [Tooltip("Players' walking speed in Classic (m/s). NPCs walk at Npc Walk Speed.")]
        [Min(1f)] public float walkSpeed = 16f;
        [Tooltip("Players' sprint speed in Classic (m/s), while stamina lasts.")]
        [Min(1f)] public float sprintSpeed = 21f;

        [Header("Stamina (players)")]
        [Tooltip("Stamina of every player who is not a murderer: how much sprinting a full bar holds.")]
        [Min(1f)] public float staminaMax = 100f;
        [Tooltip("Stamina a player who is not a murderer regains per second once they stop sprinting.")]
        [Min(0f)] public float staminaRegen = 15f;
        [Tooltip("Seconds after a sprint before a player who is not a murderer starts to regain stamina.")]
        [Min(0f)] public float staminaCooldown = 0.8f;
        [Tooltip("A player murderer's stamina. Higher than everyone else's, so the murderer can run a victim down.")]
        [Min(1f)] public float murdererStaminaMax = 165f;
        [Tooltip("Stamina a player murderer regains per second.")]
        [Min(0f)] public float murdererStaminaRegen = 25f;
        [Tooltip("Seconds after a sprint before a player murderer starts to regain stamina.")]
        [Min(0f)] public float murdererStaminaCooldown = 0.6f;

        [Header("Movement (NPCs)")]
        [Tooltip("How fast NPCs walk while they wander (m/s).")]
        [Min(1f)] public float npcWalkSpeed = 18f;
        [Tooltip("How fast NPCs run from a murderer, and how fast NPC murderers charge (m/s).")]
        [Min(1f)] public float npcRunSpeed = 21f;

        [Header("Who plays")]
        [Tooltip("NPC townsfolk fill the house up to this many characters (players + NPCs).")]
        [Min(2)] public int fillToCharacters = 18;
        [Tooltip("At least this many NPCs join, however many players there are.")]
        [Min(0)] public int minNpcs = 4;
        [Tooltip("One murderer, and one more for every this many characters beyond it.")]
        [Min(2)] public int charactersPerMurderer = 24;
        [Tooltip("One sheriff, and one more for every this many characters beyond it.")]
        [Min(2)] public int charactersPerSheriff = 24;

        [Header("Role odds (players)")]
        [Tooltip("A player's starting weight in the role draw. NPCs weigh 1, so a higher value makes players likelier to get the big roles.")]
        [Min(0.1f)] public float playerRoleWeight = 3f;
        [Tooltip("Weight a player gains for every round they were not dealt the role, so everyone gets a turn.")]
        [Min(0f)] public float luckPerRound = 1.5f;
        [Tooltip("Luck stops growing after this many rounds.")]
        [Min(0)] public int maxLuckRounds = 12;
        [Tooltip("In a round filled up with NPCs, the players together get at least this share of the murderer and sheriff draws " +
                 "(before luck), so a small lobby does not spend most rounds as an innocent among bots. 0 = NPCs and players weigh as set above.")]
        [Range(0f, 0.9f)] public float playerShareOfBigRoles = 0.4f;
        [Tooltip("However much luck a player has saved up, their chance of being the murderer, or the sheriff, in a round " +
                 "never goes above this. Keeps a solo player from being the murderer most rounds. 1 = no cap.")]
        [Range(0.2f, 1f)] public float maxPlayerRoleChance = 0.5f;

        [Header("Murderer")]
        [Tooltip("After the round starts nobody can kill for this long, so everyone can scatter.")]
        [Min(0f)] public float murdererGraceSeconds = 8f;
        [Tooltip("After a kill, a player murderer cannot kill again for this long.")]
        [Min(0f)] public float playerKillCooldownSeconds = 1.5f;
        [Tooltip("After a kill, an NPC murderer cannot kill again for this long, so NPCs do not clear the house in a minute.")]
        [Min(0f)] public float npcKillCooldownSeconds = 9f;
        [Tooltip("Seconds between knife throws.")]
        [Min(0.2f)] public float throwCooldownSeconds = 3f;
        [Tooltip("Speed of a thrown knife (m/s). Players walk at Walk Speed and NPCs at Npc Walk Speed.")]
        [Min(5f)] public float throwSpeed = 75f;
        [Tooltip("A thrown knife drops after flying this far (metres).")]
        [Min(5f)] public float throwRange = 90f;
        [Tooltip("Thickness of a thrown knife for hits (metres). The robots are about 2 m wide.")]
        [Min(0.05f)] public float throwRadius = 0.6f;
        [Tooltip("A knife leaves the hand this high above the thrower's feet (the robot is about 5.6 m tall).")]
        [Min(0f)] public float throwHeight = 3.6f;
        [Tooltip("A throw aimed at nobody (the cursor on the floor or a wall) flies level instead of diving into the floor short of the target.")]
        public bool levelThrowsAimedAtNobody = true;
        [Tooltip("A throw counts as aimed at someone when a living character stands this close to the aim point (metres).")]
        [Min(0f)] public float throwAimAssistRadius = 3f;
        [Tooltip("Townsfolk treat a murderer who just threw as a threat for this long (seconds).")]
        [Min(0f)] public float throwPanicSeconds = 2.5f;

        [Header("NPC murderers")]
        [Tooltip("Chance per second that an NPC murderer with a clear line throws at its target instead of running it down.")]
        [Range(0f, 1f)] public float npcThrowChancePerSecond = 0.25f;
        [Tooltip("NPC murderers only throw at targets between these distances (metres).")]
        public Vector2 npcThrowDistance = new(14f, 45f);
        [Tooltip("How long an NPC murderer holds the knife up before throwing, so a sharp sheriff can react.")]
        [Min(0f)] public float npcThrowWindupSeconds = 0.45f;
        [Tooltip("An NPC sheriff this close is rushed by NPC murderers that may kill (metres).")]
        [Min(0f)] public float sheriffNoticeDistance = 30f;
        [Tooltip("After this much of the round NPC murderers go looking for the sheriff anywhere on the map. Above the round length = never.")]
        [Min(0f)] public float sheriffManhuntAfterSeconds = 70f;
        [Tooltip("How far NPC murderers notice the sheriff once the manhunt is on (metres).")]
        [Min(0f)] public float manhuntNoticeDistance = 1000f;
        [Tooltip("Each further NPC murderer joins the manhunt this much later (seconds).")]
        [Min(0f)] public float manhuntStaggerSeconds = 35f;
        [Tooltip("Inside this distance of an armed sheriff an NPC murderer creeps instead of charging (metres). 0 = always charge.")]
        [Min(0f)] public float sheriffCreepDistance = 22f;
        [Tooltip("How fast an NPC murderer creeps up on an armed sheriff (m/s). Compare Npc Walk Speed and Npc Run Speed.")]
        [Min(0.5f)] public float sheriffCreepSpeed = 6f;
        [Tooltip("Multiplies an NPC's attack detection radius for an armed sheriff (1 = like anyone else).")]
        [Min(0f)] public float sheriffDetectionMultiplier = 1.5f;
        [Tooltip("Extra target priority an armed sheriff gets with NPC murderers (0 = none).")]
        [Min(0f)] public float sheriffTargetPriority = 1f;
        [Tooltip("NPC murderers carry a random knife skin up to this one (index into MM_KnifeSkins).")]
        [Min(0)] public int npcKnifeSkinMax = 2;

        [Header("Sheriff")]
        [Tooltip("Shots in the sheriff's gun before it reloads (MM2 style: one).")]
        [Min(1)] public int gunClip = 1;
        [Tooltip("Reload time after the clip is empty (seconds).")]
        [Min(0.1f)] public float gunReloadSeconds = 2.2f;
        [Tooltip("What happens to a sheriff who shoots an innocent.")]
        public MM_WrongShotPenalty wrongShotPenalty = MM_WrongShotPenalty.SheriffDies;
        [Tooltip("With the Jam penalty: how long the gun stays jammed (seconds).")]
        [Min(0f)] public float wrongShotJamSeconds = 20f;

        [Header("Dropped gun")]
        [Tooltip("A dropped gun floats this high above the floor where the sheriff fell (metres).")]
        [Min(0f)] public float gunFloatHeight = 1.6f;
        [Tooltip("How far from the body to look for floor to put the gun on (metres).")]
        [Min(0.5f)] public float gunFloorSearchRadius = 8f;
        [Tooltip("Players get this long to reach the gun first; then the nearest NPC townsperson goes for it and becomes the hero. Negative = NPCs never take it.")]
        public float npcHeroDelaySeconds = 10f;
        [Tooltip("How fast that NPC heads for the gun (m/s). Compare Npc Walk Speed.")]
        [Min(1f)] public float npcHeroSpeed = 20f;
        [Tooltip("The NPC takes the gun this close to it (metres).")]
        [Min(0.5f)] public float npcHeroReachDistance = 4f;
        [Tooltip("An NPC that cannot reach the gun in this long gives up and the next nearest one tries (seconds).")]
        [Min(1f)] public float npcHeroGiveUpSeconds = 20f;
        [Tooltip("An NPC that gets less than Npc Hero Stall Progress closer along its path in this long is stuck " +
                 "(on furniture, say) and gives up early (seconds).")]
        [Min(0.5f)] public float npcHeroStallSeconds = 3f;
        [Tooltip("How much closer to the gun an NPC must get in each Npc Hero Stall Seconds (metres).")]
        [Min(0f)] public float npcHeroStallProgress = 1f;
        [Tooltip("How often the round looks for the next NPC to send while the gun lies unclaimed (seconds).")]
        [Min(0.1f)] public float npcHeroSearchInterval = 1f;

        [Header("NPC sheriff")]
        [Tooltip("An NPC sheriff sees a drawn knife or a kill this far away (metres), given a clear line.")]
        [Min(1f)] public float npcSheriffSightDistance = 45f;
        [Tooltip("Half-angle of the NPC sheriff's view (degrees). Kills it hears behind it within the hearing distance also count.")]
        [Range(10f, 180f)] public float npcSheriffViewAngle = 75f;
        [Tooltip("An NPC sheriff hears a kill this close even without seeing it (metres).")]
        [Min(0f)] public float npcSheriffHearingDistance = 14f;
        [Tooltip("Seconds between spotting the murderer and the first shot (random between x and y).")]
        public Vector2 npcSheriffReactionSeconds = new(0.9f, 1.6f);
        [Tooltip("How far off an NPC sheriff's aim drifts per 10 m of distance (metres), so long shots can miss.")]
        [Min(0f)] public float npcSheriffAimErrorPer10m = 0.55f;
        [Tooltip("An NPC sheriff forgets a murderer it has not seen for this long (seconds).")]
        [Min(1f)] public float npcSheriffMemorySeconds = 12f;
        [Tooltip("NPC sheriffs open fire within this range (metres).")]
        [Min(5f)] public float npcSheriffFireRange = 38f;

        [Header("Townsfolk NPCs")]
        [Tooltip("Townsfolk run from a murderer with the knife out this close (metres).")]
        [Min(0f)] public float npcPanicDistance = 22f;
        [Tooltip("Townsfolk keep running from a murderer for this long after seeing a kill (seconds).")]
        [Min(0f)] public float npcPanicAfterKillSeconds = 6f;
        [Tooltip("Fleeing townsfolk stop running once the murderer is this many times the panic distance away.")]
        [Min(1f)] public float npcPanicClearMultiplier = 1.5f;

        [Header("Coins")]
        [Tooltip("Coins a player's bag holds per round.")]
        [Min(1)] public int coinBagSize = 40;
        [Tooltip("The map keeps at most this many coins lying around.")]
        [Min(0)] public int coinsOnMap = 45;
        [Tooltip("Seconds between coin spawns while the map is below its limit.")]
        [Min(0.1f)] public float coinSpawnInterval = 0.8f;
        [Tooltip("Coins spawned at once when the round starts.")]
        [Min(0)] public int coinsAtStart = 30;

        [Header("Smoke bomb (innocents)")]
        [Tooltip("Coins a smoke bomb takes from the bag (and from the lifetime total towards the next knife skin; " +
                 "an unlocked skin is never lost). 0 = free.")]
        [Min(0)] public int smokeCoinCost = 6;
        [Tooltip("Seconds between one innocent's smoke bombs.")]
        [Min(0f)] public float smokeCooldownSeconds = 18f;
        [Tooltip("How long the burst of speed lasts (seconds).")]
        [Min(0f)] public float smokeBoostSeconds = 2.5f;
        [Tooltip("Walk and sprint speed while the burst lasts, as a multiple of the normal speeds.")]
        [Min(1f)] public float smokeSpeedMultiplier = 1.5f;
        [Tooltip("NPC murderers lose track of the innocent for this long after the bomb goes off (seconds).")]
        [Min(0f)] public float smokeHideSeconds = 3.5f;

        [Header("Perks")]
        [Tooltip("Haste: a murderer's throw cooldown is multiplied by this.")]
        [Range(0.1f, 1f)] public float hasteThrowCooldownMultiplier = 0.65f;
        [Tooltip("Ninja: a drawn knife makes townsfolk and NPC sheriffs notice the murderer only this close (metres). " +
                 "Kills and throws are noticed as usual.")]
        [Min(0f)] public float ninjaKnifeNoticeDistance = 8f;
        [Tooltip("Longshot: a murderer's thrown knife flies this many times as far.")]
        [Min(1f)] public float longshotRangeMultiplier = 1.6f;
        [Tooltip("Sixth Sense: seconds between pings (the first comes this long after the grace period ends).")]
        [Min(1f)] public float sixthSenseIntervalSeconds = 20f;
        [Tooltip("Sixth Sense: how long the ping's markers stay on the murderer's screen (seconds).")]
        [Min(0.2f)] public float sixthSenseRevealSeconds = 2.5f;
        [Tooltip("Lucky: extra coins the bag holds.")]
        [Min(0)] public int luckyExtraBagCoins = 15;
        [Tooltip("Light Feet: the smoke bomb cooldown is multiplied by this.")]
        [Range(0.1f, 1f)] public float lightFeetSmokeCooldownMultiplier = 0.6f;
        [Tooltip("Light Feet: extra seconds of the smoke bomb's burst of speed.")]
        [Min(0f)] public float lightFeetExtraBoostSeconds = 1f;
        [Tooltip("Heartbeat: a murderer with the knife out starts the heartbeat this close (metres).")]
        [Min(1f)] public float heartbeatRange = 24f;
        [Tooltip("Heartbeat: at this distance or closer the heartbeat is at its strongest (metres).")]
        [Min(0f)] public float heartbeatNearDistance = 6f;
        [Tooltip("Bloodlust: how long a murderer's burst of speed lasts after each kill (seconds).")]
        [Min(0f)] public float bloodlustSeconds = 2.5f;
        [Tooltip("Bloodlust: walk and sprint speed during the burst, as a multiple of the normal speeds.")]
        [Min(1f)] public float bloodlustSpeedMultiplier = 1.35f;
        [Tooltip("Marathon: the stamina bar is this many times as big.")]
        [Min(1f)] public float marathonStaminaMultiplier = 1.6f;
        [Tooltip("Marathon: stamina refills this many times as fast.")]
        [Min(1f)] public float marathonRegenMultiplier = 1.4f;

        [Header("Blackout")]
        [Tooltip("Chance that the power fails once during a hunt (0 = never).")]
        [Range(0f, 1f)] public float blackoutChance = 0.45f;
        [Tooltip("The blackout starts at a random moment this many seconds into the hunt, at the earliest...")]
        [Min(0f)] public float blackoutEarliestSeconds = 40f;
        [Tooltip("...and at the latest.")]
        [Min(0f)] public float blackoutLatestSeconds = 120f;
        [Tooltip("How long the lights stay out (seconds).")]
        [Min(1f)] public float blackoutSeconds = 14f;
        [Tooltip("In the dark, townsfolk and NPC sheriffs notice a drawn knife only this close (metres; kills and throws still show).")]
        [Min(0f)] public float blackoutKnifeNoticeDistance = 10f;

        [Header("Rewards (XP)")]
        [Min(0)] public int xpPerKill = 10;
        [Tooltip("For the sheriff or hero who shoots a murderer.")]
        [Min(0)] public int xpForStoppingMurderer = 40;
        [Min(0)] public int xpForSurviving = 15;
        [Min(0)] public int xpForWinning = 25;
        [Tooltip("XP per coin bagged.")]
        [Min(0)] public int xpPerCoin = 1;

        [Header("Endgame")]
        [Tooltip("When no player is left alive the round is cut to at most this many seconds, and NPC murderers stop waiting between kills.")]
        [Min(0)] public int secondsLeftWhenPlayersOut = 25;
        [Tooltip("When no player is left alive, NPC murderers search this many times as far for someone to attack, so the round ends " +
                 "instead of waiting on a chance meeting. NPCs vs Players uses it for its NPC killers from the start.")]
        [Min(1f)] public float huntAttackDetectionMultiplier = 3.5f;
        [Tooltip("Players this close to a kill hear and see it (kill sting, sparks). The victim and the killer always do.")]
        [Min(0f)] public float killAudibleDistance = 45f;

        /// <summary>The coin bag of a character with <paramref name="perk"/>.</summary>
        public int BagSizeFor(MM_Perk perk) => coinBagSize + (perk == MM_Perk.Lucky ? luckyExtraBagCoins : 0);

        /// <summary>Seconds between knife throws for a murderer with <paramref name="perk"/>.</summary>
        public float ThrowCooldownFor(MM_Perk perk) => throwCooldownSeconds * (perk == MM_Perk.Haste ? hasteThrowCooldownMultiplier : 1f);

        /// <summary>How far a knife thrown by a murderer with <paramref name="perk"/> flies.</summary>
        public float ThrowRangeFor(MM_Perk perk) => throwRange * (perk == MM_Perk.Longshot ? longshotRangeMultiplier : 1f);

        /// <summary>Seconds between smoke bombs, and the burst's length, for an innocent with <paramref name="perk"/>.</summary>
        public float SmokeCooldownFor(MM_Perk perk) => smokeCooldownSeconds * (perk == MM_Perk.LightFeet ? lightFeetSmokeCooldownMultiplier : 1f);
        public float SmokeBoostFor(MM_Perk perk) => smokeBoostSeconds + (perk == MM_Perk.LightFeet ? lightFeetExtraBoostSeconds : 0f);

        /// <summary>Multipliers for the stamina bar's size and refill rate of a character with <paramref name="perk"/>.</summary>
        public float StaminaMultiplierFor(MM_Perk perk) => perk == MM_Perk.Marathon ? marathonStaminaMultiplier : 1f;
        public float StaminaRegenMultiplierFor(MM_Perk perk) => perk == MM_Perk.Marathon ? marathonRegenMultiplier : 1f;

        /// <summary>How many murderers and sheriffs a round with this many characters gets.</summary>
        public int MurderersFor(int characters) => MM_RoleOdds.RoleCount(characters, charactersPerMurderer);
        public int SheriffsFor(int characters) => MM_RoleOdds.RoleCount(characters, charactersPerSheriff);

        /// <summary>How many NPCs join a round with <paramref name="players"/> players.</summary>
        public int NpcsFor(int players) => Mathf.Max(minNpcs, fillToCharacters - players);

        /// <summary>
        /// How close an armed sheriff must be before an NPC murderer that may kill goes for them.
        /// <paramref name="hunterRank"/> is the murderer's place in the manhunt (0 = first to join).
        /// </summary>
        public float SheriffNoticeDistance(float huntSecondsElapsed, int hunterRank) =>
            huntSecondsElapsed >= sheriffManhuntAfterSeconds + hunterRank * manhuntStaggerSeconds
                ? Mathf.Max(sheriffNoticeDistance, manhuntNoticeDistance)
                : sheriffNoticeDistance;
    }

    public enum MM_WrongShotPenalty : byte {
        /// <summary>MM2: shooting an innocent kills the sheriff, and the gun drops.</summary>
        SheriffDies,
        /// <summary>The gun jams for a while.</summary>
        Jam,
    }
}
