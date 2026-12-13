using System.Collections.Generic;
using RyanAssets.Rounds;
using UnityEngine;

namespace Universes.UniverseData.tower_defense {
    // Wire enums (bytes on the network): APPEND-ONLY, never renumber.
    public enum TD_EnemyKind : byte { Scout, Apc, Tank, Chopper, Boss, Shield, Medic, Carrier, Drone, Raider, Juggernaut, Gunship, SkyFortress, Jammer }
    public enum TD_TowerKind : byte { Gunner, Cannon, Frost, Sniper, Tesla, Mortar, Missile, Laser, Depot }

    public readonly struct TD_EnemyStats {
        public readonly string name;
        public readonly int health;
        public readonly float speed;
        public readonly int reward;
        public readonly int leakDamage;
        public readonly bool flying;
        public readonly float armor; // flat damage reduction per hit
        /// <summary>Energy shield as a share of health: soaks hits until it breaks, and weak hits and frost bounce off it.</summary>
        public readonly float shield;
        /// <summary>Health per second given to every other enemy within <see cref="TD_Rules.HealRadius"/>, as a share of this enemy's own maximum health.</summary>
        public readonly float heal;
        /// <summary>Drones released when this enemy is destroyed.</summary>
        public readonly int splits;
        /// <summary>Enemies of <see cref="deployKind"/> it launches each time it deploys (0 = never), every <see cref="deployEvery"/> seconds, <see cref="deployTimes"/> times.</summary>
        public readonly int deploy;
        public readonly TD_EnemyKind deployKind;
        public readonly float deployEvery;
        public readonly int deployTimes;
        /// <summary>Towers whose cell is this close to it (metres) cannot fire while it is on the road and not stunned (0 = it jams nothing).</summary>
        public readonly float jam;
        /// <summary>A short line for the new-enemy card on why this enemy is a threat ("Shield blocks weak hits").</summary>
        public readonly string trait;
        /// <summary>What beats it, for the new-enemy card the first time it comes ("Use Cannons, Snipers or Tesla").</summary>
        public readonly string counter;

        public TD_EnemyStats(string name, int health, float speed, int reward, int leakDamage, bool flying, float armor,
            float shield = 0f, float heal = 0f, int splits = 0, string trait = "", string counter = "",
            int deploy = 0, float deployEvery = 0f, int deployTimes = 0, TD_EnemyKind deployKind = TD_EnemyKind.Drone, float jam = 0f) {
            this.name = name; this.health = health; this.speed = speed * TD_Rules.WorldScale; this.reward = reward;
            this.leakDamage = leakDamage; this.flying = flying; this.armor = armor;
            this.shield = shield; this.heal = heal; this.splits = splits; this.trait = trait; this.counter = counter;
            this.deploy = deploy; this.deployEvery = deployEvery; this.deployTimes = deploy > 0 ? deployTimes : 0; this.deployKind = deployKind;
            this.jam = jam * TD_Rules.WorldScale;
        }

        /// <summary>Enemies it launches over its whole life (on top of the drones a carrier releases when destroyed).</summary>
        public int DeployedTotal => deploy * deployTimes;
    }

    public readonly struct TD_TowerStats {
        public readonly string name;
        public readonly int cost;
        public readonly float range;
        public readonly float damage;
        public readonly float fireRate;
        public readonly float splash;
        public readonly float slow;
        public readonly bool hitsAir;
        public readonly string blurb;
        /// <summary>Extra enemies a shot jumps to at level 1 (one more per level); 0 = single target.</summary>
        public readonly int chain;
        /// <summary>Enemies closer than this are too close to shell (mortar).</summary>
        public readonly float minRange;
        /// <summary>Retention unlock id that lets a player build it; empty = everyone can.</summary>
        public readonly string unlockId;
        /// <summary>
        /// Team cash it pays after every wave cleared at level 1 (0 = none). A tower with income is a support building:
        /// it never fires, and its range is the reach of its elite aura (<see cref="TD_EliteStats.auraDamage"/>).
        /// </summary>
        public readonly int income;

        /// <summary>Whether it shoots at all (support buildings such as the Supply Depot do not).</summary>
        public bool Fires => damage > 0f && fireRate > 0f;

        public TD_TowerStats(string name, int cost, float range, float damage, float fireRate, float splash, float slow, bool hitsAir, string blurb,
            int chain = 0, float minRange = 0f, string unlockId = "", int income = 0) {
            this.income = income;
            this.name = name; this.cost = cost; this.range = range * TD_Rules.WorldScale; this.damage = damage; this.fireRate = fireRate;
            this.splash = splash * TD_Rules.WorldScale; this.slow = slow; this.hitsAir = hitsAir; this.blurb = blurb;
            this.chain = chain; this.minRange = minRange * TD_Rules.WorldScale; this.unlockId = unlockId ?? "";
        }
    }

