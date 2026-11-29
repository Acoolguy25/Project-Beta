using System.Collections.Generic;
using UnityEngine;

namespace Universes.UniverseData.murder_mystery.Editor.Hotel {
    /// <summary>The furniture, lamps and garden of Hotel Aurora (see <see cref="MM_HotelPlan"/>).</summary>
    public static partial class MM_HotelPlan {
        // Declared before Props: static fields are set up in order, and Props is built from these.
        /// <summary>The guest rooms' door x along the corridor (room centres).</summary>
        static readonly float[] GuestRoomCentres = { 5.6f, 16.8f, 28f, 39.2f, 50.4f };
        /// <summary>Front-wall lanterns: between the windows (x 4, 11, 21, 35, 45, 52) and either side of the arch (x 28).</summary>
        static readonly float[] FrontSconces = { 7.5f, 16f, 24.5f, 31.5f, 40f, 48.5f };
        const float SconceHeight = 2.2f, SconceOut = 0.35f;
        /// <summary>Every guest room is this wide: the dividing walls sit half of it either side of a centre.</summary>
        const float GuestRoomWidth = 11.2f;
        /// <summary>The wall between the corridor and the guest rooms, and the rooms' back (outside) wall, as plan z.</summary>
        const float CorridorNorthWall = 34f, GuestRoomBackWall = 42f;
        /// <summary>Each bed sits this far west of its room's centre, headboard to the back wall at <see cref="BedZ"/>.</summary>
        const float BedOffset = 2.6f, BedZ = 39.6f;
        /// <summary>The nightstands stand this far either side of the bed, against the back wall at <see cref="NightstandZ"/>.</summary>
        const float NightstandGap = 2.4f, NightstandZ = 41.4f, TableLampHeight = 0.8f;

        /// <summary>Canvas sizes, in plan metres: a corridor landscape between doors, a wider one over each bed.</summary>
        static readonly Vector2 CorridorCanvas = new(1.2f, 0.85f), BedCanvas = new(1.5f, 0.95f);
        /// <summary>Canvas centre heights: eye level in the corridor, above the headboard in the rooms.</summary>
        const float CorridorPaintingHeight = 1.7f, BedPaintingHeight = 1.9f;

        public static readonly PropSpec[] Props = BuildProps();
        public static readonly PaintingSpec[] Paintings = BuildPaintings();

        static PropSpec Solid(string model, float x, float z, float yaw = 0f, float scale = 1f, float y = 0f) => new(model, P(x, y, z), yaw, scale);
        static PropSpec Flat(string model, float x, float z, float yaw = 0f, float scale = 1f, float y = 0f) => new(model, P(x, y, z), yaw, scale, solid: false);
        /// <summary>A light: solid when it stands on the floor, not when it sits on a table or hangs on a wall (<paramref name="y"/> above 0).</summary>
        static PropSpec Lamp(string model, float x, float z, float yaw = 0f, float y = 0f) => new(model, P(x, y, z), yaw, 1f, solid: y <= 0f, lit: true);

        static PropSpec[] BuildProps() {
            var props = new List<PropSpec>();
            Lounge(props);
            Lobby(props);
            Restaurant(props);
            Ballroom(props);
            PoolCourt(props);
            Kitchen(props);
            BackOfHouse(props);
            GuestRooms(props);
            Garden(props);
            return props.ToArray();
        }

        static void Lounge(List<PropSpec> p) {
            for (int i = 0; i < 4; i++) p.Add(Solid("furniture/chair_stool_wood", 5f, 3.4f + i * 1.8f));
            // Two armchair corners round low tables, and a couch facing the room.
            p.Add(Flat("furniture/rug_oval_A", 11f, 4f));
            p.Add(Solid("furniture/table_low", 11f, 4f));
            p.Add(Solid("furniture/armchair_pillows", 9.2f, 4f, 90f));
            p.Add(Solid("furniture/armchair_pillows", 12.8f, 4f, -90f));
            p.Add(Flat("furniture/rug_oval_B", 11f, 9f));
            p.Add(Solid("furniture/couch_pillows", 11f, 10.9f, 180f));
            p.Add(Solid("furniture/table_low", 11f, 8.8f));
            p.Add(Lamp("furniture/lamp_standing", 15f, 1f));
            p.Add(Lamp("furniture/lamp_standing", 7.6f, 11.2f));
            p.Add(Lamp("furniture/lamp_standing", 1.2f, 11f));
            p.Add(Lamp("furniture/lamp_standing", 1.2f, 1f));
        }

