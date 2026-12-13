using System.Collections.Generic;
using UnityEngine;

namespace Universes.UniverseData.tower_defense {
    /// <summary>A tower on a pad, as the server simulates it.</summary>
    public sealed class TD_SimTower {
        public byte slot;
        public TD_TowerKind kind;
        public int level = 1;
        public float cooldown;
        /// <summary>The builder's id (a connection's client id on the server); -1 for none.</summary>
        public int owner = -1;
        /// <summary>The builder's perks, fixed when it was built.</summary>
        public TD_TowerPerks perks = TD_TowerPerks.None;
        /// <summary>Cash spent on it so far (build plus upgrades, after discounts).</summary>
        public int spent;
        /// <summary>Which enemy in range it shoots (players can change it).</summary>
        public TD_TargetMode target;
        /// <summary>Enemies it destroyed this game.</summary>
        public int kills;
        /// <summary>Health and shield it took off enemies this game (overkill not counted).</summary>
        public float damageDealt;
        /// <summary>Its elite form once specialised at level 3 (<see cref="TD_Elites"/>).</summary>
        public TD_TowerPath path;

        public TD_EliteStats Elite => TD_Elites.Get(kind, path);

        public int Refund => Mathf.RoundToInt(spent * perks.refundRate);
    }

    /// <summary>An enemy destroyed (or a shield broken) and who did it.</summary>
    public struct TD_Kill {
        public ushort enemy;
        public TD_EnemyKind kind;
        /// <summary>The tower's pad, or -1 for an ability.</summary>
        public int slot;
        /// <summary>The tower's builder or the ability's caster (-1 for none).</summary>
        public int owner;
        public int reward;
    }

    /// <summary>What happened since the events were last cleared: what clients draw and the server counts.</summary>
    public sealed class TD_SimEvents {
        public readonly List<TD_Shot> shots = new();
        /// <summary>Enemies destroyed (by towers or abilities).</summary>
        public readonly List<ushort> killed = new();
        /// <summary>Enemies that reached the base.</summary>
        public readonly List<ushort> leaked = new();
        /// <summary>Enemies a medic healed.</summary>
        public readonly List<ushort> healed = new();
        /// <summary>Who destroyed what, for rewards, stats and challenges.</summary>
        public readonly List<TD_Kill> kills = new();
        /// <summary>Who broke which shield.</summary>
        public readonly List<TD_Kill> shieldBreaks = new();
        /// <summary>Enemies that launched drones (a Sky Fortress).</summary>
        public readonly List<ushort> deployed = new();
        /// <summary>Base health lost to leaks.</summary>
        public int baseDamage;
        /// <summary>Cash paid for kills.</summary>
        public int cashEarned;

        public bool Any => shots.Count > 0 || killed.Count > 0 || leaked.Count > 0 || healed.Count > 0 || deployed.Count > 0;

        public void Clear() {
            shots.Clear(); killed.Clear(); leaked.Clear(); healed.Clear(); kills.Clear(); shieldBreaks.Clear(); deployed.Clear();
            baseDamage = 0;
            cashEarned = 0;
        }
    }

    /// <summary>What a build, upgrade or specialisation did (server side only; not on the wire).</summary>
    public enum TD_BuildResult : byte {
        Built, Upgraded, MaxLevel, NoCash, BadSlot,
        /// <summary>A level 3 tower became an elite form.</summary>
        Specialised,
        /// <summary>The tower is at level 3: the next step is a specialisation, which needs a path.</summary>
        NeedsPath,
    }

    /// <summary>
    /// One game of tower defense without any networking: the purse, the base, the towers on their pads,
    /// the wave's spawn schedule, enemy movement, targeting, damage, shields, medics, carriers and the
    /// players' abilities. The server runner owns one and broadcasts what it does; tests and the balance
    /// bots play whole games with it.
    /// </summary>
    public sealed class TD_Simulation {
        struct Spawn {
            public float time;
            public TD_EnemyKind kind;
        }

        /// <summary>An airstrike called but not landed yet (the jet is on its way).</summary>
        struct PendingStrike {
            public float time, distance;
            public int owner;
            /// <summary>Its share of full damage (<see cref="TD_Abilities.RepeatScale"/>).</summary>
            public float scale;
        }

