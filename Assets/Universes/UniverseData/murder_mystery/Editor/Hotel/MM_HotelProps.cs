using UnityEditor;
using UnityEngine;

namespace Universes.UniverseData.murder_mystery.Editor.Hotel {
    /// <summary>
    /// Resolves the plan's "pack/model" names to the KayKit models under Assets/ThirdParty/KayKit (CC0, see each
    /// pack's LICENSE.txt) and says how big each pack is drawn in plan metres.
    /// </summary>
    public static class MM_HotelProps {
        const string KayKit = "Assets/ThirdParty/KayKit";
        /// <summary>KayKit furniture is built at about 1.33x real size (a door is 2.8 units); this makes it plan metres.</summary>
        const float KayKitToPlan = 0.75f;
        /// <summary>City Builder Bits is street-map scale (a car is under a unit long); this makes a car about 4.5 m.</summary>
        const float CityToPlan = 4.8f;

        static string Folder(string pack) => pack switch {
            "furniture" => $"{KayKit}/FurnitureBits/Models",
            "restaurant" => $"{KayKit}/RestaurantBits/Models",
            "halloween" => $"{KayKit}/HalloweenBits/Models",
            "city" => $"{KayKit}/CityBuilderBits/Models",
            "dungeon" => $"{KayKit}/DungeonRemastered/Models",
            "nature" => $"{KayKit}/MedievalHexagonPack/decoration/nature",
            _ => throw new System.ArgumentException($"Unknown model pack '{pack}'. Add it to {nameof(MM_HotelProps)}."),
        };

        public static string PathOf(string model) {
            int slash = model.IndexOf('/');
            if (slash <= 0)
                throw new System.ArgumentException($"Model '{model}' must be written as pack/name.");
            return $"{Folder(model[..slash])}/{model[(slash + 1)..]}.fbx";
        }

        /// <summary>Loads a model, failing loudly so a typo in the plan never silently drops furniture.</summary>
        public static GameObject Load(string model) {
            string path = PathOf(model);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path)
                ?? throw new System.IO.FileNotFoundException($"[MM] Missing model {path} (from '{model}').");
        }

        public static float PackScale(string model) => model.StartsWith("city/") ? CityToPlan : KayKitToPlan;

        /// <summary>Whether <paramref name="model"/> is one of the City pack's cars (they get lamps: <see cref="MM_HotelBuilder"/>).</summary>
        public static bool IsCar(string model) => model.StartsWith("city/car_");

        /// <summary>Whether <paramref name="model"/> is one of the Furniture pack's shaded lamps (their shades glow: <see cref="MM_HotelMaterials.LampShade"/>).</summary>
        public static bool IsShadedLamp(string model) => model.StartsWith("furniture/lamp_");

        /// <summary>
        /// Packs drawn at no scale the plan can rely on (the dungeon's bottles, the hexagon map's trees): a prop
        /// from one must say how tall it stands (<see cref="PropSpec.height"/>).
        /// </summary>
        public static bool NeedsHeight(string model) => model.StartsWith("dungeon/") || model.StartsWith("nature/");
    }
}
