# Murder Mystery

Server-authoritative murder mystery on the old mansion map. Mode is picked by a vote at the start of each
round (`MM_VoteMode`): NPCs vs Players, Classic, or Infection.

## Classic (MM2-style)

One murderer with a knife, one sheriff with a gun, everyone else innocent. Nobody reports bodies and there
are no meetings: the round is a chase. The murderer wins by eliminating everyone; the innocents win if the
murderer is shot or the clock runs out with anyone left.

| Phase | Length | What happens |
|---|---|---|
| Role reveal | 6 s | Roles are dealt (`MM_Roles.DealClassic`), everyone is invulnerable, each player sees a private role card with their goal. |
| Hunt | 180 s | The murderer stabs up close or throws the knife (**E**). The sheriff has one bullet at a time (2.2 s reload). Coins spawn round the house for everyone to collect. The top bar shows how many innocents are left and the clock. |
| Results | 12 s | Starts the moment a death decides the round (`MM_ClassicRound.OnCharacterDied` cuts the hunt's 1 s wait short); the top bar reads "Next round · 0:05". "Innocents win" or "Murderer wins", who stopped the murderer, the cast (murderer, sheriff, hero), your own round (win or loss, coins, XP), every character's role, fate, kills and coins, and your odds for the next round (a dagger and a badge, each with a percentage). Your own row is highlighted, so name colours stay neutral. |

The round fills to 18 characters with NPCs (at least 4). One murderer and one sheriff per 24 characters.
Players start each round in the open and in light (`MM_ServerRunner` spawn settings): of `spawnSamples` (24)
NavMesh points, the one with the most room around it (8 rays at `spawnClearanceHeight`, open when nothing is
within `spawnClearance`, 7 m) wins, and a lamp within `litSpawnDistance` (16 m) with a clear line to the point
breaks ties. Open beats lit, so the camera is never jammed against a wall when the role card shows. There is
no spawn-shield ring in Classic. A player who joins during the results gets that round's results card.
Every character plays under an alias from `alien_names` (`MM_AliasDeck`): the deck is shuffled each round and
dealt without repeats, so no two characters share a name. Each player is sent their own alias
(`MM_StateBroadcast.alias`) so the role card and the results can show which character is theirs.

Stamina (`MM_ClassicTuning`, applied by `MM_ServerRunner.OnSetPlayerTeam` in every mode): a murderer gets
`murdererStaminaMax` 165, `murdererStaminaRegen` 25 a second and `murdererStaminaCooldown` 0.6 s before it
refills; everyone else `staminaMax` 100, `staminaRegen` 15 and `staminaCooldown` 0.8 s. Players walk at
`walkSpeed` 16 and sprint at `sprintSpeed` 21; NPCs walk at `npcWalkSpeed` 18 and run (fleeing or charging)
at `npcRunSpeed` 21.

### The roles

- **Murderer**: 8 s grace at the start of the hunt, then may kill at will (1.5 s between player kills,
  9 s for NPC murderers). Stab with the knife, or press **E** with the knife drawn to throw it at the
  cursor: the server flies it (75 m/s, 90 m range, `MM_KnifeThrows`), so it can be dodged and it sticks in
  walls. A throw aimed at nobody flies level instead of diving into the floor, and one that reaches the
  end of its range just vanishes (no thud). The knife in the murderer's hand is hidden until it comes
  back (3 s between throws).
- **Sheriff**: shoot the murderer. Shoot an innocent and the sheriff dies too, dropping the gun
  (`wrongShotPenalty`, MM2 rules; `Jam` instead jams the gun for 20 s).
- **Innocent**: survive and collect coins. Press **E** to throw a **smoke bomb** (`MM_SmokeRules`): it costs
  `smokeCoinCost` (6) coins from the bag, bursts into a grey cloud where you stand, and you run 1.5x as fast
  for 2.5 s (`smokeBoostSeconds`, `smokeSpeedMultiplier`). NPC murderers lose sight of you for 3.5 s
  (`smokeHideSeconds`), and a player murderer has to guess which way you ran. One every 18 s. The cloud wears the
  smoke colour you equipped in the shop. The E prompt shows the price, the cooldown, or how many coins you still need. When the sheriff dies, their gun drops to the floor where they
  fell (snapped to the NavMesh), enlarged (4x), drawn in a glowing blue-white material and with a beam over it, and every living innocent
  gets a compass chip ("Sheriff's gun · 12 m" with an arrow). The first living, empty-handed innocent to
  touch it becomes the **Hero** (a sheriff in gold). Players get a head start (`npcHeroDelaySeconds`, 10 s);
  after that the nearest NPC townsperson goes for the gun (`MM_NpcGunSeeker`) and, if it gets there, becomes
  an NPC hero with the NPC sheriff's behaviour. An NPC that is stuck or too slow gives up and the next one
  tries (`npcHeroStallSeconds` 3 s without `npcHeroStallProgress` 1 m of progress along its path;
`npcHeroSearchInterval` 1 s between searches). Only the hero is told who it is; everyone else hears
"Someone took the gun". The compass chip sits at the bottom left, above the role chip.

NPC sheriffs are not told who the murderer is (`MM_NpcSheriff`): they wander with the gun holstered until
they see a murderer with the knife out or see (or hear, within 14 m) a kill, then react after 0.9 to 1.6 s
and fire with an aim that drifts with distance. A wrong shot kills them too. NPC townsfolk only run from a
murderer who gives themselves away (knife out, a recent kill or throw: `LocalNPC.FleeThreatFilter`), so a
murderer who keeps the knife away blends in. NPC murderers sometimes throw from mid range after a short
wind-up (the sheriff's chance to react).

If no player is left alive the round is cut to 25 s, the NPC murderers stop waiting between kills and search
`huntAttackDetectionMultiplier` (3.5) times as far for a target ("No players left"), so spectators are not
kept watching a long NPC chase. NPCs vs Players gives its NPC killers the same reach from the start.

### Who gets the big roles

`MM_RoleOdds` (unit-tested): players weigh 3 in the draw against 1 for an NPC, and every round a player
misses a role adds 1.5 to their weight for it (up to 12 rounds), saved between sessions. In a small lobby
the NPCs' weight is lowered so the players together hold `playerShareOfBigRoles` (40%) of each big role,
so a solo player is not "innocent among bots" almost every round. Luck never takes one player's chance of
either role above `maxPlayerRoleChance` (50%, `MM_RoleOdds.CapPlayerWeights`), so a solo player is not the
murderer most rounds either. The murderer is
drawn first, the sheriff from whoever is left. Players see their exact chance for the next round in the
lobby and on the results card.

### Coins and the shop

Coins appear round the house (30 at the start, then one every 0.8 s up to 45 on the map). Each player's bag
holds 40 a round; the coin chip on the role chip counts it and a full bag says so. Every coin also pays account
gold, which the **shop** spends (key **P**, or the button bottom right; the shared shop kit in
`Packages/com.ryan.gameframework/Runtime/Shop`). The catalog is `Shared/MM_ShopCatalog.cs`, built from five lists:
knife skins (`MM_KnifeSkins`, 15 from Rusty to Celestial), gun skins (`MM_GunSkins`, 10), smoke colours
(`MM_SmokeStyles`, 10), kill effects (`MM_KillEffects`, 8) and the perks (`MM_Perks`, 9). Items are bought once and equipped any time; an equipped
item applies when the next round starts. A murderer's knife, in the hand and in flight, wears the equipped knife
skin for everyone to see (the skin colours the blade only, higher tiers glow, the trail matches); a sheriff or
hero's gun wears the gun skin; NPCs do not pick up coins. What a player owns and wears is saved in the player's
progress document (`shop` in `MM_SaveData`, version 6). The migration from version 5 keeps what players had:
knife skins their lifetime coins had unlocked, perks their rounds had unlocked, and the perks they had picked.
The **Kill effect** tab (`Shared/MM_KillEffects.cs`, 8 from Classic to Supernova) sets what a player murderer's knife
kill looks like to everyone who sees it: a burst at the victim's chest, a ring on the floor in the effect's colour, and
for some an echo ring or a few extra puffs round the feet (sparks, smoke, coins, confetti, the kit's heal glow or a small
blast, `MM_KillFxPiece`). The server picks it (`MM_ClassicRound.KillEffectFor`) and sends it in `MM_KillBroadcast.effect`;
gun kills and NPC murderers keep the plain red sparks.
`Shared/MM_Milestones.cs` adds 15 long-term goals (rounds, wins, survivals, kills, throw kills, smoke bombs,
coins, win streak) that pay gold once, at the end of the round that reaches them. XP: 1 per coin, 10 per kill,
40 for stopping the murderer, 15 for surviving, 25 for winning.

All of these numbers live in one serializable block, **Classic Tuning** (`MM_ClassicTuning`) on the
`MM_ServerRunner` component, so they can be tuned in the Inspector without code changes. What ships today
is the code defaults in `MM_ClassicTuning`: `MM_ServerRunner.prefab` (folder root) has no `classicTuning`
values in it. The prefab only saves from an Editor in the Linux Server build profile; once it is saved
there, the values in the prefab win over the code defaults.

### Perks

MM2-style perks (`Shared/MM_Perks.cs`, unit-tested in `Tests/MM_PerkTests.cs`), bought in the shop. Every player
wears up to two: one for when they are dealt **murderer** and one for every other role (a hero keeps theirs). A
change applies from the next round (perks are read when the roles are dealt). During the hunt a chip in the role
chip names the perk in play.

| Perk | Slot | Price (gold) | What it does (tuning in `MM_ClassicTuning`, "Perks") |
|---|---|---|---|
| Haste | Murderer | 200 | Throw cooldown x0.65 (`hasteThrowCooldownMultiplier`). |
| Ninja | Murderer | 450 | A drawn knife makes townsfolk and NPC sheriffs notice you only within 8 m (`ninjaKnifeNoticeDistance`; kills and throws still show at any range), and the Heartbeat perk cannot hear you. |
| Sixth Sense | Murderer | 900 | Every 20 s (`sixthSenseIntervalSeconds`, first one 20 s after the grace period) the server sends you where every living non-murderer stands (`MM_SensePingBroadcast`); red markers show over them through walls for 2.5 s with a low bell. |
| Lucky | Innocent | 120 | Coin bag +15 (`luckyExtraBagCoins`). |
| Light Feet | Innocent | 260 | Smoke bomb cooldown x0.6 and the dash 1 s longer. |
| Heartbeat | Innocent | 600 | The server tells you (state `heartbeat`, 0-255) how close the nearest murderer with the knife out is, within 24 m (`heartbeatRange`, full at `heartbeatNearDistance` 6 m); a heartbeat and a red edge quicken as they close in. |
| Longshot | Murderer | 750 | Thrown knives fly 1.6x as far (`longshotRangeMultiplier`). |
| Bloodlust | Murderer | 1100 | Every kill gives a 2.5 s burst of speed (`bloodlustSeconds`, x1.35 `bloodlustSpeedMultiplier`), with speed lines on your screen (`MM_KillBroadcast.boostSeconds`). |
| Marathon | Innocent | 380 | A stamina bar 1.6x as big that refills 1.4x as fast (`marathonStaminaMultiplier`, `marathonRegenMultiplier`; applied by `MM_ServerRunner.ApplyStamina` once the role is dealt, and kept by a hero). |

NPCs have no perks. The picks are saved (`murdererPerk`, `innocentPerk`, save v5) and re-checked against the
unlocks on load, so a hand-edited save cannot equip a locked perk. Server: `Server/MM_PerkPicker.cs` (requests,
`MM_PerksBroadcast`) and the effects in `MM_ClassicRound`. Client: `Client/MM_PerkHud.cs`.

### Blackout

In some hunts (`blackoutChance`, 45%) the power fails once, at a random moment between `blackoutEarliestSeconds` (40) and
`blackoutLatestSeconds` (120) into the hunt, for `blackoutSeconds` (14); the window is squeezed so the lights are back
15 s before the clock ends (`Shared/MM_Blackout.cs`, tested in `Tests/MM_ContentTests.cs`). While it lasts, townsfolk
and NPC sheriffs notice a drawn knife only within `blackoutKnifeNoticeDistance` (10 m; kills and throws still show), so
it is the murderer's moment. Everyone gets a "LIGHTS OUT" banner (the murderer's says "Strike unseen") and "POWER
RESTORED" after. The server sends the seconds left in every `MM_StateBroadcast.blackoutSeconds`; the client
(`Client/MM_BlackoutFx.cs`) makes the map's lamps stutter and die, sinks the moon and the ambient light, plays a
synthesized power-down hum, and puts a faint cool glow round your own character so you can still find a door (a
glowing knife skin stands out in the dark). When the power comes back the lamps stutter on and every light is put back
exactly as it was; a map change or the HUD going away restores them at once.

### NPC murderers and the sheriff

`MM_NPC` lets NPC murderers prefer an armed sheriff over other targets: within `sheriffNoticeDistance`
(30 m) at first, from anywhere after `sheriffManhuntAfterSeconds` (70 s), each further murderer joining
`manhuntStaggerSeconds` (35 s) later. Inside `sheriffCreepDistance` (22 m) they creep (6 m/s) instead of
charging, which is the sheriff's chance to see them coming.

Editor-only switch **Debug First Player Role** on `MM_ServerRunner`: deals the chosen role to the first
player (for example Innocent, so an NPC gets the gun and one person can test the drop and the hero). It
does nothing in builds.

## Presentation and feel (client)

`MM_ClientHUD` reacts to the server's broadcasts with the shared game-feel kit (`RyanAssets.GameFeel`), and
`MM_KnifeFx` flies the thrown knives and paints the knife skins:

| Moment | Feedback |
|---|---|
| Role reveal | The role card at the top of the screen (your character stays in view below it), a pizzicato sting and a flash in the role's colour; the camera swings behind your character at a low angle (`revealCameraPitch`, 16°; the shared camera default looks almost straight down). Again when you become the hero. |
| Knife throw | A whoosh, the knife spinning along its line with a trail in the skin's colour; a thud, dust and sparks where it sticks in a wall, and a small light on the stuck knife so it reads in a dark room (`stuckGlow*`); a stuck knife is drawn at twice its flying size (`stuckScale`). |
| Kill | Sparks (or the murderer's kill effect from the shop), a shockwave ring under the victim and a kill sting where it happened, camera shake by distance (1.5x for the killer). Only players within earshot (`killAudibleDistance`, 45 m) are told. The victim gets a red flash and "YOU WERE KILLED". |
| Coin | A spinning gold coin with a star on each face (shared coin prefab) that bursts on pickup, a coin sound that climbs in pitch while you pick them up in a row, a floating +1 over your head (at the coin it was hidden behind your own character), the bag chip pops; "BAG FULL" when it is. |
| Smoke bomb | A pop and a whoosh, a thick grey cloud (`MM_SmokeFx`: a poof, a ring and a column of the kit's smoke, topped up five times so it hangs about 3 s), a smoke trail behind the runner, speed lines on the thrower's screen for the burst. |
| Sheriff down | A horn and alarm, a blue flash, "The sheriff is down" with what it means for you; the floating gun is shown larger with a blue glow (`Prefabs/MM_GunGlow.prefab`), a beam, and a compass chip for living innocents. |
| Gun taken, last survivor, wrong shot | A banner at the top for everyone ("It's you" for the last survivor, whose screen edge also pulses amber, stronger when it is you). Each banner stays at least `announcementMinSeconds` (2.5 s); one that arrives sooner waits its turn, and a waiting one older than `announcementMaxWaitSeconds` (6 s) is dropped. |
| Final 10 s | A beep every second, higher for the last three. |
| Murderer cooldowns | The dagger chip counts the kill cooldown down, the throw prompt counts the throw down; a beep when the knife is ready. |
| After death | The camera follows the character you spectate at `spectateCameraPitch` (20°), set once per new target. The shared spectate bar (themed for every game, `SpectateBarAuthoring`) says "Spectating", the name in a softened team colour, the level for players, and health only when hurt. |
| Results | The shared spectate bar is hidden under the results card (`ClientSpectate.SetBarHidden`). A win or lose sting, confetti over you when you win, and your win streak from the second win in a row ("3 wins in a row · best"). |
| Blackout | The lamps stutter and die with a power-down hum, glowing shades go dark, the moon and ambient sink and a faint cool glow stays round your own character; "LIGHTS OUT" (the murderer's banner says "Strike unseen"), then the lamps stutter back on with "POWER RESTORED" (`MM_BlackoutFx`). |

The HUD also applies the kit's **WarmIndoor** post-processing mood while the game is open. Shot tracers,
impacts and footsteps come from the shared weapon and character code.

Sounds are Kenney CC0 (see `CREDITS.md`) in `Audio/`, wired by the authoring menu.

## Atmosphere

**Ryan > Murder Mystery > Apply Atmosphere** lights `murder_mystery_start.unity` as a house at night with
two hues:

- **Cool moonlight** for everything that is not near a lamp: blue-grey fog and trilight ambient, and the
  directional "Global Visibility Fill" tinted moon blue. It is the main light and the only one that casts
  (soft) shadows, so characters and lamps throw a shadow.
- **Warm tungsten from lamps** spread through the house, so a warm source is in view from anywhere you
  stand: a standing lamp (`Prefabs/MM_StandingLamp.prefab`, KayKit model with an emissive shade
  `Materials/MM_LampGlow.mat`, a point light in the shade at intensity 50 and range 24 m, a thin capsule
  collider and a NavMeshObstacle) goes against the nearest wall at each ceiling light and room fill,
  skipping any spot within 15 m of a lamp on the same storey. A "wall" is at least 4 m wide, so a pillar
  does not count, and a spot with no wall in reach (the middle of the Lower Hall, the stair at its north
  end) gets no lamp rather than one in the walkway. A ceiling light with no floor under it uses its
  nearest fill's floor instead. `ExtraLampAnchors` adds lamps where the map has no light: the landing at
  the top of the Secret Room stairs and two in the 30 m ramp corridor south of Workshop 1 (1 m from the
  side wall, without furniture, since the corridor is 5 m wide). Where the wall has room, the lamp comes
  as `Prefabs/MM_LampCorner.prefab`: an armchair, a cabinet and a rug round it (KayKit Furniture Bits,
  box colliders and NavMeshObstacles). The scene has 26 lamps, 7 of them corners. The obstacles do not
  carve (`m_Carve: 0`): NPCs steer round them, because a hole carved in the NavMesh at runtime cut the
  Control Room off in an earlier pass.
- The room fill nearest each lamp (within 10 m) is switched off: the lamp replaces it, so the floors do
  not stack more lights against the 8-per-object limit. The other fills are a short-range (13 m), nearly
  white bounce, so pools stay separate and characters keep their own colours; a fill within 3 m of a wall
  is dimmed in proportion (down to 25 %), so it does not paint a hard disc on the wall. The ceiling lights
  are a dim top light (24 m).
- The ambient is a cool blue strong enough that a wall no lamp reaches is dark blue rather than black. The
  map's walls and floors are a few meshes that span the whole house, and URP lights each object with only
  its 8 most important lights, so far from those a wall gets the ambient and nothing else.
- The Secret Room round the stair landing (no lights in the map) gets one extra room fill
  (`ExtraFills`), marked Important so the house-wide wall mesh picks it.
- `MM_Backdrop` (scene root, rebuilt by the tool): a panel in the map's Cement2 look
  (`Materials/MM_Backdrop.mat`) on the step down at the north end of the Lower Hall. The map has that face
  only from the other side, so the lower floor and the hall camera looked through it at the void.

The Upper Hall's floor and walls are inactive in the map (only the balcony edge is visible from the Lower
Hall), so it gets no lamps.

Pipeline limits (shared `StarterAssetsURPAsset`, not changed): Forward, 8 additional lights per object,
no additional-light shadows, so point lights are authored with shadows off. On the cloud test machine
(OpenGL Core) URP also keeps only 32 additional lights per camera (256 on DirectX/Vulkan/Metal), so
frames taken there can be darker than the game on a player's PC. The tool also puts the
"Dense Warm Fill Lights" and "Additional Warm Lights" containers back to an identity transform under
`Map` (they had a transform that left all 56 lights near the world origin). Re-running it is safe and
rebuilds the lamp prefabs and the lamps.

The shade's glow holds because `MM_LampGlow.mat` has the `RealtimeEmissive` GI flag: URP's material
validation turns `_EMISSION` off again (on import, in Play mode, on Editor stop) for a material without an
emissive GI flag, which is what cleared it in earlier passes. `MM_LampGlowTests` checks the asset.

Colour bands in dark gradients on the cloud test machine (olive and red rings round a lamp's pool on a dark
wall) come from the colour-grading pass of the shared mood volume on the software renderer (llvmpipe):
the same frame with the volume off is a smooth gradient. The post-processing look
(`MoodPreset.WarmIndoor`) is applied at runtime by the HUD; judge the result in Play mode.

## Maps

Two maps: the **Mansion** (the original) and **Hotel Aurora**, a ring of lounge, lobby, restaurant,
ballroom, kitchen, back office, linen room and five guest rooms round an open pool court, with a drive,
cars and a garden outside. Every round starts with the mode vote, then a map vote (`mapVoteSeconds`,
10 s). A tie or no votes moves on to the next map in the list (`Shared/MM_Maps.cs`, tested in
`Tests/MM_MapTests.cs`), so a quiet lobby still sees both. `pinnedMap` on the runner (an `MM_MapId`
index, -1 for none) plays one map every round. With `DebugNoIntermission` and no pin, the map does not change.

Both maps live in `murder_mystery_start.unity`, each under a root with an `MM_MapSite` (its fog, ambient
light and moon). Only the map being played is active: `MM_MapSite.Show` switches roots and applies the
night, the server re-samples the NavMesh (`ServerPathfinding.Invalidate`), forgets the lamp spots and
clears coins, then sends `MM_MapBroadcast` (also in every `MM_StateBroadcast` and to anyone who joins).
Clients follow it and show the map's name on a dark backdrop with a whoosh (`MM_MapPresenter`); the server
waits the same `MM_Maps.TitleSeconds` before anyone spawns, so the name plays alone, then the role card.
New characters face their longest clear view (`SpawnRotationFunction`), so a round never opens on a wall.
Each map card on the vote shows the map's `MM_MapSite.preview`, rendered from the map's "Preview View" child by
**Ryan > Murder Mystery > Render Map Previews** (`Editor/MM_MapPreviews.cs`, into `Materials/MapPreviews/`); the vote
names the picture set (`SharedDynamicVote.imageSet`, `ClientVote.RegisterImages`). Both maps share a night sky
(`Materials/MM_NightSky.mat`, `MM_MapSite.sky`).

Rebuild the hotel with **Ryan > Murder Mystery > Build Hotel** in a client Editor. It is generated from
plan data in metres (`Editor/Hotel/MM_HotelPlan*.cs`: rooms, walls with doors, arches and windows,
blocks, props, paintings), scaled by 5.6/1.8 so a 1.8 m person is the game's robot, textured with Poly Haven
materials (`map_hotel/Materials`), lit by `MM_HotelLighting` and checked against URP's 8 lights per
object. It saves `map_hotel/MM_MapHotel.prefab` (one switched-off instance in the scene) and its own
`map_hotel/NavMesh-Hotel.asset`, baked for the mansion's agent type, with the pool, roof, walls and all furniture
marked not walkable (`MM_HotelBuilder.NotWalkable`; `Tests/MM_HotelNavMeshTests.cs` fails on any walkable top).
The wall paintings are four landscapes drawn in code (`Editor/Hotel/MM_HotelPaintings.cs`) and saved next to
the other materials; add a scene to `MM_HotelPaintings.Scene` and its `Sample` case to hang a new one.
**Wire Maps** gathers the mansion's scene pieces under its `Map Mansion` root; it is safe to run again.

**Ryan > Murder Mystery > Light Mansion** (`Editor/MM_MansionLighting.cs`) warms the mansion. URP gives each
object only 8 lights, and the mansion's floors, walls and ceilings are a few huge meshes, so most of a hall went
black. The pass cuts every big map mesh into 4 m tiles (saved in `map1/MM_MansionTiles.asset`). The originals keep
their colliders, so physics and the NavMesh are unchanged, but stop drawing. Next it probes the floors (collider hits
with a ceiling over them and NavMesh under them). It stands a KayKit lamp with a little furniture against an
unbroken wall about every 8 m, and hangs a warm fill under a ceiling fixture wherever a spot is still dark,
about every 7 m. It leaves out any light that would put a surface over the limit and logs the worst surface.
Everything goes under `Map Mansion/MM_MansionDressing`, with no colliders, and a rerun replaces it. Run it after
**Apply Atmosphere** (it reads that pass's lamps). **Remove Mansion Lighting** undoes it.
The hotel's outside windows are frosted (they face the garden wall).

## Saved progress

`Server/MM_SaveData.cs` (version 6): rounds played, Classic wins per role, the current and best win
streak (only a round your team won *and* you survived extends it, `MM_RoundRules.ExtendsStreak`), rounds survived,
murders and throw kills, murderers shot, guns picked up, coins collected, smoke bombs thrown, the shop inventory
(`shop`: every perk, skin, smoke colour and kill effect you own and wear), the milestones already paid, and the luck
that raises a player's odds of being murderer or sheriff after rounds without the role. New shop items need no
save change: they are new ids in the same inventory.

## Code

- `Server/MM_ServerRunner.Maps.cs` the map vote and switching (see Maps). `Shared/MM_Maps.cs`, `Shared/MM_MapSite.cs`, `Client/MM_MapPresenter.cs`.
- `Server/MM_ServerRunner.cs` spawning, roles, tools, win conditions, mode vote; sends each player an `MM_StateBroadcast` twice a second.
  Its **Debug Single Npc** switch spawns one NPC `debugNpcDistance` (3) in front of the players, on whichever map is played.
- `Server/MM_ClassicRound.cs` the Classic phases above: deaths, the gun drop and the hero, coins, knife throws, results, XP and saves.
- `Server/MM_KnifeThrows.cs` server-simulated thrown knives. `Server/MM_NpcSheriff.cs` the NPC sheriff. `Server/MM_Sight.cs` line-of-sight checks.
- `Server/MM_NpcGunSeeker.cs` sends an NPC townsperson for a dropped gun nobody took.
- `Shared/MM_Protocol.cs` broadcasts between server and client. Fields are only ever appended. (The one
  exception was the MM2 rework, which removed the meeting and body-report messages and fields in the same
  change that removed meetings; server and client ship together.)
- `Shared/MM_ClassicTuning.cs`, `Shared/MM_KillClock.cs`, `Shared/MM_RoleOdds.cs`, `Shared/MM_RoundRules.cs`,
  `Shared/MM_DropRules.cs`, `Shared/MM_KnifeSkins.cs`, `Shared/MM_AliasDeck.cs` Classic tuning and pure rules (tested in `Tests/`).
- `Client/MM_ClientHUD.cs` role card and chip, coin bag, throw prompt, odds, announcements, results, sounds and effects.
  `Client/MM_KnifeFx.cs` thrown knives and knife skins.
- `Editor/MM_Authoring.cs` (menu **Ryan > Murder Mystery > Rebuild HUD and Knife**) rebuilds `Prefabs/MM_HUD.prefab`,
  `Prefabs/MM_ThrownKnife.prefab`, `Prefabs/MM_GunGlow.prefab`, one material per skin and the
  blade mask they share in `Materials/KnifeSkins/`, `Materials/MM_DroppedGun.mat` (the glowing material a
  dropped gun is drawn with), the coin (see below), and makes sure the HUD is in `murder_mystery_start.unity`. Run it from a client Editor.
  The same menu has **Apply Atmosphere** for the scene (lighting, lamps, backdrop); it does not touch the HUD.

Outside this folder: the coin look is generated by the same menu onto the shared `com.ryan.gameframework`
coin prefab, which only this game spawns: `CoinGold.mat` (emissive gold body), `CoinFace.mat` and
`CoinFace.png` (an embossed star on both faces), `CoinFloat.anim` (a steady spin), scale 70, value 1 (so the
bag and the gold counter agree). The constants are at the top of `MM_Authoring.cs`.
The mode vote's title and pitches ("Pick a mode", "One hidden murderer, one hidden sheriff") are in
`com.ryan.hud`'s `VoteDeclarations.prefab`. `LevelsServer.AwardPlayerXP` (shared by every game) sends one
"Name reached level N" line per award, for the highest level reached; the results pay the win and survival XP
as one award. `FloatingToolShared.HoverTransform` was exposed so the HUD can enlarge a dropped gun. `com.ryan.hud`'s `ClientSpectate.SetBarHidden` (opt-in, off by default) lets a game hide the spectate bar.