        readonly List<Spawn> schedule = new();
        readonly List<PendingStrike> strikes = new();
        readonly List<TD_SimEnemy> chainHits = new();
        int nextSpawn, strikesThisWave, empsThisWave;
        /// <summary>A Jammer is on the road this tick (only then does each tower check whether it is jammed).</summary>
        bool checkJam;
        float waveStart;
        ushort nextId = 1;

        public readonly List<TD_SimEnemy> Enemies = new();
        /// <summary>The tower on each pad (index = slot), or null.</summary>
        public readonly TD_SimTower[] Towers = new TD_SimTower[TD_Rules.MaxSlots];
        public readonly TD_SimEvents Events = new();

        public TD_Difficulty Mode { get; private set; }
        public TD_ModeStats ModeStats => TD_Modes.Get(Mode);
        /// <summary>The day's twist on this game (<see cref="TD_Daily"/>).</summary>
        public TD_Modifier Modifier { get; private set; }
        public TD_ModifierStats ModifierStats => TD_Daily.Get(Modifier);
        public int Cash { get; set; }
        public int BaseHealth { get; set; }
        /// <summary>The wave being fought or about to be (0 before wave 1).</summary>
        public int Wave { get; private set; }
        /// <summary>Simulation clock in seconds (runs faster under fast forward).</summary>
        public float Time { get; private set; }

        public TD_Simulation(TD_Difficulty mode = TD_Difficulty.Normal, TD_Modifier modifier = TD_Modifier.None) => Reset(mode, modifier);

        /// <summary>A fresh game of <paramref name="mode"/> under <paramref name="modifier"/>: its starting cash, a full base, no towers or enemies.</summary>
        public void Reset(TD_Difficulty mode, TD_Modifier modifier = TD_Modifier.None) {
            Mode = TD_Modes.IsValid(mode) ? mode : TD_Difficulty.Normal;
            Modifier = TD_Daily.IsValid(modifier) ? modifier : TD_Modifier.None;
            Cash = TD_Daily.StartCash(Mode, Modifier);
            BaseHealth = TD_Rules.BaseHealth;
            Wave = 0;
            Time = 0f;
            OverclockUntil = 0f;
            napalm = default;
            Enemies.Clear();
            schedule.Clear();
            strikes.Clear();
            nextSpawn = 0;
            System.Array.Clear(Towers, 0, Towers.Length);
            Events.Clear();
        }

        /// <summary>Waves to win (0 in Endless).</summary>
        public int WaveCount => ModeStats.waveCount;
        public bool Endless => ModeStats.Endless;
        public bool Defeated => BaseHealth <= 0;
        public int PendingSpawns => schedule.Count - nextSpawn;
        /// <summary>
        /// Enemies still to beat this wave: those to spawn, those on the road, and the ones the road's enemies will
        /// still let loose (a carrier's drones, a fortress's launches left), so the count only ever falls and
        /// starts at <see cref="TD_Rules.EnemyCount"/>.
        /// </summary>
        public int EnemiesLeft {
            get {
                int left = 0;
                for (int i = nextSpawn; i < schedule.Count; i++) left += Carried(schedule[i].kind, TD_Rules.Enemy(schedule[i].kind).deployTimes);
                foreach (var e in Enemies) left += Carried(e.kind, e.deploysLeft);
                return left;
            }
        }

        /// <summary>One enemy of <paramref name="kind"/> plus what it releases on death and its <paramref name="launches"/> deploys.</summary>
        static int Carried(TD_EnemyKind kind, int launches) {
            var stats = TD_Rules.Enemy(kind);
            return 1 + stats.splits + launches * stats.deploy;
        }
        public bool WaveCleared => PendingSpawns == 0 && Enemies.Count == 0;
        /// <summary>The game is won once the last wave of a non-endless mode is cleared.</summary>
        public bool IsLastWave => !Endless && Wave >= WaveCount;

        // ---------------------------------------------------------------- waves

        /// <summary>Starts <paramref name="wave"/>: lays out its spawn schedule from the wave plan.</summary>
        public void StartWave(int wave) {
            Wave = wave;
            schedule.Clear();
            strikes.Clear(); // a strike still in the air when the last wave ended hits nothing
            nextSpawn = 0;
            strikesThisWave = empsThisWave = 0;
            waveStart = Time;
            float t = 0f;
            foreach (var group in TD_Rules.Wave(wave)) {
                t += group.delay;
                for (int i = 0; i < group.count; i++) {
                    schedule.Add(new Spawn { time = t, kind = group.kind });
                    t += group.spacing;
                }
            }
        }

