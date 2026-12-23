using HarmonyLib;
using TF.InputDisplayer.Domain;
using TF.InputDisplayer.Domain.Models;
using TowerFall;

namespace TF.InputDisplayer.Patchs
{
    [HarmonyPatch(typeof(ReplayViewer))]
    internal static class ReplayViewerPatch
    {
        private static readonly AccessTools.FieldRef<ReplayViewer, ReplayData> Data = AccessTools.FieldRefAccess<ReplayViewer, ReplayData>("data");

        private static readonly AccessTools.FieldRef<ReplayViewer, int> FrameMarker = AccessTools.FieldRefAccess<ReplayViewer, int>("frameMarker");

        private static readonly AccessTools.FieldRef<ReplayViewer, InputRenderer[]> InputRenderers = AccessTools.FieldRefAccess<ReplayViewer, InputRenderer[]>("inputRenderers");

        private static readonly InputHistory _history = new();

        private static bool _ready;

        private static ReplayData _replayData;

        private static int[] _ticks;

        internal static bool Active => DisplayOptions.Enabled && DisplayOptions.ShowInInstantReplay;

        internal static void Render(ReplayViewer viewer, bool outside)
        {
            if (!Active)
            {
                return;
            }

            Sync(viewer);

            if (!_ready)
            {
                return;
            }

            var hasTicks = _ticks != null && TickHistory.Current != null;
            var history = hasTicks ? TickHistory.Current : _history;
            var frame = hasTicks ? _ticks[FrameMarker(viewer)] : FrameMarker(viewer);

            if (outside)
            {
                InputDisplay.RenderOutside(history, frame);
            }
            else
            {
                InputDisplay.RenderInside(history, frame, -(ScreenBounds.WideOffset?.Invoke() ?? 0f));
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch("PostScreenRender")]
        public static void ReplayViewer_PostScreenRender(ReplayViewer __instance)
        {
            Render(__instance, outside: false);
        }

        [HarmonyPostfix]
        [HarmonyPatch(MethodType.Constructor)]
        public static void ReplayViewer_ctor(ReplayViewer __instance)
        {
            if (Active)
            {
                InputRenderers(__instance) = null;
            }
        }

        private static void Sync(ReplayViewer viewer)
        {
            var data = Data(viewer);

            if (data == _replayData)
            {
                return;
            }

            _replayData = data;
            _ready = false;
            _ticks = null;

            var frames = data?.Frames;

            if (frames == null)
            {
                return;
            }

            _ticks = TickHistory.GetTicksFrom(frames);

            _history.Begin(InputHistory.MaxSeats);

            for (int frame = 0; frame < frames.Length; frame++)
            {
                var input = frames[frame]?.Input;

                if (input == null)
                {
                    continue;
                }

                for (int seat = 0; seat < InputHistory.MaxSeats; seat++)
                {
                    var state = seat < input.Length ? input[seat] : default;
                    var packed = InputPacker.Pack(state.MoveX, state.MoveY, state.JumpCheck, state.ShootCheck, state.AltShootCheck, state.DodgeCheck, state.JumpPressed, state.ShootPressed, state.AltShootPressed, state.DodgePressed);
                    _history.Push(frame, seat, packed);
                }
            }

            _ready = _history.HasFrames;
        }
    }
}
