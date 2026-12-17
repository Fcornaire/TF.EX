using Microsoft.Extensions.Logging;
using TF.EX.Domain.Models;

namespace TF.EX.Domain.Externals
{
    public static class NativeLog
    {
        private static bool _isSupported = true;

        public static void Flush()
        {
            if (!_isSupported)
            {
                return;
            }

            try
            {
                var lines = GGRSFFI.netplay_logs();

                if (lines.len == 0)
                {
                    return;
                }

                using var handle = lines.ToModel();
                var logger = ServiceCollections.ResolveLogger();

                foreach (var line in handle._events)
                {
                    logger.LogInformation("[ggrs] {line}", line);
                }
            }
            catch (EntryPointNotFoundException)
            {
                _isSupported = false;
            }
        }
    }
}
