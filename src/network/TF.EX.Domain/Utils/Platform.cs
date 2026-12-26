namespace TF.EX.Domain.Utils
{
    public static class Platform
    {
        public static string Current { get; } =
            OperatingSystem.IsWindows() ? "Windows"
            : OperatingSystem.IsLinux() ? "Linux"
            : OperatingSystem.IsMacOS() ? "macOS"
            : "Unknown";

        private static readonly string[] CompatiblePlatforms = ["Windows", "Linux"];

        public static bool CanDesyncWith(string other)
        {
            return !string.IsNullOrEmpty(other)
                && other != Current
                && !(CompatiblePlatforms.Contains(Current) && CompatiblePlatforms.Contains(other));
        }
    }
}
