using Microsoft.Extensions.Logging;
using Monocle;
using MonoMod.Utils;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using TF.EX.Common.Extensions;
using TF.EX.Common.Handle;
using TF.EX.Domain.Context;
using TF.EX.Domain.CustomComponent;
using TF.EX.Domain.Extensions;
using TF.EX.Domain.Externals;
using TF.EX.Domain.Interop;
using TF.EX.Domain.Models;
using TF.EX.Domain.Ports;
using TF.EX.Domain.Ports.TF;
using TowerFall;
namespace TF.EX.Domain.Services
{
    public class NetplayManager : INetplayManager
    {
        //TODO: refactor this to only use native GGRSFFI
        private bool _isInitInternal;
        private double _framesToReSimulateInternal;
        private NetplayMode _netplayModeInternal;
        private bool _isRollbackFrameInternal;
        private bool _isUpdatingInternal;
        private int _framesAhead;
        private bool _spectatorCatchupEnabled = false;

        private bool _isInit
        {
            get => _isInitInternal;
            set
            {
                _isInitInternal = value;
                PublishCaptureFlag();
            }
        }

        private NetplayMode _netplayMode
        {
            get => _netplayModeInternal;
            set
            {
                _netplayModeInternal = value;
                ExFlags.IsTestMode = value == NetplayMode.Test;
                ExFlags.IsReplayMode = value == NetplayMode.Replay;
                ExFlags.Push();
                PublishCaptureFlag();
            }
        }

        private bool _isRollbackFrame
        {
            get => _isRollbackFrameInternal;
            set
            {
                _isRollbackFrameInternal = value;
                ExFlags.IsRollbackFrame = value;
                ExFlags.Push();
            }
        }

        private bool _isUpdating
        {
            get => _isUpdatingInternal;
            set
            {
                _isUpdatingInternal = value;
                ExFlags.IsRestoring = value;
                StateApi.Current.SetRestoring(value);
            }
        }

        private double _framesToReSimulate
        {
            get => _framesToReSimulateInternal;
            set
            {
                _framesToReSimulateInternal = value;
                ExFlags.FramesToReSimulate = value;
                ExFlags.Push();
            }
        }
        private bool _hasFailedInitialConnection = false;
        private string _failedConnectionMessage = "";
        private volatile bool _pendingAbortToVersusOptions = false;
        private TowerFall.RoundLogic _pendingSessionRoundLogic;
        private Stopwatch _synchronizationTimer;
        private readonly List<string> _pendingLateSpectators = new List<string>();

        private readonly IInputService _inputService;
        private readonly IGameContext _gameContext;
        private readonly IArcherService _archerService;
        private readonly ISyncTestUtilsService _syncTestUtilsService;
        private readonly ILogger _logger;

        private List<string> _events;
        private List<NetplayRequest> _netplayRequests;
        private NetworkStats _networkStats;
        private IReadOnlyDictionary<int, NetworkStats> _networkStatsPerSeat = new Dictionary<int, NetworkStats>();
        private bool _supportsPerSeatStats = true;
        private bool _isLinkInterrupted;
        private const string UnknownPlayerName = "PLAYER";
        private int? _sessionInputDelay;
        private CancellationTokenSource _cancellationTokenSource;
        private CancellationToken _cancellationToken;

        public GGRSConfig GGRSConfig { get; internal set; }

        public NetplayManager(
            IInputService inputService,
            IGameContext gameContext,
            IArcherService archerService,
            ISyncTestUtilsService syncTestUtilsService,
            ILogger logger)
        {
            _isInit = false;
            _netplayRequests = new List<NetplayRequest>();
            _events = new List<string>();
            _framesToReSimulate = 0;
            _networkStats = new NetworkStats();
            _isRollbackFrame = false;
            _isUpdating = false;
            _framesAhead = 0;
            _gameContext = gameContext;

            _netplayMode = NetplayMode.Uninitialized;

            GGRSConfig = new GGRSConfig
            {
                Netplay = new NetplayConfig(),
            };

            _inputService = inputService;
            _logger = logger;
            _archerService = archerService;
            _syncTestUtilsService = syncTestUtilsService;
        }

