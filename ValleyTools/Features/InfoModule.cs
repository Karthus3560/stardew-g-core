using System.Collections.Generic;
using HarmonyLib;
using Microsoft.Xna.Framework;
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
        private const string KeyTv = "info.queenofsauce";
        private const string KeyTrees = "info.trees";
        private const string KeyPrices = "info.prices";
        private const string KeyCart = "info.travelingcart";
        private const string KeyHover = "info.hover";

        /// <summary>The Hover notes master switch: off hides every hover note (Look closer tooltips and item notes); each row keeps its own setting.</summary>
        private static bool HoverOn => Val(KeyHover, 1) != 0;

        /// <summary>A Look closer or Item notes row: greyed out while Hover notes is off.</summary>
        private static MenuOption UnderHover(MenuOption row)
        {
            if (row is not HeaderOption && row.Id != FoodTipKey) // that one is another mod's tooltip
            {
                row.ParentOn = () => HoverOn;
                row.ParentOffReason = "Hover notes is off";
            }
            return row;
        }

        public override string Id => "info";
        public override string Name => "Info";
        public override string Icon => IconOr("info", "eye");
        public override bool TopTab => true;

        private static string IconOr(string wanted, string fallback) => Mod.Icons.ContainsKey(wanted) ? wanted : fallback;

        /************ hooks ************/

        public override void Patch(Harmony harmony)
        {
            this.TryPatch("info.artisan.silentPreview", () => harmony.Patch(
                AccessTools.Method(typeof(Game1), nameof(Game1.showRedMessage), new[] { typeof(string), typeof(bool) }),
                prefix: new HarmonyMethod(typeof(InfoModule), nameof(AllowMachineWarning)) { priority = Priority.First }));
            this.TryPatch(KeyXpAll, () => harmony.Patch(
                AccessTools.Method(typeof(HUDMessage), nameof(HUDMessage.draw)),
                prefix: new HarmonyMethod(typeof(InfoModule), nameof(MessageDraw_Prefix))));
            this.HookIconRow();
            this.HookXp();
            this.HookAnimalMarks();
            this.HookLookup();
            Mod.Helper.Events.Display.RenderedActiveMenu += (_, e) =>
            {
                if (Context.IsWorldReady && AnyMarkOn)
                {
                    var menu = Game1.activeClickableMenu;
                    var (item, shop) = MenuHoveredItem(menu);
                    this.SafeDraw("item notes", () => this.DrawItemCard(e.SpriteBatch, item, shop, menu));
                }
                if (Context.IsWorldReady && (HeartFillOn || GiftMarkOn))
                    this.SafeDraw("social tab", () => this.DrawSocialExtras(e.SpriteBatch));
            };
            Mod.Helper.Events.Display.RenderedHud += (_, e) =>
            {
                if (Context.IsWorldReady && AnyMarkOn && Game1.activeClickableMenu == null)
                    this.SafeDraw("item notes", () => this.DrawItemCard(e.SpriteBatch, ToolbarHoveredItem(), false, null));
            };
        }

        public override void Update(uint ticks)
        {
            if (HoverRowsOn)
                this.UpdateHover(ticks);
            if (On(KeyBadge) && ticks % 60 == 0)
                this.RefreshBadge();
            this.UpdateXp(ticks);
        }

        public override void DayStarted()
        {
            this.badgeDirty = true;
            this.bundleCacheMenu = null;
            if (On(KeyBirthdays))
                AnnounceBirthdays(On(KeyBirthdaysTomorrow));
            this.SafeDraw("reminders", () => AnnounceShows(On(KeyTv), On(KeyCart)));
        }

        public override void RenderedHud(SpriteBatch b)
        {
            if (Game1.eventUp || !Game1.displayHUD)
                return;
            this.badgeBounds.Value = Rectangle.Empty;
            if (On(KeyBadge))
                this.DrawBadge(b);
            if (RowOn)
                this.SafeDraw("icon row", () => this.DrawIconRow(b));
            if (XpAnyOn)
            {
                this.SafeDraw("XP bar", () => this.DrawXpBar(b));
                this.SafeDraw("level-up popup", () => this.DrawLevelPopup(b));
            }
            if (HoverRowsOn)
                this.DrawHover(b);
        }

        /************ rows ************/

        public override IEnumerable<MenuOption> Build()
        {
            yield return new HeaderOption("Look closer");
            yield return new ToggleOption(KeyHover, "Hover notes", () => HoverOn, v => Set(KeyHover, v))
            {
                Description = "One switch for every hover note: the crop, machine, tree, bush and trash can tooltips and their sell prices, and the item notes card (sell price, seed harvest price, museum, never shipped, bundle hints, machine products). Off hides them all; each one below keeps its own setting for when you turn this back on.",
                Keywords = "hover notes tooltip master all info item notes off hide",
                Icon = IconOr("hovernotes", "info"),
            };
            yield return this.LookupRow();
            yield return LookupSpoilersRow();
            yield return UnderHover(Toggle(KeyCrops, "Crop info on hover",
                "Point at a planted crop to see what it is, how many days are left, whether it's watered today and how often it regrows.",
                "crop hover tooltip days ready watered regrow", icon: "sprout"));
            yield return UnderHover(Toggle(KeyMachines, "Machine info on hover",
                "Point at a working machine to see what it's making and how long is left.",
                "machine keg jar furnace hover tooltip time ready", icon: IconOr("machineinfo", "keg")));
            yield return UnderHover(new ToggleOption(KeyTrees, "Tree and bush info on hover", () => Val(KeyTrees, 1) != 0, v => Set(KeyTrees, v))
            {
                Description = "Point at a tree, fruit tree, tea bush or modded bush (Cornucopia and the like), in the ground or in a garden pot. You see its growth stage, days until mature, fruit quality and whether it's ready. Wild berry bushes are left out.",
                Keywords = "tree fruit tree tea bush hover tooltip growth stage mature quality cornucopia",
                Icon = "treeinfo",
            });
            yield return UnderHover(new ChoiceOption(KeyTrash, "Trash can info on hover", TrashModes, () => System.Math.Clamp(Val(KeyTrash), 0, TrashModes.Length - 1), v => Set(KeyTrash, v))
            {
                Description = "Point at a trash can in town. Contents: what's inside today, or that it's empty. Odds: the chance of a find with today's luck, and the can's own special finds. Looking doesn't search the can or change what's in it.",
                Keywords = "trash can garbage bin hover tooltip contents luck odds chance linus spoiler",
                Icon = "trashcan",
            });
            yield return UnderHover(new ToggleOption(KeyPrices, "Value in world tooltips", () => Val(KeyPrices, 1) != 0, v => Set(KeyPrices, v))
            {
                Description = "The crop, tree, bush and machine tooltips add what the harvest or product sells for, with your professions counted. It's a line inside G-Core's own tooltip, so it never stacks with another mod's price box.",
                Keywords = "price sell value gold money hover tooltip harvest",
                Icon = "sellprice",
            });
            foreach (var row in this.ItemCardRows())
                yield return UnderHover(row);
            foreach (var row in this.SocialRows())
                yield return row;

            yield return new HeaderOption("Daily notes");
            yield return Toggle(KeyBadge, "Luck and weather badge",
                "A small badge under the clock with today's luck and tomorrow's weather.",
                "luck weather tomorrow forecast hud badge", icon: "clover");
            yield return new ChoiceOption("info.birthdaymsg", "Birthday message", new[] { "Off", "Today", "Today and tomorrow" },
                () => !On(KeyBirthdays) ? 0 : On(KeyBirthdaysTomorrow) ? 2 : 1,
                v => { Set(KeyBirthdays, v > 0 ? 1 : 0); Set(KeyBirthdaysTomorrow, v > 1 ? 1 : 0); })
            {
                Description = "Each morning, a message names today's birthdays (and tomorrow's, if you like) and the loved gifts you're carrying. The birthday faces in the icon row show the same people all day, until you've given them a gift.",
                Keywords = "birthday reminder gift loved morning tomorrow message",
                Icon = "birthdaymsg",
            };
            yield return Toggle(KeyTv, "Queen of Sauce reminder",
                "On Sundays (new recipe) and Wednesdays (rerun), a morning message reminds you to watch The Queen of Sauce on TV.",
                "queen of sauce tv cooking recipe sunday wednesday reminder", icon: "tvreminder");
            yield return Toggle(KeyCart, "Traveling Cart reminder",
                "On days the Traveling Cart is in Cindersap Forest (Fridays, Sundays and the Night Market), a morning message tells you.",
                "traveling cart merchant forest friday sunday night market reminder", icon: "cartreminder");
            foreach (var row in this.IconRowRows())
                yield return row;
            foreach (var row in this.XpRows())
                yield return row;
            foreach (var row in this.AnimalMarkRows())
                yield return row;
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
