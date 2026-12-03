using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

using Cysharp.Threading.Tasks;

using Core;

using Fusion;
using Fusion.Matchmaking;

using Photon.Client;
using Photon.Realtime;
using Fusion.Photon.Realtime;

using UnityEngine;
using UnityEngine.SceneManagement;

#if UNITY_EDITOR
using UnityEditor;
using System.Linq.Expressions;
#endif

namespace Xorwire.Network
{
    using Xorwire.Data;
    using Xorwire.Cloud;
    using Xorwire.Player;
    using Xorwire.Cosmetics;
    using Xorwire.Diagnostics;
    using Xorwire.Network.Gamemode;
    
    public class XorwireNetwork : SimulationSingleton<XorwireNetwork>, INetworkRunnerCallbacks
    {
        [Header("Prefabs")]
        [SerializeField, Tooltip("The Network Runner prefab that will be spawned when connected to Fusion.")] private NetworkRunner runnerPrefab;
        [SerializeField, Tooltip("The Xorwire Network Player prefab that will be spawned when a player joins a lobby.")] private NetworkPrefabRef playerPrefab;
        [SerializeField, Tooltip("The LobbyTags prefab spawned by the master client when it creates a lobby.")] private NetworkPrefabRef lobbyTagsPrefab;
        [SerializeField, Tooltip("The XWGamemodeHandler prefab spawned by the master client when it creates a lobby.")] private NetworkPrefabRef gamemodeHandlerPrefab;

        [Header("Rig")]
        [SerializeField, Tooltip("The transform used to drive the Head position on the network player.")] private Transform headTransform;
        [SerializeField, Tooltip("The transform used to drive the LeftHand position on the network player.")] private Transform leftHandTransform;
        [SerializeField, Tooltip("The transform used to drive the RightHand position on the network player.")] private Transform rightHandTransform;

        [Header("Config")]
        [SerializeField, Tooltip("If set to true, the player will be connected on start.")] private bool connectOnStart = true;
        [SerializeField, Tooltip("If set to true, the player will join a random lobby after they have connected on startup.")] private bool joinLobbyOnConnect = true;
        [SerializeField, Tooltip("The network config defined to drive the network's behaviour.")] private NetConfig networkConfig;

        public NetConfig NetworkConfig => networkConfig;
        
        [Serializable]
        public class NetConfig
        {
            [Tooltip("The maximum defined amount of players allowed into a single session.")] public int MaxPlayers = 16;
            [Tooltip("The matchmaking mode used when joining a random session.")] public MatchmakingMode MatchmakingMode = MatchmakingMode.FillRoom;
            [Tooltip("If set to true, public rooms prolly wont work.")] public bool DisableSessionBrowsing = false;
            [Tooltip("If set to true, the network will manually discover a list of STUN servers used for high speed direct connection.")] public bool CustomStunDiscovery = false;

            [Space]

            [Tooltip("The region used when connecting to the network.")] public string NetworkRegion = "us";

            [Space]
            
            [Tooltip("The radius in which the Runner's AreaOfInterest is driven by.")] public float InterestRadius = 64f;
            
            [Space]

            [Tooltip("If set to true, when the player tries to join a new session/room while already in one, the network will leave the current room and join the new one.")] public bool forceLeaveOnJoin = true;

            [Space]

            [Header("Debug")]
            [Tooltip("If set to true, the XorwireNetwork will show debug information including task elapsed time, etc.")] public bool NetworkDebug = false;
        }

        /// <summary>
        /// The realtime client used by the XorwireNetwork.
        /// </summary>
        public static RealtimeClient Client => HasSingleton() ? Singleton.client : null;
        /// <summary>
        /// Round-Trip-Time in milliseconds.
        /// </summary>
        public static int RTT => HasSingleton(throwError: false) ? (Singleton.statsSnapshot != null ? (int)Singleton.statsSnapshot.RoundtripTime : -1) : -1; 
        /// <summary>
        /// Returns if the player is currently in a room.
        /// </summary>
        public static bool IsInRoom => HasSingleton(throwError: false) && Singleton.runner != null && Singleton.runner.IsInSession;
        /// <summary>
        /// Returns if the player is currently connected to the master server.
        /// </summary>
        public static bool IsConnected => HasSingleton(throwError: false) && Singleton.client != null && Singleton.client.IsConnected;
        /// <summary>
        /// Returns the amount of players that are currently online.
        /// </summary>
        public static int PlayerCount => GetPlayersOnline();
        /// <summary>
        /// Returns the network statistics within the current connection.
        /// </summary>
        public static NetworkStats Stats => GetStats();

        /// <summary>
        /// Returns the local XorwireNetPlayer.
        /// </summary>
        public static XorwireNetPlayer LocalPlayer => HasSingleton() ? Singleton.localPlayer : null;
        /// <summary>
        /// Returns the player prefab assigned in the XorwireNetwork singleton. RUNTIME ONLY
        /// </summary>
        public static NetworkPrefabRef PlayerPrefab => HasSingleton() ? Singleton.playerPrefab : NetworkPrefabRef.Empty;

        // lookup tables
        private readonly Dictionary<PlayerRef, XorwireNetPlayer> refToPlayer = new();

        // callbacks
        private readonly HashSet<IOnNetEvents> eventListeners = new();
        private IOnNetEvents[] listenerSnapshot = new IOnNetEvents[8];

        private readonly HashSet<XorwireNetPlayer> netPlayers = new();
        public static HashSet<XorwireNetPlayer> MunkiePlayers => HasSingleton() ? Singleton.netPlayers : null;

        private RealtimeClient client;
        private STUNServerDiscovery stunDiscovery;

        private SceneRef loadedScene;
        private NetworkRunner runner;
        private XorwireNetPlayer localPlayer;

        private UniTask? connectTask;
        private UniTask<StartGameResult>? joinTask;
        private UniTask? runnerShutdownTask;
        private bool runnerRegistered;

        private XorwireObjectProvider objectProvider;
        private NetworkSceneManagerDefault sceneManager;

        private const float StatsSampleWindow = 1f;
        private TrafficStatsSnapshot statsSnapshot;
        private int cachedBytesInPerSec;
        private int cachedBytesOutPerSec;