        public void Init(TowerFall.RoundLogic roundLogic)
        {
            if (_isInit)
            {
                return;
            }

            _hasFailedInitialConnection = false;
            _pendingAbortToVersusOptions = false;

            StateApi.Current.ResetSfx();
            StateApi.Current.SetFrameDriver(Models.Constants.DRIVER_NAME);

            Interop.NetplayGameModes.StartSession(ServiceCollections.ResolveMatchmakingService().GetOwnLobby());

            GGRSConfig.Name = NetplayPreferences.Name;
            GGRSConfig.InputDelay = ServiceCollections.ResolveMatchmakingService().GetOwnLobby().SeriesInputDelay ?? GetEffectiveInputDelay();
            GGRSConfig.MaxInputDelay = NetplayPreferences.ToFrames(NetplayPreferences.MaxInputDelay);

            _cancellationTokenSource = new CancellationTokenSource();
            _cancellationToken = _cancellationTokenSource.Token;

            if (_netplayMode == NetplayMode.Test || _netplayMode == NetplayMode.Replay)
            {
                NativeInit();
                _isInit = true;
                return;
            }

            _pendingSessionRoundLogic = roundLogic;

            _inputService.ResetPolledInput();

            ApplyRelay();

            Task.Run(() => Connect(), _cancellationToken);
        }

        private void ApplyRelay()
        {
            var matchmakingService = ServiceCollections.ResolveMatchmakingService();
            var relayPeers = matchmakingService.GetRelayedPeers();
            var relayUrl = matchmakingService.GetRelayUrl();

            if (GGRSConfig.Netplay.ServerConf != null)
            {
                GGRSConfig.Netplay.ServerConf.RelayUrl = relayUrl;
                GGRSConfig.Netplay.ServerConf.RelayPeers = relayPeers;
            }

            if (GGRSConfig.Netplay.SpectatorConf != null)
            {
                GGRSConfig.Netplay.SpectatorConf.RelayUrl = relayUrl;
            }

            if (relayPeers.Count > 0)
            {
                _logger.LogDebug<NetplayManager>("Relay session starting");
            }
        }

        public void EstablishSessionIfSynchronized()
        {
            FlushPendingLateSpectators();

            if (_pendingSessionRoundLogic == null || !_isInit || !IsSynchronized())
            {
                return; //Already or not yet
            }

            var roundLogic = _pendingSessionRoundLogic;
            _pendingSessionRoundLogic = null;

            OnSessionEstablished(roundLogic);
        }

        private StatusImpl NativeInit()
        {
            using var handle = new SafeBytes<GGRSConfig>(GGRSConfig, true);

            GGRSFFI.IsInInit = true;

            try
            {
                return GGRSFFI.netplay_init(handle.ToBytesFFI()).ToModelGGrsFFI();
            }
            finally
            {
                GGRSFFI.IsInInit = false;
            }
        }

        private static int[] GetLocalHandles()
        {
            try
            {
                var count = GGRSFFI.netplay_local_player_handle_count();

                return [.. Enumerable.Range(0, Math.Max(count, 0))
                    .Select(GGRSFFI.netplay_local_player_handle_at)
                    .Where(handle => handle >= 0)];
            }
            catch (EntryPointNotFoundException)
            {
                return [];
            }
        }

        private void Connect()
        {
            try
            {
                var status = NativeInit();

                if (!status.IsOk)
                {
                    var info = status.Info.AsString();

                    if (!info.Contains("Initialization failed"))
                    {
                        throw new InvalidOperationException($"Init error : {info}");
                    }

                    _logger.LogError<NetplayManager>($"Failed to initialize netplay session : {info}");
                    AbortToVersusOptions(info);

                    return;
                }

                _logger.LogDebug<NetplayManager>("Netplay initialization succeeded");
                _gameContext.SetSessionSeats(GetLocalHandles());
                _synchronizationTimer = Stopwatch.StartNew();
                _isInit = true;
            }
            catch (Exception e)
            {
                _logger.LogError<NetplayManager>($"Error when initializing netplay session : {e.Message}");
                AbortToVersusOptions();
            }
        }

        public void AbortIfSynchronizationFailed()
        {
            if (_pendingSessionRoundLogic == null || _synchronizationTimer == null || !_isInit || IsSynchronized())
            {
                return;
            }

            if (!IsDisconnected() && _synchronizationTimer.ElapsedMilliseconds < Constants.CONNECTION_TIMEOUT_MS)
            {
                return;
            }

            _logger.LogError<NetplayManager>("Failed to etablish a connection to the opponent, aborting session");

            Reset();

            _isInit = false;
            AbortToVersusOptions();
        }

        private void AbortToVersusOptions(string info = "")
        {
            _failedConnectionMessage = FailedConnectionMessage(info);
            _pendingSessionRoundLogic = null;
            _hasFailedInitialConnection = true;
            _pendingAbortToVersusOptions = true;
        }

