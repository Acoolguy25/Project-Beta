using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Universes.UniverseData.murder_mystery.Editor.Hotel {
    /// <summary>
    /// Builds <see cref="MM_HotelPlan"/> under one root, in plan metres, then scales the root to the game's
    /// characters, so the plan reads like a real floor plan. Walls are split round their doors and windows
    /// (and into short pieces, for the per-object light limit), outside walls get a brick skin, rooms get a
    /// floor, a ceiling and a roof over them, props get box colliders, and lit props and big rooms get
    /// shadowless point lights (<see cref="MM_HotelLighting"/>).
    /// </summary>
    public sealed class MM_HotelBuilder {
        /// <summary>Name of the group that holds the pool's basin (the NavMesh treats it as not walkable).</summary>
        public const string PoolBasinName = "Pool Basin";

        readonly MM_HotelMaterials materials;
        readonly float scale;
        readonly Transform root;
        Transform structure, glazing, furniture, lighting, grounds;
        // Unlit or decorative renderers the light-reach check skips (glass, water, roofs above the ceilings).
        readonly HashSet<Renderer> skipLightCheck = new();
        readonly List<Transform> notWalkable = new();

        /// <param name="scale">World units per plan metre.</param>
        public MM_HotelBuilder(MM_HotelMaterials materials, float scale, string name) {
            this.materials = materials;
            this.scale = scale;
            root = new GameObject(name).transform;
        }

        public Transform Root => root;
        public Transform PoolBasin { get; private set; }

        /// <summary>
        /// Groups whose tops must never be NavMesh: the pool, the roof, every wall (garden walls and the pool rim
        /// included) and all furniture, desks and counters. Baked as walkable, each top becomes an island that
        /// NPCs, coins and spawns land on (a figure on the roof or a car).
        /// </summary>
        public IReadOnlyList<Transform> NotWalkable => notWalkable;

        public Transform Build() {
            structure = Group("Structure");
            glazing = Group("Windows");
            furniture = Group("Furniture");
            notWalkable.Add(furniture);
            lighting = Group("Lights");
            grounds = Group("Grounds");
            BuildGrounds();
            foreach (RoomSpec room in MM_HotelPlan.Rooms)
                BuildRoom(room);
            BuildRoof();
            BuildPool();
            foreach (WallSpec wall in MM_HotelPlan.Walls)
                BuildWall(wall);
            foreach (BlockSpec block in MM_HotelPlan.Blocks)
                Box(block.name, furniture, block.center, block.size, block.finish);
            foreach (PropSpec prop in MM_HotelPlan.Props)
                PlaceProp(prop);
            foreach (PaintingSpec painting in MM_HotelPlan.Paintings)
                HangPainting(painting);
            root.localScale = Vector3.one * scale;
            // Ranges grow with the map; intensities with its square (point lights fall off with distance squared).
            foreach (Light light in lighting.GetComponentsInChildren<Light>()) {
                light.range *= scale;
                light.intensity *= scale * scale;
            }
            return root;
        }

        Transform Group(string name, Transform parent = null) {
            Transform group = new GameObject(name).transform;
            group.SetParent(parent != null ? parent : root, false);
            return group;
        }

        // ---------------------------------------------------------------- boxes

        /// <summary>A textured box in plan metres (centre and size), with a collider unless told otherwise.</summary>
        GameObject Box(string name, Transform parent, Vector3 center, Vector3 size, Finish finish, bool collider = true, bool shadows = true) {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = center;
            box.transform.localScale = size;
            MeshRenderer renderer = box.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = materials.For(finish, size);
            if (!shadows)
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (finish is Finish.Glass or Finish.Water)
                skipLightCheck.Add(renderer);
            if (!collider)
                Object.DestroyImmediate(box.GetComponent<Collider>());
            GameObjectUtility.SetStaticEditorFlags(box, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            return box;
        }

        /// <summary>A flat box cut into equal tiles no longer than <paramref name="maxTile"/>, for the per-object light limit.</summary>
        Transform Tiled(string name, Transform parent, Vector3 center, Vector3 size, Finish finish, bool collider = true, bool shadows = true,
            float maxTile = MM_HotelLighting.MaxTile) {
            int nx = Mathf.Max(1, Mathf.CeilToInt(size.x / maxTile - 0.01f));
            int nz = Mathf.Max(1, Mathf.CeilToInt(size.z / maxTile - 0.01f));
            if (nx * nz == 1)
                return Box(name, parent, center, size, finish, collider, shadows).transform;
            Transform group = Group(name, parent);
            group.localPosition = center;
            Vector3 tile = new(size.x / nx, size.y, size.z / nz);
            for (int ix = 0; ix < nx; ix++)
            for (int iz = 0; iz < nz; iz++)
                Box($"{name}_{ix}_{iz}", group, new Vector3(tile.x * (ix + 0.5f - nx * 0.5f), 0f, tile.z * (iz + 0.5f - nz * 0.5f)), tile, finish, collider, shadows);
            return group;
        }

        /// <summary>A slab whose top is at <paramref name="top"/>, covering <paramref name="area"/>.</summary>
        Transform Slab(string name, Transform parent, Rect area, float top, float thickness, Finish finish, bool collider = true, float maxTile = MM_HotelLighting.MaxTile) =>
            Tiled(name, parent, new Vector3(area.center.x, top - thickness * 0.5f, area.center.y), new Vector3(area.width, thickness, area.height), finish, collider, maxTile: maxTile);

        /// <summary><paramref name="outer"/> without <paramref name="hole"/> (which must lie inside it), as up to four rectangles.</summary>
        static IEnumerable<Rect> Around(Rect outer, Rect hole) {
            if (hole.yMin > outer.yMin) yield return Rect.MinMaxRect(outer.xMin, outer.yMin, outer.xMax, hole.yMin);
            if (hole.yMax < outer.yMax) yield return Rect.MinMaxRect(outer.xMin, hole.yMax, outer.xMax, outer.yMax);
            if (hole.xMin > outer.xMin) yield return Rect.MinMaxRect(outer.xMin, hole.yMin, hole.xMin, hole.yMax);
            if (hole.xMax < outer.xMax) yield return Rect.MinMaxRect(hole.xMax, hole.yMin, outer.xMax, hole.yMax);
        }

        // ---------------------------------------------------------------- ground, rooms, roof

        void BuildGrounds() {
            Rect house = MM_HotelPlan.House;
            int part = 0;
            // The lawn stops at the hotel (which has its own floors), a little lower so the two never fight.
            foreach (Rect lawn in Around(MM_HotelPlan.Grounds, house))
                Slab($"Lawn {++part}", grounds, lawn, -0.02f, 1f, Finish.Lawn, maxTile: MM_HotelLighting.MaxLawnTile);
            // A paved walk round the building and the cobbled drive from the gate to the front door.
            const float walk = 2.4f;
            Rect ring = Rect.MinMaxRect(house.xMin - walk, house.yMin - walk, house.xMax + walk, house.yMax + walk);
            part = 0;
            foreach (Rect strip in Around(ring, house))
                Slab($"Garden Walk {++part}", grounds, strip, 0.02f, 0.04f, Finish.Paving, maxTile: MM_HotelLighting.MaxLawnTile);
            Slab("Drive", grounds, Rect.MinMaxRect(23f, MM_HotelPlan.Grounds.yMin, 33f, house.yMin - walk), 0.025f, 0.05f, Finish.Cobbles, maxTile: MM_HotelLighting.MaxLawnTile);
            Slab("Turning Circle", grounds, Rect.MinMaxRect(16f, -14f, 40f, -6f), 0.03f, 0.06f, Finish.Cobbles, maxTile: MM_HotelLighting.MaxLawnTile);
        }

        void BuildRoom(RoomSpec room) {
            Transform group = Group(room.name, structure);
            if (room.area.Overlaps(MM_HotelPlan.Pool)) {
                int part = 0;
                foreach (Rect floor in Around(room.area, MM_HotelPlan.Pool))
                    Slab($"Floor {++part}", group, floor, 0f, MM_HotelPlan.SlabThickness, room.floor);
            } else {
                Slab("Floor", group, room.area, 0f, MM_HotelPlan.SlabThickness, room.floor);
            }
            if (!room.indoor)
                return;
            float ceiling = MM_HotelPlan.StoreyHeight;
            Transform ceilingTiles = Slab("Ceiling", group, room.area, ceiling + 0.02f, 0.04f, Finish.Stucco, collider: false);
            foreach (Renderer renderer in ceilingTiles.GetComponentsInChildren<Renderer>())
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (room.fill > 0f)
                AddFills(room);
        }

        /// <summary>A grid of dim ceiling lights, so a big room has no black middle between its lamps.</summary>
        void AddFills(RoomSpec room) {
            Rect a = room.area;
            int nx = Mathf.Max(1, Mathf.RoundToInt(a.width / MM_HotelLighting.FillSpacing));
            int nz = Mathf.Max(1, Mathf.RoundToInt(a.height / MM_HotelLighting.FillSpacing));
            float y = MM_HotelPlan.StoreyHeight - MM_HotelLighting.FillDrop;
            for (int ix = 0; ix < nx; ix++)
            for (int iz = 0; iz < nz; iz++) {
                Vector3 at = new(a.xMin + a.width * (ix + 0.5f) / nx, y, a.yMin + a.height * (iz + 0.5f) / nz);
                PointLight($"{room.name} Fill", at, MM_HotelLighting.FillColor, MM_HotelLighting.FillRange, MM_HotelLighting.FillIntensity * room.fill);
            }
        }

        /// <summary>A flat roof over every indoor room (the court stays open to the sky), standing proud of the walls.</summary>
        void BuildRoof() {
            Rect court = MM_HotelPlan.Rooms.First(room => !room.indoor).area;
            const float overhang = 0.6f;
            Rect house = MM_HotelPlan.House;
            Rect outer = Rect.MinMaxRect(house.xMin - overhang, house.yMin - overhang, house.xMax + overhang, house.yMax + overhang);
            Transform roof = Group("Roof", structure);
            notWalkable.Add(roof);
            int part = 0;
            foreach (Rect piece in Around(outer, court))
                foreach (Renderer renderer in Slab($"Roof {++part}", roof, piece, MM_HotelPlan.StoreyHeight + 0.35f, 0.3f, Finish.Roof, maxTile: MM_HotelLighting.MaxLawnTile)
                             .GetComponentsInChildren<Renderer>())
                    skipLightCheck.Add(renderer);
        }

        /// <summary>A shallow pool sunk into the court: tiled sides and floor, lit from below, under a glassy surface.</summary>
        void BuildPool() {
            Rect pool = MM_HotelPlan.Pool;
            float depth = MM_HotelPlan.PoolDepth;
            PoolBasin = Group(PoolBasinName, structure);
            notWalkable.Add(PoolBasin);
            Slab("Pool Floor", PoolBasin, pool, -depth, 0.2f, Finish.PoolTile);
            const float side = 0.2f;
            float y = -depth * 0.5f;
            Box("Pool Side S", PoolBasin, new Vector3(pool.center.x, y, pool.yMin + side * 0.5f), new Vector3(pool.width, depth, side), Finish.PoolTile);
            Box("Pool Side N", PoolBasin, new Vector3(pool.center.x, y, pool.yMax - side * 0.5f), new Vector3(pool.width, depth, side), Finish.PoolTile);
            Box("Pool Side W", PoolBasin, new Vector3(pool.xMin + side * 0.5f, y, pool.center.y), new Vector3(side, depth, pool.height), Finish.PoolTile);
            Box("Pool Side E", PoolBasin, new Vector3(pool.xMax - side * 0.5f, y, pool.center.y), new Vector3(side, depth, pool.height), Finish.PoolTile);
            Box("Water", PoolBasin, new Vector3(pool.center.x, -0.08f, pool.center.y), new Vector3(pool.width - side * 2f, 0.02f, pool.height - side * 2f), Finish.Water, collider: false, shadows: false);
            float third = pool.width / 3f;
            for (int i = 0; i < 2; i++)
                PointLight("Pool Glow", new Vector3(pool.xMin + third * (i + 1), -depth + 0.15f, pool.center.y),
                    MM_HotelLighting.PoolGlow, MM_HotelLighting.PoolGlowRange, MM_HotelLighting.PoolGlowIntensity);
        }

        // ---------------------------------------------------------------- walls

        void BuildWall(WallSpec wall) {
            (float thickness, float height, Finish finish) = wall.kind switch {
                WallKind.Exterior => (MM_HotelPlan.ExteriorThickness, MM_HotelPlan.StoreyHeight + 0.6f, Finish.Stucco),
                WallKind.Garden => (0.5f, MM_HotelPlan.GardenWallHeight, Finish.Brick),
                WallKind.PoolRim => (0.3f, MM_HotelPlan.PoolRimHeight, Finish.PoolTile),
                _ => (MM_HotelPlan.InteriorThickness, MM_HotelPlan.StoreyHeight, Finish.Stucco),
            };
            Vector2 along = (wall.b - wall.a).normalized;
            float length = wall.Length;
            Transform group = Group($"{wall.kind} Wall", structure);
            notWalkable.Add(group);
            // Outside walls wear brick on the face away from the hotel's middle.
            Vector2 normal = new(-along.y, along.x);
            if (Vector2.Dot(normal, MM_HotelPlan.House.center - (wall.a + wall.b) * 0.5f) > 0f)
                normal = -normal;
            bool skin = wall.kind == WallKind.Exterior;

            // Cut the wall at every gap edge, then fill each strip round the gap that spans it.
            List<float> cuts = new() { 0f, length };
            foreach (Gap gap in wall.gaps) {
                cuts.Add(Mathf.Clamp(gap.at - gap.width * 0.5f, 0f, length));
                cuts.Add(Mathf.Clamp(gap.at + gap.width * 0.5f, 0f, length));
            }
            cuts = cuts.Distinct().OrderBy(cut => cut).ToList();
            for (int i = 0; i < cuts.Count - 1; i++) {
                float u0 = cuts[i], u1 = cuts[i + 1];
                if (u1 - u0 < 0.001f)
                    continue;
                Gap? hole = null;
                foreach (Gap gap in wall.gaps)
                    if (gap.at - gap.width * 0.5f <= u0 + 0.001f && gap.at + gap.width * 0.5f >= u1 - 0.001f)
                        hole = gap;
                if (hole == null) {
                    Strip(group, wall, along, normal, u0, u1, 0f, height, thickness, finish, skin);
                    continue;
                }
                Gap g = hole.Value;
                if (g.bottom > 0f)
                    Strip(group, wall, along, normal, u0, u1, 0f, g.bottom, thickness, finish, skin);
                float top = g.bottom + g.height;
                if (top < height)
                    Strip(group, wall, along, normal, u0, u1, top, height, thickness, finish, skin);
                if (g.glazed) {
                    Vector2 mid = wall.a + along * ((u0 + u1) * 0.5f);
                    Box("Window", glazing, new Vector3(mid.x, g.bottom + g.height * 0.5f, mid.y), Oriented(along, u1 - u0, g.height, 0.05f), Finish.Glass, shadows: false);
                }
            }
        }

        /// <summary>
        /// One run of wall between <paramref name="u0"/> and <paramref name="u1"/> along it, from
        /// <paramref name="y0"/> to <paramref name="y1"/>, in pieces no longer than the light tile; an outside wall
        /// gets a thin brick skin on its outer face.
        /// </summary>
        void Strip(Transform group, WallSpec wall, Vector2 along, Vector2 normal, float u0, float u1, float y0, float y1, float thickness, Finish finish, bool skin) {
            int pieces = Mathf.Max(1, Mathf.CeilToInt((u1 - u0) / MM_HotelLighting.MaxTile - 0.01f));
            float step = (u1 - u0) / pieces;
            const float skinThickness = 0.05f;
            for (int p = 0; p < pieces; p++) {
                float a = u0 + step * p, b = a + step;
                Vector2 mid = wall.a + along * ((a + b) * 0.5f);
                Vector3 center = new(mid.x, (y0 + y1) * 0.5f, mid.y);
                Box("Wall", group, center, Oriented(along, b - a, y1 - y0, thickness), finish);
                if (!skin)
                    continue;
                Vector3 outward = new Vector3(normal.x, 0f, normal.y) * (thickness * 0.5f + skinThickness * 0.5f);
                Box("Brick", group, center + outward, Oriented(along, b - a, y1 - y0, skinThickness), Finish.Brick, collider: false);
            }
        }

        /// <summary>A box size for a wall piece running along x or z.</summary>
        static Vector3 Oriented(Vector2 along, float length, float height, float thickness) =>
            Mathf.Abs(along.x) > 0.5f ? new Vector3(length, height, thickness) : new Vector3(thickness, height, length);

        // ---------------------------------------------------------------- props and lights

        void PlaceProp(PropSpec spec) {
            GameObject source = MM_HotelProps.Load(spec.model);
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(source, furniture);
            model.transform.localPosition = spec.at;
            model.transform.localRotation = Quaternion.Euler(0f, spec.yaw, 0f);
            model.transform.localScale = Vector3.one * (MM_HotelProps.PackScale(spec.model) * spec.scale);
            foreach (Collider existing in model.GetComponentsInChildren<Collider>())
                Object.DestroyImmediate(existing);
            GameObjectUtility.SetStaticEditorFlags(model, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            Bounds local = LocalBounds(model.transform, model.transform);
            if (spec.solid) {
                BoxCollider box = model.AddComponent<BoxCollider>();
                box.center = local.center;
                box.size = local.size;
            }
            if (spec.lit)
                AddPropLight(spec, model.transform, local);
        }

        /// <summary>Frame thickness round the canvas, and how far the frame stands off the wall (plan metres).</summary>
        const float FrameBorder = 0.07f, FrameDepth = 0.05f;

        /// <summary>A wooden frame flat on the wall with the painting's canvas just in front of it.</summary>
        void HangPainting(PaintingSpec spec) {
            Transform pivot = new GameObject($"Painting {spec.scene}").transform;
            pivot.SetParent(furniture, false);
            pivot.localPosition = spec.at;
            pivot.localRotation = Quaternion.Euler(0f, spec.yaw, 0f);
            Vector3 frame = new(spec.canvas.x + 2f * FrameBorder, spec.canvas.y + 2f * FrameBorder, FrameDepth);
            Box("Frame", pivot, new Vector3(0f, 0f, FrameDepth * 0.5f), frame, Finish.Wood, collider: false, shadows: false);

            GameObject canvas = GameObject.CreatePrimitive(PrimitiveType.Quad);
            canvas.name = "Canvas";
            Object.DestroyImmediate(canvas.GetComponent<Collider>());
            canvas.transform.SetParent(pivot, false);
            // A quad shows its face to -z; turned round, it faces out of the wall like the frame's front.
            canvas.transform.localPosition = new Vector3(0f, 0f, FrameDepth + 0.004f);
            canvas.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            canvas.transform.localScale = new Vector3(spec.canvas.x, spec.canvas.y, 1f);
            MeshRenderer renderer = canvas.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = materials.Painting(spec.scene, spec.canvas);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(canvas, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        }

        void AddPropLight(PropSpec spec, Transform model, Bounds local) {
            PropLight preset = MM_HotelLighting.PropLightFor(spec.model);
            Vector3 inModel = new(local.center.x, local.min.y + local.size.y * preset.height, local.center.z);
            Vector3 at = lighting.InverseTransformPoint(model.TransformPoint(inModel));
            string name = spec.model[(spec.model.IndexOf('/') + 1)..];
            PointLight(name + " Light", at, preset.color, preset.range, preset.intensity);
        }

        Light PointLight(string name, Vector3 at, Color color, float range, float intensity) {
            GameObject go = new(name, typeof(Light));
            go.transform.SetParent(lighting, false);
            go.transform.localPosition = at;
            Light light = go.GetComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            return light;
        }

        /// <summary>The bounds of every renderer under <paramref name="model"/>, in <paramref name="space"/>'s local frame.</summary>
        static Bounds LocalBounds(Transform model, Transform space) {
            Bounds bounds = default;
            bool any = false;
            foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>()) {
                if (filter.sharedMesh == null)
                    continue;
                Bounds mesh = filter.sharedMesh.bounds;
                Matrix4x4 toSpace = space.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++) {
                    Vector3 corner = mesh.center + Vector3.Scale(mesh.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 point = toSpace.MultiplyPoint3x4(corner);
                    if (!any) {
                        bounds = new Bounds(point, Vector3.zero);
                        any = true;
                    } else {
                        bounds.Encapsulate(point);
                    }
                }
            }
            return any ? bounds : new Bounds(Vector3.up * 0.5f, Vector3.one);
        }

        /// <summary>
        /// The most point lights whose range reaches one lit renderer, and which renderer that is. URP drops
        /// lights past its per-object limit, which shows as lamp pools popping in and out.
        /// </summary>
        public (int count, string where) CheckLightReach() {
            Light[] lights = lighting.GetComponentsInChildren<Light>();
            int most = 0;
            string where = "";
            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>()) {
                if (skipLightCheck.Contains(renderer))
                    continue;
                Bounds b = renderer.bounds;
                int n = lights.Count(light => b.SqrDistance(light.transform.position) <= light.range * light.range);
                if (n > most) {
                    most = n;
                    where = renderer.transform.parent != null ? $"{renderer.transform.parent.name}/{renderer.name}" : renderer.name;
                }
            }
            return (most, where);
        }

        public int LightCount => lighting.GetComponentsInChildren<Light>().Length;
    }
}
