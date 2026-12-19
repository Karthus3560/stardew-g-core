using System;
using System.Collections.Generic;
using HarmonyLib;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;

namespace ValleyTools.Framework
{
    /// <summary>
    /// One menu page plus the game hooks behind it. Each module lives in its own file and keeps its
    /// settings in <see cref="CheatSettings.Values"/> under keys starting with its page id (e.g. "farm.instantgrow").
    /// ModEntry calls every hook inside a guard, so an exception only switches that module's hook off.
    /// </summary>
    internal abstract class FeatureModule
    {
        private readonly HashSet<string> activePatches = new();

        /// <summary>Page id (also the settings-key prefix).</summary>
        public abstract string Id { get; }
        /// <summary>Tab name.</summary>
        public abstract string Name { get; }
        /// <summary>Tab icon (assets/{name}.png).</summary>
        public abstract string Icon { get; }
        /// <summary>True puts the tab on the top row with the general pages instead of down the left side.</summary>
        public virtual bool TopTab => false;
        /// <summary>False: the module keeps running but has no page of its own (its rows are shown on other pages, see <see cref="MenuLayout"/>).</summary>
        public virtual bool HasPage => true;

        /// <summary>A picture panel shown beside the page's rows (made new each time the menu opens), or null.</summary>
        public virtual IPreviewPanel? CreatePreview() => null;

        protected static ModEntry Mod => ModEntry.Instance;
        protected static IMonitor Monitor => ModEntry.Instance.Monitor;
        protected static CheatSettings S => ModEntry.Instance.Config.Cheats;

        /************ settings ************/

        protected static bool On(string key) => S.Get(key) != 0;
        protected static int Val(string key, int fallback = 0) => S.Get(key, fallback);
        protected static void Set(string key, int value) => S.Set(key, value);
        protected static void Set(string key, bool value) => S.Set(key, value ? 1 : 0);

        /// <summary>A toggle row bound to a settings key.</summary>
        protected static ToggleOption Toggle(string key, string label, string description, string keywords = "", bool hostOnly = false, string? icon = null, Func<bool>? available = null)
            => new(key, label, () => On(key), v => Set(key, v))
            {
                Description = description,
                Keywords = keywords,
                HostOnly = hostOnly,
                Icon = icon,
                Available = available,
            };

        /// <summary>A slider row bound to a settings key.</summary>
        protected static SliderOption Slider(string key, string label, int min, int max, int fallback, Func<int, string> format, string description, string keywords = "", bool hostOnly = false, string? icon = null, Func<bool>? available = null)
            => new(key, label, min, max, () => Val(key, fallback), v => Set(key, v), format)
            {
                Description = description,
                Keywords = keywords,
                HostOnly = hostOnly,
                Icon = icon,
                Available = available,
            };

        /************ patches ************/

        /// <summary>Apply one Harmony patch; if it throws, the feature is logged and marked unavailable.</summary>
        protected void TryPatch(string key, Action patch)
        {
            try
            {
                patch();
                this.activePatches.Add(key);
            }
            catch (Exception ex)
            {
                Monitor.Log($"Feature '{key}' disabled: its game patch failed.\n{ex}", LogLevel.Warn);
            }
        }

        protected bool IsPatched(string key) => this.activePatches.Contains(key);

        /// <summary>Run code inside a patch; on error the patch switches itself off instead of breaking the game.</summary>
        protected static void Guard(FeatureModule module, string key, Action body)
        {
            if (!module.activePatches.Contains(key))
                return;
            try
            {
                body();
            }
            catch (Exception ex)
            {
                module.activePatches.Remove(key);
                Monitor.Log($"Feature '{key}' hit an error and was switched off until restart.\n{ex}", LogLevel.Error);
            }
        }

        /************ hooks (all optional) ************/

        /// <summary>Called once at launch. Use <see cref="TryPatch"/> for each patch.</summary>
        public virtual void Patch(Harmony harmony) { }

        /// <summary>Every tick while a save is loaded.</summary>
        public virtual void Update(uint ticks) { }

        public virtual void DayStarted() { }

        /// <summary>While a save is loaded and the player is free (no menu).</summary>
        public virtual void ButtonPressed(ButtonPressedEventArgs e) { }

        public virtual void RenderedWorld(SpriteBatch b) { }

        /// <summary>While the game draws people, trees and buildings, sorted by depth: use layerDepth = feet Y / 10000 to stand among them.</summary>
        public virtual void RenderedSorted(SpriteBatch b) { }

        public virtual void RenderedHud(SpriteBatch b) { }

        /// <summary>The page's rows. Called whenever the menu opens or rebuilds.</summary>
        public abstract IEnumerable<MenuOption> Build();
    }
}