        private string FailedConnectionMessage(string info)
        {
            if (!IsSpectatorMode())
            {
                return "Connection to the other players failed";
            }

            return info.Contains("no spectator slot left") ? "No more spectators allowed in this lobby" : "Connection failed, check your firewall";
        }

        public bool ConsumeAbortToVersusOptions()
        {
            if (!_pendingAbortToVersusOptions)
            {
                return false;
            }

            _pendingAbortToVersusOptions = false;

            return true;
        }

        private void OnSessionEstablished(TowerFall.RoundLogic roundLogic)
        {
            var matchmakingService = ServiceCollections.ResolveMatchmakingService();
            var isSpectator = matchmakingService.IsSpectator();

            var opponentNames = _gameContext.GetPlayers()
                .Where(entry => entry.Item1 != LocalSeat)
                .Select(entry => entry.Item2.Name);

            _logger.LogDebug<NetplayManager>(isSpectator
                ? "Netplay session etablished as spectator"
                : $"Netplay session etablished with {string.Join(", ", opponentNames)}");

            _gameContext.ResetPlayersIndex();

            if (_netplayMode == NetplayMode.Local)
            {
                return;
            }

            _archerService.ApplyToGame();

            SpawnFirstRound(roundLogic);
        }

        private static void SpawnFirstRound(TowerFall.RoundLogic roundLogic)
        {
            if (roundLogic is IRoundPlayerSpawner spawner)
            {
                spawner.SpawnRoundPlayers();
                return;
            }

            if (Interop.NetplayGameModes.TrySpawnRoundPlayers(roundLogic, withVersusStart: true))
            {
                return;
            }

            var dynRoundLogic = DynamicData.For(roundLogic);

            roundLogic.Session.CurrentLevel.Add(new VersusStart(roundLogic.Session));
            dynRoundLogic.Set("Players", dynRoundLogic.Invoke("SpawnPlayersFFA"));
        }

        public void Poll()
        {
            if (_isInit)
            {
                NativePoll();
                if (!IsDisconnected())
                {
                    _framesAhead = GGRSFFI.netplay_frames_ahead();
                    GetEventAndUpdate();
                    if (IsSynchronized())
                    {
                        UpdateNetworkStats();
                    }
                }
            }
        }

        private void NativePoll()
        {
            var status = GGRSFFI.netplay_poll().ToModelGGrsFFI();
            if (!status.IsOk)
            {
                if (status.Info.AsString().Contains("Disconnected")
                    || status.Info.AsString().Contains("local_frame_advantage bigger than")
                    || status.Info.AsString().Contains("No session found"))
                {
                    _logger.LogError<NetplayManager>($"Error when handling opponent communication : {status.Info.AsString()}");
                }
                else
                {
                    throw new InvalidOleVariantTypeException($"Error when polling remote client : {status.Info.AsString()}");
                }
            }
        }

        private void GetEventAndUpdate()
        {
            var netplayEvents = GGRSFFI.netplay_events();

            using (var handle = netplayEvents.ToModel())
            {
                _events = handle._events.ToList();
                handle.Dispose();
            }

            if (_events.ToList().Count > 0)
            {
                if (_events.Any(s => s.Contains(Event.NetworkInterrupted.ToString())))
                {
                    _isLinkInterrupted = true;

                    if (!ServiceCollections.ResolveMatchmakingService().GetOwnLobby().IsEmpty)
                    {
                        Notification.Create(TFGame.Instance.Scene, "Trying to re sync", 10, 300, false, true);
                    }
                }

                if (_events.Any(s => s.Contains(Event.NetworkResumed.ToString())))
                {
                    _isLinkInterrupted = false;
                    Notification.Clear(TFGame.Instance.Scene, 4);
                }

                if (_events.Any(s => s.Contains(Event.Synchronized.ToString())))
                {
                    Sounds.ui_clickSpecial.Play();
                    Notification.Create(TFGame.Instance.Scene, "Synchronized!", 10, 150);
                }

                if (_events.Any(s => s.Contains(Event.Disconnected.ToString())))
                {
                    _isLinkInterrupted = false;
                    Notification.Clear(TFGame.Instance.Scene, 4);

                    if (!IsDisconnected()
                        && IsSpectatorMode()
                        && GGRSFFI.netplay_frames_behind() > 2 * Models.Constants.NETPLAY_FPS)
                    {
                        ServiceCollections.ResolveMatchmakingService().QueueSpectatorNotice("MATCH OVER, WILL END OR RESTART");
                    }

                    if (IsDisconnected())
                    {
                        var matchmakingService = ServiceCollections.ResolveMatchmakingService();

                        if (matchmakingService.IsInUnfinishedRankedGame())
                        {
                            matchmakingService.LeaveRankedGameOnLinkLost("CONNECTION LOST");
                        }
                        else
                        {
                            ServiceCollections.ResolveReplayService().Export();

                            //Leave lobby if the game is not over and we are disconnected
                            if ((TFGame.Instance.Scene as TowerFall.Level).Session.GetWinner() == -1)
                            {
                                matchmakingService.LeaveLobby(matchmakingService.ResetLobby, matchmakingService.ResetLobby);
                            }
                        }
                    }
                    else if (IsUnfinishedTeamMatch())
                    {
                        ServiceCollections.ResolveReplayService().Export();
                        ServiceCollections.ResolveMatchmakingService().LeaveLobby(() => { }, () => { });
                        EndMatch("A PLAYER LEFT");
                    }
                }

                foreach (var desynchString in _events.Where(s => s.Contains(Event.DesyncDetected.ToString())))
                {
                    _logger.LogWarning<NetplayManager>(desynchString);
                    MatchReport.MarkDesync();
                }
            }
        }