        static void Lobby(List<PropSpec> p) {
            // Waiting area east of the front door: two couches over a rug.
            p.Add(Flat("furniture/rug_rectangle_A", 34f, 6f, 90f, 1.4f));
            p.Add(Solid("furniture/couch_pillows", 34f, 3.4f));
            p.Add(Solid("furniture/couch_pillows", 34f, 8.6f, 180f));
            p.Add(Solid("furniture/table_low", 34f, 6f));
            p.Add(Solid("furniture/armchair", 37.8f, 6f, -90f));
            // Plants either side of the door, and the desk lamp.
            p.Add(Solid("furniture/cactus_medium_A", 25.4f, 1f));
            p.Add(Solid("furniture/cactus_medium_B", 30.6f, 1f));
            p.Add(Lamp("furniture/lamp_table", 21f, 9.6f, 0f, 1.1f));
            p.Add(Lamp("furniture/lamp_standing", 17f, 1f));
            p.Add(Lamp("furniture/lamp_standing", 39f, 1f));
            p.Add(Lamp("furniture/lamp_standing", 39f, 11f));
        }

        static void Restaurant(List<PropSpec> p) {
            float[] xs = { 44f, 48.5f, 53f };
            float[] zs = { 3.5f, 8.2f };
            foreach (float x in xs)
            foreach (float z in zs) {
                p.Add(Solid("restaurant/table_round_A_decorated", x, z));
                p.Add(Solid("restaurant/chair_A", x - 1.1f, z, 90f));
                p.Add(Solid("restaurant/chair_A", x + 1.1f, z, -90f));
            }
            p.Add(Lamp("furniture/lamp_standing", 41f, 1f));
            p.Add(Lamp("furniture/lamp_standing", 55f, 1f));
            p.Add(Lamp("furniture/lamp_standing", 55f, 11f));
            p.Add(Lamp("furniture/lamp_standing", 41f, 11f));
        }

        static void Ballroom(List<PropSpec> p) {
            p.Add(Flat("furniture/rug_rectangle_stripes_A", 8f, 19f, 90f, 2f));
            // Tables for the guests round the dance floor.
            p.Add(Solid("restaurant/table_round_A_small_decorated", 2f, 14.2f));
            p.Add(Solid("restaurant/table_round_A_small_decorated", 14f, 21f));
            p.Add(Solid("restaurant/table_round_A_small_decorated", 2f, 25f));
            // The band's chairs on the stage (its top is 0.6 m up).
            p.Add(Solid("furniture/chair_B_wood", 4.5f, 28f, 180f, 1f, 0.6f));
            p.Add(Solid("furniture/chair_B_wood", 7.5f, 28f, 180f, 1f, 0.6f));
            p.Add(Lamp("furniture/lamp_standing", 1f, 13f));
            p.Add(Lamp("furniture/lamp_standing", 15f, 13f));
            p.Add(Lamp("furniture/lamp_standing", 2.4f, 29.2f, 0f, 0.6f));
            p.Add(Lamp("furniture/lamp_standing", 9.6f, 29.2f, 0f, 0.6f));
            p.Add(Lamp("furniture/lamp_standing", 15f, 29f));
        }

