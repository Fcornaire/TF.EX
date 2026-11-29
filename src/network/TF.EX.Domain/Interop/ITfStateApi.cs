namespace TF.EX.Domain.Interop
{
    public interface ITfStateApi
    {
        int ApiVersion { get; }
        string GetStateSchemaVersion();

        bool IsStateAvailable();
        bool HasStateEvents(string id);
        void RegisterStateEvents(string modName, string key, Func<byte[]> onSaveState, Action<byte[]> onLoadState, Func<bool> isActive);
        byte[] GetGameStateBytes();
        byte[] GetGameStateBytesForRecording();
        bool LoadGameStateBytes(byte[] state);
        int GetFrameOf(byte[] state);
        string CompareStates(byte[] stateA, byte[] stateB);
        string[] DescribePlayers(byte[] state);
        bool IsRoundStarted(byte[] state);
        string[] ClassifyStateDiff(byte[] liveState, byte[] recordedState);
        bool StateMatchesWithFrame(byte[] candidate, byte[] liveState, int frame);
        void ResetRngOverride();
        void StepOwnedControllers();

        int RestoreGameStateBytes(byte[] state);
        byte[] CaptureGameState();

        void SetFrameDriver(string ownerModName);
        string GetFrameDriver();

        void SetDriverFlags(int currentFrame, bool isCaptureActive, bool isTestMode,bool isReplayMode, bool isRollbackFrame, double framesToReSimulate);
        void SetSfxCapture(bool active);
        void SetRestoring(bool value);
        void SetCurrentFrame(int frame);
        int GetCurrentFrame();

        void SynchronizeSfx(int currentFrame, bool isTestMode);
        void ClearSfx();
        void ResetSfx();
        void ResetSession();
        void SetSessionRoundStarted(bool value);

        string DumpEntities();
        void GenerateVersusLevels(TowerFall.MatchSettings matchSettings, int mapId, int startLevel);
        void SetVersusLevels(TowerFall.MatchSettings matchSettings, IEnumerable<string> levelPaths);

        void SetSeed(int seed);
        int GetSeed();
        void ResetRng();

        void ResetMatch();
        void PurgeCache();
        void SetSpawnHatRules(bool?[] startsWithoutHat);

        void SetInstantReplay(bool enabled);
        bool IsInstantReplayEnabled();
        void SetInstantReplayBaking(bool baking);
        int GetRoundResultsAge();
        bool StartInstantReplay(TowerFall.ReplayData footage);
        bool IsInstantReplayPlaying();
        void TickInstantReplay();
        void StopInstantReplay();
    }
}