        private void UpdateNetworkStats()
        {
            if (GGRSFFI.netplay_network_stats(-1, out var stats).ToModelGGrsFFI().IsOk)
            {
                _networkStats = stats;
            }

            if (!_supportsPerSeatStats)
            {
                return;
            }

            // one ping per remote seat,
            var perSeat = new Dictionary<int, NetworkStats>();

            try
            {
                var remoteCount = GGRSFFI.netplay_remote_player_handle_count();

                for (int index = 0; index < remoteCount; index++)
                {
                    var seat = GGRSFFI.netplay_remote_player_handle_at(index);

                    if (GGRSFFI.netplay_network_stats(seat, out var seatStats).ToModelGGrsFFI().IsOk)
                    {
                        perSeat[seat] = seatStats;
                    }
                }
            }
            catch (EntryPointNotFoundException)
            {
                _supportsPerSeatStats = false;
                return;
            }

            _networkStatsPerSeat = perSeat;
        }

        public StatusImpl AdvanceFrame(Input input)
        {
            var status = GGRSFFI.netplay_advance_frame(input).ToModelGGrsFFI();

            if (!status.IsOk)
            {
                var info = status.Info.AsString();

                if (info.Contains("Peer Disconnected!") || info.Contains("No session found"))
                {
                    _logger.LogError<NetplayManager>($"Error when advancing frame : {info}");

                    return status;
                }
                else if (info.Contains("Detected checksum mismatch"))
                {
                    string mismatch = "";
                    string patternToFindNumbers = @"\b(\d+)\b";
                    MatchCollection matches = Regex.Matches(info, patternToFindNumbers);
                    int frame = -1;
                    if (matches.Count > 0)
                    {
                        string lastNumber = matches[matches.Count - 1].Value;
                        frame = int.Parse(lastNumber);
                        mismatch = $"\n\n {_syncTestUtilsService.Compare(frame)}";
                    }

                    if (IsTestMode())
                    {
                        _logger.LogError<NetplayManager>($"Sync test desync detected : {info} {mismatch}");

                        TowerFall.Sounds.ui_invalid.Play();
                        Reset();
                        ResetMode();

                        if (ScenarioSweeper.IsRunning)
                        {
                            ScenarioSweeper.OnDesync(frame);

                            return status;
                        }

                        TFGame.Instance.Scene = new MainMenu(MainMenu.MenuState.PressStart);

                        return status;
                    }

                    _logger.LogError<NetplayManager>($"Cross-peer desync detected : {info} {mismatch}");

                    TowerFall.Sounds.ui_invalid.Play();
                    Reset();

                    if (TFGame.Instance.Scene is Level desyncedLevel)
                    {
                        desyncedLevel.GoToNetplayEntryMenu();
                    }

                    Notification.Create(TFGame.Instance.Scene, "DESYNC DETECTED - match ended", 15, 450);

                    return status;
                }
                else if (!info.Equals("PredictionThreshold"))
                {
                    if (_netplayMode == NetplayMode.Spectator)
                    {
                        Task.Run(async () =>
                        {
                            await ServiceCollections.ResolveMatchmakingService().LeaveLobby(() => { }, () => { });
                        }).GetAwaiter().GetResult();

                        var mainMenu = new MainMenu(Models.MenuState.NetplaySelect.ToTFModel());
                        Engine.Instance.Scene = mainMenu;
                        (TFGame.Instance.Scene as Level).Session.MatchSettings.LevelSystem.Dispose();

                        Sounds.ui_invalid.Play();
                        Notification.Create(TFGame.Instance.Scene, "A error occured while spectating");

                        return status;
                    }

                    EndMatchOnNetplayError(info);

                    return status;
                }
            }

            return status;
        }

