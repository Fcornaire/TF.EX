using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Monocle;
using TF.EX.Domain.Interop;
using TF.EX.Domain.Models;
using TowerFall;

namespace TF.EX.Domain
{
    public static class SpectatorInputDisplay
    {
        private const float GuideY = 226f;
        private const float GuideRight = 313f;
        private const float IconGap = 3f;
        private const float EntryGap = 5f;

        private static readonly Dictionary<string, Subtexture> _icons = new Dictionary<string, Subtexture>();

        private static int _seats;
        private static bool _started;
        private static bool _guideHidden;

        public static bool CanShowNames { get; private set; }

        private static bool _isToggleHeld;
        private static bool _isCatchupHeld;
        private static bool _isBrighterHeld;
        private static bool _isDimmerHeld;
        private static bool _isGuideHeld;
        private static bool _isNamesHeld;

        public static void Feed(IList<Input> inputs, int frame)
        {
            var api = InputDisplayerApi.Current;

            if (api == null || inputs == null || inputs.Count == 0)
            {
                return;
            }

            if (inputs.Count != _seats)
            {
                _seats = inputs.Count;
                _started = true;

                api.BeginSession(_seats);
            }

            for (int seat = 0; seat < _seats; seat++)
            {
                var input = inputs[seat];

                api.PushSeat(frame, seat, input.move_x, input.move_y,
                             input.jump_check != 0, input.shoot_check != 0,
                             input.alt_shoot_check != 0, input.dodge_check != 0,
                             input.jump_pressed != 0, input.shoot_pressed != 0,
                             input.alt_shoot_pressed != 0, input.dodge_pressed != 0);
            }
        }

        public static void Render(int frame)
        {
            var api = InputDisplayerApi.Current;

            if (api == null)
            {
                return;
            }

            Controls(api);

            if (api.IsEnabled)
            {
                api.RenderAt(frame);
            }
        }

        public static void Stop()
        {
            _icons.Clear();

            if (!_started)
            {
                return;
            }

            _started = false;
            _seats = 0;

            InputDisplayerApi.Current?.EndSession();
        }

        public static void RenderGuide(float uiOffset)
        {
            var api = InputDisplayerApi.Current;

            if (api == null)
            {
                return;
            }

            var right = GuideRight + uiOffset * 2f;

            if (_guideHidden)
            {
                DrawEntry("G", "GUIDE", ref right);
                return;
            }

            DrawEntry("G", "HIDE", ref right);
            DrawEntry(["OemMinus", "OemPlus"], "OPACITY", ref right);
            DrawEntry("I", api.IsEnabled ? "INPUTS ON" : "INPUTS OFF", ref right);
            DrawEntry("N", CanShowNames ? "NAMES ON" : "NAMES OFF", ref right);

            var netplayManager = ServiceCollections.ResolveNetplayManager();
            DrawEntry("C", netplayManager.IsSpectatorCatchupEnabled() ? "GO DELAYED" : "GO LIVE", ref right);
        }

        private static void DrawEntry(string key, string label, ref float right)
        {
            DrawEntry([key], label, ref right);
        }

        private static void DrawEntry(string[] keys, string label, ref float right)
        {
            var labelWidth = TFGame.Font.MeasureString(label).X;

            Draw.OutlineTextCentered(TFGame.Font, label, new Vector2(right - labelWidth / 2f, GuideY), Color.White, Color.Black);

            right -= labelWidth;

            for (int i = keys.Length - 1; i >= 0; i--)
            {
                var icon = Icon(keys[i]);

                if (icon == null)
                {
                    continue;
                }

                right -= IconGap;
                Draw.TextureCentered(icon, new Vector2(right - icon.Width / 2f, GuideY), Color.White);
                right -= icon.Width;
            }

            right -= EntryGap;
        }

        private static Subtexture Icon(string key)
        {
            if (_icons.TryGetValue(key, out var cached))
            {
                return cached;
            }

            Subtexture icon = null;

            try
            {
                icon = TFGame.MenuAtlas[$"controls/keyboard/{key}"];
            }
            catch
            {
            }

            _icons[key] = icon;

            return icon;
        }

        private static void Controls(IInputDisplayerApi api)
        {
            if (Tapped(ref _isToggleHeld, Keys.I))
            {
                api.SetEnabled(!api.IsEnabled);
            }

            if (Tapped(ref _isBrighterHeld, Keys.OemPlus, Keys.Add))
            {
                api.StepOpacity(1f);
            }

            if (Tapped(ref _isDimmerHeld, Keys.OemMinus, Keys.Subtract))
            {
                api.StepOpacity(-1f);
            }

            if (Tapped(ref _isGuideHeld, Keys.G))
            {
                _guideHidden = !_guideHidden;
            }

            if (Tapped(ref _isNamesHeld, Keys.N))
            {
                CanShowNames = !CanShowNames;
            }

            if (Tapped(ref _isCatchupHeld, Keys.C))
            {
                var netplayManager = ServiceCollections.ResolveNetplayManager();
                netplayManager.SetSpectatorCatchup(!netplayManager.IsSpectatorCatchupEnabled());
            }
        }

        private static bool Tapped(ref bool held, params Keys[] keys)
        {
            var down = false;

            foreach (var key in keys)
            {
                down |= MInput.Keyboard.Check(key);
            }

            var tapped = down && !held;
            held = down;

            return tapped;
        }

    }
}