        /// <summary>Pays the end-of-wave bonus for the current wave and returns it.</summary>
        public int PayWaveBonus() {
            int bonus = TD_Daily.WaveBonus(Wave, Mode, Modifier);
            Cash += bonus;
            return bonus;
        }

        /// <summary>Health scale of enemies spawned now.</summary>
        public float HealthScale => TD_Daily.HealthScale(Mathf.Max(1, Wave), Mode, Modifier);

        /// <summary>Puts an enemy on the road (also used by probes and tests).</summary>
        public TD_SimEnemy AddEnemy(TD_EnemyKind kind, float distance = 0f, float healthScale = -1f) {
            var stats = TD_Rules.Enemy(kind);
            float hp = stats.health * (healthScale > 0f ? healthScale : HealthScale);
            var e = new TD_SimEnemy {
                id = nextId++, kind = kind, distance = distance, health = hp, maxHealth = hp, maxShield = hp * stats.shield,
                deploysLeft = stats.deployTimes, nextDeploy = Time + stats.deployEvery,
            };
            e.shield = e.maxShield;
            if (nextId == 0) nextId = 1;
            Enemies.Add(e);
            return e;
        }

        // ---------------------------------------------------------------- simulation

        /// <summary>Advances the game <paramref name="dt"/> simulation seconds; what happens lands in <see cref="Events"/>.</summary>
        public void Tick(float dt) {
            if (dt <= 0f || Defeated) return;
            Time += dt;
            while (nextSpawn < schedule.Count && schedule[nextSpawn].time <= Time - waveStart) AddEnemy(schedule[nextSpawn++].kind);
            TD_Battle.Heal(Enemies, dt, Events.healed);
            BurnRoad(dt);
            int leak = TD_Battle.Advance(Enemies, dt, Time, Events.leaked, ModifierStats.speedScale);
            Deploy();
            if (leak > 0) {
                BaseHealth = Mathf.Max(0, BaseHealth - leak);
                Events.baseDamage += leak;
            }
            for (int i = strikes.Count - 1; i >= 0; i--) {
                if (strikes[i].time > Time) continue;
                StrikeAt(strikes[i].distance, strikes[i].owner, strikes[i].scale);
                strikes.RemoveAt(i);
            }
            checkJam = AnyJammer();
            foreach (var tower in Towers)
                if (tower != null) Fire(tower, dt);
        }

        /// <summary>Airstrikes called and still on their way.</summary>
        public int PendingStrikes => strikes.Count;

        // ---------------------------------------------------------------- napalm and jamming

        /// <summary>Napalm burning on the road: until when, over which stretch, how hard and whose it is.</summary>
        struct Burn {
            public float until, from, to, dps;
            public int owner;
        }

        Burn napalm;

        /// <summary>Whether Napalm is burning now.</summary>
        public bool Burning => Time < napalm.until;

        /// <summary>
        /// Napalm: the last stretch of road before the base (<see cref="TD_Abilities.NapalmStretch"/>) burns every ground
        /// enemy on it for <paramref name="seconds"/>, at <paramref name="dps"/> a second (through armour, shields and
        /// the shield bounce rule). A second call while it burns restarts it at the stronger of the two.
        /// </summary>
        public void Napalm(int owner, float dps, float seconds) {
            Vector2 stretch = TD_Abilities.NapalmStretch();
            if (Burning) dps = Mathf.Max(dps, napalm.dps);
            napalm = new Burn { until = Time + seconds, from = stretch.x, to = stretch.y, dps = dps, owner = owner };
        }

        void BurnRoad(float dt) {
            if (!Burning) return;
            for (int i = Enemies.Count - 1; i >= 0; i--) {
                if (i >= Enemies.Count) continue;
                var e = Enemies[i];
                if (!e.Flying && e.distance >= napalm.from && e.distance <= napalm.to)
                    Hit(-1, napalm.owner, e, napalm.dps * dt, true, ignoreBlock: true);
            }
        }

