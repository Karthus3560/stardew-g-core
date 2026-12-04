using System;
using System.Collections.Generic;
using StardewValley;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Zoom out past the game's 75% limit. The game accepts any zoom internally; only its options slider stops at 75%.</summary>
    internal static class SpecialsZoom
    {
        private const string Key = "specials.zoom";
        private const int Steps = 13; // 70% .. 10%

        /// <summary>The player's own zoom from before we changed it.</summary>
        private static float? original;

        private static CheatSettings S => ModEntry.Instance.Config.Cheats;

        private static float Target(int step) => 0.75f - 0.05f * step;

        public static void Update()
        {
            var options = Game1.options;
            if (options == null)
                return;
            int step = Math.Clamp(S.Get(Key), 0, Steps);
            if (step == 0)
            {
                if (original.HasValue)
                {
                    options.desiredBaseZoomLevel = original.Value;
                    original = null;
                }
                return;
            }

            // a zoom below the game's minimum can only be ours (e.g. saved in the options file last session): fall back to 100% when restoring
            original ??= options.desiredBaseZoomLevel >= StardewValley.Options.minZoom ? options.desiredBaseZoomLevel : 1f;
            float target = Target(step);
            if (Math.Abs(options.desiredBaseZoomLevel - target) > 0.001f)
                options.desiredBaseZoomLevel = target;
        }

        public static IEnumerable<MenuOption> Build()
        {
            yield return new SliderOption(Key, "Zoom out", 0, Steps, () => Math.Clamp(S.Get(Key), 0, Steps), v => S.Set(Key, v),
                v => v == 0 ? "Game setting" : $"{Math.Round(Target(v) * 100)}%")
            {
                Description = "See much more of the map than the game's 75% limit allows. Very far zoom can slow older PCs. Set it back to \"Game setting\" to return to your normal zoom.",
                Keywords = "zoom out camera view far wide",
                Icon = "zoomout",
            };
        }
    }
}
