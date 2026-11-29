# Cloud dev environment (Unity + ParrelSync)

Scripts that let a Linux cloud container (for example a Claude Code cloud session) install the
exact Unity Editor this project uses and run the game locally as **server + client** through a
ParrelSync clone. UnityBackend isn't needed for this; it's optional.

| Script | What it does | When |
|---|---|---|
| `setup.sh` | System libraries, Xvfb, the Unity Editor plus Linux Server, Windows Server and Windows Mono modules (version and changeset read from `ProjectSettings/ProjectVersion.txt`, md5-checked against Unity's release manifest), Git LFS assets, the Unity CLI (sha256-checked), and optionally the UnityBackend venv | Once per container (works as the environment's **Setup script**) |
| `license.sh` | Restores the saved Unity license (automatic at session start) or activates one, and accepts the Editor terms if the account owner agreed | Automatic; by hand about once a month to renew |
| `local-multiplayer.sh` | Imports the project, creates the ParrelSync clone, starts a server Editor and a client Editor under Xvfb, enters Play mode, takes screenshots | Whenever you want a local client/server run |
| `backend.sh` | Runs UnityBackend locally in debug mode on `127.0.0.1:8212` (`start`, `stop`, `status`, `log`) | Used by `local-multiplayer.sh` with `BACKEND=1`, or on its own |

## Quick start

```bash
sudo Tools/CloudEnv/setup.sh                 # sudo INSTALL_BACKEND=1 ... to also clone UnityBackend + venv
source /etc/profile.d/project-beta-unity.sh
Tools/CloudEnv/license.sh                    # see "License" below
Tools/CloudEnv/local-multiplayer.sh          # import -> clone -> start -> play -> shot
Tools/CloudEnv/local-multiplayer.sh shot     # more screenshots, in Logs/local-multiplayer/
Tools/CloudEnv/local-multiplayer.sh stop
```

### With UnityBackend

```bash
sudo INSTALL_BACKEND=1 Tools/CloudEnv/setup.sh   # clones https://github.com/Acoolguy25/UnityBackend.git to ../UnityBackend if missing, pip install -e .[dev]
BACKEND=1 Tools/CloudEnv/local-multiplayer.sh    # backend + server + client; the client joins through the backend
BACKEND=1 Tools/CloudEnv/local-multiplayer.sh stop
```

With `BACKEND=1` the Editors run with `PROJECT_BETA_DIRECT_CONNECTION=0`, which overrides
`editor_direct_connection` in `LocalNetworkConfig.asset` for that process only (Editor-only code in
`NetworkSettings.cs`; `1` forces direct connection, unset uses the asset). So:

- `backend.sh` runs `unitybackend serve` with `UNITYBACKEND_MODE=debug`: it listens on
  `127.0.0.1:8212`, which `LocalNetworkConfig`/`ServerNetworkConfig` already point at, takes the
  player id as the bearer token, skips the client version check, and hands every player the server
  Editor as `unity-test-server` on port 20000.
- Its database and config live in `~/.cache/project-beta-backend`, so the UnityBackend checkout
  stays clean (`BACKEND_RESET=1` starts from an empty database). It adds `BACKEND_UNIVERSES`
  (default `war_valley`) with `unitybackend universe add`.
- The server Editor registers with the backend over its websocket. The client logs in (`no_login`),
  and the main menu's EasyDebug `DebugPlayGame` asks the backend to play `war_valley`; the backend
  hands back `unity-test-server` on `127.0.0.1:20000`, and the server adds the player through the
  backend's internal API.

To use it as the cloud environment's setup script, set the script to:

```bash
#!/bin/bash
set -euo pipefail
if [ -f /home/user/Project-Beta/Tools/CloudEnv/setup.sh ]; then
  bash /home/user/Project-Beta/Tools/CloudEnv/setup.sh
else  # repo not cloned yet: fetch only the two folders the script needs
  git clone -q --depth 1 --filter=blob:none --sparse https://github.com/Acoolguy25/Project-Beta.git /tmp/pb-setup
  git -C /tmp/pb-setup sparse-checkout set Tools/CloudEnv ProjectSettings
  PROJECT_DIR=/tmp/pb-setup bash /tmp/pb-setup/Tools/CloudEnv/setup.sh
fi
```

Setup scripts can't read the environment's secrets, so licensing doesn't depend on any: see "License" below.

## A second player (Linux test client)

