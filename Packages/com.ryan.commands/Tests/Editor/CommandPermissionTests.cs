using System.Linq;
using NUnit.Framework;
using RyanAssets.Commands.Client;
using RyanAssets.Commands.Shared;

namespace RyanAssets.Commands.Tests {
    public class CommandPermissionTests {
        static CommandConfig Command(string name, CommandPermission? permission = null) {
            CommandConfig config = new() { commandName = name };
            if (permission.HasValue)
                config.permission = permission.Value;
            return config;
        }

        [Test]
        public void CommandWithoutAPermissionIsAdminOnly() {
            CommandConfig config = Command("shutdown");
            Assert.AreEqual(CommandPermission.Admin, config.permission);
            Assert.IsFalse(CommandPermissions.CanRun(config, callerIsAdmin: false));
            Assert.IsTrue(CommandPermissions.CanRun(config, callerIsAdmin: true));
        }

        [Test]
        public void PlayerCommandIsOpenToEveryone() {
            CommandConfig config = Command("help", CommandPermission.Player);
            Assert.IsTrue(CommandPermissions.CanRun(config, callerIsAdmin: false));
            Assert.IsTrue(CommandPermissions.CanRun(config, callerIsAdmin: true));
        }

        [Test]
        public void UnknownPermissionLevelIsDenied() {
            CommandConfig config = Command("future", (CommandPermission)200);
            Assert.IsFalse(CommandPermissions.CanRun(config, callerIsAdmin: false));
            Assert.IsFalse(CommandPermissions.CanRun(config, callerIsAdmin: true));
        }

        [Test]
        public void RunnableKeepsOnlyAllowedCommandsInOrder() {
            CommandConfig[] configs = {
                Command("kick"), Command("help", CommandPermission.Player), Command("skip"), Command("clear", CommandPermission.Player)
            };
            CollectionAssert.AreEqual(new[] { "help", "clear" },
                CommandPermissions.Runnable(configs, callerIsAdmin: false).Select(c => c.commandName).ToArray());
            CollectionAssert.AreEqual(new[] { "kick", "help", "skip", "clear" },
                CommandPermissions.Runnable(configs, callerIsAdmin: true).Select(c => c.commandName).ToArray());
        }

        [Test]
        public void EveryBuiltInServerCommandIsAdminOnly() {
            // /kick, /shutdown, /restart, /skip, /kill, /respawn and the speed and stamina setters all touch
            // other players or the whole server.
            Assert.IsNotEmpty(SharedCommands.AllGameCommands);
            foreach (CommandConfig config in SharedCommands.AllGameCommands)
                Assert.AreEqual(CommandPermission.Admin, config.permission, $"/{config.commandName} must be admin-only");
        }

        [Test]
        public void LocalHelpAndClearStayOpenToPlayers() {
            foreach (CommandConfig config in ClientCommands.ClientGameCommands)
                Assert.AreEqual(CommandPermission.Player, config.permission, $"/{config.commandName} only affects the caller's own chat");
        }

        [Test]
        public void DeniedMessageNamesTheCommand() {
            StringAssert.Contains("/shutdown", CommandPermissions.DeniedMessage("shutdown"));
        }
    }
}
