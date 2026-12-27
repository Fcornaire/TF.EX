using HarmonyLib;
using TF.Replay.Domain;
using TowerFall;

namespace TF.Replay.Patchs.Scene
{
    [HarmonyPatch(typeof(Level))]
    internal static class LevelHitboxes
    {
        [HarmonyPostfix]
        [HarmonyPatch("Render")]
        public static void Level_Render(Level __instance)
        {
            if (!PlaybackControls.ShouldShowHitboxes || PlaybackControls.HideOverlay)
            {
                return;
            }

            if (Level.DebugMode || __instance.ReplayViewer.Visible)
            {
                return;
            }

            if (ServiceCollections.ResolveReplayService()?.IsPlayback != true)
            {
                return;
            }

            Level.DebugMode = true;

            try
            {
                __instance.DebugModeRender();
            }
            finally
            {
                Level.DebugMode = false;
            }
        }
    }
}
