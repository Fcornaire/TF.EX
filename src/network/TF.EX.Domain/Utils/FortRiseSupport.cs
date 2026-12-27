using FortRise;
using System.Text.Json;

namespace TF.EX.Domain.Utils
{
    public static class FortRiseSupport
    {
        private static readonly SemanticVersion? required = Check();

        public static string Current { get; } = RiseCore.FortRiseVersion.ToString();

        public static string Supported => required?.ToString() ?? "";

        public static bool IsCurrentSupported => IsSupported(Current);

        public static bool WasLoadedAfterLaunch { get; set; }

        public static bool IsSupported(string version)
        {
            if (required is not { } supported)
            {
                return true;
            }

            return SemanticVersion.TryParse(version.AsSpan(), out var parsed) && parsed == supported;
        }

        private static SemanticVersion? Check()
        {
            try
            {
                using var stream = typeof(FortRiseSupport).Assembly.GetManifestResourceStream("TF.EX.meta.json");
                if (stream == null)
                {
                    return null;
                }

                using var document = JsonDocument.Parse(stream);
                foreach (var dependency in document.RootElement.GetProperty("dependencies").EnumerateArray())
                {
                    if (dependency.GetProperty("name").GetString() == "FortRise"
                        && SemanticVersion.TryParse(dependency.GetProperty("version").GetString().AsSpan(), out var version))
                    {
                        return version;
                    }
                }
            }
            catch (Exception)
            {
            }

            return null;
        }
    }
}