        static void PoolCourt(List<PropSpec> p) {
            p.Add(Lamp("city/streetlight", 18.5f, 14.5f, 45f));
            p.Add(Lamp("city/streetlight", 37.5f, 14.5f, -45f));
            p.Add(Lamp("city/streetlight", 18.5f, 27.5f, 135f));
            p.Add(Lamp("city/streetlight", 37.5f, 27.5f, -135f));
            p.Add(Solid("city/bench", 28f, 14.4f, 0f));
            p.Add(Solid("city/bench", 28f, 27.6f, 180f));
            p.Add(Solid("city/bench", 18.3f, 21f, 90f));
            p.Add(Solid("city/bench", 37.7f, 21f, -90f));
            foreach (var (x, z) in new[] { (17.2f, 13.2f), (38.8f, 13.2f), (17.2f, 28.8f), (38.8f, 28.8f) })
                p.Add(Solid("city/bush", x, z));
            p.Add(Solid("halloween/tree_pine_yellow_medium", 20f, 21f));
            p.Add(Solid("halloween/tree_pine_yellow_medium", 36f, 21f));
            p.Add(Lamp("halloween/lantern_standing", 22.4f, 17.9f));
            p.Add(Lamp("halloween/lantern_standing", 33.6f, 24.1f));
        }

        static void Kitchen(List<PropSpec> p) {
            // Counters along the north wall (left of the linen-room door), the cooking line on the east wall.
            for (int i = 0; i < 4; i++) p.Add(Solid("restaurant/kitchencounter_straight_A_backsplash", 41.4f + i * 2f, 25.2f, 180f));
            p.Add(Solid("restaurant/kitchencounter_sink_backsplash", 49.4f, 25.2f, 180f));
            p.Add(Solid("restaurant/stove_multi", 55.2f, 13.5f, -90f));
            p.Add(Solid("restaurant/oven", 55.2f, 15.6f, -90f));
            p.Add(Solid("restaurant/fridge_A", 55.2f, 22.6f, -90f));
            p.Add(Solid("restaurant/fridge_A_decorated", 55.2f, 24.6f, -90f));
            // Two prep islands in the middle of the room: cover to dodge round.
            foreach (float x in new[] { 45.5f, 50.5f })
            foreach (float z in new[] { 17.6f, 20.4f })
                p.Add(Solid("restaurant/kitchentable_A_large_decorated", x, z, 90f));
            p.Add(Solid("restaurant/crate_tomatoes", 41f, 13f));
            p.Add(Solid("restaurant/crate_potatoes", 42.2f, 13f));
        }

        static void BackOfHouse(List<PropSpec> p) {
            // The manager's office: a desk, a lamp and a bookcase.
            p.Add(Solid("furniture/table_medium", 44f, 28.6f));
            p.Add(Solid("furniture/chair_A_wood", 44f, 29.5f, 180f));
            p.Add(Lamp("furniture/lamp_table", 45f, 28.6f, 0f, 0.75f));
            p.Add(Solid("furniture/shelf_B_large_decorated", 40.5f, 28f, 90f));
            p.Add(Solid("furniture/cabinet_medium_decorated", 47.3f, 29.4f, 180f));
            // The corridor: a console table with a lamp at the west end, plants between the doors.
            p.Add(Solid("furniture/cabinet_small_decorated", 0.6f, 32f, 90f));
            p.Add(Lamp("furniture/lamp_table", 0.6f, 32f, 0f, 0.8f));
            // Between the guest room doors: a plant under a painting (BuildPaintings).
            foreach (float wall in CorridorPaintingXs())
                p.Add(Solid("furniture/cactus_small_A", wall, 33.5f));
        }

        static void GuestRooms(List<PropSpec> p) {
            for (int i = 0; i < GuestRoomCentres.Length; i++) {
                float cx = GuestRoomCentres[i];
                float bed = cx - BedOffset;
                p.Add(Solid(i % 2 == 0 ? "furniture/bed_double_A" : "furniture/bed_double_B", bed, BedZ, 180f));
                p.Add(Flat("furniture/rug_oval_A", bed, BedZ - 3f));
                // A painting over the bed (BuildPaintings) and a nightstand with a lamp either side of it.
                foreach (float side in new[] { -NightstandGap, NightstandGap }) {
                    p.Add(Solid("furniture/cabinet_small", bed + side, NightstandZ, 180f));
                    p.Add(Lamp("furniture/lamp_table", bed + side, NightstandZ, 0f, TableLampHeight));
                }
                p.Add(Solid("furniture/armchair", cx + 3.2f, 36.6f, -45f));
                p.Add(Solid("furniture/table_small", cx + 3.6f, 39.4f));
                p.Add(Solid("furniture/shelf_A_small", cx + 4.6f, 41.5f, 180f));
                p.Add(Lamp("furniture/lamp_standing", cx + 1.2f, 41.4f));
            }
        }

