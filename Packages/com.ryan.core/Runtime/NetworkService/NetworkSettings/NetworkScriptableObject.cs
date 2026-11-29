using UnityEngine;

namespace RyanAssets.NetworkService {
    [CreateAssetMenu(menuName = "Config/Network Scriptable Object")]
    public sealed class NetworkScriptableObject : ScriptableObject
    {
        [Header("Connection")]
        [SerializeField] public string backend_server_ip = "127.0.0.1";
        [SerializeField] public bool backend_server_encrypted = false;
    #if UNITY_EDITOR
        [SerializeField] public bool use_in_debug = false;
        [SerializeField] public bool no_login = false;
#endif
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [Header("Local Testing (LocalNetworkConfig only)")]
        [Tooltip("Connect a client Editor directly to a server Editor on this machine. Bypasses backend login, matchmaking and persistence. Development builds only do this with PROJECT_BETA_DIRECT_CONNECTION=1.")]
        public bool editor_direct_connection;
        public string editor_universe_id = "war_valley";
        [Range(1, 65535)] public int editor_game_port = 20000;
#endif
    }
}