        private bool isQuitting = false; // used for runner shutdown conditions

        private readonly string VersionIdentifier = ((char)1).ToString();
        private readonly string QueueIdentifier = ((char)2).ToString();

        private const byte DefaultQueue = 1;

        private bool NetDebug => networkConfig.NetworkDebug;
        private XWDebugWatch.Scope NetWatch([CallerMemberName] string name = "") => NetDebug ? XWDebugWatch.Auto(name) : default;
        private XWDebugWatch.Scope NetWatchAsync([CallerMemberName] string name = "") => NetDebug ? XWDebugWatch.AutoAsync(name) : default;
        private void NetWatchLog([CallerMemberName] string name = "") { if (NetDebug) XWLogger.Log($"{name} took {XWDebugWatch.Get(name).LastMs:F2}ms", "XorwireNetworkDebug"); }

        private System.Random rng;
        private const string RNGCharset = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

        private void Awake()
        {
            ValidateSelf();
        }

        private void SetReferences()
        {
            rng = new(Guid.NewGuid().GetHashCode());
            objectProvider = gameObject.AddComponent<XorwireObjectProvider>();
            stunDiscovery = networkConfig.CustomStunDiscovery ? gameObject.AddComponent<STUNServerDiscovery>() : null;
            Application.quitting += AppQuitting;
        }

        private void Start() => StartAsync().Forget();

        private async UniTaskVoid StartAsync()
        {
            transform.parent = null;
            DontDestroyOnLoad(this);

            SetReferences();
            
            XWCloudManager.Init();
            LoginResponse login = await XWCloudManager.Login();
            
            if (!login.ok)
            { 
                XWLogger.LogError($"Login failed ({login.status}/{login.code}): {login.message}"); 
                return;
            }

            if(connectOnStart)
            {
                await ConnectAsync();
            }

            if(joinLobbyOnConnect && client != null)
            {
                await JoinRandomLobbyAsync();
            }
        }

        private bool TrySetupClient()
        {
            if(client != null) return true; // how

            try
            {
                PhotonAppSettings.Global.AppSettings.FixedRegion = networkConfig.NetworkRegion;
                client = new RealtimeClient().SetupForFusion(PhotonAppSettings.Global.AppSettings);
                client.AddCallbackTarget(this);
                statsSnapshot = null;
            } 
            catch (Exception e)
            {
                XWLogger.LogError($"Failed to setup realtime client! Error: {e.Message}");
                return false;
            }

            return true;
        }

        #region Connection
        
        /// <summary>
        /// Connects to the master server.
        /// </summary>
        public static void Connect() => ConnectAsync().Forget();

        /// <summary>
        /// Connects to the master server asynchronously.
        /// </summary>
        /// <returns>The asynchronous task used to connect to the master server.</returns>
        public static UniTask ConnectAsync()
        {
            if (!HasSingleton()) return UniTask.CompletedTask;
            return Singleton.ConnectInternal();
        }

        private UniTask ConnectInternal()
        {
            if (client != null && client.IsConnected)  // no connect if already connected.
                return UniTask.CompletedTask;
            if (connectTask?.Status != UniTaskStatus.Pending)
                connectTask = ConnectTask().Preserve();
            return connectTask.Value;
        }

        private async UniTask ConnectTask()
        {
            using (NetWatchAsync("Connect"))
            {
                try
                {
                    if (!TrySetupClient())
                        return;
                    
                    AuthenticationValues authValues = GetAuthValues();
                    client.AuthValues = authValues;

                    await client.ConnectUsingSettingsAsync(PhotonAppSettings.Global.AppSettings);
                    XWLogger.Log($"Connected! Players online: {GetPlayersOnline()}");
                }
                catch (Exception e)
                {
                    XWLogger.LogError($"Failed to connect: {e.Message}");
                }
                finally
                {
                    connectTask = null;
                }
            }

            NetWatchLog("Connect");
        }

        #endregion

        private void Update()
        {
            if (!IsInRoom && client != null && client.Handler == null)
                client.Service(); // ensure the realtime client is running as fusion does not do it themselves until we start a game.
        }

        public override void FixedUpdateNetwork()
        {
            base.FixedUpdateNetwork();

            if(runner == null || localPlayer == null || localPlayer.Head == null || networkConfig.InterestRadius <= 0) return; // shouldnt happen but just in case

            runner.AddPlayerAreaOfInterest(runner.LocalPlayer, localPlayer.Head.position, networkConfig.InterestRadius);
        }

        #region Room Methods

        /// <summary>
        /// Joins a random lobby.
        /// </summary>
        public static void JoinRandomLobby() => JoinRandomLobbyAsync().Forget();

        /// <summary>
        /// Joins a random lobby asynchronously.
        /// </summary>
        /// <returns>The asynchronous task used to join a random lobby.</returns>
        public static UniTask<StartGameResult> JoinRandomLobbyAsync()
        {
            if (!HasSingleton()) return UniTask.FromResult<StartGameResult>(null);
            if (Singleton.joinTask?.Status != UniTaskStatus.Pending)
                Singleton.joinTask = Singleton.JoinTask().Preserve();
            return Singleton.joinTask.Value;
        }

        private async UniTask<StartGameResult> JoinTask()
        {
            try
            {
                return await InternalJoinLobby(RandomRoomArgs);
            }
            finally
            {
                joinTask = null;
            }
        }

        /// <summary>
        /// Leaves the current room.
        /// </summary>
        public static void Shutdown() => ShutdownAsync().Forget();

        /// <summary>
        /// Leaves the current room asynchronously.
        /// </summary>
        /// <returns>The asynchronous task used to shutdown the network runner.</returns>
        public static async UniTask ShutdownAsync()
        {
            if(!HasSingleton()) return;

            await Singleton.ShutdownRunner(true);
        }

        #endregion

        #region Player Methods

        /// <summary>
        /// Sets the name of the player to the given name.
        /// </summary>
        /// <param name="name">The new name that is to be set.</param>
        public static void SetName(string name)
        {
            if(!HasSingleton()) return; // no sir

            if(IsInRoom)
                Singleton.localPlayer.SetNetworkName(name);
            else
                UniversalPlayerData.Username = name;
        }

