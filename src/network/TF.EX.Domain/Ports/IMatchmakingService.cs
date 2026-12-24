using TF.EX.Domain.Models;
using TF.EX.Domain.Models.WebSocket;
using TF.EX.Domain.Models.WebSocket.Client;
using TF.EX.Domain.Models.WebSocket.Server;

namespace TF.EX.Domain.Ports
{
    public interface IMatchmakingService
    {
        int? GetPingTo(Player player);
        ConnectionQuality? GetConnectionQualityTo(Player player);
        bool? IsRelayedWith(Player player);
        List<string> GetRelayedPeers();
        void StartOrStopPingMeasurementIfNeeded(bool inLobbyMenu);
        bool IsConnectedToServer();
        bool ConnectToServerAndListen(bool isBackground = false);

        void DisconnectFromServer();

        Task GetLobbies(Action onSuccess, Action onFail);

        void ResetLobbies();

        IEnumerable<Lobby> GetLobbies();

        Lobby GetOwnLobby();

        void UpdateOwnLobby(Lobby lobby);
        Task CreateLobby(Action onSuccess, Action onFail);
        Task JoinLobby(string roomId, bool isPlayer, Action onSucess, Action onFail);
        Task JoinPrivate(string code, bool asPlayer, Action<Lobby> onSuccess, Action onFail);
        Task EnterQuickPlay(Action<int> onQueued, Action<Lobby> onMatched, Action<string> onFail);
        Task ExitQuickPlay();
        Task RequestLeaderboard(Action<LeaderboardData> onResult, Action onFail);
        Task RequestPlayerProfile(int? rank, Action<PlayerProfile> onResult, Action onFail);
        void RequestRankedRating(Action<RankedRating> onResult);
        Task EnterRanked(Action<Lobby> onMatched, Action<int, bool> onConfirm, Action onReady, Action<string> onRequeued, Action<string> onFail);
        Task ExitRanked();
        Task AcceptRankedMatch();
        void ReportRankedPingIfDue();
        RankedNoContestChoice GetRankedNoContestChoice();
        int GetRankedNoContestSecondsLeft();
        void UpdateNoContestOfferClock();
        bool TryOfferRankedNoContest();
        void AcceptRankedNoContest();
        bool IsSearchingQuickPlay();
        int GetSearchingCount();
        int GetStandardSearchingCount();
        int GetWideSearchingCount();
        bool IsSearchWide();
        bool IsQuickPlayStarting();

        Task UpdatePlayer(Player player, Action onSucess, Action onFail);
        void PublishInputDelay();
        Task UpdateLobbySettings(int maxPlayers, GameData gameData, ICollection<CustomMod> mods);
        bool CanEditLobbySettings();
        void RequestRollcallReconcile();
        void PublishCustomSkin(Models.WebSocket.Player player);
        Task LeaveLobby(Action onSuccess, Action onFail);
        bool IsInUnfinishedRankedGame();
        void LeaveRankedGameOnLinkLost(string message);
        void UpdateLostLobby();
        void LeaveLobbyIfLost();
        void ResetPeer();
        bool IsLobbyReady();
        bool IsLobbyFull();
        bool CanHostStart();
        bool IsWaitingForHostStart();
        bool IsCheckingConnections();
        void RequestStart();
        void ResetLobby();
        void QueueSpectatorNotice(string text);
        void ShowMatchStartWarnings(Monocle.Scene scene);
        void ShowPendingSpectatorNoticeIfAny();
        bool IsSpectator();
        string GetRoomPeerId();
        string GetRelayUrl();
        int GetLocalSeat();
        Models.WebSocket.Player GetOwnPlayer();
        IReadOnlyList<Models.WebSocket.Player> GetLocalPlayers();
        void ReconcileRollcallIfPending();
        void RunOnGameThread(Action action);
        void DrainGameThreadActions();
        void ApplyTeamsToMatchSettings();
        void RestoreArchersFromLobbyIfNeeded();
        void NotifyMatchEnded(int winnerSeat, IList<int> scores, IList<SeatStats> stats, int? tower);
        IEnumerable<EndGameStatus> GetEndGameStatus();
        Task RematchChoice();
        Task ArcherSelectChoice();
        Task SeriesContinueChoice();
        Task PickSeriesMap(int mapId);
        bool IsSeriesPicker();
    }
}
