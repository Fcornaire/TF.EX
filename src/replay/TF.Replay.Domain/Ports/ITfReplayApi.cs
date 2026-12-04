namespace TF.Replay.Domain.Ports
{
    public interface ITfReplayApi
    {
        int ApiVersion { get; }
        string GetReplayFormatVersion();

        int InputStride { get; }

        void SetRecordDriver(string ownerModName);
        string GetRecordDriver();

        void AddRecordingMod(string name, string[] dataKeys, string[] dataValues);
        void SetRecordingModProvider(string name, Func<Dictionary<string, string>> data);

        void BeginRecording(int towerId, int mode, int versusMatchLength, string[] variants);
        void AddRecord(byte[] state, int[] inputs, int frame);
        void RemovePredictedRecords(int frame);
        string Export();
        void ResetRecording();

        void SetLocalSeat(int seat);
        void SetPlayerCount(int count);
        void SetSeed(int seed);
        void SetArcher(int seat, int archerIndex, int archerType, bool hasWon, int score, string name);

        void SetArchersFlat(int[] seats, int[] indexes, int[] types, bool[] hasWon, int[] scores, string[] names);
        void SetArcherCustomIds(string[] customArcherIds);
        void SetArcherSkinIds(string[] skinArcherIds);
        void SetArcherStartsWithoutHat(bool?[] startsWithoutHat);

        void SetArcherTeams(int[] teams);
        void SetGameMode(string gameMode);

        bool IsRecording { get; }
        bool IsPlayback { get; }
        int PlaybackFrame { get; }
        int RecordCount { get; }

        int ConsumeNextRecordFrame();

        int GetLoadedReplayMode();
        string GetLoadedReplayGameMode();
        Dictionary<string, string> GetLoadedModData(string name);
        string[] GetLoadedArcherNames();

        int[] GetInputsAtFrame(int frame);
        byte[] GetStateAtFrame(int frame);

        string StartPlayback(string replayFileName);
        void StopPlayback();
        bool SeekTo(int frame);

        bool UpdatePlaybackControls();

        int GetTakeoverSeat();
        bool IsTakeoverInProgress();
        bool IsTakeoverCapturing();
        int[] GetTakeoverInputFlat();

        void SetPlaybackStartedCallback(Action<int> onStarted);
        void SetPlaybackStoppedCallback(Action onStopped);

        void SetHostCallbacks(Action<bool> setInputEnabled, Action ensureFakeControllers, Action<string> notify, Func<string, string, string> launchReplay);
    }

    public static class TfReplayApiData
    {
        public const string Name = "TF.Replay";
    }
}
