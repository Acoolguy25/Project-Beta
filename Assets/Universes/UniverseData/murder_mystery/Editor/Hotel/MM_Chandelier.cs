using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Universes.UniverseData.murder_mystery.Editor.Hotel {
    /// <summary>
    /// A candle chandelier hung from a ceiling: an oak ceiling rose, a rod down to an oak ring that carries a circle of
    /// candles, and a glowing glass bowl under the ring where its light hangs. Used by the hotel's ballroom (in place of
    /// its fills' flush fixtures) and by the mansion's big halls (<see cref="MM_MansionLighting"/>). Sizes are in plan
    /// metres; the caller says how many of its parent's units a metre is. Decoration only: no colliders, no shadows.
    /// </summary>
    public static class MM_Chandelier {
        /// <summary>The ceiling rose's diameter and depth.</summary>
        const float RoseDiameter = 0.35f, RoseDepth = 0.05f;
        /// <summary>The rod's diameter.</summary>
        const float RodDiameter = 0.05f;
        /// <summary>The candle ring: its diameter and depth.</summary>
        const float RingDiameter = 1.1f, RingDepth = 0.06f;
        /// <summary>How far the chandelier reaches out from its rod (its ring's radius, plan metres): what must keep clear of it.</summary>
        public const float Radius = RingDiameter * 0.5f;
        /// <summary>The glass bowl under the ring: its diameter and depth.</summary>
        const float BowlDiameter = 0.5f, BowlDepth = 0.14f;
        /// <summary>How many candles stand round the ring, how far out from its middle, and at what share of KayKit's size.</summary>
        const int Candles = 6;
        const float CandleRadius = 0.46f, CandleScale = 0.8f;
        const string CandleModel = "halloween/candle_thin";
        /// <summary>How far below the ceiling the chandelier's lowest point hangs when the room allows (<see cref="Height"/> says how tall it is).</summary>
        public const float DefaultDrop = 0.9f;

        /// <summary>Its height from the ceiling to the bottom of the bowl, for a rod <paramref name="drop"/> long (plan metres).</summary>
        public static float Height(float drop) => RoseDepth + drop + RingDepth + BowlDepth;

        /// <summary>
        /// Hangs a chandelier under <paramref name="parent"/> from <paramref name="ceiling"/> (a point on the ceiling, in the
        /// parent's space), its rod <paramref name="drop"/> plan metres long, at <paramref name="scale"/> parent units per
        /// plan metre. Returns the middle of its bowl (parent space), where its light belongs.
        /// </summary>
        public static Vector3 Hang(Transform parent, Vector3 ceiling, float drop, float scale, MM_HotelMaterials materials) {
            Transform root = new GameObject("Chandelier").transform;
            root.SetParent(parent, false);
            root.localPosition = ceiling;
            Material oak = materials.For(Finish.Wood, Vector3.one * RingDiameter), glass = materials.For(Finish.Glow, Vector3.one);
            float y = 0f;
            Cylinder("Ceiling Rose", root, ref y, RoseDiameter, RoseDepth, scale, oak);
            Cylinder("Rod", root, ref y, RodDiameter, drop, scale, oak);
            Cylinder("Ring", root, ref y, RingDiameter, RingDepth, scale, oak);
            float ringTop = y + RingDepth * scale;
            Cylinder("Bowl", root, ref y, BowlDiameter, BowlDepth, scale, glass);
            GameObject candle = MM_HotelProps.Load(CandleModel);
            for (int i = 0; i < Candles; i++) {
                float angle = i * 2f * Mathf.PI / Candles;
                var model = (GameObject)PrefabUtility.InstantiatePrefab(candle, root);
                model.name = "Candle";
                model.transform.SetLocalPositionAndRotation(new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (CandleRadius * scale) + Vector3.up * ringTop,
                    Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f));
                model.transform.localScale = Vector3.one * (MM_HotelProps.PackScale(CandleModel) * CandleScale * scale);
                foreach (Collider collider in model.GetComponentsInChildren<Collider>())
                    Object.DestroyImmediate(collider);
                foreach (MeshRenderer renderer in model.GetComponentsInChildren<MeshRenderer>())
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                GameObjectUtility.SetStaticEditorFlags(model, StaticEditorFlags.BatchingStatic);
            }
            return ceiling + Vector3.up * (y + BowlDepth * 0.5f * scale);
        }

        /// <summary>
        /// A flat cylinder (plan metres) hung with its top at <paramref name="top"/> (parent units, moved down past it), no collider or shadow.
        /// </summary>
        static void Cylinder(string name, Transform parent, ref float top, float diameter, float depth, float scale, Material material) {
            GameObject shape = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shape.name = name;
            Object.DestroyImmediate(shape.GetComponent<Collider>());
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = Vector3.up * (top - depth * 0.5f * scale);
            // Unity's cylinder is 1 across and 2 tall.
            shape.transform.localScale = new Vector3(diameter, depth * 0.5f, diameter) * scale;
            MeshRenderer renderer = shape.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(shape, StaticEditorFlags.BatchingStatic);
            top -= depth * scale;
        }
    }
}