        /// <summary>The paintings: one on each corridor wall between guest room doors, and one over every bed.</summary>
        static PaintingSpec[] BuildPaintings() {
            var paintings = new List<PaintingSpec>();
            MM_HotelPaintings.Scene[] scenes = MM_HotelPaintings.All;
            float[] corridor = CorridorPaintingXs();
            for (int i = 0; i < corridor.Length; i++)
                paintings.Add(new PaintingSpec(scenes[i % scenes.Length], P(corridor[i], CorridorPaintingHeight, CorridorNorthWall - InteriorThickness * 0.5f), 180f, CorridorCanvas));
            for (int i = 0; i < GuestRoomCentres.Length; i++)
                paintings.Add(new PaintingSpec(scenes[(i + 2) % scenes.Length], P(GuestRoomCentres[i] - BedOffset, BedPaintingHeight, GuestRoomBackWall - ExteriorThickness * 0.5f), 180f, BedCanvas));
            return paintings.ToArray();
        }

        /// <summary>The corridor walls between neighbouring guest room doors: half a room either side of each centre.</summary>
        static float[] CorridorPaintingXs() {
            var xs = new float[GuestRoomCentres.Length - 1];
            for (int i = 0; i < xs.Length; i++)
                xs[i] = GuestRoomCentres[i] + GuestRoomWidth * 0.5f;
            return xs;
        }

        static void Garden(List<PropSpec> p) {
            // The drive: a taxi at the door, a car parked, street lamps down to the gate.
            p.Add(Solid("city/car_taxi", 21f, -5f, 90f));
            p.Add(Solid("city/car_sedan", 38f, -8f, -90f));
            p.Add(Solid("halloween/tree_pine_orange_medium", 28f, -14f, 0f, 1f, 0.9f));
            foreach (float x in new[] { 15f, 41f })
            foreach (float z in new[] { -3f, -14f })
                p.Add(Lamp("city/streetlight", x, z, x < 28f ? 90f : -90f));
            // Lanterns on the front wall between the windows, along the front walk, and street lamps down both side
            // paths, so the outside is never dark.
            foreach (float x in FrontSconces)
                p.Add(Lamp("halloween/lantern_hanging", x, -SconceOut, 180f, SconceHeight));
            foreach (float x in new[] { 5f, 11f, 45f, 51f })
                p.Add(Lamp("halloween/lantern_standing", x, -2.4f));
            foreach (float z in new[] { 6f, 22f, 38f }) {
                p.Add(Lamp("city/streetlight", -4f, z, 0f));
                p.Add(Lamp("city/streetlight", 60f, z, 180f));
            }
            // Hedges along the front, trees round the gardens, lanterns along the back.
            foreach (float x in new[] { 2f, 8f, 14f, 42f, 48f, 54f })
                p.Add(Solid("city/bush", x, -1.2f));
            foreach (var (x, z) in new[] { (-8f, -10f), (64f, -10f), (-8f, 10f), (64f, 8f), (-8f, 34f), (64f, 40f), (8f, 49f), (30f, 49f), (50f, 49f) })
                p.Add(Solid("halloween/tree_pine_orange_large", x, z));
            foreach (var (x, z) in new[] { (-7f, 0f), (-7f, 24f), (-7f, 46f), (63f, 0f), (63f, 26f), (63f, 46f), (20f, 47f), (40f, 47f) })
                p.Add(Lamp("halloween/lantern_standing", x, z));
            p.Add(Solid("city/bench", -9f, 21f, 90f));
            p.Add(Solid("city/bench", 28f, 50f, 180f));
            // The kitchen's service yard by the east door.
            p.Add(Solid("restaurant/crate_carrots", 58f, 15.5f));
            p.Add(Solid("restaurant/crate_onions", 58.4f, 23f));
            p.Add(Solid("city/dumpster", 60f, 13f, 90f));
        }
    }
}