        /// <summary>
        /// Sets the color of the player to the given color.
        /// </summary>
        /// <param name="color">The new color that is to be set.</param>
        public static void SetColor(Color color)
        {
            if(!HasSingleton()) return; // no sir

            if(IsInRoom)
                Singleton.localPlayer.SetNetworkColor(color);
            else
                UniversalPlayerData.FurColor = color;
        }

        /// <summary>
        /// Equips or unequips a cosmetic based on the NetCosmetic value.
        /// </summary>
        /// <param name="cosmetic">NetCosmetic value to equip or unequip.</param>
        /// <param name="equip">Wether or not to equip the cosmetic or not. If null, it will toggle the cosmetic.</param>
        public static void SetCosmetic(NetCosmetic cosmetic, bool? equip = null)
        {
            if(!HasSingleton()) return; // no sir

            if(IsInRoom)
                Singleton.localPlayer.SetNetworkCosmetic(cosmetic, equip);
            else
                UniversalPlayerData.SetCosmetic(cosmetic, equip);
        }

        #endregion
        
        public static void SetTransforms(ref Transform head, ref Transform leftHand, ref Transform rightHand)
        {
            if(!HasSingleton()) return;

            head = Singleton.headTransform;
            leftHand = Singleton.leftHandTransform;
            rightHand = Singleton.rightHandTransform;
        }

        #region Helper Methods

        #region Private

        // unsafe join lobby method, does not check for singleton, do not use without checking for one.
        private static async UniTask<StartGameResult> InternalJoinLobby(Func<StartGameArgs> args)
        {
            try
            {
                using(Singleton.NetWatchAsync("JoinLobby"))
                {
                    if(Singleton.client == null) // no realtime client, no lobby
                    {
                        XWLogger.LogWarning($"Unabled to join lobby. The realtime client has not been connected yet! Please connect before trying to join a room.");
                        return null;
                    }

                    if(!Singleton.networkConfig.forceLeaveOnJoin && IsInRoom) return null; // Runner already in a room but the config doesnt allow for joining a new room while already in one.
                    else if(Singleton.networkConfig.forceLeaveOnJoin && IsInRoom) await Singleton.ShutdownRunner(true);

                    await Singleton.CreateRunner();

                    StartGameResult result = await StartGame(args());
                    if(!result.Ok) return result;

                    XWLogger.Log($"Joined lobby: {Singleton.runner.SessionInfo.Name}");

                    return result;
                }
            }
            finally
            {
                Singleton.NetWatchLog("JoinLobby");
            }
        }

        // unsafe start game method, does not check for singleton, do not use without checking for one.
        private static async UniTask<StartGameResult> StartGame(StartGameArgs args)
        {
            try
            {
                using(Singleton.NetWatchAsync("Start Game"))
                {
                    Singleton.objectProvider.StartGame();

                    if(Singleton.stunDiscovery != null && args.GameMode != GameMode.Shared)
                    {
                        try
                        {
                            var (addr, rtt) = await Singleton.stunDiscovery.GetBestServer();
                            args.CustomSTUNServer = addr;
                            XWLogger.Log($"Found a STUN server: {addr}. Ping: {rtt}");
                        }
                        catch (Exception e)
                        {
                            XWLogger.LogWarning($"STUN discovery failed, using Photon's default. Error: {e.Message}");
                        }
                    }

                    StartGameResult res = await Singleton.runner.StartGame(args);
                    if (!res.Ok)
                    {
                        XWLogger.LogError($"Failed to complete StartGame operation! Error: {res.ErrorMessage}");
                    }
                    else
                    {
                        Singleton.runner.AddGlobal(Singleton);
                        Singleton.runnerRegistered = true;

                        if (Singleton.runner.IsSharedModeMasterClient && LobbyTags.Instance == null && Singleton.lobbyTagsPrefab.IsValid)
                            Singleton.runner.Spawn(Singleton.lobbyTagsPrefab, flags: NetworkSpawnFlags.DontDestroyOnLoad | NetworkSpawnFlags.SharedModeStateAuthMasterClient);

                        if (Singleton.runner.IsSharedModeMasterClient && XWGamemodeHandler.Instance == null && Singleton.gamemodeHandlerPrefab.IsValid)
                            Singleton.runner.Spawn(Singleton.gamemodeHandlerPrefab, flags: NetworkSpawnFlags.DontDestroyOnLoad | NetworkSpawnFlags.SharedModeStateAuthMasterClient);
                    }

                    return res;
                }
            }
            finally
            {
                Singleton.NetWatchLog("Start Game");
            }
        }

        private StartGameArgs RandomRoomArgs() => GetRoomArgs(null, true);

        private StartGameArgs GetRoomArgs(string sessionName = null, bool open = true)
        {
            NetworkSceneInfo sceneInfo = new();
            if (loadedScene.IsValid)
                sceneInfo.AddSceneRef(loadedScene, LoadSceneMode.Single);

            StartGameArgs args = new()
            {
                SessionName = sessionName,
                SessionNameGenerator = RandomRoomCodeFactory,
                SessionProperties = new() { { VersionIdentifier, AppVersion.Packed }, { QueueIdentifier, DefaultQueue } }, // Version checking, and queues.
                
                Scene = sceneInfo,
                GameMode = GameMode.Shared,                

                ObjectProvider = objectProvider,
                SceneManager = sceneManager,

                RealtimeClient = client,
                
                IsOpen = open,

                PlayerCount = networkConfig.MaxPlayers,
                IsVisible = !networkConfig.DisableSessionBrowsing,
                MatchmakingMode = networkConfig.MatchmakingMode,

                AuthValues = GetAuthValues(),
            };

            return args;
        }

        private AuthenticationValues GetAuthValues()
        {
            return XWCloudManager.GetAuthTokens();
        }

        private Func<int, string> RandomStringFactory => len =>
        {
            Span<char> buffer = len <= 256 ? stackalloc char[len] : new char[len];
            for (int i = 0; i < len; i++)
                buffer[i] = RNGCharset[rng.Next(RNGCharset.Length)];

            return new string(buffer);
        };

