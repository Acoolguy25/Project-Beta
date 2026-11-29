using System;

namespace RyanAssets.Commands.Shared {
    public enum CommandArgumentType {
        Int,
        Float,
        Player,
        Players,
        String
    }

    [Serializable]
    public struct CommandArgumentConfig {
        public string name;
        public CommandArgumentType type;
        public float min;
        public float max;
        public string[] suggestions;
        public bool optional;
    }

    /// <summary>
    /// Who may run a command. <see cref="Admin"/> is the zero value on purpose: a command that never
    /// sets <see cref="CommandConfig.permission"/> is admin-only, so a new command is denied by default.
    /// </summary>
    public enum CommandPermission : byte {
        /// <summary>Only players the backend lists as admins (UNITYBACKEND_ADMIN_PLAYER_IDS).</summary>
        Admin = 0,
        /// <summary>Every signed-in player. Use only for commands that cannot affect anyone else.</summary>
        Player = 1
    }

    [Serializable]
    public struct CommandConfig {
        public string commandType;
        public string commandName;
        public string description;
        // A getter accepts the selector arguments with the final value omitted.
        public bool supportsGetter;
        public CommandArgumentConfig[] arguments;
        /// <summary>Who may run it; defaults to <see cref="CommandPermission.Admin"/>.</summary>
        public CommandPermission permission;
    }
}
