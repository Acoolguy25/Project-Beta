using FishNet.Connection;
using RyanAssets.DataService;
using RyanAssets.Rounds;
using RyanAssets.Shared.Declarations;
using RyanAssets.Shop;
using RyanAssets.Shop.Server;
using UnityEngine;
using Channel = FishNet.Transporting.Channel;

namespace Universes.UniverseData.tycoon.Server {
    // Shop abilities and the equipped look. Dash and Overdrive are triggered by the player (TY_AbilityRequest)
    // and recharge; the rest work on their own. All of it is server-side: Dash scales the character's speed values,
    // Overdrive scales the plot's income, Magnet widens the gold coin's grab zone, Radar shortens the wait for the
    // next coin, Lucky Charm shortens the wait for the next lucky brick and Golden Touch raises what a coin pays.
    public sealed partial class TY_ServerRunner {
        /// <summary>What a player equipped and bought from the shop, plus the live state of their triggered abilities.</summary>
        sealed class Loadout {
            public byte brick, trail;
            public TY_AbilityLevels abilities;
            /// <summary>Time.time values: when each running ability ends and when it can be used again.</summary>
            public float dashUntil, dashReadyAt, overUntil, overReadyAt;

            public bool DashOn(float now) => now < dashUntil;
            public bool OverdriveOn(float now) => now < overUntil;
        }

        void OnAbilityRequest(NetworkConnection connection, TY_AbilityRequest request, Channel channel) {
            if (!connection.IsAuthenticated || !players.TryGetValue(connection, out Tycooner t) || !t.loaded) return;
            Loadout l = t.loadout;
            float now = Time.time;
            int level = l.abilities.Level(request.ability);
            if (level <= 0 || now < ReadyAt(l, request.ability)) return;
            switch (request.ability) {
                case TY_AbilityId.Dash:
                    l.dashUntil = now + TY_Abilities.DashSeconds(level);
                    l.dashReadyAt = now + TY_Abilities.DashCooldown(level);
                    if (PlayerData.TryGetPlayerData(connection, out PlayerData player)) ApplySpeed(player, t);
                    break;
                case TY_AbilityId.Overdrive:
                    l.overUntil = now + TY_Abilities.OverdriveSeconds(level);
                    l.overReadyAt = now + TY_Abilities.OverdriveCooldown(level);
                    plotsDirty = true;
                    break;
                default:
                    return;
            }
            Event(connection, TY_EventKind.Ability, t.plot, (int)request.ability, level, TY_Abilities.Get(request.ability).name, 1);
            SendWallet(connection);
        }

        static float ReadyAt(Loadout l, TY_AbilityId id) => id == TY_AbilityId.Dash ? l.dashReadyAt : l.overReadyAt;

        /// <summary>Ends a finished Dash or Overdrive (called every physics step for each player).</summary>
        void TickAbilities(NetworkConnection connection, Tycooner t) {
            Loadout l = t.loadout;
            float now = Time.time;
            if (l.dashUntil > 0f && now >= l.dashUntil) {
                l.dashUntil = 0f;
                if (PlayerData.TryGetPlayerData(connection, out PlayerData player)) ApplySpeed(player, t);
                Event(connection, TY_EventKind.Ability, t.plot, (int)TY_AbilityId.Dash, l.abilities.dash, "", 0);
                SendWallet(connection);
            }
            if (l.overUntil > 0f && now >= l.overUntil) {
                l.overUntil = 0f;
                plotsDirty = true;
                Event(connection, TY_EventKind.Ability, t.plot, (int)TY_AbilityId.Overdrive, l.abilities.overdrive, "", 0);
                SendWallet(connection);
            }
        }

        /// <summary>The speed multiplier of a running Dash (1 when none).</summary>
        float DashSpeedOf(Tycooner t) => t.loadout.DashOn(Time.time) ? TY_Abilities.DashSpeed(t.loadout.abilities.dash) : 1f;

        /// <summary>The income multiplier of a running Overdrive (1 when none).</summary>
        float OverdriveOf(Tycooner t) => t.loadout.OverdriveOn(Time.time) ? TY_Abilities.OverdriveMultiplier(t.loadout.abilities.overdrive) : 1f;