        /// <summary>
        /// Whether a Jammer is silencing the tower on <paramref name="slot"/>: one on the road (not stunned) within its
        /// jam radius of the cell. Support buildings are never jammed (they have no gun to silence).
        /// </summary>
        public bool Jammed(int slot) {
            var tower = IsSlot(slot) ? Towers[slot] : null;
            if (tower == null || !TD_Rules.Tower(tower.kind).Fires) return false;
            Vector2 at = Flat(TD_Rules.Slots[slot]);
            foreach (var e in Enemies) {
                float jam = TD_Rules.Enemy(e.kind).jam;
                if (jam <= 0f || Time < e.stunUntil) continue;
                if ((Flat(TD_Rules.LaneTrack.Evaluate(e.distance)) - at).sqrMagnitude <= jam * jam) return true;
            }
            return false;
        }

        bool AnyJammer() {
            foreach (var e in Enemies)
                if (TD_Rules.Jams(e.kind)) return true;
            return false;
        }

        // ---------------------------------------------------------------- support buildings

        /// <summary>Team cash every Supply Depot pays at the end of a wave, per slot (0 for other towers).</summary>
        public int Income(int slot) {
            var tower = IsSlot(slot) ? Towers[slot] : null;
            return tower == null ? 0 : TD_Elites.Income(tower.kind, tower.level, tower.path);
        }

        /// <summary>Pays every Supply Depot's income into the purse and returns the total (each depot's owner is in <paramref name="byOwner"/> when given).</summary>
        public int PayIncome(Dictionary<int, int> byOwner = null) {
            int total = 0;
            for (int slot = 0; slot < Towers.Length; slot++) {
                int income = Income(slot);
                if (income <= 0) continue;
                total += income;
                if (byOwner != null) {
                    byOwner.TryGetValue(Towers[slot].owner, out int sum);
                    byOwner[Towers[slot].owner] = sum + income;
                }
            }
            Cash += total;
            return total;
        }

        /// <summary>
        /// The strongest Command Post aura (a damage share) over the tower on <paramref name="slot"/>: the best of every
        /// support building whose range reaches the cell (auras never stack). 0 for none.
        /// </summary>
        public float AuraBonus(int slot) {
            if (!IsSlot(slot)) return 0f;
            Vector2 at = Flat(TD_Rules.Slots[slot]);
            float best = 0f;
            foreach (var post in Towers) {
                if (post == null || post.slot == slot) continue;
                float aura = post.Elite.auraDamage;
                if (aura <= best) continue;
                float range = TD_Elites.Range(post.kind, post.level, post.path, Modifier);
                if ((Flat(TD_Rules.Slots[post.slot]) - at).sqrMagnitude <= range * range) best = aura;
            }
            return best;
        }

        /// <summary>
        /// Enemies that launch drones (a Sky Fortress) do so on their timer, the flight spread out just behind
        /// them. A stunned launcher holds its drones until it wakes (EMP buys time against it too).
        /// </summary>
        void Deploy() {
            for (int i = Enemies.Count - 1; i >= 0; i--) {
                var e = Enemies[i];
                if (e.deploysLeft <= 0 || Time < e.nextDeploy || Time < e.stunUntil) continue;
                var stats = TD_Rules.Enemy(e.kind);
                e.deploysLeft--;
                e.nextDeploy = Time + stats.deployEvery;
                for (int d = 0; d < stats.deploy; d++) AddEnemy(stats.deployKind, Mathf.Max(0f, e.distance - (d + 1) * TD_Rules.SplitSpacing));
                Events.deployed.Add(e.id);
            }
        }

        static Vector2 Flat(Vector3 p) => new(p.x, p.z);

        bool InRange(TD_SimTower tower, TD_SimEnemy e, float range) {
            if (!TD_Rules.CanHit(tower.kind, e.kind)) return false;
            float d2 = (Flat(TD_Rules.LaneTrack.Evaluate(e.distance)) - Flat(TD_Rules.Slots[tower.slot])).sqrMagnitude;
            float min = TD_Rules.Tower(tower.kind).minRange;
            return d2 <= range * range && d2 >= min * min;
        }