        private Func<string> RandomRoomCodeFactory => () => RandomStringFactory(5);

        private string GenerateString(int len = 5)
        {
            string generated = "";
            for(int i = 0; i < len; i++)
                generated += Convert.ToChar(rng.Next(0, 26) + 65);

            return generated;
        }

        private async UniTask<NetworkRunner> CreateRunner()
        {
            try
            {
                using(NetWatchAsync("Create Runner"))
                {
                    if(runner != null)
                    {
                        if(!runner.IsShutdown)
                            await ShutdownRunner();

                        Destroy(runner.gameObject); // ensures no reuse or desync.

                        runner = null;
                    }

                    int buildIndex = SceneManager.GetActiveScene().buildIndex;
                    if (buildIndex < 0 || buildIndex >= SceneManager.sceneCountInBuildSettings)
                    {
                        XWLogger.LogError($"The active scene was not found in the build index!");
                        return null;
                    }

                    loadedScene = SceneRef.FromIndex(buildIndex);

                    runner = Instantiate(runnerPrefab, Vector3.zero, Quaternion.identity);
                    if (runner == null)
                    {
                        XWLogger.LogError($"Failed to instantiate runner prefab! Prefab: {runnerPrefab.name}.");
                        return null;
                    }

                    sceneManager = runner.GetComponent<NetworkSceneManagerDefault>();
                    if (sceneManager == null)
                        sceneManager = runner.gameObject.AddComponent<NetworkSceneManagerDefault>();

                    runner.AddCallbacks(this);

                    return runner;
                }
            }
            finally
            {
                NetWatchLog("Create Runner");
            }
        }

        private void SpawnPlayer()
        {
            if(!IsInRoom) return;

            NetworkSpawnStatus status = runner.TrySpawn(playerPrefab, out NetworkObject obj, null, null, runner.LocalPlayer, null, NetworkSpawnFlags.DontDestroyOnLoad | NetworkSpawnFlags.SharedModeStateAuthLocalPlayer);
            if(status != NetworkSpawnStatus.Spawned)
            {
                XWLogger.LogError($"Failed to spawn Player Prefab for the local player! Status: {status}");
                return;
            }

            if(!obj.TryGetBehaviour(out XorwireNetPlayer player))
            {
                XWLogger.LogError($"Local player object does not have the XorwireNetPlayer component attached to it!");
                runner.Despawn(obj);
                return;
            }

            localPlayer = player;
            runner.SetPlayerObject(runner.LocalPlayer, player.Object);
        }

        public UniTask ShutdownRunner(bool manualShutdown = false, ShutdownReason reason = ShutdownReason.OperationCanceled)
        {
            if (runnerShutdownTask?.Status != UniTaskStatus.Pending)
                runnerShutdownTask = ManagedShutdown(manualShutdown, reason).Preserve();
            return runnerShutdownTask.Value;
        }

        private async UniTask ManagedShutdown(bool manualShutdown, ShutdownReason reason)
        {
            try
            {
                await ShutdownRunnerInternal(manualShutdown, reason);
            }
            catch (Exception e)
            {
                XWLogger.LogError($"Runner shutdown faulted: {e}");
            }
            finally
            {
                runnerShutdownTask = null;
            }
        }

        private async UniTask ShutdownRunnerInternal(bool manualShutdown, ShutdownReason reason)
        {
            using(NetWatchAsync("Shutdown"))
            {
                try
                {
                    if(runner != null)
                    {
                        if(!manualShutdown)
                            XWLogger.Log($"Runner shutdown. Reason: {reason}");

                        runner.RemoveCallbacks(this);

                        if (runnerRegistered)
                        {
                            runner.RemoveGlobal(this);
                            runnerRegistered = false;
                        }
                        
                        if(!runner.IsShutdown) // check if its already shutdown
                            await runner.Shutdown();
                        
                        Destroy(runner.gameObject); // ensures no reuse or desync.

                        runner = null;

                        DispatchLeaveEvent(reason); // ensure the listeners know of the shutdown
                    }
                }
                finally
                {
                    // local cleanup
                    localPlayer = null;

                    // clear lookup tables and references
                    refToPlayer.Clear();
                    netPlayers.Clear();

                    // tell the object provider that fusion has shutdown
                    objectProvider.Shutdown();

                    // non-persistent, lives on runner
                    sceneManager = null;
                    //statisticManager = null;

                    await ShutdownClient();
                }
            }

            NetWatchLog("Shutdown");
        }

        private async UniTask ShutdownClient()
        {
            using(NetWatchAsync("Shutdown Client"))
            {
                // lets try to fully shut it down
                if(client != null)
                {
                    try
                    {
                        if(client.IsConnected)
                            await client.DisconnectAsync(); // we can remove this if you REALLY want faster shutdown, its just here to ensure the proper state transition
                    }
                    catch { }
                    finally
                    {
                        client = null; // we cant use it no more
                    }
                }

                if (!isQuitting)
                {
                    try
                    {
                        // since the realtime client gets destroyed with the network runner on shutdown, we create a new one.
                        await ConnectAsync(); // we gotta wait for it because fusion doesnt like if we dont
                    }
                    catch { }
                }
            }

            NetWatchLog("Shutdown Client");
        }

        private void AppQuitting()
        {
            isQuitting = true;
        }

        private int SnapshotListeners()
        {
            if (listenerSnapshot.Length < eventListeners.Count)
                listenerSnapshot = new IOnNetEvents[eventListeners.Count * 2];

            eventListeners.CopyTo(listenerSnapshot);
            return eventListeners.Count;
        }

        private void DispatchJoinEvent(NetworkRunner runner, XorwireNetPlayer localNetPlayer)
        {
            int count = SnapshotListeners();
            for (int i = 0; i < count; i++)
                listenerSnapshot[i].OnJoinedLobby(runner, localNetPlayer);
        }

        private void DispatchLeaveEvent(ShutdownReason reason)
        {
            int count = SnapshotListeners();
            for (int i = 0; i < count; i++)
                listenerSnapshot[i].OnLeftLobby(reason);
        }

