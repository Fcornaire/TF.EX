using MessagePack;
using TowerFall;

namespace TF.EX.Domain.Models.WebSocket
{
    public enum LobbyKind
    {
        Standard,
        QuickPlay,
        Private,
        Ranked,
    }

    [MessagePackObject(keyAsPropertyName: true)]
    public class Lobby
    {
        public string Name { get; set; } = "";
        public string RoomId { get; set; } = "";
        public int MaxPlayers { get; set; } = 2;
        public ICollection<Player> Players { get; set; } = [];
        public ICollection<Player> Spectators { get; set; } = [];
        public GameData GameData { get; set; } = new GameData();
        public ICollection<EndGameVote> EndGameChoice { get; set; } = [];
        public ICollection<CustomMod> Mods { get; set; } = [];

        public bool InGame { get; set; } = false;

        public string Kind { get; set; } = nameof(LobbyKind.Standard);
        public string JoinCode { get; set; } = "";
        public Series Series { get; set; } = null;
        public ICollection<string[]> RelayedPairs { get; set; } = [];
        public bool IsCheckingConnections { get; set; } = false;
        public bool IsReportEnabled { get; set; } = false;
        public bool IsSpectatorHosted { get; set; } = false;
        public ICollection<Player> MatchPlayers { get; set; } = [];
        public List<RankedSeat> RankedSeats { get; set; } = [];

        [IgnoreMember]
        public LobbyKind KindValue => Enum.TryParse<LobbyKind>(Kind, out var kind) ? kind : LobbyKind.Standard;

        [IgnoreMember]
        public bool IsSeriesLobby => GameData.BestOf > 0;

        [IgnoreMember]
        public bool IsSeriesInProgress => Series?.IsInProgress == true;

        [IgnoreMember]
        public bool IsFull => Players.Count >= MaxPlayers;

        [IgnoreMember]
        public bool IsSpectateOnly => InGame || IsSeriesInProgress || IsFull;

        [IgnoreMember]
        public ICollection<Player> SessionPlayers => MatchPlayers.Count > 0 ? MatchPlayers : Players;

        [IgnoreMember]
        public bool IsPrivate => KindValue == LobbyKind.Private;

        [IgnoreMember]
        public bool IsQuickPlay => KindValue == LobbyKind.QuickPlay;

        [IgnoreMember]
        public bool IsRanked => KindValue == LobbyKind.Ranked;

        [IgnoreMember]
        public string BrowserName
        {
            get
            {
                var host = Players.FirstOrDefault(player => player.IsHost)?.Name;

                return KindValue switch
                {
                    LobbyKind.QuickPlay => $"quickplay_{host}",
                    LobbyKind.Ranked => $"ranked_{host}",
                    _ => Name,
                };
            }
        }

        [IgnoreMember]
        public bool IsEmpty => Players.Count == 0 && Spectators.Count == 0;

        [IgnoreMember]
        public bool IsAwaitingPlayers => IsSpectatorHosted && Players.Count == 0 && Spectators.Count > 0;

        [IgnoreMember]
        public int? SeriesInputDelay => IsSeriesLobby ? Players.FirstOrDefault(player => player.IsHost)?.InputDelay : null;

        [IgnoreMember]
        public bool IsTeamMode => !IsEmpty && (Interop.NetplayGameModes.Resolve(GameData.Mode)?.IsTeamMode ?? false);

        [IgnoreMember]
        public bool CanJoin { get; set; } = true;

        [IgnoreMember]
        public string CanNotJoinReason { get; set; } = "";

        public List<string> MissingVariants { get; set; } = [];
    }

    [MessagePackObject(keyAsPropertyName: true)]
    public class EndGameVote
    {
        public string RoomPeerId { get; set; } = "";
        public string Choice { get; set; } = "";
    }

    [MessagePackObject(keyAsPropertyName: true)]
    public class RankedSeat
    {
        public int Seat { get; set; }
        public int Rating { get; set; }
        public bool Provisional { get; set; }
        public int? Delta { get; set; }
        public FavoriteArcher FavoriteArcher { get; set; }
    }

    [MessagePackObject(keyAsPropertyName: true)]
    public class FavoriteArcher
    {
        public int Archer { get; set; }
        public int ArcherAlt { get; set; }
        public string CustomArcherId { get; set; } = "";
    }

    public class EndGameStatus
    {
        public int Seat { get; set; }
        public string Name { get; set; } = "";
        public string Choice { get; set; }
    }

