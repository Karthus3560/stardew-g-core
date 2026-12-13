using System.Collections.Generic;
using HarmonyLib;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Info page: hover details for crops and machines, a daily luck/weather badge, birthday reminders and bundle hints.</summary>
    internal sealed partial class InfoModule : FeatureModule
    {
        private const string KeyCrops = "info.crops";
        private const string KeyMachines = "info.machines";
        private const string KeyBadge = "info.badge";
        private const string KeyBirthdays = "info.birthdays";
        private const string KeyBirthdaysTomorrow = "info.birthdaystomorrow";
        private const string KeyBundles = "info.bundles";

        public override string Id => "info";
        public override string Name => "Info & View";
        public override string Icon => IconOr("info", "eye");
        public override bool TopTab => true;

        private static string IconOr(string wanted, string fallback) => Mod.Icons.ContainsKey(wanted) ? wanted : fallback;

        /************ hooks ************/

        public override void Patch(Harmony harmony)
        {
            // no Harmony patches: the menu overlay needs its own draw event, which the module base doesn't forward
            Mod.Helper.Events.Display.RenderedActiveMenu += (_, e) =>
            {
                if (Context.IsWorldReady && On(KeyBundles))
                    this.SafeDraw("bundle hints", () => this.DrawBundleHint(e.SpriteBatch));
            };
        }

        public override void Update(uint ticks)
        {
            if (On(KeyCrops) || On(KeyMachines))
                this.UpdateHover(ticks);
            if (On(KeyBadge) && ticks % 60 == 0)
                this.RefreshBadge();
        }

        public override void DayStarted()
        {
            this.badgeDirty = true;
            this.bundleCacheMenu = null;
            if (On(KeyBirthdays))
                AnnounceBirthdays(On(KeyBirthdaysTomorrow));
        }

        public override void RenderedHud(SpriteBatch b)
        {
            if (Game1.eventUp || !Game1.displayHUD)
                return;
            if (On(KeyBadge))
                this.DrawBadge(b);
            if (On(KeyCrops) || On(KeyMachines))
                this.DrawHover(b);
        }

        /************ rows ************/

        public override IEnumerable<MenuOption> Build()
        {
            yield return new HeaderOption("Look closer");
            yield return Toggle(KeyCrops, "Crop info on hover",
                "Point at a planted crop to see what it is, how many days are left, whether it's watered today and how often it regrows.",
                "crop hover tooltip days ready watered regrow", icon: "sprout");
            yield return Toggle(KeyMachines, "Machine info on hover",
                "Point at a working machine to see what it's making and how long is left.",
                "machine keg jar furnace hover tooltip time ready", icon: "keg");
            yield return Toggle(KeyBundles, "Bundle hints on items",
                "Point at an item in your inventory or a chest: if an unfinished Community Center bundle still needs it, a small note names the bundle.",
                "bundle community center needed hover inventory chest", icon: IconOr("bundle", "basket"));

            yield return new HeaderOption("Daily notes");
            yield return Toggle(KeyBadge, "Luck and weather badge",
                "A small badge under the clock with today's luck and tomorrow's weather.",
                "luck weather tomorrow forecast hud badge", icon: "clover");
            yield return Toggle(KeyBirthdays, "Birthday reminder",
                "Each morning, a message names today's birthdays and the loved gifts you're carrying for them.",
                "birthday reminder gift loved morning", icon: "calendar");
            yield return Toggle(KeyBirthdaysTomorrow, "Also tomorrow's birthdays",
                "The morning reminder also mentions birthdays coming up tomorrow.",
                "birthday tomorrow reminder", icon: "gift", available: () => On(KeyBirthdays));
        }

        /************ helpers ************/

        private readonly HashSet<string> failed = new();

        /// <summary>Run a drawing step; on error, log once and switch only that step off.</summary>
        private void SafeDraw(string name, System.Action body)
        {
            if (this.failed.Contains(name))
                return;
            try
            {
                body();
            }
            catch (System.Exception ex)
            {
                this.failed.Add(name);
                Monitor.Log($"Info: {name} hit an error and was switched off until restart.\n{ex}", LogLevel.Error);
            }
        }
    }
}