        private void DispatchPlayerJoinEvent(NetworkRunner runner, PlayerRef player, XorwireNetPlayer netPlayer)
        {
            int count = SnapshotListeners();
            for (int i = 0; i < count; i++)
                listenerSnapshot[i].OnPlayerJoined(runner, player, netPlayer);
        }

        private void DispatchPlayerLeaveEvent(NetworkRunner runner, PlayerRef player, XorwireNetPlayer netPlayer)
        {
            int count = SnapshotListeners();
            for (int i = 0; i < count; i++)
                listenerSnapshot[i].OnPlayerLeft(runner, player, netPlayer);
        }

        private void DispatchPlayerUpdateEvent(NetworkRunner runner, PlayerRef player, XorwireNetPlayer netPlayer, XWChangedProperties changedProperties)
        {
            int count = SnapshotListeners();
            for (int i = 0; i < count; i++)
                listenerSnapshot[i].OnPlayerPropertyChanged(runner, player, netPlayer, changedProperties);
        }

        #endregion

        #region Public

        /// <summary>
        /// Registers the given listener to the network to receive network callbacks based on changes within the network.
        /// </summary>
        /// <param name="listener">The listener to add.</param>
        public static void AddCallbacks(IOnNetEvents listener)
        {
            if(!HasSingleton()) return;

            if (!Singleton.eventListeners.Add(listener))
            {
                XWLogger.LogWarning($"Failed to add callbacks for a IOnMunkieNetEvents listener!");
                return;
            }
        }

        /// <summary>
        /// Deregisters the given listener from the network to no longer receive network callbacks based on changes within the network.
        /// </summary>
        /// <param name="listener">The listener to remove.</param>
        public static void RemoveCallbacks(IOnNetEvents listener)
        {
            if(!HasSingleton(throwError: false)) return;

            if (!Singleton.eventListeners.Remove(listener))
            {
                XWLogger.LogWarning($"Failed to remove callbacks for a IOnMunkieNetEvents listener!");
                return;
            }
        }

        /// <summary>
        /// Gets the current SessionInfo.
        /// </summary>
        /// <returns>The SessionInfo related to the current session.</returns>
        public static SessionInfo GetSessionInfo()
        {
            if(!HasSingleton()) return null;

            if (Singleton.runner == null || Singleton.runner.SessionInfo == null) return null;

            return Singleton.runner.SessionInfo;
        }

        /// <summary>
        /// Gets the current amount of total players online.
        /// </summary>
        /// <returns>Current amount of total players online.</returns>
        public static int GetPlayersOnline()
        {
            if(!HasSingleton(throwError: false)) return -1;
            if(Singleton.client == null) return -1;

            return Singleton.client.PlayersOnMasterCount + Singleton.client.PlayersInRoomsCount; // Both players that are connected and players that are in rooms.
        }
        
        /// <summary>
        /// Returns the XorwireNetPlayer related to the given PlayerRef.
        /// </summary>
        /// <param name="player">The PlayerRef whose associated XorwireNetPlayer should be looked up.</param>
        /// <returns>The XorwireNetPlayer owned by the given PlayerRef.</returns>
        public static XorwireNetPlayer GetPlayer(PlayerRef player)
        {
            if(!HasSingleton()) return null;
            if(!Singleton.refToPlayer.TryGetValue(player, out XorwireNetPlayer netPlayer)) return null;

            return netPlayer;
        }

        /// <summary>
        /// Gets the network statistics within the current connection.
        /// </summary>
        /// <returns>Network Statistics within the current connection.</returns>
        public static NetworkStats GetStats()
        {
            if(!HasSingleton()) return default;

            if (Singleton.client == null || Singleton.client.RealtimePeer == null)
                return default;

            TrafficStats stats = Singleton.client.RealtimePeer.Stats;

            if (Singleton.statsSnapshot == null)
            {
                Singleton.statsSnapshot = stats.ToSnapshot();
            }
            else
            {
                TrafficStatsDelta delta = stats.ToDelta(Singleton.statsSnapshot);
                float seconds = delta.DeltaTime / 1000f;

                if (seconds >= StatsSampleWindow)
                {
                    Singleton.cachedBytesInPerSec = (int)(delta.BytesIn / seconds);
                    Singleton.cachedBytesOutPerSec = (int)(delta.BytesOut / seconds);
                    Singleton.statsSnapshot = stats.ToSnapshot();
                }
            }

            return new NetworkStats
            {
                RoundTripTime = stats.RoundtripTime,
                RoundTripTimeJitter = stats.RoundtripTimeVariance,
                LastRoundTripTime = stats.LastRoundtripTime,

                BytesIn = stats.BytesIn,
                BytesOut = stats.BytesOut,
                BytesInPerSec = Singleton.cachedBytesInPerSec,
                BytesOutPerSec = Singleton.cachedBytesOutPerSec,
                PackagesIn = stats.PackagesIn,
                PackagesOut = stats.PackagesOut,

                ReliableCommandsResent = stats.UdpReliableCommandsResent,
                ReliableCommandsInFlight = stats.UdpReliableCommandsInFlight,

                QueuedIncomingCommands = Singleton.client.RealtimePeer.QueuedIncomingCommands,
                QueuedOutgoingCommands = Singleton.client.RealtimePeer.QueuedOutgoingCommands,
            };
        }

        #endregion

        #region Internal

        internal static bool RegisterPlayer(XorwireNetPlayer netPlayer, PlayerRef player)
        {
            if(!HasSingleton() || !IsInRoom) return false;

            if (!Singleton.netPlayers.Add(netPlayer))
            {
                XWLogger.LogWarning($"Failed to register XorwireNetPlayer! The player has probably already been registered.");
                return false;
            }

            // populate lookup tables
            Singleton.refToPlayer[player] = netPlayer;

            if(Singleton.runner.LocalPlayer == player)
                Singleton.DispatchJoinEvent(Singleton.runner, netPlayer);
            
            Singleton.DispatchPlayerJoinEvent(Singleton.runner, player, netPlayer);

            return true;
        }