        /// <summary>The gold coin's grab zone, widened by the player's Coin Magnet.</summary>
        ZoneBox GoldenZoneFor(Tycooner t, Plot plot) {
            ZoneBox zone = map.GoldenZone(t.plot, plot.goldenPosition);
            float range = TY_Abilities.MagnetRange(t.loadout.abilities.magnet);
            zone.size += new Vector3(range * 2f, 0f, range * 2f);
            return zone;
        }

        /// <summary>Seconds a Coin Radar saves on the wait for the next gold coin (a factor on the wait).</summary>
        float RadarFactorOf(NetworkConnection owner) =>
            owner != null && players.TryGetValue(owner, out Tycooner t) ? TY_Abilities.RadarFactor(t.loadout.abilities.radar) : 1f;

        /// <summary>The factor on the wait between lucky bricks from the owner's Lucky Charm (1 when none).</summary>
        float LuckyCharmFactorOf(NetworkConnection owner) =>
            owner != null && players.TryGetValue(owner, out Tycooner t) ? TY_Abilities.LuckyWaitFactor(t.loadout.abilities.luckyCharm) : 1f;

        /// <summary>What the player's Golden Touch multiplies a gold coin's reward by (1 when none).</summary>
        static float GoldenTouchOf(Tycooner t) => TY_Abilities.GoldenTouchMultiplier(t.loadout.abilities.goldenTouch);

        // ---------------------------------------------------------------- shop
        void CreateShop() {
            shop = new ShopService<TY_SaveData>(TY_Shop.Catalog, save => save.shop) {
                LevelOf = connection => retention != null ? retention.LevelOf(connection) : 1,
                EquipOnPurchase = true,
            };
            shop.LoadoutChanged += OnShopChanged;
            shop.Purchased += OnShopPurchased;
        }

        void DisposeShop() {
            if (shop == null) return;
            shop.LoadoutChanged -= OnShopChanged;
            shop.Purchased -= OnShopPurchased;
            shop.Dispose();
        }

        void OnShopChanged(NetworkConnection connection) {
            if (players.TryGetValue(connection, out Tycooner t)) RefreshLoadout(connection, t);
        }

        void OnShopPurchased(NetworkConnection connection, ShopItem item, int rank) {
            if (players.TryGetValue(connection, out Tycooner t)) RefreshLoadout(connection, t);
        }

        /// <summary>Reads what the player wears and owns from the shop into the live loadout, and tells everyone.</summary>
        void RefreshLoadout(NetworkConnection connection, Tycooner t) {
            if (shop == null) return;
            Loadout l = t.loadout;
            l.brick = (byte)TY_Shop.BrickIndex(shop.Equipped(connection, TY_Shop.BrickSlot));
            l.trail = (byte)TY_Shop.TrailIndex(shop.Equipped(connection, TY_Shop.TrailSlot));
            foreach (TY_Ability ability in TY_Abilities.All)
                l.abilities = l.abilities.WithLevel(ability.id, shop.Rank(connection, TY_Shop.AbilityItem(ability.id)));
            if (PlayerData.TryGetPlayerData(connection, out PlayerData player)) ApplySpeed(player, t);
            plotsDirty = true;
            SendWallet(connection);
        }

        /// <summary>Wallet fields of the loadout: levels, looks and the seconds left on each ability.</summary>
        void FillLoadout(Tycooner t, ref TY_WalletBroadcast wallet) {
            Loadout l = t.loadout;
            float now = Time.time;
            wallet.abilities = l.abilities;
            wallet.brick = l.brick;
            wallet.trail = l.trail;
            wallet.dashReady = Mathf.Max(0f, l.dashReadyAt - now);
            wallet.overdriveReady = Mathf.Max(0f, l.overReadyAt - now);
            wallet.overdriveLeft = Mathf.Max(0f, l.overUntil - now);
            wallet.overdriveMultiplier = OverdriveOf(t);
        }
    }
}
