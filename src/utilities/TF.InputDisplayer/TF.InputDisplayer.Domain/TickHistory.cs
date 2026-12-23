using System.Runtime.CompilerServices;
using TowerFall;

namespace TF.InputDisplayer.Domain
{
    public static class TickHistory
    {
        private static readonly ConditionalWeakTable<ReplayFrame, StrongBox<int>> _ticks = [];

        public static InputHistory Current { get; private set; }

        public static void Begin(InputHistory history) => Current = history;

        public static void End() => Current = null;

        public static void Mark(ReplayFrame picture, int tick)
        {
            if (Current == null)
            {
                _ticks.Remove(picture);
                return;
            }

            _ticks.AddOrUpdate(picture, new StrongBox<int>(tick));
        }

        public static int[] GetTicksFrom(ReplayFrame[] pictures)
        {
            if (Current == null || pictures.Length == 0)
            {
                return null;
            }

            var ticks = new int[pictures.Length];

            for (int i = 0; i < pictures.Length; i++)
            {
                if (pictures[i] == null || !_ticks.TryGetValue(pictures[i], out var tick) || !Current.DoesCovers(tick.Value))
                {
                    return null;
                }

                ticks[i] = tick.Value;
            }

            return ticks;
        }
    }
}