    public struct TD_SpawnGroup {
        public TD_EnemyKind kind;
        public int count;
        public float spacing;
        public float delay;
    }

    /// <summary>
    /// The whole defence: lane, tower slots, enemy and tower stats, wave plan and economy. Shared so
    /// the server's simulation and the clients' drawing agree on every distance and number.
    /// </summary>
    public static class TD_Rules {
        public const int MaxLevel = 3;
        public const int BaseHealth = 100;
        public const int StartCash = 400;
        /// <summary>Waves in a Normal or Hard game; Endless keeps going (<see cref="TD_Modes"/>).</summary>
        public const int WaveCount = 20;
        /// <summary>
        /// Every distance below (lane, tower cells, ranges, speeds, blasts) is written in the original design
        /// metres and multiplied by this, so the whole battlefield is one tight, readable size and the time an
        /// enemy spends in a tower's range does not change.
        /// </summary>
        public const float WorldScale = 0.6f;
        public const float FlyHeight = 7f * WorldScale;
        /// <summary>The Sky Fortress cruises higher than other flyers: over the towers' heads and the tunnel's roof, not through them.</summary>
        public const float FortressAltitude = 14f * WorldScale;
        /// <summary>Metres between neighbouring tower cells.</summary>
        public const float CellSize = 4.5f;
        /// <summary>A player can build on, upgrade or sell a cell this close to their character.</summary>
        public const float PlaceReach = 26f;
        public const float SlowSeconds = 1.6f;
        /// <summary>Share of everything spent on a tower (build plus upgrades) paid back when it is sold.</summary>
        public const float SellRefundRate = 0.7f;
        /// <summary>Cash per build-phase second skipped when every player votes to start the next wave early.</summary>
        public const int EarlyStartBonusPerSecond = 4;
        /// <summary>The base counts as critical (alarm, heartbeat) at or below this many health points.</summary>
        public const int BaseCriticalHealth = 30;
        /// <summary>Simulation speed while fast forward is voted on.</summary>
        public const float FastSpeed = 2f;
        /// <summary>
        /// A shielded enemy ignores any hit weaker than this until its shield breaks (and frost cannot slow it).
        /// Gunners stay under it at every level (29.9 at level 3), unless Veteran Crews (+10%) lift a level 3
        /// one over it; the Veteran Crews unlock says so.
        /// </summary>
        public const float ShieldBlockBelow = 30f;
        /// <summary>Medics heal enemies up to this many metres ahead or behind them on the road.</summary>
        public const float HealRadius = 12f * WorldScale;
        /// <summary>Splash damage on enemies around the one a shell was aimed at, as a share of the hit.</summary>
        public const float SplashFalloff = 0.6f;
        /// <summary>A chain shot jumps at most this far (metres) to its next enemy.</summary>
        public const float ChainRange = 11f * WorldScale;
        /// <summary>Damage kept on each jump of a chain shot.</summary>
        public const float ChainFalloff = 0.8f;
        /// <summary>Drones released by a destroyed carrier spread out this far behind it (metres).</summary>
        public const float SplitSpacing = 1.4f * WorldScale;
        /// <summary>Health grows by this factor per wave past wave 20 in Endless, on top of the normal curve.</summary>
        public const float EndlessGrowth = 1.12f;
        /// <summary>From this wave on a Heavy Tank comes every <see cref="BossEvery"/> waves.</summary>
        public const int BossEvery = 10;

        /// <summary>Fast forward runs while more than half of the players vote for it.</summary>
        public static bool FastVotePasses(int votes, int players) => players > 0 && votes * 2 > players;

        /// <summary>Road width in metres; towers stay off it.</summary>
        public const float RoadWidth = 9f * WorldScale;
        /// <summary>Cells reach at most this far from the road: placing out of range of everything is a choice too.</summary>
        const float CellMaxRoadDistance = 18f;
        /// <summary>The most cells any map has: per-slot arrays are sized to it, and slot numbers travel as bytes.</summary>
        public const int MaxSlots = 255;

        /// <summary>One battlefield: the road enemies drive and the grid of cells beside it.</summary>
        sealed class Layout {
            public readonly Vector3[] lane;
            public readonly Vector4 area;
            public readonly Vector3[] slots;
            /// <summary>A few words on the map vote card: what makes this road different.</summary>
            public readonly string pitch;
            PathTrack track;
            public PathTrack Track => track ??= new PathTrack(lane);

