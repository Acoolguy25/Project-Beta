using System.Collections.Generic;
using System.Linq;

namespace RyanAssets.Commands.Shared {
    /// <summary>
    /// The one place that decides whether a caller may run a command. The game server enforces it on
    /// every <c>CommandBroadcast</c>; the client uses the same rule only to hide commands it can't run.
    /// </summary>
    public static class CommandPermissions {
        public static bool CanRun(in CommandConfig config, bool callerIsAdmin) => config.permission switch {
            CommandPermission.Player => true,
            CommandPermission.Admin => callerIsAdmin,
            _ => false // an unknown level (for example from a newer build) is denied
        };

        /// <summary>The commands this caller may run, in their original order.</summary>
        public static IEnumerable<CommandConfig> Runnable(IEnumerable<CommandConfig> configs, bool callerIsAdmin) =>
            configs.Where(config => CanRun(config, callerIsAdmin));

        public static string DeniedMessage(string commandName) => $"You don't have permission to use /{commandName}.";
    }
}