        private void EndMatchOnNetplayError(string info)
        {
            _logger.LogError<NetplayManager>($"Unrecoverable netplay error, ending the match : {info}");

            TowerFall.Sounds.ui_invalid.Play();

            if (IsTestMode())
            {
                Reset();
                ResetMode();

                if (ScenarioSweeper.IsRunning)
                {
                    ScenarioSweeper.Abort(info);

                    return;
                }

                TFGame.Instance.Scene = new MainMenu(MainMenu.MenuState.PressStart);

                return;
            }

            LeaveLobbyAfterError();
            EndMatch(info.Contains("cannot roll back to frame") ? "CONNECTION LOST" : "NETPLAY ERROR");
        }

        private void EndMatch(string message)
        {
            Reset();

            if (TFGame.Instance.Scene is Level level)
            {
                level.GoToNetplayEntryMenu();
            }

            Notification.Create(TFGame.Instance.Scene, message, 15, 450);
        }

        private static void LeaveLobbyAfterError()
        {
            var matchmakingService = ServiceCollections.ResolveMatchmakingService();

            if (!matchmakingService.GetOwnLobby().IsEmpty)
            {
                matchmakingService.LeaveLobby(matchmakingService.ResetLobby, matchmakingService.ResetLobby);
            }
        }

        private bool IsUnfinishedTeamMatch()
        {
            return TFGame.Instance.Scene is Level level
                && !IsSpectatorMode()
                && !IsReplayMode()
                && !IsTestMode()
                && level.Session.MatchSettings.TeamMode
                && level.Session.GetWinner() == -1;
        }


        public void UpdateNetplayRequests()
        {
            if (_netplayRequests != null && _netplayRequests.ToList().Count == 0)
            {
                var netplayReq = GGRSFFI.netplay_get_requests();

                using (var handle = netplayReq.ToModel())
                {
                    _netplayRequests = handle._requests;
                }

                if (_netplayRequests.ToList().Count > 0)
                {
                    var isRollbackFrame = _netplayRequests.ToList()[0].Equals(NetplayRequest.LoadGameState);

                    if (isRollbackFrame)
                    {
                        _isRollbackFrame = true; //Mark the start of the First RBF
                        for (int i = 0; i < _netplayRequests.ToList().Count; i++)
                        {
                            if (_netplayRequests.ToList()[i].Equals(NetplayRequest.AdvanceFrame))
                            {
                                _framesToReSimulate++;
                            }
                        }
                    }
                }
            }
            else
            {
                throw new InvalidOperationException("Netplay request are not empty/null. Please use all before getting new requests");
            }
        }

        public void SaveGameState(byte[] state)
        {
            if (_isInit)
            {
                //Already encoded by TF.State, EX only moves the blob.
                using (var handle = new SafeRawBytes(state))
                {
                    var status = GGRSFFI.netplay_save_game_state(handle.ToBytesFFI()).ToModelGGrsFFI();
                    if (!status.IsOk)
                    {
                        throw new InvalidOperationException($"Save game state error : {status.Info.AsString()}");
                    }
                }
            }
        }

        public void AdvanceGameState()
        {
            if (_isInit)
            {
                var nativeInputs = GGRSFFI.netplay_advance_game_state();

                using (var handle = nativeInputs.ToModel())
                {
                    var inputs = handle._inputs;

                    _inputService.UpdateCurrent(inputs.ToList());
                }
            }
        }


        public byte[] LoadGameState()
        {
            if (_isInit)
            {
                byte[] toLoad;

                var result = GGRSFFI.netplay_load_game_state();
                var status = result.Status.ToModelGGrsFFI();
                if (!status.IsOk)
                {
                    throw new InvalidOperationException($"LoadGameState error : {status.Info.AsString()}");
                }

                using (var safeBytes = new SafeRawBytes(result.Data, () => { GGRSFFI.netplay_free_game_state(result.Data); }))
                {
                    toLoad = safeBytes.PtrToBytes();
                }

                return toLoad;
            }

            throw new InvalidOperationException($"LoadGameState error : Netplay hasn't been initialized");
        }

        public NetworkStats GetNetworkStats()
        {
            return _networkStats;
        }

        public IReadOnlyDictionary<int, NetworkStats> GetNetworkStatsPerSeat()
        {
            return _networkStatsPerSeat;
        }

