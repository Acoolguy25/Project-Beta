# Shop kit

One shop for every game: players spend their **account gold** (the number in the top bar, saved with
the account) on items; what they own and wear is saved **per game** in the game's own progress document.
No backend change or migration is needed.

| Part | Where | What |
|---|---|---|
| Rules | `Shared` (`RyanAssets.Shop`) | `ShopCatalog` (slots + items), `ShopInventorySave`, pure `ShopRules` (tested in EditMode), wire structs |
| Server | `Server` (`RyanAssets.Shop.Server`) | `ShopService<TSave>`: checks and applies every request, deducts gold, tells clients |
| Client | `Client` (`RyanAssets.Shop.Client`) | `ShopPanel` (window, key **P**, open button), `ShopState` (my ranks, what everyone wears) |
| Editor | `Editor` (`RyanAssets.Shop.Editor`) | `ShopPanelAuthoring` builds `Generated/ShopPanel.prefab`; menu Ryan > Shop > Rebuild Panel |

## Adding a shop to a game

1. **Catalog** (game's `Shared`): a static `ShopCatalog` with `ShopSlot`s (`capacity` = how many items of the
   slot can be worn at once) and `ShopItem`s. `prices` is one price per rank: `0` = free and owned from the
   start (the default skin), one price = bought once, several = ranks 1..N (abilities, perks).
   `MinLevel` locks an item behind the game's own level. Icons are theme icon names or empty for a swatch of `Tint`.
2. **Save**: add `public ShopInventorySave shop = new();` to the game's `ProgressData` and, in `Validate`,
   `shop ??= new(); ShopRules.Repair(Catalog, shop);`. Reference `RyanAssets.Shop` from the game's Shared asmdef.
3. **Server**: `shop = new ShopService<MySave>(Catalog, save => save.shop) { LevelOf = conn => level };` in Awake,
   `shop.Dispose()` in OnDestroy. Read `shop.Equipped(conn, "slot")`, `shop.Rank(conn, id)`, `shop.IsEquipped(conn, id)`;
   react to `shop.LoadoutChanged` (also fires on the first sync) and `shop.Purchased`.
4. **Client HUD**: in the game's HUD authoring `ShopPanelAuthoring.AddTo(canvasRoot, Catalog)` (loads the icons the
   catalog names), keep the returned `ShopPanel` in the HUD component and call `panel.Bind(Catalog, () => level)` at
   runtime. Move the open button with `SetOpenButtonPlacement`. Players see each other's items through
   `ShopState.EquippedBy(clientId)` / `ShopState.EquippedIn(catalog, clientId, slot)`.

Gold itself is never stored by the kit: it lives in `PlayerData.gold`. A game that pays gold only through
retention rewards should pay enough for its prices (a few hundred gold a round is a good rhythm).

Equipping is allowed any time; a game decides when an equipped item takes effect.

## Notes

- The open key defaults to **P** (B is the shared Build panel). `ShopPanel.SetOpenKey("<Keyboard>/x")` moves it.
- A catalog with more tabs than fit beside the title and the gold (about five) calls `ShopPanel.PutTabsOnOwnRow()` once before `Bind`: the tabs get a full-width row under the title and the window grows by it (Murder Mystery does).
- `ShopPanel.ContainsPointer(screenPoint)` tells a board or world click it landed on the shop.
- `ShopService.EquipOnPurchase = true` makes a buy also equip the item in one step.
- `ShopItem.EquippedByDefault` puts a free starter item on the player once (first save).
- `ShopItem.EarnedBy = "All 8 pages"` makes an item a reward, not stock: it is never sold (its card shows a lock and that
  text) and the game gives it with `ShopService.Grant(conn, id, equip)` (`ShopRules.Grant` in tests). Give it a price of 0.
