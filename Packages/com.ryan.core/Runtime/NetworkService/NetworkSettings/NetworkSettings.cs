using UnityEngine;

namespace RyanAssets.NetworkService {
    public static class NetworkSettings {
#if UNITY_EDITOR
        public static readonly string DEPLOY_SERVER_IP = "ryangames.duckdns.org";
#endif
        // public static readonly ushort BackendAPIPort = 8212;
        // #if (LOCAL_BACKEND && UNITY_EDITOR) || SERVER_BUILD
        //     public static readonly string YOUR_SERVER_IP = "127.0.0.1";
        // #else
        //     public static readonly string YOUR_SERVER_IP = DEPLOY_SERVER_IP;
        // #endif
        public static string BackendAPIURL { get; private set; }

        public static NetworkScriptableObject activeConfig;
        public static bool noNetworkLogin;
        public static bool EditorDirectConnection { get; private set; }
        public static string EditorUniverseId { get; private set; }
        public static ushort EditorGamePort { get; private set; }
        public static string EditorPlayerId { get; private set; }

        // Local profiles are session data; they never enter the backend's player database.
        public static Newtonsoft.Json.Linq.JObject CreateEditorPlayerProfile(string playerId) => new() {
            ["player_id"] = playerId,
            ["username"] = "Editor " + playerId.Substring("editor-".Length, 8),
            ["xp"] = 0UL,
            ["gold"] = 0UL
        };
        // public static NetworkScriptableObject productionConfig;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init() {
            EditorDirectConnection = false;
            EditorUniverseId = null;
            EditorGamePort = 0;
            EditorPlayerId = null;
            noNetworkLogin = false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            ConfigureLocalDirectConnection();
#endif
#if UNITY_SERVER
                activeConfig = loadResource("ServerNetworkConfig");
#else
            NetworkScriptableObject productionConfig = loadResource("ProductionNetworkConfig");
#if UNITY_EDITOR
            if (!productionConfig.use_in_debug) {
                activeConfig = loadResource("LocalNetworkConfig");
            } else {
                activeConfig = productionConfig;
            }
            noNetworkLogin = activeConfig.no_login;
#else
                    activeConfig = productionConfig;
                    noNetworkLogin = false;
#endif
#endif
            InitConfig();
            noNetworkLogin |= EditorDirectConnection;
            BackendNetwork.SetBackendURL(BackendAPIURL);
            BackendSocket.SetBaseAddress(BackendAPIURL);
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Local testing without UnityBackend: the client joins a server on 127.0.0.1 directly and
        // both sides make up an "editor-<guid>" player id (loopback only, see UnityTokenAuthenticator).
        //   PROJECT_BETA_DIRECT_CONNECTION  1 = on, 0 = off. Editors fall back to editor_direct_connection
        //                                   in LocalNetworkConfig; development builds are off unless it is 1.
        //   PROJECT_BETA_UNIVERSE           universe to play (default: editor_universe_id)
        //   PROJECT_BETA_GAME_PORT          game server port (default: editor_game_port)
        //   PROJECT_BETA_PLAYER_SLOT        gives copies of the same build distinct player ids
        static void ConfigureLocalDirectConnection() {
            var config = loadResource("LocalNetworkConfig");
            if (config == null)
                return;
            string directOverride = System.Environment.GetEnvironmentVariable("PROJECT_BETA_DIRECT_CONNECTION");
#if UNITY_EDITOR
            EditorDirectConnection = directOverride == "1" || (directOverride != "0" && config.editor_direct_connection);
#else
            EditorDirectConnection = directOverride == "1";
#endif
            if (!EditorDirectConnection)
                return;
            string universe = System.Environment.GetEnvironmentVariable("PROJECT_BETA_UNIVERSE");
            EditorUniverseId = string.IsNullOrWhiteSpace(universe) ? config.editor_universe_id : universe.Trim();
            int port = int.TryParse(System.Environment.GetEnvironmentVariable("PROJECT_BETA_GAME_PORT"), out int p) ? p : config.editor_game_port;
            EditorGamePort = (ushort)Mathf.Clamp(port, 1, ushort.MaxValue);
            string slot = System.Environment.GetEnvironmentVariable("PROJECT_BETA_PLAYER_SLOT");
            string idSource = string.IsNullOrWhiteSpace(slot) ? Application.dataPath : Application.dataPath + "|" + slot.Trim();
            EditorPlayerId = "editor-" + Hash128.Compute(idSource).ToString();
            Debug.Log($"Local direct connection: {EditorUniverseId} at 127.0.0.1:{EditorGamePort}; backend disabled.");
        }
#endif
        static NetworkScriptableObject loadResource(string name) {
            return Resources.Load<NetworkScriptableObject>("NetworkSettings/" + name);
        }
        static void InitConfig() {
            if (activeConfig.backend_server_encrypted)
                BackendAPIURL = $"https://{activeConfig.backend_server_ip}";
            else
                BackendAPIURL = $"http://{activeConfig.backend_server_ip}";
        }
    }
}