        public bool IsTestMode()
        {
            return _netplayMode == NetplayMode.Test;
        }

        public bool IsRollbackFrame()
        {
            return _isRollbackFrame;
        }

        public void SetIsRollbackFrame(bool isRollbackFrame)
        {
            _isRollbackFrame = isRollbackFrame;
        }

        public bool HaveFramesToReSimulate()
        {
            return _framesToReSimulate > 0;
        }

        public void UpdateFramesToReSimulate(int frame)
        {
            _framesToReSimulate = frame;
        }

        public bool IsInit()
        {
            return _isInit && !IsDisconnected();
        }

        public bool HasSessionDisconnected()
        {
            return _isInit && IsDisconnected();
        }

        public bool HasRunningSession()
        {
            return IsInit() && IsSynchronized();
        }

        public bool IsLinkInterrupted()
        {
            return _isLinkInterrupted;
        }

        public void PublishCaptureFlag()
        {
            ExFlags.IsCaptureActive = _netplayModeInternal == NetplayMode.Replay || (_netplayModeInternal != NetplayMode.Uninitialized && !(_isInitInternal && IsDisconnected()));
            ExFlags.Push();
        }

        public NetplayMode GetNetplayMode()
        {
            return _netplayMode;
        }

        public bool CanAdvanceFrame()
        {
            return _netplayRequests.Count == 1 && _netplayRequests.FirstOrDefault().Equals(NetplayRequest.AdvanceFrame);
        }

        public bool HaveRequestToHandle()
        {
            return _netplayRequests.ToList().Count > 0;
        }

        public NetplayRequest ConsumeNetplayRequest()
        {
            var req = _netplayRequests.First();

            _netplayRequests.RemoveAt(0);

            return req;
        }

        public bool IsSynchronized()
        {
            if (GGRSFFI.IsInInit || !_isInit)
            {
                return false;
            }

            var res = GGRSFFI.netplay_is_synchronized().ToModelGGrsFFI();

            return res.IsOk;
        }

        public bool IsDisconnected()
        {
            if (GGRSFFI.IsInInit || IsTestMode() || (_pendingSessionRoundLogic != null && !_isInit))
            {
                return false;
            }

            var res = GGRSFFI.netplay_is_disconnected().ToModelGGrsFFI();

            return res.IsOk;
        }

        public double GetFramesToReSimulate()
        {
            return _framesToReSimulate;
        }

        public bool IsFramesAhead()
        {
            return _framesAhead > 0;
        }

        public bool IsUpdating()
        {
            return _isUpdating;
        }

        public void SetIsUpdating(bool isUpdating)
        {
            _isUpdating = isUpdating;
        }

        public bool IsReplayMode()
        {
            return _netplayMode == NetplayMode.Replay;
        }

        public void Reset()
        {
            _pendingSessionRoundLogic = null;
            _pendingLateSpectators.Clear();
            Interop.NetplayGameModes.EndSession();
            StateApi.Current.SetFrameDriver(null);
            StateApi.Current.SetSpawnHatRules(null);
            if (_isInit || HasSetMode())
            {
                TowerFall.MapScene.NoRandom.Clear();
            }

            if (_isInit)
            {
                using var status = GGRSFFI.netplay_reset().ToModelGGrsFFI();

                if (!status.IsOk)
                {
                    if (status.Info.AsString().Contains("No session found"))
                    {
                        _logger.LogError<NetplayManager>($"Netplay error when reseting : {status.Info.AsString()}, skipping netplay reset");
                    }
                    else
                    {
                        throw new InvalidOperationException($"Reset error : {status.Info.AsString()}");
                    }
                }

                StateApi.Current.ResetSession();
                StateApi.Current.ResetSfx();

                _isInit = false;
                _netplayRequests = new List<NetplayRequest>();
                _events = new List<string>();
                _framesToReSimulate = 0;
                _networkStats = new NetworkStats();
                _isRollbackFrame = false;
                _framesAhead = 0;
                _isLinkInterrupted = false;
                _isUpdating = false;
                _gameContext.Reset();

                _cancellationTokenSource.Cancel();
                GGRSFFI.IsInInit = false;
                _cancellationTokenSource = new CancellationTokenSource();
                _cancellationToken = _cancellationTokenSource.Token;
            }
        }

        public int GetEffectiveInputDelay() => _sessionInputDelay ?? NetplayPreferences.InputDelayFrames;

        public void SetSessionInputDelay(int inputDelay)
        {
            _sessionInputDelay = inputDelay;
            _logger.LogDebug<NetplayManager>($"Session input delay set to {inputDelay}");
        }