        internal static bool UnRegisterPlayer(XorwireNetPlayer netPlayer, PlayerRef player)
        {
            if(!HasSingleton()) return false; // dont check if in room in-case the runner's state gets updated before the despawn     

            if(netPlayer != null && Singleton.netPlayers.Count != 0 && !Singleton.netPlayers.Remove(netPlayer))
            {
                XWLogger.LogWarning($"Failed to un-register XorwireNetPlayer! The player has probably already been removed from the list.");
                return false;
            }

            // de-populate lookup tables
            Singleton.refToPlayer.Remove(player);

            Singleton.DispatchPlayerLeaveEvent(Singleton.runner, player, netPlayer);

            return true;
        }

        internal static void PlayerUpdate(XorwireNetPlayer netPlayer, PlayerRef player, XWChangedProperties changedProperties)
        {
            if(!HasSingleton() || !IsInRoom) return;

            if(netPlayer == null || !Singleton.netPlayers.Contains(netPlayer)) return; // player doesnt exist or hasnt been registered yet.

            if(player.IsInvalid) return; // wut

            Singleton.DispatchPlayerUpdateEvent(Singleton.runner, player, netPlayer, changedProperties);
        }

        #endregion

        #endregion

        #region Callbacks

        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            if(runner.LocalPlayer == player) // the joined player is the local player.
                SpawnPlayer();
            