            public Layout(string pitch, Vector4 area, params Vector3[] designLane) {
                this.pitch = pitch;
                lane = new Vector3[designLane.Length];
                for (int i = 0; i < designLane.Length; i++) lane[i] = designLane[i] * WorldScale;
                this.area = area;
                slots = BuildCells(lane, area);
            }
        }

        // The road runs from the dark tunnel the enemies drive out of to the base, on flat ground (y = 0). The
        // first point is deep inside the tunnel (enemies start there, out of sight) and the second is its mouth.
        // The build area is the rectangle (x, z min and max) cells may cover.
        static readonly Layout[] Layouts = {
            // Meadow: the original zigzag across the field.
            new("Long road, many corners", new Vector4(-54f, -40f, 54f, 34f),
                new Vector3(-70f, 0f, -70f), new Vector3(-70f, 0f, -48f), new Vector3(-70f, 0f, 28f), new Vector3(-36f, 0f, 28f), new Vector3(-36f, 0f, -30f), new Vector3(0f, 0f, -30f),
                new Vector3(0f, 0f, 40f), new Vector3(34f, 0f, 40f), new Vector3(34f, 0f, -44f), new Vector3(70f, 0f, -44f), new Vector3(70f, 0f, 10f)),
            // Switchback: long horizontal legs stacked like a snake, so one tower covers two or three of them.
            new("Lanes run close: cover two", new Vector4(-52f, -36f, 38f, 34f),
                new Vector3(-90f, 0f, 44f), new Vector3(-70f, 0f, 44f), new Vector3(50f, 0f, 44f), new Vector3(50f, 0f, 12f), new Vector3(-50f, 0f, 12f),
                new Vector3(-50f, 0f, -20f), new Vector3(50f, 0f, -20f), new Vector3(50f, 0f, -48f), new Vector3(0f, 0f, -48f)),
            // Spiral: one long loop around the field that winds inward to a base in the middle, so towers inside
            // the loop reach two rings of road and the last ring passes right under the whole defence.
            new("Loops inward to the base", new Vector4(-48f, -36f, 46f, 30f),
                new Vector3(-96f, 0f, -50f), new Vector3(-76f, 0f, -50f), new Vector3(50f, 0f, -50f), new Vector3(50f, 0f, 34f), new Vector3(-58f, 0f, 34f),
                new Vector3(-58f, 0f, -22f), new Vector3(24f, 0f, -22f), new Vector3(24f, 0f, 8f), new Vector3(-22f, 0f, 8f)),
        };

        static Layout current = Layouts[0];
        static TD_MapId currentId;

        /// <summary>How many maps there are (<see cref="TD_MapId"/>).</summary>
        public static int MapCount => Layouts.Length;
        /// <summary>The map vote's title: clients draw a vote with this title on the HUD's own vote panel (TD_MapVote).</summary>
        public const string MapVoteTitle = "PICK A MAP";
        /// <summary>The map vote card's line for <paramref name="id"/>.</summary>
        public static string MapPitch(TD_MapId id) => Layouts[Mathf.Clamp((int)id, 0, Layouts.Length - 1)].pitch;
        /// <summary>The map the road, cells and lane track describe now.</summary>
        public static TD_MapId Map => currentId;

        /// <summary>Switches the road and cells every other member reads. The server picks a map per game; clients follow its state.</summary>
        public static void UseMap(TD_MapId id) {
            int index = (int)id;
            if (index < 0 || index >= Layouts.Length) index = 0;
            currentId = (TD_MapId)index;
            current = Layouts[index];
        }

        /// <summary>The road of the current map, in world metres.</summary>
        public static Vector3[] Lane => current.lane;
        /// <summary>The rectangle (x, z min and max) the current map's cells may cover.</summary>
        public static Vector4 BuildArea => current.area;

        /// <summary>
        /// Every tower cell of the current map: a grid anywhere beside the road (off the road, the enemy tunnel and
        /// the base), so where a tower goes is the player's choice. The index of a cell is its slot number on the wire.
        /// </summary>
        public static Vector3[] Slots => current.slots;

