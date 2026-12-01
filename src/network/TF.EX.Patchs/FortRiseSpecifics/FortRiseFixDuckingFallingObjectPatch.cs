using HarmonyLib;
using Microsoft.Extensions.Logging;
using System.Reflection;
using TF.EX.Domain;

namespace TF.EX.Patchs.FortRiseSpecifics
{
    [HarmonyPatch]
    internal class FortRiseFixDuckingFallingObjectPatch
    {
        internal static bool ShouldDisable;

        private static readonly MethodBase Target = AccessTools.Method("FortRise.Bugfixes.BugfixesModule:TryGetDuckingOffset");

        public static bool Prepare()
        {
            if (Target == null)
            {
                ServiceCollections.ResolveLogger().LogWarning("FortRise.Bugfixes ducking fix not found");
            }

            return Target != null;
        }

        public static MethodBase TargetMethod() => Target;

        public static bool Prefix(ref bool __result, ref float offset)
        {
            if (!ShouldDisable)
            {
                return true;
            }

            offset = 0f;
            __result = false;
            return false;
        }
    }
}
