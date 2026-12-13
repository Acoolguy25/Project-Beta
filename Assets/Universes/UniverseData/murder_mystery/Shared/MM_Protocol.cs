using FishNet.Broadcast;
using UnityEngine;

namespace Universes.UniverseData.murder_mystery {
    /// <summary>Where a round is. Other modes only use Lobby, Hunt and Results.</summary>
    public enum MM_Phase : byte { Lobby, RoleReveal, Hunt, Results }

    /// <summary>A player's secret role. Matches the TeamColor the server uses (Red/Blue/Green).</summary>
    public enum MM_Role : byte { None, Innocent, Sheriff, Murderer, Spectator }

    /// <summary>How a Classic round ended, for the results card's headline and colour.</summary>
    public enum MM_Outcome : byte {
        None,
        /// <summary>The murderer was shot (or otherwise died).</summary>
        MurdererStopped,
        /// <summary>Time ran out with innocents still alive.</summary>
        InnocentsSurvived,
        /// <summary>Nobody but the murderers is left.</summary>
        MurdererWon,
    }

    /// <summary>One player's view of the round, sent to that player about twice a second.</summary>
    public struct MM_StateBroadcast : IBroadcast {
        public int round;
        public MM_Phase phase;
        /// <summary>True when the running mode is Classic (roles, coins, the gun drop).</summary>
        public bool classic;
        public int secondsLeft;
        public MM_Role role;
        public bool alive;
        /// <summary>Sheriff by picking up the dead sheriff's gun.</summary>
        public bool hero;
        /// <summary>Living characters that are not murderers: the people the murderer still has to get.</summary>
        public int survivorsLeft;
        /// <summary>Murderers only: whole seconds until they may kill again (grace period, kill cooldown).</summary>
        public int killCooldown;
        /// <summary>Murderers only: seconds until the knife can be thrown again (0 = ready).</summary>
        public float throwCooldown;
        /// <summary>Coins in this player's bag this round, and how many the bag holds.</summary>
        public int coins, coinCap;
        /// <summary>True while a dead sheriff's gun lies on the floor waiting for an innocent to take it.</summary>
        public bool gunDropped;
        /// <summary>Where the dropped gun lies, when <see cref="gunDropped"/>.</summary>
        public Vector3 gunPosition;
        /// <summary>This player's chance (0-100) of being dealt murderer / sheriff next round.</summary>
        public byte murdererChance, sheriffChance;
        /// <summary>Innocents: what a smoke bomb costs, and seconds until the next one may be thrown (0 = ready).</summary>
        public int smokeCost;
        public float smokeCooldown;
        /// <summary>The perk that applies to this player this round (<see cref="MM_Perks"/>), None outside a round.</summary>
        public MM_Perk perk;
        /// <summary>Heartbeat perk: how close a murderer with the knife out is (0 = none near, 255 = right there).</summary>
        public byte heartbeat;
        /// <summary>Sixth Sense perk: seconds until the next ping.</summary>
        public float senseCooldown;
        /// <summary>The map being played; a client that missed <see cref="MM_MapBroadcast"/> catches up from this.</summary>
        public MM_MapId map;
        /// <summary>
        /// The alias this player's character goes by this round (the name over its head and on the results card), or
        /// null when they are not dealt into a Classic round. The role card and the results show it so a player can find their own character.
        /// </summary>
        public string alias;
        /// <summary>Seconds the blackout still lasts (<see cref="MM_Blackout"/>); 0 while the lights are on.</summary>
        public float blackoutSeconds;
    }

    /// <summary>Sixth Sense: where every living non-murderer stood at the moment of the ping. Sent to that murderer only.</summary>
    public struct MM_SensePingBroadcast : IBroadcast {
        public Vector3[] positions;
        /// <summary>How long the markers stay up (seconds).</summary>
        public float seconds;
    }

    /// <summary>The map being played (<see cref="MM_MapSite.Show"/>). Sent to everyone when it changes and to each player who joins.</summary>
    public struct MM_MapBroadcast : IBroadcast {
        public MM_MapId map;
    }