        static Vector3[] BuildCells(Vector3[] lane, Vector4 area) {
            var cells = new List<Vector3>();
            Vector3 mouth = lane[1], end = lane[^1];
            for (float x = area.x; x <= area.z + 0.01f; x += CellSize)
                for (float z = area.y; z <= area.w + 0.01f; z += CellSize) {
                    var cell = new Vector3(x, 0f, z);
                    float road = DistanceToLane(lane, cell);
                    if (road < RoadWidth * 0.5f + 1.7f || road > CellMaxRoadDistance) continue;
                    if (FlatDistance(cell, mouth) < 12f || FlatDistance(cell, end) < 20f) continue;
                    cells.Add(cell);
                }
            return cells.ToArray();
        }

        static float FlatDistance(Vector3 a, Vector3 b) => Mathf.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));

        /// <summary>Metres from <paramref name="p"/> to the nearest point of the road's centre line.</summary>
        public static float DistanceToLane(Vector3 p) => DistanceToLane(Lane, p);

        static float DistanceToLane(Vector3[] lane, Vector3 p) {
            float best = float.MaxValue;
            for (int i = 0; i + 1 < lane.Length; i++) {
                Vector3 a = lane[i], ab = lane[i + 1] - a;
                float t = Mathf.Clamp01(((p.x - a.x) * ab.x + (p.z - a.z) * ab.z) / (ab.x * ab.x + ab.z * ab.z));
                best = Mathf.Min(best, FlatDistance(p, a + ab * t));
            }
            return best;
        }

        /// <summary>The cell nearest to a ground point, however far (-1 only without cells).</summary>
        public static int NearestCell(Vector3 point) {
            int best = -1;
            float bestSqr = float.MaxValue;
            for (int i = 0; i < Slots.Length; i++) {
                float d = (Slots[i].x - point.x) * (Slots[i].x - point.x) + (Slots[i].z - point.z) * (Slots[i].z - point.z);
                if (d < bestSqr) { bestSqr = d; best = i; }
            }
            return best;
        }

        /// <summary>The cell nearest to a ground point (or -1 when no cell is within half a cell of it).</summary>
        public static int CellAt(Vector3 point) {
            int best = -1;
            float bestSqr = CellSize * CellSize * 0.5f;
            for (int i = 0; i < Slots.Length; i++) {
                float d = (Slots[i].x - point.x) * (Slots[i].x - point.x) + (Slots[i].z - point.z) * (Slots[i].z - point.z);
                if (d < bestSqr) { bestSqr = d; best = i; }
            }
            return best;
        }

        public static readonly TD_EnemyStats[] Enemies = {
            new("Scout", 70, 7.5f, 6, 2, false, 0f),
            new("APC", 190, 4.6f, 10, 4, false, 3f, trait: "Light armour",
                counter: "Cannons"),
            new("Tank", 650, 2.9f, 28, 10, false, 10f, trait: "Heavy armour",
                counter: "Cannons, Snipers"),
            new("Chopper", 260, 5.6f, 18, 6, true, 0f, trait: "Flies: ground guns can't hit it",
                counter: "Gunners, Snipers, Missiles"),
            new("Heavy Tank", 5200, 2.1f, 250, 40, false, 18f, trait: "Thick armour, crushes the base",
                counter: "Snipers, Frost, Airstrike"),
            new("Shield Tank", 300, 3.4f, 24, 4, false, 6f, shield: 1.1f, trait: "Shield blocks weak hits",
                counter: "Cannons, Snipers, Tesla"),
            new("Medic", 260, 4.2f, 20, 5, false, 2f, heal: 0.1f, trait: "Heals others: kill it first",
                counter: "Snipers, Cannons"),
            new("Carrier", 520, 3.6f, 24, 8, false, 4f, splits: 4, trait: "Bursts into drones near the base",
                counter: "Cannons, Snipers, then Tesla"),
            new("Drone", 40, 9f, 3, 1, true, 0f, trait: "Fast swarm",
                counter: "Gunners, Tesla"),
            new("Raider", 140, 8.5f, 9, 3, false, 4f, trait: "Very fast",
                counter: "Frost, Tesla"),
            new("Juggernaut", 1500, 2.4f, 110, 20, false, 14f, shield: 0.4f, trait: "Armour and shield",
                counter: "Snipers, Lasers"),
            new("Gunship", 800, 3.6f, 70, 12, true, 8f, trait: "Armoured flyer",
                counter: "Snipers, Lasers, Missiles"),
            // The final boss of a 20-wave game: a flying fortress that launches drone flights as it crosses the
            // field, so a defence with no anti-air (or only one gun for it) falls on the last wave.
            new("Sky Fortress", 8000, 1.9f, 400, 45, true, 8f, trait: "Launches drone flights",
                counter: "Snipers, Lasers, Missiles", deploy: 3, deployEvery: 7f, deployTimes: 6),
            // A radio truck that jams every tower near the road it drives past: kill it from out of its reach
            // (Snipers, Artillery) or stun it (an EMP or a stun silences it too).
            new("Jammer", 420, 4.2f, 26, 6, false, 4f, trait: "Towers near it can't fire",
                counter: "Snipers, Artillery, EMP", jam: JamDesignRadius),
        };

        /// <summary>A Jammer's reach in design metres: the two rows of cells nearest the road, never a Sniper's or Artillery's range.</summary>
        const float JamDesignRadius = 15f;

        /// <summary>Whether enemies of <paramref name="kind"/> jam towers.</summary>
        public static bool Jams(TD_EnemyKind kind) => Enemy(kind).jam > 0f;

        public static readonly TD_TowerStats[] Towers = {
            new("Gunner", 120, 15f, 11f, 5f, 0f, 0f, true, "Fast shots"),
            new("Cannon", 220, 17f, 70f, 0.8f, 4f, 0f, false, "Heavy shells"),
            new("Frost", 160, 13f, 5f, 2f, 0f, 0.45f, true, "Ice beam"),
            new("Sniper", 320, 34f, 190f, 0.45f, 0f, 0f, true, "Long range"),
            new("Tesla", 280, 15f, 34f, 1.1f, 0f, 0f, true, "Chain lightning", chain: 2, unlockId: TD_Retention.TeslaUnlock),
            // The Mortar kind (and its unlock id) shipped first; the tower shows as Artillery to fit its models.
            new("Artillery", 360, 44f, 150f, 0.3f, 7f, 0f, false, "Long-range shells", minRange: 12f, unlockId: TD_Retention.MortarUnlock),
            new("Missiles", 340, 20f, 46f, 0.9f, 3.5f, 0f, true, "Blasts that hit air", unlockId: TD_Retention.MissileUnlock),
            new("Laser", 400, 22f, 22f, 2.4f, 0f, 0f, true, "Beam ignores armour", unlockId: TD_Retention.LaserUnlock),
            // A support building: no gun, it pays the team after every wave (more per level). Its range is the
            // reach of the Command Post elite's damage aura.
            new("Depot", 300, 14f, 0f, 0f, 0f, 0f, false, "Cash after every wave", unlockId: TD_Retention.DepotUnlock, income: 40),
        };

        /// <summary>Income at level 2 and 3 as a multiple of level 1's.</summary>
        static readonly float[] IncomeByLevel = { 1f, 1.9f, 3f };

        /// <summary>Team cash a <paramref name="kind"/> tower of <paramref name="level"/> pays after each wave (0 for towers that fire).</summary>
        public static int Income(TD_TowerKind kind, int level) =>
            Mathf.RoundToInt(Tower(kind).income * IncomeByLevel[Mathf.Clamp(level, 1, MaxLevel) - 1]);

        public static PathTrack LaneTrack => current.Track;

        public static TD_EnemyStats Enemy(TD_EnemyKind kind) => Enemies[(int)kind];
        public static TD_TowerStats Tower(TD_TowerKind kind) => Towers[(int)kind];

        public static float Damage(TD_TowerKind kind, int level) => Tower(kind).damage * Mathf.Pow(1.65f, level - 1);
        /// <summary>Range and slow both grow by this fraction per level above 1.</summary>
        public const float PerLevelGrowth = 0.15f;

        public static float Range(TD_TowerKind kind, int level) => Tower(kind).range * (1f + PerLevelGrowth * (level - 1));
        public static float FireRate(TD_TowerKind kind, int level) => Tower(kind).fireRate * (1f + 0.1f * (level - 1));
        public static int UpgradeCost(TD_TowerKind kind, int level) => Mathf.RoundToInt(Tower(kind).cost * 0.8f * level);

        /// <summary>The upgrade price after a discount (0..1, from a player's perks).</summary>
        public static int UpgradeCost(TD_TowerKind kind, int level, float discount) =>
            Mathf.Max(1, Mathf.RoundToInt(UpgradeCost(kind, level) * (1f - Mathf.Clamp01(discount))));

        /// <summary>Enemies a chain shot of <paramref name="kind"/> at <paramref name="level"/> hits in total (1 = no chain).</summary>
        public static int ChainTargets(TD_TowerKind kind, int level) => Tower(kind).chain > 0 ? 1 + Tower(kind).chain + (level - 1) : 1;

        /// <summary>Everything spent on a tower of <paramref name="level"/>: its price plus every upgrade.</summary>
        public static int Invested(TD_TowerKind kind, int level) {
            int total = Tower(kind).cost;
            for (int l = 1; l < Mathf.Min(level, MaxLevel); l++) total += UpgradeCost(kind, l);
            return total;
        }

        public static int SellRefund(TD_TowerKind kind, int level) => Mathf.RoundToInt(Invested(kind, level) * SellRefundRate);

        /// <summary>Bonus for starting the next wave with <paramref name="secondsLeft"/> of the build phase unused.</summary>
        public static int EarlyStartBonus(int secondsLeft) => Mathf.Max(0, secondsLeft) * EarlyStartBonusPerSecond;

        /// <summary>
        /// The early-call bonus for <paramref name="wave"/>: none before wave 1, whose long first build
        /// phase is for spending the starting cash, not for farming the bonus.
        /// </summary>
        public static int EarlyStartBonus(int wave, int secondsLeft) => wave <= 1 ? 0 : EarlyStartBonus(secondsLeft);

        /// <summary>Speed multiplier on an enemy hit by a <paramref name="kind"/> tower of <paramref name="level"/> (1 = no slow).</summary>
        public static float SlowFactor(TD_TowerKind kind, int level) => Mathf.Clamp01(1f - Tower(kind).slow * (1f + PerLevelGrowth * (level - 1)));

        /// <summary>The slow of <see cref="SlowFactor"/> as a whole percentage, for cards ("Slows 45%").</summary>
        public static int SlowPercent(TD_TowerKind kind, int level) => Mathf.RoundToInt((1f - SlowFactor(kind, level)) * 100f);

        /// <summary>From this wave on, every <see cref="FortressEvery"/> waves one Heavy Tank is replaced by a Sky Fortress.</summary>
        public const int FortressEvery = 20;

        /// <summary>Bosses: the Heavy Tank and the Sky Fortress (the boss bar, boss stats and the boss stun rule).</summary>
        public static bool IsBoss(TD_EnemyKind kind) => kind is TD_EnemyKind.Boss or TD_EnemyKind.SkyFortress;

        /// <summary>
        /// Which boss the boss bar follows when several are on the road: the highest rank (the Sky Fortress over a
        /// Heavy Tank), however far along the others are. 0 for anything that is not a boss.
        /// </summary>
        public static int BossRank(TD_EnemyKind kind) => kind switch { TD_EnemyKind.SkyFortress => 2, TD_EnemyKind.Boss => 1, _ => 0 };

        /// <summary>Health damage of a <paramref name="raw"/> hit on <paramref name="target"/> after armour (unless it pierces); never less than 1.</summary>
        public static float ArmorDamage(float raw, TD_EnemyKind target, bool pierce) => Mathf.Max(1f, raw - (pierce ? 0f : Enemy(target).armor));

        /// <summary>Damage one hit does after armour (snipers ignore it); never less than 1.</summary>
        public static float HitDamage(TD_TowerKind kind, int level, TD_EnemyKind target) => ArmorDamage(Damage(kind, level), target, Pierces(kind));

        public static bool Pierces(TD_TowerKind kind) => kind is TD_TowerKind.Sniper or TD_TowerKind.Laser;

        public static bool CanHit(TD_TowerKind kind, TD_EnemyKind target) => !Enemy(target).flying || Tower(kind).hitsAir;

        /// <summary>Health scales gently with the wave, so late waves need upgrades, not only more towers.</summary>
        public static float HealthScale(int wave) => 1f + 0.09f * (wave - 1) + 0.006f * (wave - 1) * (wave - 1);

        /// <summary>Health scale in a game of <paramref name="mode"/>: the mode's multiplier and, past wave 20 in Endless, compound growth.</summary>
        public static float HealthScale(int wave, TD_Difficulty mode) {
            float scale = HealthScale(wave) * TD_Modes.Get(mode).healthScale;
            if (wave > WaveCount) scale *= Mathf.Pow(EndlessGrowth, wave - WaveCount);
            return scale;
        }

        public static int WaveBonus(int wave) => 60 + 15 * wave;

        public static int WaveBonus(int wave, TD_Difficulty mode) => Mathf.RoundToInt(WaveBonus(wave) * TD_Modes.Get(mode).waveBonusScale);

        /// <summary>Cash for destroying <paramref name="kind"/> in a game of <paramref name="mode"/> (at least 1).</summary>
        public static int KillReward(TD_EnemyKind kind, TD_Difficulty mode) => Mathf.Max(1, Mathf.RoundToInt(Enemy(kind).reward * TD_Modes.Get(mode).rewardScale));

        /// <summary>Base health a win needs for three stars, and for two.</summary>
        public const int ThreeStarHealth = 80, TwoStarHealth = 40;

        /// <summary>Stars for holding a game with <paramref name="baseHealth"/> left: 3 at <see cref="ThreeStarHealth"/>+, 2 at <see cref="TwoStarHealth"/>+, 1 for any win, 0 for a loss.</summary>
        public static int Stars(int baseHealth) => baseHealth >= ThreeStarHealth ? 3 : baseHealth >= TwoStarHealth ? 2 : baseHealth > 0 ? 1 : 0;

        public const int MaxStars = 3;

        /// <summary>Whether a hit of <paramref name="raw"/> damage bounces off a shield (and so does nothing until it breaks).</summary>
        public static bool BouncesOffShields(float raw) => raw < ShieldBlockBelow;

        /// <summary>
        /// Share of a game's waves a player must have been in for its win to count (Hard unlock, wins, stars,
        /// the win challenges): someone who joins on wave 18 of 20 did not win it.
        /// </summary>
        public const float WinShare = 0.5f;

        /// <summary>Whether a win counts for a player whose game began on <paramref name="joinedWave"/> of <paramref name="waves"/>.</summary>
        public static bool WinCounts(int joinedWave, int waves) => waves - Mathf.Max(1, joinedWave) + 1 >= Mathf.CeilToInt(waves * WinShare);

        /// <summary>The last wave a player can join on and still have the win count.</summary>
        public static int LastWinJoinWave(int waves) => waves + 1 - Mathf.CeilToInt(waves * WinShare);

        public static Vector3 EnemyPosition(TD_EnemyKind kind, float distance, out Vector3 forward) {
            Vector3 p = LaneTrack.Evaluate(distance, out forward);
            p.y += Altitude(kind);
            return p;
        }

        /// <summary>How high above the road an enemy travels (0 for ground units).</summary>
        public static float Altitude(TD_EnemyKind kind) =>
            kind == TD_EnemyKind.SkyFortress ? FortressAltitude : Enemy(kind).flying ? FlyHeight : 0f;

        public static Vector3 EnemyPosition(TD_EnemyKind kind, float distance) => EnemyPosition(kind, distance, out _);

        /// <summary>
        /// Where the simulation measures splash, flak and chain distances: every flyer at <see cref="FlyHeight"/>.
        /// The Sky Fortress only looks higher (<see cref="Altitude"/>), so it is as easy to reach as any other flyer.
        /// </summary>
        public static Vector3 CombatPosition(TD_EnemyKind kind, float distance) {
            Vector3 p = LaneTrack.Evaluate(distance);
            if (Enemy(kind).flying) p.y += FlyHeight;
            return p;
        }

        public static bool IsBossWave(int wave) => wave >= BossEvery && wave % BossEvery == 0;

        /// <summary>
        /// The groups of wave <paramref name="wave"/> (1-based), spawned in order. Waves past 20 (Endless)
        /// keep the same formulas, so the army keeps growing; every tenth wave brings more Heavy Tanks.
        /// Each enemy type answers a lazy build: shields and armour beat weak fast guns, medics beat slow
        /// damage, carriers and drone swarms beat single-target towers and ground-only splash.
        /// </summary>
        public static List<TD_SpawnGroup> Wave(int wave) {
            var groups = new List<TD_SpawnGroup>();
            void Add(TD_EnemyKind kind, int count, float spacing, float delay = 0f) {
                if (count > 0) groups.Add(new TD_SpawnGroup { kind = kind, count = count, spacing = spacing, delay = delay });
            }
            Add(TD_EnemyKind.Scout, 4 + wave, Mathf.Max(0.5f, 1.2f - wave * 0.03f));
            // Tanks come in pairs of waves; the waves where the tank count holds get two extra APCs, so
            // the ground army grows every wave instead of in steps.
            int tanks = wave >= 6 ? (wave - 4) / 2 : 0;
            if (wave >= 3) Add(TD_EnemyKind.Apc, wave - 2 + (tanks > 0 && wave % 2 == 1 ? 2 : 0), 1.6f, 2f);
            // Shield tanks from wave 6: Gunners (at any level, without Veteran Crews) and Frost cannot touch them until the shield breaks.
            if (wave >= 6) Add(TD_EnemyKind.Shield, 1 + (wave - 6) / 3, 2.2f, 2f);
            Add(TD_EnemyKind.Tank, tanks, 3f, 3f);
            // Medics ride right behind the tanks (they are faster, so they catch up) and keep them topped up.
            if (wave >= 7 && wave % 2 == 1) Add(TD_EnemyKind.Medic, 1 + (wave - 7) / 3, 1.2f, 0.6f);
            if (wave % 4 == 0) Add(TD_EnemyKind.Chopper, 2 + wave / 3, 1.8f, 2f);
            // Carriers burst into drones when destroyed, so killing them late lets a swarm loose near the base.
            if (wave >= 11) Add(TD_EnemyKind.Carrier, 1 + (wave - 11) / 2, 2.6f, 2f);
            // Drone swarms: fast and flying, from wave 9 every fourth wave, and every odd wave from 15.
            if (wave >= 9 && (wave % 4 == 1 || (wave >= 15 && wave % 2 == 1))) Add(TD_EnemyKind.Drone, 8 + (wave - 9) * 2, 0.32f, 1.5f);
            // A second, faster scout rush grows from wave 8 on (no sudden jump at any wave).
            if (wave >= 8) Add(TD_EnemyKind.Scout, (wave - 7) * 2, 0.45f, 1f);
            // Raiders (very fast, light armour) from wave 5 every third wave: they reach the base before slow towers can aim.
            if (wave >= 5 && wave % 3 == 2) Add(TD_EnemyKind.Raider, 3 + (wave - 5) / 2, 0.7f, 1f);
            // Armoured gunships from wave 12 every fourth wave: only air towers with punch hurt them.
            if (wave >= 12 && wave % 4 == 0) Add(TD_EnemyKind.Gunship, 1 + (wave - 12) / 4, 3f, 3f);
            // Juggernauts (a shielded heavy) from wave 13 on, one more every fourth wave (Endless keeps adding them).
            if (wave >= 13) Add(TD_EnemyKind.Juggernaut, 1 + (wave - 13) / 4, 5f, 4f);
            // Jammers from wave 9 every third wave, riding with the heavy armour so the towers they silence are needed most.
            if (wave >= 9 && wave % 3 == 0) Add(TD_EnemyKind.Jammer, 1 + (wave - 9) / 6, 3.5f, 1.5f);
            if (IsBossWave(wave)) {
                int fortresses = wave % FortressEvery == 0 ? wave / FortressEvery : 0;
                Add(TD_EnemyKind.Boss, wave / BossEvery - fortresses, 8f, 4f);
                // The fortress comes last, behind the tanks, so its drones launch over a defence already busy.
                Add(TD_EnemyKind.SkyFortress, fortresses, 10f, 6f);
            }
            return groups;
        }

        static readonly Dictionary<int, int[]> waveCounts = new();
        static readonly int[] noEnemies = new int[System.Enum.GetValues(typeof(TD_EnemyKind)).Length];

        /// <summary>
        /// Enemies of each kind (index = <see cref="TD_EnemyKind"/>) in <paramref name="wave"/>, computed once
        /// per wave and shared: callers must not modify the array. Below wave 1 it is all zeros.
        /// </summary>
        public static int[] WaveCounts(int wave) {
            if (wave < 1) return noEnemies;
            if (waveCounts.TryGetValue(wave, out int[] cached)) return cached;
            var counts = new int[Enemies.Length];
            foreach (var g in Wave(wave)) counts[(int)g.kind] += g.count;
            return waveCounts[wave] = counts;
        }

        /// <summary>Enemies in <paramref name="wave"/>, including the drones its carriers release and its fortresses launch.</summary>
        public static int EnemyCount(int wave) {
            int n = 0;
            int[] counts = WaveCounts(wave);
            for (int i = 0; i < counts.Length; i++) n += counts[i] * (1 + Enemies[i].splits + Enemies[i].DeployedTotal);
            return n;
        }

        public static bool HasBoss(int wave) => WaveCounts(wave)[(int)TD_EnemyKind.Boss] > 0;

        static int[] firstWaves;

        /// <summary>The first wave <paramref name="kind"/> comes in (from the wave plan; 0 = never in a 20-wave game).</summary>
        public static int FirstWave(TD_EnemyKind kind) {
            if (firstWaves == null) {
                var first = new int[Enemies.Length];
                for (int wave = WaveCount; wave >= 1; wave--) {
                    int[] counts = WaveCounts(wave);
                    for (int i = 0; i < counts.Length; i++)
                        if (counts[i] > 0) first[i] = wave;
                }
                firstWaves = first;
            }
            return firstWaves[(int)kind];
        }

        /// <summary>Whether <paramref name="wave"/> is the first with <paramref name="kind"/> in it (a new enemy to introduce; never wave 1).</summary>
        public static bool IsNew(TD_EnemyKind kind, int wave) => wave > 1 && FirstWave(kind) == wave;
    }
}
