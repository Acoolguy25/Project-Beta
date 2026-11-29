using System;
using RyanAssets.GameFeel;
using UnityEngine;

namespace Universes.UniverseData.murder_mystery.Client {
    /// <summary>How the client marks a new map: its name across the screen and a whoosh.</summary>
    [Serializable]
    public sealed class MM_MapTitleSettings {
        [Tooltip("The map's name, shown across the middle of the screen when the round moves to a new map.")]
        public Color color = new(1f, 0.86f, 0.55f);
        [Min(0.5f)] public float seconds = 2.4f;
        [Min(20f)] public float size = 84f;
        [Range(0f, 1f)] public float whooshVolume = 0.6f;
    }

    /// <summary>
    /// Follows the server's map (<see cref="MM_MapBroadcast"/>, and the map in every state broadcast in case
    /// that one was missed): shows its root in the scene and names it on screen when it changes.
    /// </summary>
    public sealed class MM_MapPresenter : IDisposable {
        readonly MM_MapTitleSettings title;

        public MM_MapPresenter(MM_MapTitleSettings title) {
            this.title = title ?? new MM_MapTitleSettings();
            MM_MapSite.Shown += OnShown;
        }

        public void Dispose() => MM_MapSite.Shown -= OnShown;

        /// <summary>Shows <paramref name="map"/> unless it is already the one in the scene.</summary>
        public void Follow(MM_MapId map) {
            if (map != MM_MapSite.Current || MM_MapSite.Find(map) is { gameObject: { activeSelf: false } })
                MM_MapSite.Show(map);
        }

        void OnShown(MM_MapId map) {
            ScreenFx.ShowText(MM_Maps.NameOf(map).ToUpperInvariant(), title.color, title.seconds, title.size);
            GameSfx.Play(SfxCue.Whoosh, title.whooshVolume);
        }
    }
}