        /// <summary>
        /// Picks a target in range by the tower's <see cref="TD_SimTower.target"/> mode. Frost first looks for
        /// enemies it can still slow (not shielded, not already slowed), so it spreads its chill instead of
        /// re-freezing one enemy.
        /// </summary>
        TD_SimEnemy Target(TD_SimTower tower) {
            float range = TD_Elites.Range(tower.kind, tower.level, tower.path, Modifier) * (1f + tower.perks.rangeBonus);
            Vector2 at = Flat(TD_Rules.Slots[tower.slot]);
            TD_SimEnemy target = null;
            float targetSqr = 0f;
            bool frost = tower.kind == TD_TowerKind.Frost;
            foreach (var e in Enemies) {
                if (!InRange(tower, e, range)) continue;
                float sqr = (Flat(TD_Rules.LaneTrack.Evaluate(e.distance)) - at).sqrMagnitude;
                if (target == null || Better(tower, frost, e, target, sqr, targetSqr)) {
                    target = e;
                    targetSqr = sqr;
                }
            }
            return target;
        }

        bool Better(TD_SimTower tower, bool frost, TD_SimEnemy e, TD_SimEnemy current, float sqr, float currentSqr) {
            if (frost) {
                bool open = !e.Shielded && Time >= e.slowUntil, currentOpen = !current.Shielded && Time >= current.slowUntil;
                if (open != currentOpen) return open;
            }
            return TD_Targeting.Prefers(tower.target, e, current, sqr, currentSqr);
        }

        /// <summary>Sets what the tower on <paramref name="slot"/> shoots at; false when the pad is empty or the mode unknown.</summary>
        public bool SetTarget(int slot, TD_TargetMode mode) {
            var tower = IsSlot(slot) ? Towers[slot] : null;
            if (tower == null || !TD_Targeting.IsValid(mode)) return false;
            tower.target = mode;
            return true;
        }

        /// <summary>Simulation time until which every tower fires faster (Overclock).</summary>
        public float OverclockUntil { get; private set; }

        /// <summary>Whether Overclock is running.</summary>
        public bool Overclocked => Time < OverclockUntil;

        /// <summary>
        /// Overclock: every tower fires <see cref="TD_AbilityStats.amount"/> times faster for
        /// <paramref name="seconds"/> (the caster's rank decides). A second call only extends the time; it never stacks.
        /// </summary>
        public void Overclock(float seconds) => OverclockUntil = Mathf.Max(OverclockUntil, Time + seconds);

        /// <summary>Repair: restores <paramref name="amount"/> base health (never above the maximum). Returns the health actually restored.</summary>
        public int Repair(int amount) {
            int before = BaseHealth;
            if (before <= 0) return 0;
            BaseHealth = Mathf.Min(TD_Rules.BaseHealth, before + amount);
            return BaseHealth - before;
        }

        void Fire(TD_SimTower tower, float dt) {
            if (!TD_Rules.Tower(tower.kind).Fires) return;
            tower.cooldown -= dt;
            if (tower.cooldown > 0f) return;
            // A jammed tower holds its shot (loaded, so it fires the moment the Jammer is gone).
            if (checkJam && Jammed(tower.slot)) { tower.cooldown = 0f; return; }
            var target = Target(tower);
            if (target == null) { tower.cooldown = 0f; return; }
            tower.cooldown = 1f / (TD_Elites.FireRate(tower.kind, tower.level, tower.path, Modifier) * (1f + tower.perks.fireRateBonus) * (Overclocked ? TD_Abilities.Get(TD_Ability.Overclock).amount : 1f));
            var stats = TD_Rules.Tower(tower.kind);
            var elite = tower.Elite;
            float raw = TD_Elites.Damage(tower.kind, tower.level, tower.path) * tower.perks.damageScale * (1f + AuraBonus(tower.slot));
            int shot = Events.shots.Count;
            Events.shots.Add(new TD_Shot { slot = tower.slot, enemy = target.id });
            if (stats.slow > 0f && !target.Shielded) {
                target.slowUntil = Time + TD_Rules.SlowSeconds;
                target.slowFactor = TD_Elites.SlowFactor(tower.kind, tower.level, tower.path);
                if (elite.brittle) target.brittleUntil = target.slowUntil;
            }
            float splash = TD_Elites.Splash(tower.kind, tower.path);
            if (splash > 0f) Splash(tower, target, raw, splash);
            else if (stats.chain > 0) Chain(tower, target, raw, shot);
            else {
                bool flying = target.Flying;
                Vector3 at = TD_Rules.CombatPosition(target.kind, target.distance);
                MarkBlocked(shot, HitAndStun(tower, target, flying ? raw * elite.airDamageScale : raw, TD_Rules.Pierces(tower.kind)));
                if (flying && elite.airBurst > 0f) AirBurst(tower, target, at, raw * elite.airDamageScale, elite.airBurst);
            }
        }