    /// <summary>Client (a murderer holding the knife) asks to throw it at a point in the world.</summary>
    public struct MM_ThrowKnifeRequest : IBroadcast {
        public Vector3 target;
    }

    /// <summary>Client (a living innocent) asks to throw a smoke bomb where they stand.</summary>
    public struct MM_SmokeRequest : IBroadcast { }

    /// <summary>A smoke bomb went off. Sent to everyone near enough to see it; the thrower also gets <see cref="yours"/>.</summary>
    public struct MM_SmokeBroadcast : IBroadcast {
        public Vector3 position;
        /// <summary>The thrower's character, so the cloud can follow the first steps of the dash.</summary>
        public int characterObjectId;
        /// <summary>True only in the copy sent to the thrower.</summary>
        public bool yours;
        /// <summary>How long the thrower runs faster (seconds).</summary>
        public float boostSeconds;
        /// <summary>The thrower's smoke colour (<see cref="MM_SmokeStyles"/>).</summary>
        public byte style;
    }

    /// <summary>A knife left someone's hand. Sent to everyone; the flight is simulated by the server.</summary>
    public struct MM_KnifeThrownBroadcast : IBroadcast {
        public int throwId;
        public Vector3 origin;
        public Vector3 direction;
        public float speed;
        public float maxDistance;
        /// <summary>The thrower's knife skin (<see cref="MM_KnifeSkins"/>).</summary>
        public byte skin;
        /// <summary>The thrower's knife tool, hidden from their hand while it is "in the air".</summary>
        public int knifeObjectId;
        /// <summary>Seconds until the knife is back in the thrower's hand (their throw cooldown).</summary>
        public float knifeReturnSeconds;
    }

    /// <summary>A thrown knife stopped: in a wall, in someone, or at the end of its range (neither flag).</summary>
    public struct MM_KnifeLandedBroadcast : IBroadcast {
        public int throwId;
        public Vector3 position;
        public bool hitCharacter;
        /// <summary>It sank into a wall, floor or prop (it sticks there with a thud).</summary>
        public bool hitSurface;
    }

    /// <summary>
    /// Someone died close to this player (or it was them). Sent only to players within earshot, so a
    /// client never learns about kills it could not have heard.
    /// </summary>
    public struct MM_KillBroadcast : IBroadcast {
        public Vector3 position;
        /// <summary>Shot by a gun rather than stabbed.</summary>
        public bool byGun;
        /// <summary>The receiving player is the one who died.</summary>
        public bool youDied;
        /// <summary>The receiving player made the kill.</summary>
        public bool youKilled;
        /// <summary>The killer's <see cref="MM_KillEffects"/> effect (0, the plain one, for gun kills and NPC murderers).</summary>
        public byte effect;
        /// <summary>Bloodlust perk: seconds of the killer's burst of speed, sent to the killer only (speed lines).</summary>
        public float boostSeconds;
    }

    /// <summary>The receiving player picked up a coin.</summary>
    public struct MM_CoinBroadcast : IBroadcast {
        public Vector3 position;
        public int coins, coinCap;
    }

    /// <summary>A moment everyone hears about: the gun dropped or was taken, the last survivor, a sheriff's fatal mistake.</summary>
    public struct MM_AnnounceBroadcast : IBroadcast {
        public MM_Announcement kind;
        public string name;
    }

    public enum MM_Announcement : byte {
        None,
        /// <summary>The sheriff died and their gun is on the floor.</summary>
        GunDropped,
        /// <summary>Someone picked the gun up (<see cref="MM_AnnounceBroadcast.name"/> is not sent: heroes stay secret).</summary>
        GunTaken,
        /// <summary>Only one survivor is left.</summary>
        LastSurvivor,
        /// <summary>The sheriff shot an innocent and paid for it.</summary>
        SheriffMistake,
        /// <summary>No players are left alive: the NPCs finish the round quickly.</summary>
        PlayersOut,
        /// <summary>The power failed: the lights are out for a few seconds (<see cref="MM_Blackout"/>).</summary>
        Blackout,
        /// <summary>The lights are back on.</summary>
        PowerRestored,
    }

