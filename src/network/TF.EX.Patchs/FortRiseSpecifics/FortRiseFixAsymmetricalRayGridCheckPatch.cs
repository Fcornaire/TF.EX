using HarmonyLib;
using Microsoft.Xna.Framework;

namespace TF.EX.Patchs.FortRiseSpecifics
{
    [HarmonyPatch(typeof(Monocle.Grid))]
    internal class FortRiseFixAsymmetricalRayGridCheckPatch
    {
        internal static bool ShouldDisable;

        [HarmonyReversePatch]
        [HarmonyPatch(nameof(Monocle.Grid.Collide), [typeof(Vector2), typeof(Vector2)])]
        public static bool Collide_Original(Monocle.Grid instance, Vector2 from, Vector2 to)
        {
            throw new NotImplementedException("This method should be patched by Harmony instead");
        }

        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        [HarmonyPatch(nameof(Monocle.Grid.Collide), [typeof(Vector2), typeof(Vector2)])]
        public static void Collide_Postfix(Monocle.Grid __instance, Vector2 from, Vector2 to, ref bool __result)
        {
            if (ShouldDisable)
            {
                __result = Collide_Original(__instance, from, to);
            }
        }
    }
}