        /// <summary>A tower's hit plus its elite stun (on an enemy the hit did not destroy).</summary>
        TD_HitResult HitAndStun(TD_SimTower tower, TD_SimEnemy e, float raw, bool pierce) {
            var result = Hit(tower.slot, tower.owner, e, raw, pierce);
            float stun = TD_Elites.Stun(tower.kind, tower.path, e.kind);
            if (stun > 0f && result is TD_HitResult.Health or TD_HitResult.Shield or TD_HitResult.ShieldBroken)
                e.stunUntil = Mathf.Max(e.stunUntil, Time + stun);
            return result;
        }

        /// <summary>Flak: every other flyer within <paramref name="radius"/> of the burst takes the splash share of the hit.</summary>
        void AirBurst(TD_SimTower tower, TD_SimEnemy target, Vector3 at, float raw, float radius) {
            for (int i = Enemies.Count - 1; i >= 0; i--) {
                if (i >= Enemies.Count) continue;
                var e = Enemies[i];
                if (e == target || !e.Flying) continue;
                if ((TD_Rules.CombatPosition(e.kind, e.distance) - at).sqrMagnitude <= radius * radius)
                    Hit(tower.slot, tower.owner, e, raw * TD_Rules.SplashFalloff, false);
            }
        }

        /// <summary>Flags shot <paramref name="index"/> as bounced off a shield, so the client can show that it did nothing.</summary>
        void MarkBlocked(int index, TD_HitResult result) {
            if (result != TD_HitResult.Blocked || index < 0 || index >= Events.shots.Count) return;
            var shot = Events.shots[index];
            shot.blocked = true;
            Events.shots[index] = shot;
        }

        void Splash(TD_SimTower tower, TD_SimEnemy target, float raw, float radius) {
            Vector3 centre = TD_Rules.LaneTrack.Evaluate(target.distance);
            for (int i = Enemies.Count - 1; i >= 0; i--) { // backwards: a kill removes the enemy
                if (i >= Enemies.Count) continue;
                var e = Enemies[i];
                if (!e.Flying && (TD_Rules.LaneTrack.Evaluate(e.distance) - centre).sqrMagnitude <= radius * radius)
                    HitAndStun(tower, e, raw * (e == target ? 1f : TD_Rules.SplashFalloff), false);
            }
        }

        /// <summary>Hits the target, then jumps to the nearest enemy not hit yet, losing <see cref="TD_Rules.ChainFalloff"/> each jump.</summary>
        void Chain(TD_SimTower tower, TD_SimEnemy first, float raw, int shot) {
            chainHits.Clear();
            int targets = TD_Elites.ChainTargets(tower.kind, tower.level, tower.path);
            var current = first;
            for (int jump = 0; jump < targets && current != null; jump++) {
                chainHits.Add(current);
                Vector3 at = TD_Rules.CombatPosition(current.kind, current.distance);
                MarkBlocked(shot, HitAndStun(tower, current, raw, false));
                raw *= TD_Rules.ChainFalloff;
                if (jump + 1 >= targets) break;
                TD_SimEnemy next = null;
                float best = TD_Rules.ChainRange * TD_Rules.ChainRange;
                foreach (var e in Enemies) {
                    if (chainHits.Contains(e)) continue;
                    float d2 = (TD_Rules.CombatPosition(e.kind, e.distance) - at).sqrMagnitude;
                    if (d2 <= best) { best = d2; next = e; }
                }
                shot = -1;
                if (next != null) {
                    shot = Events.shots.Count;
                    Events.shots.Add(new TD_Shot { slot = tower.slot, enemy = next.id, from = current.id });
                }
                current = next;
            }
        }