    /// <summary>
    /// Weapon skins as the server tells clients about them: a tool's object id and its skin. A murderer's knife
    /// wears a <see cref="MM_KnifeSkins"/> skin in full; a sheriff's or hero's gun is tinted with a <see cref="MM_GunSkins"/> skin.
    /// </summary>
    public struct MM_KnifeSkinsBroadcast : IBroadcast {
        public int[] toolObjectIds;
        public byte[] skins;
    }

    public struct MM_ResultEntry {
        /// <summary>The alias the character played under (what everyone saw over its head).</summary>
        public string name;
        /// <summary>The player's username, or null for an NPC.</summary>
        public string username;
        public MM_Role role;
        public bool isPlayer;
        public bool survived;
        public int kills;
        /// <summary>Took the dead sheriff's gun.</summary>
        public bool hero;
        public int coins;
    }

    /// <summary>End-of-round reveal of every role, personalised for the receiving player.</summary>
    public struct MM_ResultsBroadcast : IBroadcast {
        public int round;
        public MM_Outcome outcome;
        public string headline;
        public string summary;
        public MM_ResultEntry[] entries;
        public int secondsLeft;
        /// <summary>Who played the big parts: the murderer(s), the sheriff, the hero and whoever stopped the murderer.</summary>
        public string murdererName, sheriffName, heroName, stoppedBy;
        /// <summary>The receiving player's round: whether their side won, coins bagged and XP earned.</summary>
        public bool youWon;
        public int yourCoins, yourXp;
        public byte murdererChance, sheriffChance;
        /// <summary>The receiving player's Classic wins in a row (0 after a loss) and their best streak.</summary>
        public int winStreak, bestWinStreak;
        /// <summary>The receiving player's own row: an index into <see cref="entries"/>, or -1 if they did not play.</summary>
        public int yourEntry;
    }

    public static class MM_Text {
        public static string RoleName(MM_Role role) => role switch {
            MM_Role.Innocent => "Innocent",
            MM_Role.Sheriff => "Sheriff",
            MM_Role.Murderer => "Murderer",
            MM_Role.Spectator => "Spectator",
            _ => "Unassigned",
        };

        public static string RoleName(MM_Role role, bool hero) => hero && role == MM_Role.Sheriff ? "Hero" : RoleName(role);

        public static string RoleGoal(MM_Role role) => role switch {
            MM_Role.Innocent => "Survive and collect coins",
            MM_Role.Sheriff => "Shoot the murderer",
            MM_Role.Murderer => "Kill everyone",
            MM_Role.Spectator => "Next round soon",
            _ => "",
        };

        public static string OutcomeHeadline(MM_Outcome outcome) => outcome switch {
            MM_Outcome.MurdererStopped => "Innocents win",
            MM_Outcome.InnocentsSurvived => "Innocents win",
            MM_Outcome.MurdererWon => "Murderer wins",
            _ => "Round over",
        };

        public static bool MurdererWon(MM_Outcome outcome) => outcome == MM_Outcome.MurdererWon;

        public static Color RoleColor(MM_Role role) => role switch {
            MM_Role.Innocent => new Color(0.204f, 0.780f, 0.482f), // #34C77B
            MM_Role.Sheriff => new Color(0.239f, 0.545f, 1f), // #3D8BFF
            MM_Role.Murderer => new Color(0.949f, 0.329f, 0.357f), // #F2545B
            _ => new Color(0.8f, 0.8f, 0.8f),
        };

        /// <summary>The hero's gold, so a picked-up gun reads differently from the dealt sheriff.</summary>
        public static readonly Color HeroColor = new(1f, 0.78f, 0.25f);

        public static Color RoleColor(MM_Role role, bool hero) => hero && role == MM_Role.Sheriff ? HeroColor : RoleColor(role);

        /// <summary>"2:05" for the top bar.</summary>
        public static string Clock(int seconds) {
            seconds = Mathf.Max(0, seconds);
            return $"{seconds / 60}:{seconds % 60:00}";
        }

        /// <summary>"Next round · 0:05": the countdown while the results show.</summary>
        public static string NextRound(int seconds) => $"Next round · {Clock(seconds)}";
    }
}
