using FortRise;
using HarmonyLib;
using System.Reflection;
using TF.EX.Common.Interop;
using TF.EX.Domain;

namespace TF.EX.Patchs
{
    [HarmonyPatch]
    internal static class FortRiseBugfixesSettingsPatch
    {
        public static MethodBase TargetMethod() => AccessTools.Method(typeof(Mod), "SaveSettings");

        public static bool Prefix(Mod __instance)
        {
            if (!FortRiseBugfixesGuard.IsForced || __instance.Meta?.Name != BugfixesApiData.Name)
            {
                return true;
            }

            return false;
        }
    }
}