        /// <summary>One hit, its reward, its shield break and, for a carrier, the drones it releases.</summary>
        TD_HitResult Hit(int slot, int owner, TD_SimEnemy e, float raw, bool pierce, bool ignoreBlock = false) {
            float distance = e.distance, before = e.health + e.shield;
            if (Time < e.brittleUntil) raw *= 1f + TD_Elites.BrittleBonus;
            var result = TD_Battle.Strike(Enemies, e, raw, pierce, Events.killed, ignoreBlock);
            var tower = IsSlot(slot) ? Towers[slot] : null;
            if (tower != null) {
                tower.damageDealt += Mathf.Max(0f, before - (result == TD_HitResult.Killed ? 0f : e.health + e.shield));
                if (result == TD_HitResult.Killed) tower.kills++;
            }
            if (result == TD_HitResult.ShieldBroken)
                Events.shieldBreaks.Add(new TD_Kill { enemy = e.id, kind = e.kind, slot = slot, owner = owner });
            if (result != TD_HitResult.Killed) return result;
            int reward = TD_Daily.KillReward(e.kind, Mode, Modifier);
            if (tower != null && tower.perks.bountyBonus > 0f) reward = Mathf.RoundToInt(reward * (1f + tower.perks.bountyBonus));
            Cash += reward;
            Events.cashEarned += reward;
            Events.kills.Add(new TD_Kill { enemy = e.id, kind = e.kind, slot = slot, owner = owner, reward = reward });
            int splits = TD_Rules.Enemy(e.kind).splits;
            for (int i = 0; i < splits; i++) AddEnemy(TD_EnemyKind.Drone, Mathf.Max(0f, distance - i * TD_Rules.SplitSpacing));
            return result;
        }

        // ---------------------------------------------------------------- abilities

        /// <summary>
        /// Bombs the enemy furthest along the road and everything within the strike radius of it (ground
        /// and air; bombs ignore the shield bounce rule). False when the road is empty.
        /// </summary>
        public bool Airstrike(int owner, out float distance) => CallAirstrike(owner, 0f, out distance, out _);

        /// <summary>
        /// Calls an airstrike that lands <paramref name="delay"/> simulation seconds from now (the jet's
        /// flight), aimed where the lead enemy will be by then. <paramref name="distance"/> is that point
        /// on the road; <paramref name="inRadius"/> how many enemies are around it now. False (nothing
        /// called) when the road is empty.
        /// </summary>
        public bool CallAirstrike(int owner, float delay, out float distance, out int inRadius) {
            distance = 0f;
            inRadius = 0;
            TD_SimEnemy lead = null;
            foreach (var e in Enemies)
                if (lead == null || e.distance > lead.distance) lead = e;
            if (lead == null) return false;
            delay = Mathf.Max(0f, delay);
            distance = Mathf.Min(TD_Rules.LaneTrack.Length, lead.distance + TD_Daily.Speed(lead.kind, Modifier) * lead.Slow(Time) * delay);
            inRadius = InStrikeRadius(distance);
            float scale = TD_Abilities.RepeatScale(strikesThisWave++);
            if (delay <= 0f) StrikeAt(distance, owner, scale);
            else strikes.Add(new PendingStrike { time = Time + delay, distance = distance, owner = owner, scale = scale });
            return true;
        }

        int InStrikeRadius(float distance) {
            float radius = TD_Abilities.Get(TD_Ability.Airstrike).radius;
            Vector2 centre = Flat(TD_Rules.LaneTrack.Evaluate(distance));
            int count = 0;
            foreach (var e in Enemies)
                if ((Flat(TD_Rules.LaneTrack.Evaluate(e.distance)) - centre).sqrMagnitude <= radius * radius) count++;
            return count;
        }

        /// <summary>Airstrikes called so far this wave (each after the first hits softer, see <see cref="TD_Abilities.RepeatScale"/>).</summary>
        public int StrikesThisWave => strikesThisWave;
        /// <summary>EMPs fired so far this wave (each after the first stuns for less time).</summary>
        public int EmpsThisWave => empsThisWave;