A third Unity Editor does not fit in 16 GB, so extra racers are Linux development builds that join
the server Editor directly (no UnityBackend). Build one with the Editors closed (MainMenu plus one
universe's scenes, about 1.5 minutes once imported):

```bash
"$UNITY_EDITOR" -batchmode -nographics -quit -projectPath . -logFile Logs/build-client.log \
  -executeMethod LocalTestClientBuilder.BuildFromCommandLine -testUniverse obby -testOutput Builds/LinuxTestClient
```

Start the server and client Editors for that universe, then the build on its own display:

```bash
PROJECT_BETA_UNIVERSE=obby Tools/CloudEnv/local-multiplayer.sh            # server + client Editors
Xvfb :93 -screen 0 1600x900x24 -nolisten tcp &
DISPLAY=:93 PROJECT_BETA_DIRECT_CONNECTION=1 PROJECT_BETA_UNIVERSE=obby PROJECT_BETA_PLAYER_SLOT=racer2 \
  Builds/LinuxTestClient/ProjectBetaClient.x86_64 -screen-width 1600 -screen-height 900 -screen-fullscreen 0 &
DISPLAY=:93 xdotool windowfocus --sync $(DISPLAY=:93 xdotool search --name "Project Beta")   # then xdotool keydown w ...
```

Development builds only connect directly when `PROJECT_BETA_DIRECT_CONNECTION=1`; `PROJECT_BETA_PLAYER_SLOT`
gives copies of the same build different player ids. The server skips its version check for these
loopback-only direct connections, since the Editors and builds stamp different versions.

## Unity version

Never hard-coded. `setup.sh` parses `m_EditorVersionWithRevision` (for example `6000.6.9f1
(8c45277fb9c5)`) and downloads from:

- `https://download.unity3d.com/download_unity/<changeset>/unity-<version>-linux.ini` (manifest with md5s)
- `https://download.unity3d.com/download_unity/<changeset>/LinuxEditorInstaller/Unity.tar.xz`
- `https://download.unity3d.com/download_unity/<changeset>/LinuxEditorTargetInstaller/UnitySetup-Linux-Server-Support-for-Editor-<version>.tar.xz`
- `https://download.unity3d.com/download_unity/<changeset>/MacEditorTargetInstaller/UnitySetup-Windows-{Server,Mono}-Support-for-Editor-<version>.pkg`
  (Unity's Linux manifest points at these `.pkg` files; Unity Hub on Linux unpacks the same ones)

Why the Windows modules: some asmdefs exclude `WindowsStandalone64Server`, and the Editor refuses to
compile when that platform isn't installed. The client Editor uses the `Windows` build profile, like
your Windows machine, so its `bundleVersion` matches the server profile's (see Known issues).

When the project is upgraded, re-running `setup.sh` installs the new version next to the old one
under `/opt/unity/editors/<version>`.

## License

Unity can't open a project without one, and nobody should have to sign in for every container.
A Personal license is a file (`~/.local/share/unity3d/Unity/licenses/UnityEntitlementLicense.xml`)
bound to `/etc/machine-id`, and it works without being signed in. The copy saved in project files
(`/mnt/project-files/project-beta/cloud-env/license/`, override with `UNITY_LICENSE_STORE`) is
restored automatically:

- The repo's SessionStart hook (`.claude/settings.json`) runs `license.sh auto` when a session
  starts, and `setup.sh` runs it too when the store is mounted. It never signs in and never fails.
- Cloud containers get a random machine id, so in a disposable container (`CLAUDE_CODE_REMOTE=true`,
  or `UNITY_ADOPT_MACHINE_ID=1`) restore sets `/etc/machine-id` to the id the saved file is bound to.
- Unity renews the file only while signed in, about every 30 days. Restore prints the renew-by
  date and warns in the last week. To renew, run `Tools/CloudEnv/license.sh` in any container and
  sign in once; the new file is saved to the store and every later session uses it.

There is no API key for this: Unity service accounts (`unity auth login --client-id`) can't
activate licenses. `license.sh save` / `license.sh restore` do just one half of `activate`.

Otherwise it uses the first of these that's set:

1. `UNITY_LICENSE_SERIAL`: a Plus/Pro serial (env var in the cloud environment settings).
2. `UNITY_LICENSE_B64` (base64 of a `Unity_lic.ulf`) or `UNITY_LICENSE_FILE`.
3. Otherwise it runs `unity auth login`, which prints a Unity sign-in URL that works from any
   browser (it isn't a localhost callback). With `UNITY_ACCEPT_PERSONAL_EULA=1` it then activates
   Unity Personal. Only set that if the account owner accepted the Personal terms.

Unity 6.6+ also shows a blocking **Unity Editor Software Terms** dialog once per Editor version.
`license.sh` accepts them when the account owner has: `UNITY_ACCEPT_EDITOR_TERMS=1` (for example in
the cloud environment's variables, which covers every version), or a recorded acceptance for that
exact version in `<store>/editor-terms-accepted/<version>`, which `license.sh save` writes once the
terms are accepted.

`setup.sh` points the Unity CLI at the Editor's bundled licensing client
(`UNITY_CLI_INTERNAL_LICENSING_CLIENT_PATH`), because otherwise the CLI downloads one from
`public-stevedore.unity3d.com`, which some network policies block. `local-multiplayer.sh start` stops with a clear
message instead of hanging on that dialog.

## How the local client/server run works

- `Assets/Resources/NetworkSettings/LocalNetworkConfig.asset` has `editor_direct_connection: 1`,
  `editor_universe_id` (currently `war_valley`), `editor_game_port: 20000`. In that mode the server binds
  `127.0.0.1:20000`, `ClientConnector` joins it directly, and backend calls are disabled.
- The **server** is the ParrelSync clone `../Project-Beta_clone_0` (created with ParrelSync's own
  `ClonesManager.CreateCloneFromCurrent`, argument `server`), switched to the
  `Linux Server` build profile (so `UNITY_SERVER` is defined) and playing `Assets/Scenes/ServerInit.unity`.
- ParrelSync copies `Packages/` into a clone instead of linking it, so embedded packages added later
  (the `com.ryan.*` ones) would be missing there. `local-multiplayer.sh` replaces the clone's copy
  with a link to the main project's `Packages/`.
- The **client** is the main project, in the `Windows` build profile, playing `Assets/Scenes/MainMenu.unity`.
- Each Editor runs on its own Xvfb display (`:91` server, `:92` client) so screenshots are separate.
  Logs and screenshots go to `Logs/local-multiplayer/` (ignored by git).
- Graphical Editors started as root show a "running Unity as root" dialog; the script clicks
  "Continue anyway" with `xdotool`.
- Editors are driven with the Unity CLI (`unity status`, `unity command open_scene`,
  `editor_play`, `editor_stop`, `eval`) through the `com.unity.pipeline` package in the manifest.

ParrelSync comes from `Packages/manifest.json`:
`https://github.com/VeriorPies/ParrelSync.git?path=/ParrelSync` (locked to commit
`610157ad762084380380148ba8ce14e266a6da97` in `packages-lock.json`).

## Things the Linux Editor changes that you shouldn't commit

Opening the project on Linux rewrites `Packages/manifest.json` and `packages-lock.json` (adds
`com.unity.toolchain.linux-x86_64-linux`, bumps the sdk packages), deletes
`Packages/com.ryan.codegenerator/RpcGenerator.csproj.meta`, and migrates
`ProjectSettings/Packages/com.unity.dedicated-server/ContentSelectionSettings.asset`. Discard those
before committing: `git checkout -- Packages ProjectSettings/Packages`.

## Known issues found while setting this up

- `ProjectSettings` has `bundleVersion: 0.1.0`, but both build profiles override it to `0.04e`. The
  server rejects a client whose version differs, so any Editor without a build profile active
  can't join.
- `*.asset` is marked `unity-yaml` (`eol=lf`) in `.gitattributes`, but some assets are saved in
  binary, e.g. `war_valley/start_map/WarValleyTerrain.asset` and
  `war_valley/war_valley_start/NavMesh-Navigation.asset`. Line-ending normalization damages them in
  git, so a fresh clone logs "Unknown error occurred while loading" for both. Mark them `binary` in
  `.gitattributes` (like the existing `LightingData.asset` rule) and re-commit them from a working
  copy that still has the good files.
- Containers here boot with IPv6 disabled, but Unity's Mono still reports
  `Socket.OSSupportsIPv6 = true`. LiteNetLib crashed creating its IPv6 socket (`NetManager.Socket.cs`
  now falls back to IPv4), and every `HttpClient` request failed with "An address incompatible with
  the requested protocol was used" because `SocketsHttpHandler` always opens a dual-stack socket.
  `Packages/com.ryan.core/Runtime/NetworkService/IPv6Support.cs` checks once at startup and, if an IPv6 socket
  can't be created, clears Mono's cached flag so requests go over IPv4. (Mono ignores the
  `DOTNET_SYSTEM_NET_HTTP_USESOCKETSHTTPHANDLER` switch, so there's no environment-only fix.)

## Resources

The Editor is ~9 GB installed, the main project's `Library/` and the clone's copy add several GB
each. Two Editors fit in 16 GB RAM, and the first import is the slow part.