    [MessagePackObject(keyAsPropertyName: true)]
    public class GameData
    {
        public int MapId { get; set; } = -1;
        public string Mode { get; set; } = Interop.NetplayGameModes.LastManStanding;
        public int MatchLength { get; set; } = (int)MatchSettings.MatchLengths.Standard;
        public ICollection<string> Variants { get; set; } = [];
        public int Seed { get; set; } = 0;
        public int BestOf { get; set; } = 0;
    }

    [MessagePackObject(keyAsPropertyName: true)]
    public class Series
    {
        public const string InProgress = "InProgress";
        public const string Finished = "Finished";
        public const string Aborted = "Aborted";
        public const string OpponentLeft = "OPPONENT LEFT";
        public const string AgreedNoContest = "NO CONTEST AGREED";

        public int BestOf { get; set; } = 0;
        public List<List<int>> Sides { get; set; } = [];
        public List<SeriesGame> Games { get; set; } = [];
        public string Status { get; set; } = InProgress;
        public int? WinnerSide { get; set; }
        public int? PickerSide { get; set; }
        public int? NextMapId { get; set; }
        public string AbortReason { get; set; }
        public bool AwaitingResult { get; set; }
        public List<SeriesPick> Picks { get; set; } = [];
        public int? ForfeitSide { get; set; }

        [IgnoreMember]
        public bool IsInProgress => Status == InProgress;

        [IgnoreMember]
        public bool IsFinished => Status == Finished;

        [IgnoreMember]
        public bool IsAborted => Status == Aborted;

        [IgnoreMember]
        public int WinsNeeded => BestOf / 2 + 1;

        [IgnoreMember]
        public IEnumerable<int> PlayedMapIds => Games.Select(game => game.MapId);

        public int Wins(int side)
        {
            return Games.Count(game => game.WinnerSide == side);
        }

        public int? GetSideOfSeat(int seat)
        {
            var side = Sides.FindIndex(seats => seats.Contains(seat));

            return side >= 0 ? side : null;
        }

        public int? PickOf(int seat)
        {
            return Picks.FirstOrDefault(pick => pick.Seat == seat)?.MapId;
        }
    }

    [MessagePackObject(keyAsPropertyName: true)]
    public class SeriesPick
    {
        public int Seat { get; set; }
        public int MapId { get; set; }
    }

    [MessagePackObject(keyAsPropertyName: true)]
    public class SeriesGame
    {
        public int MapId { get; set; }
        public int WinnerSide { get; set; }
        public List<int> Scores { get; set; } = [];
    }

    [MessagePackObject(keyAsPropertyName: true)]
    public class Player
    {
        public string Name { get; set; } = "";
        public int ArcherIndex { get; set; } = 0;
        public int ArcherAltIndex { get; set; } = 0;
        public bool Ready { get; set; } = false;
        public string RoomPeerId { get; set; } = "";
        public bool IsHost { get; set; }

        public int Seat { get; set; } = 0;

        public int Team { get; set; } = (int)TowerFall.Allegiance.Neutral;

        public string CustomArcherId { get; set; } = "";

        public List<string> ArcherMods { get; set; } = [];

        public bool? StartsWithoutHat { get; set; }

        public List<string> CustomVariants { get; set; } = [];

        public bool UseInstantReplay { get; set; } = false;

        public bool HaveModifiedGameFiles { get; set; } = false;

        public string Platform { get; set; } = "";

        public string FortRiseVersion { get; set; } = "";

        public int? InputDelay { get; set; }

        public int LocalIndex { get; set; } = 0;

        [IgnoreMember]
        public bool IsGuest => LocalIndex > 0;

        [IgnoreMember]
        public bool HasCustomArcher => !string.IsNullOrEmpty(CustomArcherId);

        public Player WithResolvedArcher(int archerIndex, int archerAltIndex)
        {
            return new Player
            {
                Name = Name,
                ArcherIndex = archerIndex,
                ArcherAltIndex = archerAltIndex,
                Ready = Ready,
                RoomPeerId = RoomPeerId,
                IsHost = IsHost,
                Seat = Seat,
                Team = Team,
                CustomArcherId = CustomArcherId,
                ArcherMods = ArcherMods,
                StartsWithoutHat = StartsWithoutHat,
                UseInstantReplay = UseInstantReplay,
                HaveModifiedGameFiles = HaveModifiedGameFiles,
                Platform = Platform,
                FortRiseVersion = FortRiseVersion,
                InputDelay = InputDelay,
                LocalIndex = LocalIndex,
            };
        }
    }

    [MessagePackObject(keyAsPropertyName: true)]
    public class CustomMod
    {
        public const string VersionKey = "Version";

        public string Name { get; set; } = "";
        public Dictionary<string, string> Data { get; set; } = new Dictionary<string, string>();
    }
}
