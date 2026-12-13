using Microsoft.Extensions.Logging;
using TF.EX.Common.Interop;

namespace TF.EX.Domain
{
    public static class FortRiseBugfixesGuard
    {
        private sealed record SessionFix(bool Value, Func<IFortRiseBugfixesApi, bool> Get, Action<IFortRiseBugfixesApi, bool> Set);

        private static readonly Dictionary<string, SessionFix> SESSION_FIXES = new()
        {
            [nameof(IFortRiseBugfixesApi.AsymmetricalRayGridCheckFix)] = new(true, api => api.AsymmetricalRayGridCheckFix, (api, value) => api.AsymmetricalRayGridCheckFix = value),
            [nameof(IFortRiseBugfixesApi.DuckingFallingObjectFix)] = new(false, api => api.DuckingFallingObjectFix, (api, value) => api.DuckingFallingObjectFix = value),
        };

        private static Dictionary<string, bool> _own;
        private static bool _hasWarnedMissingApi;

        public static bool IsForced => _own != null;

        public static bool IsAvailable => ResolveApi() != null;

        public static void Update(bool isSessionActive)
        {
            if (!isSessionActive)
            {
                RestoreFixes();
                return;
            }

            if (_own == null)
            {
                ForceFixes(SESSION_FIXES.ToDictionary(fix => fix.Key, fix => fix.Value.Value));
            }
        }

        public static void ForceRecordedFixes(IReadOnlyDictionary<string, string> recorded)
        {
            ForceFixes(SESSION_FIXES.ToDictionary(
                fix => fix.Key,
                fix => recorded != null && recorded.TryGetValue(fix.Key, out var value) && bool.TryParse(value, out var isOn) && isOn));
        }

        public static Dictionary<string, string> GetSessionRecordingFixes()
        {
            return SESSION_FIXES.ToDictionary(fix => fix.Key, fix => fix.Value.Value.ToString());
        }

        public static Dictionary<string, string> GetLiveRecordingFixes()
        {
            var api = ResolveApi();
            return api == null ? null : SESSION_FIXES.ToDictionary(fix => fix.Key, fix => fix.Value.Get(api).ToString());
        }

        private static void ForceFixes(Dictionary<string, bool> values)
        {
            var api = ResolveApi();
            if (api == null)
            {
                return;
            }

            _own ??= SESSION_FIXES.ToDictionary(fix => fix.Key, fix => fix.Value.Get(api));
            foreach (var (name, fix) in SESSION_FIXES)
            {
                fix.Set(api, values[name]);
            }
        }

        private static void RestoreFixes()
        {
            if (_own == null)
            {
                return;
            }

            var own = _own;
            _own = null;

            var api = ResolveApi();
            if (api == null)
            {
                return;
            }

            foreach (var (name, value) in own)
            {
                SESSION_FIXES[name].Set(api, value);
            }
        }

        private static IFortRiseBugfixesApi ResolveApi()
        {
            var api = ServiceCollections.ResolveModCollections()?.ResolveFortRiseBugfixes();
            if (api == null && !_hasWarnedMissingApi)
            {
                _hasWarnedMissingApi = true;
                ServiceCollections.ResolveLogger().LogWarning("FortRise.Bugfixes API not found");
            }

            return api;
        }
    }
}
