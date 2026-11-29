namespace Universes.UniverseData.dot_invaders.Client {
    /// <summary>The special role a base shows a label and glow for. Turrets and super bases have their own art.</summary>
    public enum DI_BaseRole {
        Plain = 0,
        Speed = 1,
        Factory = 2,
        Fortress = 3,
        /// <summary>One gate of a warp pair; the pair's colour tells which gate leads where.</summary>
        Warp = 4,
    }
}