        public void ClearSessionInputDelay()
        {
            if (_sessionInputDelay != null)
            {
                _sessionInputDelay = null;
                _logger.LogDebug<NetplayManager>("Session input delay cleared");
            }
        }

        public void SetRoomAndServerMode(string roomUrl, bool isHost)
        {
            GGRSConfig.Netplay.SpectatorConf = null;
            GGRSConfig.Netplay.ServerConf = new NetplayServerConfig
            {
                RoomUrl = roomUrl,
                IsHost = isHost
            };
            _netplayMode = NetplayMode.Server;
        }

        public int LocalSeat => _gameContext.GetLocalPlayerIndex();

        public string GetNameForSeat(int seat)
        {
            if (IsReplayMode())
            {
                var recorded = Interop.ReplayApi.Current?.GetLoadedArcherNames()?.ElementAtOrDefault(seat);

                if (!string.IsNullOrWhiteSpace(recorded))
                {
                    return recorded;
                }
            }

            if (IsLocalSeat(seat))
            {
                return NetplayPreferences.Name;
            }

            var player = _gameContext.GetPlayers().FirstOrDefault(entry => entry.Item1 == seat).Item2
                ?? ServiceCollections.ResolveMatchmakingService().GetOwnLobby().SessionPlayers.FirstOrDefault(entry => entry.Seat == seat);

            return player?.Name ?? UnknownPlayerName;
        }

        private bool IsLocalSeat(int seat)
        {
            return !IsSpectatorMode() && seat == _gameContext.GetLocalPlayerIndex();
        }

        public void SetLocalSeat(int seat)
        {
            _gameContext.SetLocalSeat(seat);
        }

        public bool HasSetMode()
        {
            return _netplayMode != NetplayMode.Uninitialized;
        }

        public void SetTestMode(int checkDistance, int numPlayers, int fps = Models.Constants.NETPLAY_FPS)
        {
            _netplayMode = NetplayMode.Test;
            GGRSConfig = GGRSConfig.DefaultTest(checkDistance, numPlayers, fps);
            _syncTestUtilsService.Reset();
        }

        public int GetSessionFps()
        {
            return GGRSConfig?.Fps ?? Models.Constants.NETPLAY_FPS;
        }

        public void SetLocalMode(string addr, ushort localPort, PlayerDraw draw)
        {
            _netplayMode = NetplayMode.Local;
            GGRSConfig = GGRSConfig.DefaultLocal(addr, localPort, draw);
        }

        public void SetReplayMode()
        {
            _netplayMode = NetplayMode.Replay;
        }

        public void SetServerMode(string roomUrl)
        {
            _netplayMode = NetplayMode.Server;
            GGRSConfig = GGRSConfig.DefaultServer(roomUrl, true);
        }

        public void ResetMode()
        {
            _netplayMode = NetplayMode.Uninitialized;

            StateApi.Current.SetFrameDriver(null);
        }

        public bool HasFailedInitialConnection()
        {
            return _hasFailedInitialConnection;
        }

        public string GetFailedConnectionMessage()
        {
            return _failedConnectionMessage;
        }

        public ICollection<Models.ArcherSeatInfo> GetArchersInfo()
        {
            var archersInfo = new List<Models.ArcherSeatInfo>();

            if (TFGame.Instance.Scene is not Level)
            {
                _logger.LogError<NetplayManager>($"Scene is not a Level, it is a {TFGame.Instance.Scene.GetType().Name}");
                return new List<Models.ArcherSeatInfo>();
            }

            var level = TFGame.Instance.Scene as Level;

            var players = _gameContext.GetPlayers().ToDictionary(p => p.Item1, p => p.Item2);

            foreach ((var seat, var archerAlt) in _archerService.GetArchers().OrderBy(archer => archer.Item1))
            {
                var splitted = archerAlt.Split('-');
                Enum.TryParse(splitted[1], out ArcherData.ArcherTypes alt);

                var index = int.Parse(splitted[0]);

                archersInfo.Add(new Models.ArcherSeatInfo
                {
                    Seat = seat,
                    NetplayName = IsLocalSeat(seat)
                        ? NetplayPreferences.Name
                        : players.TryGetValue(seat, out var player) ? player.Name : UnknownPlayerName,
                    Index = index,
                    HasWon = seat < level.Session.MatchStats.Length && level.Session.MatchStats[seat].Won,
                    Score = GetScore(level.Session, seat),
                    Type = (int)alt,
                    CustomArcherId = index >= Extensions.ArcherDataExtensions.VanillaArcherCount && players.TryGetValue(seat, out var owner)
                        ? owner.CustomArcherId ?? ""
                        : "",
                    SkinArcherId = players.TryGetValue(seat, out var skinOwner) ? skinOwner.CustomArcherId ?? "" : "",
                    StartsWithoutHat = players.TryGetValue(seat, out var hatOwner) ? hatOwner.StartsWithoutHat : null,
                });
            }

            return archersInfo;
        }