            // join
        }

        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            // leave
        }

        public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
        {
            // runner shutdown
            _ = ShutdownRunner(false, shutdownReason);
        }

        #pragma warning disable UNT0006
        public void OnDisconnectedFromServer(NetworkRunner runner, Fusion.Sockets.NetDisconnectReason reason)
        {
            // disconnected
        }

        public void OnConnectedToServer(NetworkRunner runner)
        {
            // connected
        }
        #pragma warning restore UNT0006

        public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
        public void OnConnectFailed(NetworkRunner runner, Fusion.Sockets.NetAddress remoteAddress, Fusion.Sockets.NetConnectFailedReason reason) { }
        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, Fusion.Sockets.ReliableKey key, ReadOnlySpan<byte> data) { }
        public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, Fusion.Sockets.ReliableKey key, float progress) { }
        public void OnInput(NetworkRunner runner, NetworkInput input) { }
        public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
        public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) { }
        public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
        public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
        public void OnSceneLoadDone(NetworkRunner runner) { }
        public void OnSceneLoadStart(NetworkRunner runner) { }

        #endregion

        private void OnDestroy()
        {
            Application.quitting -= AppQuitting;

            try
            {
                client?.Disconnect();

                if (client != null && client.Handler != null)
                    Destroy(client.Handler.gameObject); // stupid fusion
            }
            finally
            {
                if (runner != null)
                    Destroy(runner.gameObject);
            }
        }
    }

    public struct NetworkStats
    {
        public long RoundTripTime;
        public long RoundTripTimeJitter;
        public long LastRoundTripTime;

        public long BytesIn;
        public long BytesOut;
        public int BytesInPerSec;
        public int BytesOutPerSec;
        public int PackagesIn;
        public int PackagesOut;

        public int ReliableCommandsResent;
        public int ReliableCommandsInFlight;

        public int QueuedIncomingCommands;
        public int QueuedOutgoingCommands;
    }

    #if UNITY_EDITOR

    [CustomEditor(typeof(XorwireNetwork))]
    public class MunkieNetworkEditor : Editor
    {
        private static string nameValue;
        private static Color colorValue;
        private static int selectedSlot;
        private static int selectedCosmetic;
        private static bool showCosmetics;
 
        private static string[] slotNames = Array.Empty<string>();
        private static List<(string name, byte id)>[] cosmeticsBySlot = Array.Empty<List<(string, byte)>>();
        private static int cachedPrefabHash;
 
        private static PlayerAvatar cachedAvatarForTarget;
        private static XorwireNetwork cachedAvatarTarget;
 
        private static readonly Dictionary<string, Delegate> cache = new();
        private static GUIStyle richLabelStyle;
        private static GUIStyle RichLabelStyle => richLabelStyle ??= new GUIStyle(GUI.skin.label) { richText = true };
 
        private double lastRepaintTime;
        private const double RepaintIntervalSeconds = 0.2;
 
        private void OnEnable()
        {
            nameValue = UniversalPlayerData.Username;
            colorValue = UniversalPlayerData.FurColor;
            UniversalPlayerData.OnUsernameUpdated += NameUpdated;
            UniversalPlayerData.OnColorUpdated += ColorUpdated;
 
            cachedAvatarTarget = null;
            RefreshCosmetics((XorwireNetwork)target);
 
            EditorApplication.update += ThrottledRepaint;
        }
 
        private void OnDisable()
        {
            UniversalPlayerData.OnUsernameUpdated -= NameUpdated;
            UniversalPlayerData.OnColorUpdated -= ColorUpdated;
 
            EditorApplication.update -= ThrottledRepaint;
        }
 
        private void ThrottledRepaint()
        {
            if (!EditorApplication.isPlaying) return;
 
            double now = EditorApplication.timeSinceStartup;
            if (now - lastRepaintTime < RepaintIntervalSeconds) return;
 
            lastRepaintTime = now;
            Repaint();
        }
 
        private void NameUpdated(string _) => nameValue = UniversalPlayerData.Username;
        private void ColorUpdated(Color _) => colorValue = UniversalPlayerData.FurColor;
 
        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();
            XorwireNetwork net = (XorwireNetwork)target;
 
            GUILayout.Space(15);
            DrawInlineStrButton(ref nameValue, "Change Name", XorwireNetwork.SetName);
            DrawInlineColorButton(ref colorValue, "Change Color", XorwireNetwork.SetColor);
 
            GUILayout.Space(10);
            showCosmetics = EditorGUILayout.Foldout(showCosmetics, "Cosmetics");
            if (showCosmetics)
            {
                RefreshCosmetics(net);
                DrawCosmeticsSection();
            }
 
            GUILayout.Space(15);
            if (!XorwireNetwork.IsConnected)
                DrawButton("Connect", XorwireNetwork.Connect);
            if (XorwireNetwork.IsConnected && (!XorwireNetwork.IsInRoom || net.NetworkConfig.forceLeaveOnJoin))
                DrawButton("Join Lobby", XorwireNetwork.JoinRandomLobby);
            if (XorwireNetwork.IsInRoom)
                DrawButton("Shutdown", XorwireNetwork.Shutdown);
 
            GUILayout.Space(15);
            DrawMemberValue(() => XorwireNetwork.IsConnected);
            DrawMemberValue(() => XorwireNetwork.IsInRoom);
            GUILayout.Space(5);
            DrawMemberValue(() => XorwireNetwork.PlayerCount);
            DrawMemberValue(() => XorwireNetwork.RTT);
        }
 
        private static void DrawCosmeticsSection()
        {
            if (slotNames.Length == 0) return;
 
            selectedSlot = Mathf.Clamp(selectedSlot, 0, slotNames.Length - 1);
            byte currentSlotByte = (byte)selectedSlot;
 
            NetCosmetic[] equipped = UniversalPlayerData.Cosmetics;
            bool hasEquippedInSlot = TryGetEquippedId(equipped, currentSlotByte, out byte equippedId);
 
            string slotStatusText = hasEquippedInSlot 
                ? GetCosmeticName(currentSlotByte, equippedId) 
                : "Empty";
            
            EditorGUILayout.LabelField($"Slot: {slotNames[selectedSlot]}  ({slotStatusText})", EditorStyles.miniLabel);
 
            List<(string name, byte id)> currentList = cosmeticsBySlot[selectedSlot];
 
            GUILayout.BeginHorizontal();
            {
                selectedSlot = EditorGUILayout.Popup(selectedSlot, slotNames, GUILayout.Width(110));
 
                if (currentList.Count > 0)
                {
                    selectedCosmetic = Mathf.Clamp(selectedCosmetic, 0, currentList.Count - 1);
                    string[] cNames = new string[currentList.Count];
                    for (int i = 0; i < currentList.Count; i++)
                    {
                        bool isThisEquipped = hasEquippedInSlot && equippedId == currentList[i].id;
                        cNames[i] = isThisEquipped ? $"* {currentList[i].name}" : currentList[i].name;
                    }
 
                    selectedCosmetic = EditorGUILayout.Popup(selectedCosmetic, cNames);
 
                    byte targetId = currentList[selectedCosmetic].id;
                    bool isSelectedEquipped = hasEquippedInSlot && equippedId == targetId;
 
                    if (isSelectedEquipped)
                    {
                        if (GUILayout.Button("Unequip", GUILayout.Width(70)))
                            Unequip(currentSlotByte);
                    }
                    else
                    {
                        if (GUILayout.Button("Equip", GUILayout.Width(70)))
                            Equip(currentSlotByte, targetId);
                    }
                }
                else
                {
                    EditorGUILayout.LabelField("No items in slot", GUILayout.ExpandWidth(true));
                }
            }
            GUILayout.EndHorizontal();
 
            if (equipped.Length > 0)
            {
                GUILayout.Space(4);
                GUILayout.BeginHorizontal();
                {
                    string summary = "Equipped: ";
                    for (int i = 0; i < equipped.Length; i++)
                    {
                        string sName = equipped[i].Slot < slotNames.Length ? slotNames[equipped[i].Slot] : $"Slot {equipped[i].Slot}";
                        string cName = GetCosmeticName(equipped[i].Slot, equipped[i].Id);
                        summary += $"[{sName}: {cName}] ";
                    }
                    GUILayout.Label(summary, EditorStyles.miniLabel);
 
                    if (GUILayout.Button("Clear All", GUILayout.Width(65)))
                    {
                        UniversalPlayerData.Cosmetics = Array.Empty<NetCosmetic>();
                        SyncLocalPlayerCosmetics();
                    }
                }
                GUILayout.EndHorizontal();
            }
        }
 
        private static bool TryGetEquippedId(NetCosmetic[] cosmetics, byte slot, out byte id)
        {
            for (int i = 0; i < cosmetics.Length; i++)
            {
                if (cosmetics[i].Slot == slot)
                {
                    id = cosmetics[i].Id;
                    return true;
                }
            }
            id = 0;
            return false;
        }
 
        private static string GetCosmeticName(byte slot, byte id)
        {
            if (slot < cosmeticsBySlot.Length)
            {
                var list = cosmeticsBySlot[slot];
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].id == id)
                        return list[i].name;
                }
            }
            return $"ID {id}";
        }
 
        private static void Equip(byte slot, byte id)
        {
            List<NetCosmetic> list = new(UniversalPlayerData.Cosmetics);
            list.RemoveAll(c => c.Slot == slot);
            list.Add(new NetCosmetic { Slot = slot, Id = id });
 
            UniversalPlayerData.Cosmetics = list.ToArray();
            SyncLocalPlayerCosmetics();
        }
 
        private static void Unequip(byte slot)
        {
            List<NetCosmetic> list = new(UniversalPlayerData.Cosmetics);
            list.RemoveAll(c => c.Slot == slot);
 
            UniversalPlayerData.Cosmetics = list.ToArray();
            SyncLocalPlayerCosmetics();
        }
 
        private static void SyncLocalPlayerCosmetics()
        {
            if (XorwireNetwork.LocalPlayer != null && XorwireNetwork.LocalPlayer.HasStateAuthority)
            {
                XorwireNetwork.LocalPlayer.NetPlayerCosmetics.Clear();
                NetCosmetic[] updated = UniversalPlayerData.Cosmetics;
                for (int i = 0; i < updated.Length; i++)
                {
                    XorwireNetwork.LocalPlayer.NetPlayerCosmetics.Add(updated[i]);
                }
            }
        }
 
        private static void RefreshCosmetics(XorwireNetwork network)
        {
            PlayerAvatar avatar;
            if (cachedAvatarTarget == network && cachedAvatarForTarget != null)
            {
                avatar = cachedAvatarForTarget;
            }
            else
            {
                avatar = FindPlayerAvatar(network);
                cachedAvatarTarget = network;
                cachedAvatarForTarget = avatar;
            }
 
            if (avatar == null)
            {
                slotNames = Array.Empty<string>();
                cosmeticsBySlot = Array.Empty<List<(string, byte)>>();
                return;
            }
 
            SerializedObject so = new(avatar);
            SerializedProperty slots = so.FindProperty("slots");
            SerializedProperty cosmetics = so.FindProperty("cosmetics");
            if (slots == null || cosmetics == null || slots.arraySize == 0)
            {
                slotNames = Array.Empty<string>();
                cosmeticsBySlot = Array.Empty<List<(string, byte)>>();
                return;
            }
 
            int hash = HashCode.Combine(slots.arraySize, cosmetics.arraySize, avatar.gameObject.GetEntityId());
            if (hash == cachedPrefabHash && slotNames.Length > 0) return;
            cachedPrefabHash = hash;
 
            slotNames = new string[slots.arraySize];
            cosmeticsBySlot = new List<(string, byte)>[slots.arraySize];
            Dictionary<string, byte> slotMap = new(StringComparer.OrdinalIgnoreCase);
 
            for (int i = 0; i < slots.arraySize; i++)
            {
                SerializedProperty elem = slots.GetArrayElementAtIndex(i);
                SerializedProperty nameProp = elem.FindPropertyRelative("SlotName");
                string sName = nameProp != null ? nameProp.stringValue : string.Empty;
                slotNames[i] = string.IsNullOrEmpty(sName) ? $"Slot {i}" : sName;
                cosmeticsBySlot[i] = new List<(string, byte)>();
                slotMap[slotNames[i]] = (byte)i;
            }
 
            byte[] counters = new byte[slots.arraySize];
            for (int i = 0; i < cosmetics.arraySize; i++)
            {
                SerializedProperty c = cosmetics.GetArrayElementAtIndex(i);
                SerializedProperty slotProp = c.FindPropertyRelative("Slot");
                SerializedProperty slotNameProp = slotProp != null ? slotProp.FindPropertyRelative("SlotName") : null;
                SerializedProperty nameProp = c.FindPropertyRelative("Name");
 
                string sName = slotNameProp != null ? slotNameProp.stringValue : string.Empty;
                string cName = nameProp != null ? nameProp.stringValue : string.Empty;
 
                if (!slotMap.TryGetValue(sName, out byte slotIdx)) continue;
                byte id = counters[slotIdx]++;
                cosmeticsBySlot[slotIdx].Add((string.IsNullOrEmpty(cName) ? $"Item {id}" : cName, id));
            }
        }
 
        private static PlayerAvatar FindPlayerAvatar(XorwireNetwork network)
        {
            SerializedObject netSO = new(network);
            SerializedProperty prefabProp = netSO.FindProperty("playerPrefab");
            if (prefabProp != null)
            {
                SerializedProperty copy = prefabProp.Copy();
                SerializedProperty end = prefabProp.GetEndProperty();
                while (copy.Next(true) && !SerializedProperty.EqualContents(copy, end))
                {
                    if (copy.propertyType == SerializedPropertyType.String && !string.IsNullOrEmpty(copy.stringValue))
                    {
                        string path = AssetDatabase.GUIDToAssetPath(copy.stringValue);
                        if (!string.IsNullOrEmpty(path))
                        {
                            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                            if (go != null)
                            {
                                PlayerAvatar av = go.GetComponentInChildren<PlayerAvatar>(true);
                                if (av != null) return av;
                            }
                        }
                    }
                }
            }
 
            string[] guids = AssetDatabase.FindAssets("t:Prefab");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(path)) continue;
 
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab != null && prefab.TryGetComponent(out XorwireNetPlayer _))
                {
                    PlayerAvatar avatar = prefab.GetComponentInChildren<PlayerAvatar>(true);
                    if (avatar != null) return avatar;
                }
            }
 
            return null;
        }
 
        private void DrawMemberValue<T>(Expression<Func<T>> expr)
        {
            string key = expr.ToString();
            if (!cache.TryGetValue(key, out Delegate del))
                cache[key] = del = expr.Compile();
 
            T val = ((Func<T>)del)();
            string txt = val is bool b ? (b ? "yes" : "no") : val?.ToString() ?? "null";
            GUILayout.Label($"{((MemberExpression)expr.Body).Member.Name}: {txt}", EditorStyles.miniLabel);
        }
 
        private static void DrawButton(string name, Action act) { if (GUILayout.Button(name)) act(); }
 
        private static void DrawInlineStrButton(ref string val, string name, Action<string> act)
        {
            GUILayout.BeginHorizontal();
            val = EditorGUILayout.TextField(val);
            if (GUILayout.Button(name, GUILayout.Width(100))) act(val);
            GUILayout.EndHorizontal();
        }
 
        private static void DrawInlineColorButton(ref Color val, string name, Action<Color> act)
        {
            GUILayout.BeginHorizontal();
            val = EditorGUILayout.ColorField(val);
            if (GUILayout.Button(name, GUILayout.Width(100))) act(val);
            GUILayout.EndHorizontal();
        }
    }

    [InitializeOnLoad]
    internal static class NetworkCleanup
    {
        static NetworkCleanup() => EditorApplication.playModeStateChanged += StateChanged;

        private static void StateChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode) return;

            foreach (GameObject go in Resources.FindObjectsOfTypeAll<GameObject>())
            {
                if (go.scene.IsValid() && go.name.Contains("ConnectionHandler") && go.TryGetComponent(out ConnectionHandler _))
                    UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }

    #endif

    public static class AppVersion
    {
        public static readonly int Packed = Pack(Application.version);

        public static int Pack(string v)
        {
            var p = v.Split('.');
            int major = p.Length > 0 ? int.Parse(p[0]) : 0;
            int minor = p.Length > 1 ? int.Parse(p[1]) : 0;
            int patch = p.Length > 2 ? int.Parse(p[2]) : 0;
            return (major << 24) | (minor << 16) | patch;
        }

        public static (int major, int minor, int patch) Unpack(int v) => (v >> 24 & 0xFF, v >> 16 & 0xFF, v & 0xFFFF);
    }
}