        void StrikeAt(float distance, int owner, float strikeScale) {
            var stats = TD_Abilities.Get(TD_Ability.Airstrike);
            float damage = TD_Abilities.StrikeDamage(Mathf.Max(1, Wave), Mode) * ModifierStats.healthScale * strikeScale;
            Vector2 centre = Flat(TD_Rules.LaneTrack.Evaluate(distance));
            for (int i = Enemies.Count - 1; i >= 0; i--) {
                if (i >= Enemies.Count) continue; // a carrier's drones were added, or several left at once
                var e = Enemies[i];
                if ((Flat(TD_Rules.LaneTrack.Evaluate(e.distance)) - centre).sqrMagnitude <= stats.radius * stats.radius)
                    Hit(-1, owner, e, damage, false, ignoreBlock: true);
            }
        }

        /// <summary>Stuns every enemy on the road and strips every shield. Returns how many it caught.</summary>
        public int Emp(int owner) {
            if (Enemies.Count == 0) return 0;
            float until = Time + TD_Abilities.Get(TD_Ability.Emp).stunSeconds * TD_Abilities.RepeatScale(empsThisWave++);
            foreach (var e in Enemies) {
                e.stunUntil = Mathf.Max(e.stunUntil, until);
                if (!e.Shielded) continue;
                e.shield = 0f;
                Events.shieldBreaks.Add(new TD_Kill { enemy = e.id, kind = e.kind, slot = -1, owner = owner });
            }
            return Enemies.Count;
        }

        // ---------------------------------------------------------------- building

        public static bool IsSlot(int slot) => slot >= 0 && slot < TD_Rules.Slots.Length;

        /// <summary>
        /// Builds <paramref name="kind"/> on an empty pad, or upgrades the tower already there (its own kind;
        /// <paramref name="perks"/>' discount is the buyer's). <paramref name="cost"/> is the price paid or needed.
        /// </summary>
        public TD_BuildResult Build(int slot, TD_TowerKind kind, int owner, TD_TowerPerks perks, out int cost) {
            cost = 0;
            if (!IsSlot(slot) || (int)kind >= TD_Rules.Towers.Length) return TD_BuildResult.BadSlot;
            var tower = Towers[slot];
            if (tower != null) {
                if (tower.level >= TD_Rules.MaxLevel) return TD_Elites.IsElite(tower.path) ? TD_BuildResult.MaxLevel : TD_BuildResult.NeedsPath;
                cost = TD_Rules.UpgradeCost(tower.kind, tower.level, perks.upgradeDiscount);
                if (Cash < cost) return TD_BuildResult.NoCash;
                Cash -= cost;
                tower.spent += cost;
                tower.level++;
                return TD_BuildResult.Upgraded;
            }
            cost = TD_Rules.Tower(kind).cost;
            if (Cash < cost) return TD_BuildResult.NoCash;
            Cash -= cost;
            Towers[slot] = new TD_SimTower { slot = (byte)slot, kind = kind, owner = owner, perks = perks, spent = cost, target = TD_Targeting.Default(kind) };
            return TD_BuildResult.Built;
        }

        /// <summary>
        /// Turns the level 3 tower on <paramref name="slot"/> into its elite form <paramref name="path"/>
        /// (<paramref name="perks"/>' discount is the buyer's). <paramref name="cost"/> is the price paid or needed.
        /// Upgraded is never returned: below level 3 the tower must be upgraded first (<see cref="TD_BuildResult.Upgraded"/> is Build's).
        /// </summary>
        public TD_BuildResult Specialise(int slot, TD_TowerPath path, TD_TowerPerks perks, out int cost) {
            cost = 0;
            var tower = IsSlot(slot) ? Towers[slot] : null;
            if (tower == null || !TD_Elites.IsElite(path)) return TD_BuildResult.BadSlot;
            if (TD_Elites.IsElite(tower.path)) return TD_BuildResult.MaxLevel;
            if (tower.level < TD_Elites.Level) return TD_BuildResult.BadSlot;
            cost = TD_Elites.Cost(tower.kind, path, perks.upgradeDiscount);
            if (Cash < cost) return TD_BuildResult.NoCash;
            Cash -= cost;
            tower.spent += cost;
            tower.path = path;
            return TD_BuildResult.Specialised;
        }

        /// <summary>Sells the tower on <paramref name="slot"/> for its refund; false when the pad is empty.</summary>
        public bool Sell(int slot, out TD_SimTower sold) {
            sold = IsSlot(slot) ? Towers[slot] : null;
            if (sold == null) return false;
            Cash += sold.Refund;
            Towers[slot] = null;
            return true;
        }
    }
}
