using System.Collections.Generic;
using UnityEngine;

namespace Universes.UniverseData.murder_mystery.Editor.Hotel {
    /// <summary>The furniture, lamps and garden of Hotel Aurora (see <see cref="MM_HotelPlan"/>).</summary>
    public static partial class MM_HotelPlan {
        /// <summary>The guest rooms' door x along the corridor (room centres).</summary>
        static readonly float[] GuestRoomCentres = { 5.6f, 16.8f, 28f, 39.2f, 50.4f };

        public static readonly PropSpec[] Props = BuildProps();

        static PropSpec Solid(string model, float x, float z, float yaw = 0f, float scale = 1f, float y = 0f) => new(model, P(x, y, z), yaw, scale);
        static PropSpec Flat(string model, float x, float z, float yaw = 0f, float scale = 1f, float y = 0f) => new(model, P(x, y, z), yaw, scale, solid: false);
        static PropSpec Lamp(string model, float x, float z, float yaw = 0f, float y = 0f) => new(model, P(x, y, z), yaw, 1f, solid: !model.EndsWith("lamp_table"), lit: true);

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
            // Between the guest room doors: a plant under a picture.
            string[] pictures = { "furniture/pictureframe_large_A", "furniture/pictureframe_medium", "furniture/pictureframe_large_B", "furniture/pictureframe_medium" };
            float[] between = { 11.2f, 22.4f, 33.6f, 44.8f };
            for (int i = 0; i < between.Length; i++) {
                p.Add(Solid("furniture/cactus_small_A", between[i], 33.5f));
                p.Add(Flat(pictures[i], between[i], 33.85f, 180f, 1f, 1.7f));
            }
            p.Add(Flat("furniture/rug_rectangle_stripes_B", 28f, 32f, 90f, 2.2f));
        }

        static void GuestRooms(List<PropSpec> p) {
            for (int i = 0; i < GuestRoomCentres.Length; i++) {
                float cx = GuestRoomCentres[i];
                p.Add(Solid(i % 2 == 0 ? "furniture/bed_double_A" : "furniture/bed_double_B", cx - 2.6f, 39.6f, 180f));
                p.Add(Flat("furniture/rug_oval_A", cx - 2.6f, 36.6f));
                p.Add(Solid("furniture/cabinet_small", cx - 5f, 41.4f, 180f));
                p.Add(Lamp("furniture/lamp_table", cx - 5f, 41.4f, 0f, 0.8f));
                p.Add(Solid("furniture/armchair", cx + 3.2f, 36.6f, -45f));
                p.Add(Solid("furniture/table_small", cx + 3.6f, 39.4f));
                p.Add(Solid("furniture/shelf_A_small", cx + 4.6f, 41.5f, 180f));
                p.Add(Lamp("furniture/lamp_standing", cx + 1.2f, 41.4f));
            }
        }

        static void Garden(List<PropSpec> p) {
            // The drive: a taxi at the door, a car parked, street lamps down to the gate.
            p.Add(Solid("city/car_taxi", 21f, -5f, 90f));
            p.Add(Solid("city/car_sedan", 38f, -8f, -90f));
            p.Add(Solid("halloween/tree_pine_orange_medium", 28f, -14f, 0f, 1f, 0.9f));
            foreach (float x in new[] { 15f, 41f })
            foreach (float z in new[] { -3f, -14f })
                p.Add(Lamp("city/streetlight", x, z, x < 28f ? 90f : -90f));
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
