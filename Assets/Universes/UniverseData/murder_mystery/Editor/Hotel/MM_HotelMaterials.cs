using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Universes.UniverseData.murder_mystery.Editor.Hotel {
    /// <summary>
    /// URP Lit materials for each <see cref="Finish"/>, made from Poly Haven's CC0 texture sets in
    /// Assets/ThirdParty/PolyHaven/Textures (colour, OpenGL normal and a packed mask map). Box faces are
    /// UV-mapped 0..1, so a material is tiled for the size of the box it goes on; materials are cached per
    /// finish and (rounded) tiling and saved next to the map, so a rebuild reuses them.
    /// </summary>
    public sealed class MM_HotelMaterials {
        const string TextureRoot = "Assets/ThirdParty/PolyHaven/Textures";

        readonly struct Look {
            public readonly string texture;
            public readonly float metres, smoothness;
            public readonly Color tint;
            /// <summary>A faint glow of its own (black for none): for a surface no lamp reaches that must still read at night.</summary>
            public readonly Color glow;
            /// <summary>
            /// Drawn on a recoloured copy of the texture's colour map (<see cref="Recolour"/>) instead of the map itself;
            /// null for the map as it is.
            /// </summary>
            public readonly Recolour? recolour;
            /// <summary>
            /// The surface's own metalness, with its smoothness taken as it is (not scaled by the mask's gloss channel);
            /// <see cref="FromMask"/> (the default) leaves both to the texture set's mask map.
            /// </summary>
            public readonly float metallic;

            public Look(string texture, float metres, Color tint, float smoothness = 1f, Color glow = default, Recolour? recolour = null, float metallic = FromMask) {
                this.texture = texture; this.metres = metres; this.tint = tint; this.smoothness = smoothness; this.glow = glow;
                this.recolour = recolour; this.metallic = metallic;
            }
        }

        /// <summary>A <see cref="Look"/> whose metalness and gloss come from its texture set's mask map.</summary>
        const float FromMask = -1f;

        /// <summary>
        /// How a copy of a texture's colour map is redrawn (<see cref="RecolouredMap"/>): its saturation kept (0 grey, 1 as
        /// it is), its average brightness set, and a basket weave pressed into it (how deep the grooves between threads
        /// darken it; 0 for none), and each weave cell darkened by its own hashed share of <see cref="mottle"/> (0 for none:
        /// the threads alone average out to a flat tone a few metres off, the cells' tones do not). Saved next to the
        /// materials as "<see cref="name"/>_texture.png".
        /// </summary>
        readonly struct Recolour {
            public readonly string name;
            public readonly float saturation, brightness, weave, mottle;

            public Recolour(string name, float saturation, float brightness, float weave, float mottle = 0f) {
                this.name = name; this.saturation = saturation; this.brightness = brightness; this.weave = weave; this.mottle = mottle;
            }
        }

        /// <summary>
        /// Woven pile: the stucco's grain as a grey (no colour of its own, so the tint alone sets the hue) at a set
        /// brightness, with a basket weave of threads pressed in, so carpets, rugs, the runner and the curtains read as
        /// woven cloth rather than a flat painted field (a rug measured a luminance spread of 4.8 on screen).
        /// </summary>
        static readonly Recolour Woven = new("Woven", 0f, WovenBrightness, WeaveDepth);
        const float WovenBrightness = 0.9f, WeaveDepth = 0.28f;
        /// <summary>
        /// The rugs' pile: the same grey with the weave pressed twice as deep, so a rug reads as a different, coarser
        /// weave from the carpet it lies on (at <see cref="WeaveDepth"/> its field measured a luminance spread of only 4.1: fine
        /// threads average out a few metres off, so each weave cell also gets its own tone).
        /// </summary>
        static readonly Recolour DeepWoven = new("WovenDeep", 0f, RugWovenBrightness, RugWeaveDepth, RugMottle);
        /// <summary>The deep weave's brightness before its grooves and cell tones darken it (by about a quarter on average), its groove depth, and how much its cells' tones vary.</summary>
        const float RugWovenBrightness = 1f, RugWeaveDepth = 0.5f, RugMottle = 0.45f;
        /// <summary>Basket-weave cells across the map (each cell's threads run the other way to its neighbours'); it must divide the map's width to tile.</summary>
        const int WeaveCellsAcross = 16;
        /// <summary>Threads in one weave cell.</summary>
        const int ThreadsPerCell = 4;
        /// <summary>
        /// The parquet, lifted: the diagonal parquet's own red-brown (about #A46636, green under 0.13 linear) crushed to
        /// #2B0901 on screen; part desaturated and brightened it is a honey oak, whose green the warm grade keeps.
        /// </summary>
        static readonly Recolour LightOak = new("LightOak", 0.6f, 0.6f, 0f);

        static readonly Color White = Color.white;
        /// <summary>A ceiling fixture's frosted glass: a soft sheen, not a mirror.</summary>
        const float FixtureSmoothness = 0.4f;
        /// <summary>
        /// The outside windows' pane (<see cref="Finish.LitGlass"/>): how opaque and glossy, its warm cream colour, and
        /// the glow that makes it read from the garden as a lamp-lit room behind a blind, not a blank white card.
        /// </summary>
        const float LitGlassOpacity = 0.85f, LitGlassSmoothness = 0.35f;
        static readonly Color LitGlassColor = new(0.95f, 0.78f, 0.52f);
        static readonly Color LitGlassGlow = new(0.45f, 0.30f, 0.14f);
        /// <summary>
        /// The windows between rooms (<see cref="Finish.FrostedGlass"/>): pale, unlit and only half opaque, so a body
        /// moving behind one still shows as a shape (a window is a way to be seen) without the room reading through.
        /// </summary>
        const float FrostOpacity = 0.5f, FrostSmoothness = 0.5f;
        static readonly Color FrostColor = new(0.86f, 0.9f, 0.92f);

        // Tints that set a finish's overall shade: each is the wanted colour divided by its texture's average
        // (stucco about 84% grey, #D7D3CF; the grass a mid olive #978459; the patio tiles a terracotta #B18156; the
        // cobbles a grey-brown #8E826D), since the texture multiplies the tint.
        /// <summary>
        /// The flat roof: tar and gravel, about #57524C. It is the cobbles' texture at a small repeat (<see cref="RoofGravelMetres"/>),
        /// so the stones read as loose gravel from above, not as one flat slab (the stucco's grain did).
        /// </summary>
        static readonly Color RoofTint = new(0.613f, 0.631f, 0.697f);
        /// <summary>Metres per repeat of the roof's gravel: the cobbles' stones at this repeat are a few centimetres across.</summary>
        const float RoofGravelMetres = 0.8f;
        /// <summary>
        /// The meadow beyond the garden wall: dark grass, about #5A6A44 (from the grass's colour). Lit only by the moon (the
        /// garden wall hides it from every lantern), it went to #060C0B on screen at #485838; it is lighter still, and glows
        /// faintly (<see cref="FieldGlow"/>), so it reads as dark grass (about #1C2418) and is still darker than the lawn.
        /// </summary>
        static readonly Color FieldTint = new(0.596f, 0.81f, 0.764f);
        /// <summary>The meadow's own faint glow (moonlit dew): just enough to lift it off black under the night grade.</summary>
        static readonly Color FieldGlow = new(0.08f, 0.1f, 0.065f);
        /// <summary>
        /// The mansion's ceilings: warm plaster, about #8A7058 over the stucco. At #473E38 the tall halls' ceilings (out of
        /// every lamp's reach) read as a black lid (#030000 on screen), and at #5E5247 still #1B0901; this is lighter
        /// again, and still a little darker and browner than the walls (<see cref="MansionPlasterTint"/>), so the rooms keep a top.
        /// </summary>
        static readonly Color DarkPlasterTint = new(0.642f, 0.531f, 0.425f);
        /// <summary>The mansion's floors: worn stone flags, about #4A4540 (from the patio tiles' terracotta), calm enough that the lamp pools read on them.</summary>
        static readonly Color MansionFloorTint = new(0.417f, 0.533f, 0.743f);
        /// <summary>
        /// The mansion's walls: warm light plaster, about #9C8A78 (over the stucco). At #6B5E52 the lit walls read #23150D
        /// on screen and the halls murky; this is about a stop lighter, so a lamp-lit wall reads about #5A4636.
        /// </summary>
        static readonly Color MansionPlasterTint = new(0.73f, 0.645f, 0.56f);
        /// <summary>
        /// The pool court's walls: a warm ochre plaster, about #94806A (over the stucco), matte. The court is open to the
        /// moon and the sky, whose blue still turned #8A7E70 a mauve-grey (#322B33 on screen), so the colour leans further
        /// to red and yellow to come out a warm sand once the moon and the sky's blue ambient have cooled it.
        /// </summary>
        static readonly Color CourtPlasterTint = new(0.69f, 0.61f, 0.51f);
        /// <summary>The court plaster's faint warm glow (the lamplight off the paving), so its shaded side reads as plaster, not #160D0C.</summary>
        static readonly Color CourtPlasterGlow = new(0.045f, 0.028f, 0.014f);
        /// <summary>The roof's plant housings and skylight curbs: galvanised grey, about #6E7072 (over the stucco), with a dull sheen.</summary>
        static readonly Color RoofUnitTint = new(0.512f, 0.53f, 0.55f);
        const float RoofUnitSmoothness = 0.6f;
        /// <summary>
        /// How glossy the mansion's plaster is (a multiplier on the stucco's own smoothness). At full gloss the walls and
        /// ceilings mirrored the scene's default sky reflection (a bright blue: the start scene has no baked lighting), and
        /// that blue sheen beat the taupe; matte plaster shows its own colour.
        /// </summary>
        const float MansionPlasterSmoothness = 0.3f;
        /// <summary>
        /// The rugs (<see cref="MM_HotelPlan"/>'s and the mansion's halls'): a dark walnut border round a warm gold field
        /// (#DBB37A), both in the deep weave (<see cref="DeepWoven"/>) with a faint glow of their own (<see cref="RugGlow"/>),
        /// and a pale cream fringe (#D8C8A8) at each end, so a rug stands apart from the darker carpet under it. In try 12
        /// the field (#C9A470 then) rendered #624431 and the border (#5A3626) was not clearly darker; the border is darker
        /// again (#42261A) and the field lighter, which also makes up for the stronger cell tones (<see cref="RugMottle"/>,
        /// which darken the field about a fifth on average), so the border lands at least 25 levels under the field.
        /// </summary>
        static readonly Color RugBorderTint = new(0.26f, 0.15f, 0.1f), RugFieldTint = new(0.86f, 0.7f, 0.48f);
        static readonly Color RugFringeTint = new(0.847f, 0.784f, 0.659f);
        /// <summary>
        /// The rugs' glow: what the carpet had in round 10, kept here when the carpet's was cut, so the rugs read lighter
        /// than the carpet they lie on.
        /// </summary>
        static readonly Color RugGlow = new(0.15f, 0.1f, 0.085f);
        /// <summary>
        /// The lobby's round rug's field: wine pile (#A84A3D), so it renders about #6A2E26 inside its dark border on the
        /// cream checker (on the runner's #8A5A48 it read a flat cream-brown, #553A2D).
        /// </summary>
        static readonly Color RugWineTint = new(0.66f, 0.29f, 0.24f);
        /// <summary>The urn's flowers: red and cream roses (#B83A3A, #E8D8B0), glowing a little so they read over the brass rim.</summary>
        static readonly Color BloomRedTint = new(0.722f, 0.227f, 0.227f), BloomCreamTint = new(0.91f, 0.847f, 0.69f);
        static readonly Color BloomGlow = new(0.1f, 0.06f, 0.05f);
        const float BloomSmoothness = 0.3f;
        const float RugSmoothness = 0.15f;
        /// <summary>Metres per repeat of the fringe's weave: fine, so the threads read as tassels.</summary>
        const float RugFringeMetres = 0.3f;
        /// <summary>
        /// The curtains half-drawn behind the outside windows (<see cref="MM_HotelBuilder"/>): a deep wine velvet, woven, with
        /// a glow of its own (lit from the room behind), so from the garden a window has depth instead of one flat cream panel.
        /// </summary>
        static readonly Color CurtainTint = new(0.55f, 0.25f, 0.21f), CurtainGlow = new(0.24f, 0.09f, 0.06f);
        const float CurtainSmoothness = 0.2f, CurtainMetres = 0.8f;
        /// <summary>
        /// The inner face of an outside window (<see cref="Finish.NightGlass"/>): the dark of the night outside, opaque, and
        /// glossy enough to pick up a faint reflection of the room's lamps.
        /// </summary>
        static readonly Color NightGlassColor = new(0.05f, 0.065f, 0.09f);
        const float NightGlassSmoothness = 0.92f;
        /// <summary>
        /// The pool's surface: a muted night teal (#1F5C74) at <see cref="WaterOpacity"/>, straight alpha-blended (not
        /// URP's premultiplied "preserve specular" blend), with only a faint glow from its underwater lights, so on screen
        /// it lands about #1F5C74, darker than the deck round it. At 0.9 opaque under a glow of (0.17, 0.33, 0.4) it read
        /// milky, #76959C, lighter than the deck, like ice. The glow is the value written to the material
        /// (<see cref="WaterGlow"/>); the base colour is sRGB like every tint here.
        /// </summary>
        const float WaterOpacity = 0.65f;
        static readonly Color WaterColor = new(0.122f, 0.361f, 0.455f, WaterOpacity), WaterGlow = new(0.012f, 0.05f, 0.08f);
        /// <summary>A little under a mirror, so the dark night sky's reflection does not swamp the water's own teal.</summary>
        const float WaterSmoothness = 0.9f;
        /// <summary>The pool's tiles: a muted blue-grey under the water, not a bright cyan that glowed through it.</summary>
        static readonly Color PoolTileTint = new(0.42f, 0.6f, 0.7f);
        /// <summary>
        /// Hotel carpet: a wine-rose (#A8604E, sRGB) over the grey woven pile (<see cref="Woven"/>), matte, so it reads as
        /// pile, not paint. The colour map is a neutral grey (the stucco's, about #D7D3CF), so the tint alone sets the hue.
        /// History, all on screen mid-room: #B07A6A with no glow crushed to #2D0F0B; #C08A78 with a glow of (0.15, 0.1,
        /// 0.085) overshot to #744C3B, brighter than the walls, and the rooms read as one beige. This is between the two,
        /// with only a trace of glow (<see cref="CarpetGlow"/>), aiming at about #4A2A22, darker than the walls.
        /// </summary>
        static readonly Color CarpetTint = new(0.659f, 0.376f, 0.306f);
        static readonly Color CarpetGlow = new(0.04f, 0.025f, 0.02f);
        /// <summary>The carpet's pile: next to no sheen, so the lamps' highlights do not streak it.</summary>
        const float CarpetSmoothness = 0.1f;
        /// <summary>The lifted parquet's (<see cref="LightOak"/>) wax: a soft sheen. At the mask's near-mirror gloss it reflected the dark room and read black.</summary>
        const float ParquetSmoothness = 0.5f;

        /// <summary>
        /// The office safe's painted steel: a blue-leaning bottle green (#335A52, sRGB), the stucco's grain at a small repeat
        /// reading as cast-iron texture, with its own metalness and satin gloss (<see cref="SafeSteelMetallic"/>,
        /// <see cref="SafeSteelSmoothness"/>) rather than the stucco mask's (metal 0, gloss scaled down to next to none).
        /// The body rendered #030300 out of the office lamps' reach in its corner, so the paint has a faint glow of its own
        /// (<see cref="SafeSteelGlow"/>), and the glow, not the tint, sets most of its colour there: moving the tint from
        /// #3E5A48 to #3A5A4A (under 2% a channel) left it olive (#374531) under the warm grade. Tint and glow both lean
        /// blue now (the glow's blue up from 0.085 to 0.1, its red down), aiming at #3A5A4A on screen.
        /// </summary>
        static readonly Color SafeSteelTint = new(0.2f, 0.353f, 0.32f), SafeSteelGlow = new(0.05f, 0.1f, 0.1f);
        const float SafeSteelSmoothness = 0.35f, SafeSteelMetallic = 0.2f;
        /// <summary>The safe's dial and handle: polished brass, about #C09A50, so the dial reads against the green steel.</summary>
        static readonly Color BrassTint = new(0.896f, 0.719f, 0.374f);
        /// <summary>The ledger's cover: a mid tan-brown leather, about #6A3A2A, light enough that its green and blue survive the grade.</summary>
        static readonly Color LeatherTint = new(0.5f, 0.28f, 0.2f);
        /// <summary>
        /// The mansion corridors' runner: a deep wine pile (#8A3A2E, sRGB) over the woven grey, with less glow than the rugs
        /// (<see cref="RunnerGlow"/>), aiming at #4A2620 to #5A2E24 on screen. History: #5A2E22 with no glow crushed to
        /// #2C0702; #8A5A48 with the rugs' glow read a dusty pink, #774833.
        /// </summary>
        static readonly Color RunnerTint = new(0.541f, 0.227f, 0.18f), RunnerGlow = new(0.07f, 0.04f, 0.03f);
        const float RunnerMetres = 1f;
        /// <summary>
        /// The hotel's lamps' shades (<see cref="LampShade"/>): the pack's palette as an emission map in a warm parchment
        /// (#FFE2B0) at this strength, so a shade reads as the light's source, not a flat grey cone (#796962) beside the
        /// bright pool on the wall. The mansion's lamps glow the same way, a little stronger.
        /// </summary>
        static readonly Color ShadeGlowTint = new(1f, 0.886f, 0.69f);
        const float ShadeGlowStrength = 0.35f;
        /// <summary>
        /// Finishes laid out as a grid (tiles, checks, parquet): rounded to whole repeats per box rather than half ones,
        /// so neighbouring floor pieces meet on a pattern line. At half repeats, a piece ending mid-tile met the next
        /// starting on a line, and the kitchen floor showed a stepped zig-zag seam across its tiles.
        /// </summary>
        static readonly HashSet<Finish> GridFinishes = new() { Finish.KitchenTiles, Finish.Marble, Finish.PoolTile, Finish.Paving, Finish.Parquet };
        /// <summary>The fewest repeats a box gets: under one repeat, rounded to halves.</summary>
        const float MinRepeats = 0.5f;
        /// <summary>Metres per repeat of the stucco's grain on the office's small pieces: a fine texture, not blotches.</summary>
        const float SmallPieceMetres = 0.5f;
        const float LeatherSmoothness = 0.5f;

        /// <summary>
        /// The parked cars' lamps: pale warm headlamp glass and deep red tail lamps, each with a faint glow of its own (the
        /// cars stand off, so not a beam: just enough that the lamps read under the night grade and the cars stop reading as
        /// untextured boxes).
        /// </summary>
        static readonly Color HeadlampColor = new(0.92f, 0.9f, 0.82f), HeadlampGlow = new(0.35f, 0.32f, 0.24f);
        static readonly Color TaillampColor = new(0.55f, 0.06f, 0.05f), TaillampGlow = new(0.3f, 0.02f, 0.015f);
        const float CarLampSmoothness = 0.85f;

        static readonly Dictionary<Finish, Look> Looks = new() {
            [Finish.Lawn] = new("leafy_grass", 4f, new Color(0.78f, 0.86f, 0.72f)),
            [Finish.Paving] = new("patio_tiles", 2f, new Color(0.92f, 0.9f, 0.86f)),
            [Finish.Cobbles] = new("cobblestone_floor_01", 3f, new Color(0.85f, 0.83f, 0.8f)),
            // Cream marble squares for the lobby: the checker tiles, warmed and polished.
            [Finish.Marble] = new("floor_tiles_06", 2.4f, new Color(1f, 0.95f, 0.86f), 1.3f),
            [Finish.Parquet] = new("diagonal_parquet", 2f, White, ParquetSmoothness, recolour: LightOak),
            [Finish.Planks] = new("brown_planks_05", 2.5f, new Color(0.9f, 0.76f, 0.6f)),
            [Finish.DarkPlanks] = new("dark_wooden_planks", 2.5f, new Color(1f, 0.9f, 0.8f)),
            [Finish.KitchenTiles] = new("interior_tiles", 1.6f, White),
            [Finish.Carpet] = new("white_stucco", 1.5f, CarpetTint, CarpetSmoothness, CarpetGlow, Woven),
            // Warm cream plaster, a shade under white so the lamp pools still show on it.
            [Finish.Stucco] = new("white_stucco", 3f, new Color(0.93f, 0.89f, 0.82f)),
            [Finish.Brick] = new("large_red_bricks", 2.5f, new Color(0.92f, 0.86f, 0.82f)),
            // Joinery, frames and the desk: a mid oak, light enough to keep its grain in lamplight.
            [Finish.Wood] = new("brown_planks_05", 2f, new Color(0.74f, 0.52f, 0.34f)),
            // A flat roof's gravel: the cobbles at a small repeat read as loose stones, matte. (The clay tiles were too dark
            // a brown to show at all under the moon, and the stucco's grain read as one flat slab from above.)
            [Finish.Roof] = new("cobblestone_floor_01", RoofGravelMetres, RoofTint, 0.3f),
            [Finish.PoolTile] = new("interior_tiles", 1f, PoolTileTint),
            // The meadow past the garden wall, darker than the lawn so the grounds still read as the lit place.
            [Finish.Field] = new("leafy_grass", 6f, FieldTint, 1f, FieldGlow),
            [Finish.DarkPlaster] = new("white_stucco", 3f, DarkPlasterTint, MansionPlasterSmoothness),
            // Stone flags at about 0.6 m: the patio tiles are low in contrast, so the floor reads calm, not as camouflage.
            [Finish.MansionFloor] = new("patio_tiles", 3f, MansionFloorTint, 0.6f),
            [Finish.MansionPlaster] = new("white_stucco", 3f, MansionPlasterTint, MansionPlasterSmoothness),
            [Finish.CourtPlaster] = new("white_stucco", 3f, CourtPlasterTint, MansionPlasterSmoothness, CourtPlasterGlow),
            [Finish.RoofUnit] = new("white_stucco", 2f, RoofUnitTint, RoofUnitSmoothness),
            // The rugs' pile: the woven grey at a small repeat.
            [Finish.RugBorder] = new("white_stucco", 1f, RugBorderTint, RugSmoothness, RugGlow, DeepWoven),
            [Finish.RugField] = new("white_stucco", 1.2f, RugFieldTint, RugSmoothness, RugGlow, DeepWoven),
            [Finish.RugFringe] = new("white_stucco", RugFringeMetres, RugFringeTint, RugSmoothness, RugGlow, DeepWoven),
            [Finish.SafeSteel] = new("white_stucco", SmallPieceMetres, SafeSteelTint, SafeSteelSmoothness, SafeSteelGlow, metallic: SafeSteelMetallic),
            [Finish.Runner] = new("white_stucco", RunnerMetres, RunnerTint, RugSmoothness, RunnerGlow, Woven),
            [Finish.RugWine] = new("white_stucco", 1.2f, RugWineTint, RugSmoothness, RugGlow, DeepWoven),
            [Finish.BloomRed] = new("white_stucco", SmallPieceMetres, BloomRedTint, BloomSmoothness, BloomGlow),
            [Finish.BloomCream] = new("white_stucco", SmallPieceMetres, BloomCreamTint, BloomSmoothness, BloomGlow),
            [Finish.Curtain] = new("white_stucco", CurtainMetres, CurtainTint, CurtainSmoothness, CurtainGlow, Woven),
            [Finish.Brass] = new("white_stucco", SmallPieceMetres, BrassTint),
            [Finish.Leather] = new("white_stucco", SmallPieceMetres, LeatherTint, LeatherSmoothness),
        };

        readonly string folder;
        readonly Dictionary<string, Material> cache = new();
        /// <summary>The recoloured colour maps (<see cref="RecolouredMap"/>) written this build, by path: each is made once.</summary>
        readonly Dictionary<string, Texture2D> recoloured = new();

        /// <param name="folder">Project folder the generated materials are saved in.</param>
        public MM_HotelMaterials(string folder) {
            this.folder = folder.TrimEnd('/');
            MM_HotelAssets.EnsureFolder(this.folder);
        }

        /// <summary>Tiling for a box: the face that matters is the one across its thinnest axis.</summary>
        static Vector2 FaceSize(Vector3 size) {
            if (size.y <= size.x && size.y <= size.z) return new Vector2(size.x, size.z);
            if (size.z <= size.x) return new Vector2(size.x, size.y);
            return new Vector2(size.z, size.y);
        }

        public Material For(Finish finish, Vector3 boxSize) => finish switch {
            Finish.Glass => Glass(),
            Finish.FrostedGlass => FrostedGlass(),
            Finish.LitGlass => LitGlass(),
            Finish.NightGlass => NightGlass(),
            Finish.Water => Water(),
            Finish.Glow => Glow(),
            Finish.CarHeadlamp => Lamp("CarHeadlamp", HeadlampColor, HeadlampGlow),
            Finish.CarTaillamp => Lamp("CarTaillamp", TaillampColor, TaillampGlow),
            _ => For(finish, FaceSize(boxSize)),
        };

        /// <summary>How many metres one repeat of a textured finish covers (for surfaces UV-mapped in metres, not 0..1).</summary>
        public static float RepeatMetres(Finish finish) => Looks[finish].metres;

        /// <summary>
        /// A textured finish at one repeat per UV unit, for meshes whose UVs are laid out in repeats
        /// (position / <see cref="RepeatMetres"/>) rather than 0..1 across a box.
        /// </summary>
        public Material Repeating(Finish finish) => For(finish, Vector2.one * Looks[finish].metres);

        Material For(Finish finish, Vector2 faceMetres) {
            Look look = Looks[finish];
            // Round to half repeats so boxes of similar sizes share a material (whole ones for grids: GridFinishes).
            bool grid = GridFinishes.Contains(finish);
            Vector2 tiling = new(Repeats(faceMetres.x / look.metres, grid), Repeats(faceMetres.y / look.metres, grid));
            string name = $"{finish}_{tiling.x:0.#}x{tiling.y:0.#}";
            if (cache.TryGetValue(name, out Material cached)) return cached;
            Material material = LoadOrCreate(name, "Universal Render Pipeline/Lit");
            string dir = $"{TextureRoot}/{look.texture}/{look.texture}";
            Texture2D colour = look.recolour is Recolour recolour
                ? RecolouredMap(look.texture, recolour)
                : Texture($"{dir}_diff.jpg", TextureImporterType.Default, true);
            material.SetTexture("_BaseMap", colour);
            material.SetColor("_BaseColor", look.tint);
            material.SetTextureScale("_BaseMap", tiling);
            material.SetTexture("_BumpMap", Texture($"{dir}_nor_gl.jpg", TextureImporterType.NormalMap, false));
            material.SetFloat("_BumpScale", 1f);
            material.EnableKeyword("_NORMALMAP");
            // Mask map: R metallic, G occlusion, A smoothness.
            Texture2D mask = Texture($"{dir}_mask.png", TextureImporterType.Default, false);
            material.SetFloat("_SmoothnessTextureChannel", 0f);
            material.SetFloat("_Smoothness", Mathf.Clamp01(look.smoothness));
            if (look.metallic >= 0f) {
                // Its own metal and gloss: no metallic-gloss map (a saved material that had one must lose it).
                material.SetTexture("_MetallicGlossMap", null);
                material.DisableKeyword("_METALLICSPECGLOSSMAP");
                material.SetFloat("_Metallic", Mathf.Clamp01(look.metallic));
            } else {
                material.SetTexture("_MetallicGlossMap", mask);
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            material.SetTexture("_OcclusionMap", mask);
            material.SetFloat("_OcclusionStrength", 1f);
            material.EnableKeyword("_OCCLUSIONMAP");
            if (look.glow.maxColorComponent > 0f)
                Emit(material, look.glow);
            else
                NoGlow(material);
            EditorUtility.SetDirty(material);
            return cache[name] = material;
        }

        /// <summary>
        /// A box's repeats across one face: rounded to halves (at least <see cref="MinRepeats"/>), or for a grid finish to
        /// whole repeats once it holds one, so every piece starts and ends on a pattern line.
        /// </summary>
        static float Repeats(float repeats, bool grid) =>
            grid && repeats >= 1f ? Mathf.Round(repeats) : Mathf.Max(MinRepeats, Mathf.Round(repeats * 2f) * 0.5f);

        /// <summary>
        /// A copy of <paramref name="texture"/>'s colour map redrawn as <paramref name="recolour"/> says (saturation, average
        /// brightness, weave), written as a PNG next to the materials and imported like the texture sets; made once a build.
        /// </summary>
        Texture2D RecolouredMap(string texture, Recolour recolour) {
            string path = $"{folder}/{recolour.name}_{texture}.png";
            if (recoloured.TryGetValue(path, out Texture2D made) && made != null)
                return made;
            string source = $"{TextureRoot}/{texture}/{texture}_diff.jpg";
            var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try {
                if (!image.LoadImage(File.ReadAllBytes(source)))
                    throw new IOException($"[MM] Could not read the texture {source}.");
                Color[] pixels = image.GetPixels();
                float average = 0f;
                foreach (Color pixel in pixels)
                    average += pixel.grayscale;
                average /= pixels.Length;
                float gain = recolour.brightness / Mathf.Max(average, 0.001f);
                int width = image.width, cell = Mathf.Max(1, width / WeaveCellsAcross);
                for (int i = 0; i < pixels.Length; i++) {
                    Color pixel = pixels[i];
                    float grey = pixel.grayscale;
                    Color colour = Color.Lerp(new Color(grey, grey, grey), pixel, recolour.saturation) * gain;
                    int x = i % width, y = i / width;
                    colour *= (1f - recolour.weave * Groove(x, y, cell)) * (1f - recolour.mottle * CellTone(x / cell, y / cell));
                    pixels[i] = new Color(Mathf.Clamp01(colour.r), Mathf.Clamp01(colour.g), Mathf.Clamp01(colour.b), 1f);
                }
                image.SetPixels(pixels);
                image.Apply(false);
                File.WriteAllBytes(path, image.EncodeToPNG());
            } finally {
                Object.DestroyImmediate(image);
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return recoloured[path] = Texture(path, TextureImporterType.Default, true);
        }

        /// <summary>A repeatable 0..1 tone for weave cell (<paramref name="column"/>, <paramref name="row"/>), so the cells' shades vary without a pattern.</summary>
        static float CellTone(int column, int row) {
            unchecked {
                uint h = (uint)column * 73856093u ^ (uint)row * 19349663u;
                h ^= h >> 13;
                h *= 0x5bd1e995u;
                h ^= h >> 15;
                return (h & 0xffffu) / 65535f;
            }
        }

        /// <summary>
        /// A basket weave at pixel (<paramref name="x"/>, <paramref name="y"/>): 0 on a thread's crown, 1 deep in the groove
        /// between two. Threads run across in one cell (<paramref name="cell"/> pixels square) and along in the next.
        /// </summary>
        static float Groove(int x, int y, int cell) {
            bool across = ((x / cell + y / cell) & 1) == 0;
            float threads = (across ? y : x) % cell * ThreadsPerCell / (float)cell;
            return 1f - Mathf.Sin((threads - Mathf.Floor(threads)) * Mathf.PI);
        }

        /// <summary>
        /// The hotel's standing and table lamps' material: a copy of the pack's (<paramref name="source"/>) with its palette
        /// as the emission map in <see cref="ShadeGlowTint"/>, so the cream shade glows and the dark pole barely at all.
        /// </summary>
        public Material LampShade(Material source) {
            const string name = "HotelLampShade";
            if (cache.TryGetValue(name, out Material cached)) return cached;
            string path = $"{folder}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) {
                material = new Material(source);
                AssetDatabase.CreateAsset(material, path);
            } else {
                material.shader = source.shader;
                material.CopyPropertiesFromMaterial(source);
            }
            material.SetTexture("_EmissionMap", source.mainTexture);
            Emit(material, ShadeGlowTint * ShadeGlowStrength);
            EditorUtility.SetDirty(material);
            return cache[name] = material;
        }

        /// <summary>A painting's canvas (<see cref="MM_HotelPaintings"/>), saved with the other materials.</summary>
        public Material Painting(MM_HotelPaintings.Scene scene, Vector2 canvasMetres, bool mirrored = false) =>
            MM_HotelPaintings.MaterialFor(scene, canvasMetres, folder, mirrored);

        Material Glass() => Transparent("Glass", new Color(0.72f, 0.86f, 0.95f, 0.2f), 0.95f, Color.black);

        /// <summary>
        /// The outside windows' pane: warm and glowing, so from the garden it reads as a lamp-lit room behind a blind,
        /// and from inside as a lit window rather than a view of the garden wall's brick a few metres off.
        /// </summary>
        Material LitGlass() => LitGlass(1f);

        /// <summary>
        /// The outside windows' pane with its glow at <paramref name="level"/> of <see cref="LitGlassGlow"/>, so the lit
        /// windows along a front are not all one flat cream (<see cref="MM_HotelBuilder"/> picks a level per window).
        /// Levels are rounded to tenths, so a front shares a few materials.
        /// </summary>
        public Material LitGlass(float level) {
            float tenths = Mathf.Round(level * 10f) / 10f;
            string name = Mathf.Approximately(tenths, 1f) ? "LitGlass" : $"LitGlass_{tenths * 100f:0}";
            return Transparent(name, WithAlpha(LitGlassColor, LitGlassOpacity), LitGlassSmoothness, LitGlassGlow * tenths);
        }

        /// <summary>The inner face of an outside window: the night beyond it, dark and glossy (see <see cref="NightGlassColor"/>).</summary>
        Material NightGlass() {
            const string name = "NightGlass";
            if (cache.TryGetValue(name, out Material cached)) return cached;
            Material material = LoadOrCreate(name, "Universal Render Pipeline/Lit");
            material.SetColor("_BaseColor", NightGlassColor);
            material.SetFloat("_Smoothness", NightGlassSmoothness);
            material.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(material);
            return cache[name] = material;
        }

        /// <summary>Frosted glass for the windows between rooms (see <see cref="FrostOpacity"/>).</summary>
        Material FrostedGlass() => Transparent("FrostedGlass", WithAlpha(FrostColor, FrostOpacity), FrostSmoothness, Color.black);

        static Color WithAlpha(Color color, float alpha) => new(color.r, color.g, color.b, alpha);

        /// <summary>The pool's surface: see-through blue that glows a little, so the court has a centre at night.</summary>
        Material Water() => Transparent("Water", WaterColor, WaterSmoothness, WaterGlow, preserveSpecular: false);

        /// <summary>
        /// A ceiling fixture's glass: opaque, warm and glowing, its strength capped at
        /// <see cref="MM_HotelLighting.MaxFixtureGlow"/> so the bloom round it stays a soft halo.
        /// </summary>
        Material Glow() {
            const string name = "FixtureGlow";
            if (cache.TryGetValue(name, out Material cached)) return cached;
            Material material = LoadOrCreate(name, "Universal Render Pipeline/Lit");
            material.SetColor("_BaseColor", MM_HotelLighting.FixtureColor);
            material.SetFloat("_Smoothness", FixtureSmoothness);
            Emit(material, MM_HotelLighting.FixtureColor * Mathf.Min(MM_HotelLighting.FixtureGlow, MM_HotelLighting.MaxFixtureGlow));
            EditorUtility.SetDirty(material);
            return cache[name] = material;
        }

        /// <summary>A parked car's lamp glass (<see cref="Finish.CarHeadlamp"/>, <see cref="Finish.CarTaillamp"/>): opaque, glossy and faintly glowing.</summary>
        Material Lamp(string name, Color color, Color glow) {
            if (cache.TryGetValue(name, out Material cached)) return cached;
            Material material = LoadOrCreate(name, "Universal Render Pipeline/Lit");
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", CarLampSmoothness);
            Emit(material, glow);
            EditorUtility.SetDirty(material);
            return cache[name] = material;
        }

        /// <summary>Makes a material glow in <paramref name="emission"/>.</summary>
        static void Emit(Material material, Color emission) {
            material.SetColor("_EmissionColor", emission);
            material.EnableKeyword("_EMISSION");
            // URP's material validation strips _EMISSION unless the material says it emits in real time.
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        /// <summary>Makes a material stop glowing: a saved material that used to glow (the frosted panes did) must stop.</summary>
        static void NoGlow(Material material) {
            material.SetColor("_EmissionColor", Color.black);
            material.DisableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        }

        /// <summary>
        /// A see-through Lit material. With <paramref name="preserveSpecular"/> (URP's default) the colour is premultiplied by
        /// its alpha and blended with One, so reflections stay at full strength; without it the blend is straight SrcAlpha,
        /// so a surface at partial alpha (the water) shows that much of what is under it and its sheen does not wash it out.
        /// </summary>
        Material Transparent(string name, Color color, float smoothness, Color emission, bool preserveSpecular = true) {
            if (cache.TryGetValue(name, out Material cached)) return cached;
            Material material = LoadOrCreate(name, "Universal Render Pipeline/Lit");
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            // Left to URP's material validation when on (it sets the One blend and the premultiply keyword itself).
            if (!preserveSpecular) {
                material.SetFloat("_BlendModePreserveSpecular", 0f);
                material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            }
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (emission.maxColorComponent > 0f)
                Emit(material, emission);
            else
                NoGlow(material);
            EditorUtility.SetDirty(material);
            return cache[name] = material;
        }

        Material LoadOrCreate(string name, string shader) {
            string path = $"{folder}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>Loads a texture, fixing its import settings (normal map, linear masks, repeat) once.</summary>
        static Texture2D Texture(string path, TextureImporterType type, bool sRGB) {
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
                throw new System.IO.FileNotFoundException($"[MM] Missing texture {path}.");
            if (importer.textureType != type || importer.sRGBTexture != sRGB || importer.wrapMode != TextureWrapMode.Repeat || importer.maxTextureSize != 1024) {
                importer.textureType = type;
                importer.sRGBTexture = sRGB;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.mipmapEnabled = true;
                importer.anisoLevel = 4;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