        private static int GetScore(TowerFall.Session session, int seat)
        {
            var scoreIndex = session.GetScoreIndex(seat);

            return scoreIndex >= 0 && scoreIndex < session.Scores.Length ? session.Scores[scoreIndex] : 0;
        }

        public bool IsServerMode()
        {
            return _netplayMode == NetplayMode.Server;
        }

        public void SetSpectatorMode(string roomUrl, string toSpectate)
        {
            _netplayMode = NetplayMode.Spectator;
            _spectatorCatchupEnabled = false;
            GGRSConfig.Netplay.ServerConf = null;
            GGRSConfig.Netplay.SpectatorConf = new NetplaySpectatorConfig
            {
                ToSpectate = toSpectate,
                RoomUrl = roomUrl,
            };
        }

        public void SetSpectatorCatchup(bool enabled)
        {
            _spectatorCatchupEnabled = enabled;
        }

        public bool IsSpectatorCatchupEnabled()
        {
            return _spectatorCatchupEnabled;
        }

        public bool IsSpectatorMode()
        {
            return _netplayMode == NetplayMode.Spectator;
        }

        public void AddLateSpectator(string peerId)
        {
            if (GGRSFFI.IsInInit || !_isInit)
            {
                if (!_pendingLateSpectators.Contains(peerId))
                {
                    _pendingLateSpectators.Add(peerId);
                }

                _logger.LogDebug<NetplayManager>($"Late spectator {peerId} queued until the session is up");
                return;
            }

            RegisterLateSpectator(peerId);
        }

        private void FlushPendingLateSpectators()
        {
            if (_pendingLateSpectators.Count == 0 || GGRSFFI.IsInInit || !_isInit)
            {
                return;
            }

            var pending = _pendingLateSpectators.ToList();
            _pendingLateSpectators.Clear();

            foreach (var peerId in pending)
            {
                RegisterLateSpectator(peerId);
            }
        }

        private void RegisterLateSpectator(string peerId)
        {
            var status = GGRSFFI.netplay_add_spectator(peerId).ToModelGGrsFFI();
            if (!status.IsOk)
            {
                _logger.LogError<NetplayManager>($"Failed to add late spectator {peerId} : {status.Info.AsString()}");
                return;
            }

            _logger.LogDebug<NetplayManager>($"Late spectator {peerId} added to the session");
        }

        public void AddSpectators(IEnumerable<Domain.Models.WebSocket.Player> spectators)
        {
            foreach (var spectator in spectators)
            {
                var peerId = spectator.RoomPeerId;
                GGRSConfig.Netplay.Spectators.Add(peerId);
            }
        }

        public void UpdatePlayers(ICollection<Domain.Models.WebSocket.Player> players, ICollection<Domain.Models.WebSocket.Player> spectators)
        {
            GGRSConfig.Netplay.Players = new List<string>();
            GGRSConfig.Netplay.Spectators = new List<string>();
            GGRSConfig.Netplay.LocalPeerId = ServiceCollections.ResolveMatchmakingService().GetRoomPeerId();

            if (GGRSConfig.Netplay.ServerConf != null)
            {
                GGRSConfig.Netplay.ServerConf.IsHost = players.Any(player => player.IsHost && player.RoomPeerId == GGRSConfig.Netplay.LocalPeerId);
            }

            foreach (var player in players.OrderBy(player => player.Seat))
            {
                var peerId = player.RoomPeerId;
                GGRSConfig.Netplay.Players.Add(peerId);
            }

            foreach (var spectator in spectators)
            {
                var peerId = spectator.RoomPeerId;
                GGRSConfig.Netplay.Spectators.Add(peerId);
            }

            if (_netplayMode == NetplayMode.Spectator)
            {
                var hostPeerId = players.First(p => p.IsHost).RoomPeerId;
                GGRSConfig.Netplay.SpectatorConf.ToSpectate = hostPeerId;
            }
        }

        public void UpdateNumPlayers(int count)
        {
            GGRSConfig.Netplay.NumPlayers = count;
        }

        public int GetNumPlayers()
        {
            return GGRSConfig.Netplay.NumPlayers;
        }
    }
}
