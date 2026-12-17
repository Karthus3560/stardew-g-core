using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;

namespace ValleyTools.Framework
{
    /// <summary>
    /// The Stardew G-Core API for add-on mods. Get it with
    /// <c>helper.ModRegistry.GetApi&lt;IStardewGCoreApi&gt;("K4rthus.StardewGCore")</c> in GameLaunched,
    /// copying this interface (or the parts you use) into your mod.
    /// Title rows show on a page of your own, opened from G-Core's title-screen Settings.
    /// Game rows show on the "Add-ons" tab of the F7 menu while a save is loaded.
    /// </summary>
    public interface IStardewGCoreApi
    {
        /// <summary>Register your mod as an add-on. Call this first. <paramref name="onSave"/> runs when the player closes your title page.</summary>
        void RegisterAddon(IManifest mod, string name, string description, Func<Texture2D?>? icon, Action? onSave);

        void AddTitleToggle(IManifest mod, string label, string hint, Func<bool> get, Action<bool> set, Func<Texture2D?>? icon);
        void AddTitleChoice(IManifest mod, string label, string hint, string[] choices, Func<int> get, Action<int> set, Func<Texture2D?>? icon);
        void AddTitleButton(IManifest mod, string label, string hint, string buttonText, Action onClick, Func<Texture2D?>? icon);

        void AddGameSection(IManifest mod, string title);
        /// <summary>A line of text that is re-read every time it's drawn (live status).</summary>
        void AddGameText(IManifest mod, Func<string> text);
        void AddGameToggle(IManifest mod, string label, string hint, Func<bool> get, Action<bool> set, Func<Texture2D?>? icon);
        /// <summary>A row of buttons; <paramref name="onClick"/> gets the index of the button pressed.</summary>
        void AddGameButtons(IManifest mod, string label, string hint, string[] buttons, Action<int> onClick, Func<Texture2D?>? icon);
        /// <summary>A block you draw yourself (a grid, a picture), <paramref name="height"/> pixels tall and as wide as the page.
        /// <paramref name="draw"/> gets the block's area and the mouse position; <paramref name="click"/> gets the click position;
        /// <paramref name="hover"/> returns the tooltip for a position, or null.</summary>
        /// <summary>Give this add-on its own tab in the F7 menu, named <paramref name="name"/>, instead of a section on the Add-ons tab.
        /// <paramref name="icon"/> is an item ("item:(P)0", any qualified item id) or empty for the add-on's icon.</summary>
        void AddGamePage(IManifest mod, string name, string icon);
        /// <summary>A list of blocks you draw yourself whose length can change: <paramref name="count"/> is asked each time the
        /// page is built, and each callback gets the block's index. Call <see cref="RefreshGameMenu"/> after the count changes.</summary>
        void AddGameCustomList(IManifest mod, Func<int> count, int height, Action<int, SpriteBatch, Microsoft.Xna.Framework.Rectangle, Microsoft.Xna.Framework.Point> draw, Action<int, int, int>? click, Func<int, int, int, string?>? hover);
        /// <summary>Rebuild the open F7 menu (keeps the scroll position). Does nothing when it isn't open.</summary>
        void RefreshGameMenu();
        void AddGameCustom(IManifest mod, int height, Action<SpriteBatch, Microsoft.Xna.Framework.Rectangle, Microsoft.Xna.Framework.Point> draw, Action<int, int>? click, Func<int, int, string?>? hover);

        /// <summary>Add a monster to G-Core's monster spawner list (Monsters tab), under its own group header. <paramref name="create"/> builds it at a pixel position; <paramref name="icon"/> is drawn whole as the row picture.</summary>
        void AddMonster(IManifest mod, string name, string group, Func<Microsoft.Xna.Framework.Vector2, StardewValley.Monsters.Monster> create, Func<Texture2D?>? icon);

        /// <summary>Offer one of your mod's characters on the Hire Help list, even when it isn't in the world right now.
        /// <paramref name="npcName"/> is its internal name (it needs a Data/Characters entry for its name and portrait).
        /// <paramref name="jobs"/> is one or two of Fighter, Miner, Farmhand, Fisher, Forager, Medic, Lumberjack (comma-separated);
        /// <paramref name="weapon"/> an internal weapon name from Data/Weapons. <paramref name="unavailable"/> returns why it can't be hired
        /// right now, or null. <paramref name="summon"/> puts it in the given location at a tile and returns it (or null) when it's hired
        /// and isn't already in the world; <paramref name="sendOff"/> takes it away again when the job ends (instead of walking home).
        /// <paramref name="swing"/>, if set, is called when it swings a tool or weapon (with the item's qualified id): return true if
        /// your character animates the swing itself, so G-Core doesn't draw the item in its hand.</summary>
        void AddHireable(IManifest mod, string npcName, string about, string jobs, string weapon, Func<string?>? unavailable,
            Func<StardewValley.GameLocation, Microsoft.Xna.Framework.Vector2, StardewValley.NPC?> summon, Action<StardewValley.NPC> sendOff, Func<StardewValley.NPC, string, bool>? swing);
    }

    internal enum AddonRowKind { Toggle, Choice, Button, Buttons, Section, Text, Custom, CustomList }

    internal sealed class AddonRow
    {
        public AddonRowKind Kind { get; init; }
        public string Label { get; init; } = "";
        public string Hint { get; init; } = "";
        public string[] Choices { get; init; } = Array.Empty<string>();
        public Func<bool>? GetBool { get; init; }
        public Action<bool>? SetBool { get; init; }
        public Func<int>? GetInt { get; init; }
        public Action<int>? SetInt { get; init; }
        public Action? Click { get; init; }
        public Func<string>? Text { get; init; }
        public Func<Texture2D?>? Icon { get; init; }
        public int Height { get; init; }
        public Action<SpriteBatch, Microsoft.Xna.Framework.Rectangle, Microsoft.Xna.Framework.Point>? Draw { get; init; }
        public Action<int, int>? ClickAt { get; init; }
        public Func<int, int, string?>? HoverAt { get; init; }
        public Func<int>? Count { get; init; }
        public Action<int, SpriteBatch, Microsoft.Xna.Framework.Rectangle, Microsoft.Xna.Framework.Point>? DrawItem { get; init; }
        public Action<int, int, int>? ClickItem { get; init; }
        public Func<int, int, int, string?>? HoverItem { get; init; }
    }

    internal sealed class Addon
    {
        public Addon(IManifest mod) => this.Mod = mod;
        public IManifest Mod { get; }
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public Func<Texture2D?>? Icon { get; set; }
        public Action? OnSave { get; set; }
        public List<AddonRow> TitleRows { get; } = new();
        public List<AddonRow> GameRows { get; } = new();
        /// <summary>Set when the add-on wants its own tab: the tab's name and icon.</summary>
        public string? PageName { get; set; }
        public string PageIcon { get; set; } = "";
        /// <summary>For a sub-page: the page that closing it goes back to.</summary>
        public Addon? Back { get; set; }
    }

    /// <summary>Every add-on that registered with G-Core.</summary>
    internal static class Addons
    {
        private static readonly Dictionary<string, Addon> All = new(StringComparer.OrdinalIgnoreCase);

        public static IEnumerable<Addon> List => All.Values.OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase);
        public static bool AnyGameRows => All.Values.Any(a => a.GameRows.Count > 0 && a.PageName == null);

        public static Addon Get(IManifest mod, bool create = false)
        {
            if (!All.TryGetValue(mod.UniqueID, out var addon))
            {
                if (!create)
                    throw new InvalidOperationException($"{mod.Name} must call RegisterAddon before adding rows.");
                All[mod.UniqueID] = addon = new Addon(mod) { Name = mod.Name, Description = mod.Description };
            }
            return addon;
        }

        public static void SafeRun(Addon addon, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                ModEntry.Instance.Monitor.Log($"Add-on {addon.Name} failed: {ex}", LogLevel.Error);
            }
        }

        /// <summary>The icon for a row, cached in G-Core's icon table so the F7 menu can draw it by name.</summary>
        public static string? IconKey(Addon addon, Func<Texture2D?>? icon, int index)
        {
            var tex = SafeIcon(icon ?? addon.Icon);
            if (tex == null)
                return null;
            string key = $"addon:{addon.Mod.UniqueID}:{index}";
            ModEntry.Instance.Icons[key] = tex;
            return key;
        }

        public static Texture2D? SafeIcon(Func<Texture2D?>? icon)
        {
            try
            {
                return icon?.Invoke();
            }
            catch
            {
                return null;
            }
        }
    }

    public sealed class StardewGCoreApi : IStardewGCoreApi
    {
        public void RegisterAddon(IManifest mod, string name, string description, Func<Texture2D?>? icon, Action? onSave)
        {
            var addon = Addons.Get(mod, create: true);
            addon.Name = string.IsNullOrWhiteSpace(name) ? mod.Name : name;
            addon.Description = description ?? "";
            addon.Icon = icon;
            addon.OnSave = onSave;
            ModEntry.Instance.Monitor.Log($"Add-on registered: {addon.Name} ({mod.UniqueID}).", LogLevel.Trace);
        }

        public void AddTitleToggle(IManifest mod, string label, string hint, Func<bool> get, Action<bool> set, Func<Texture2D?>? icon)
            => Addons.Get(mod).TitleRows.Add(new AddonRow { Kind = AddonRowKind.Toggle, Label = label, Hint = hint, GetBool = get, SetBool = set, Icon = icon });

        public void AddTitleChoice(IManifest mod, string label, string hint, string[] choices, Func<int> get, Action<int> set, Func<Texture2D?>? icon)
            => Addons.Get(mod).TitleRows.Add(new AddonRow { Kind = AddonRowKind.Choice, Label = label, Hint = hint, Choices = choices, GetInt = get, SetInt = set, Icon = icon });

        public void AddTitleButton(IManifest mod, string label, string hint, string buttonText, Action onClick, Func<Texture2D?>? icon)
            => Addons.Get(mod).TitleRows.Add(new AddonRow { Kind = AddonRowKind.Button, Label = label, Hint = hint, Choices = new[] { buttonText }, Click = onClick, Icon = icon });

        public void AddGameSection(IManifest mod, string title)
            => Addons.Get(mod).GameRows.Add(new AddonRow { Kind = AddonRowKind.Section, Label = title });

        public void AddGameText(IManifest mod, Func<string> text)
            => Addons.Get(mod).GameRows.Add(new AddonRow { Kind = AddonRowKind.Text, Text = text });

        public void AddGameToggle(IManifest mod, string label, string hint, Func<bool> get, Action<bool> set, Func<Texture2D?>? icon)
            => Addons.Get(mod).GameRows.Add(new AddonRow { Kind = AddonRowKind.Toggle, Label = label, Hint = hint, GetBool = get, SetBool = set, Icon = icon });

        public void AddGameCustomList(IManifest mod, Func<int> count, int height, Action<int, SpriteBatch, Microsoft.Xna.Framework.Rectangle, Microsoft.Xna.Framework.Point> draw, Action<int, int, int>? click, Func<int, int, int, string?>? hover)
            => Addons.Get(mod).GameRows.Add(new AddonRow { Kind = AddonRowKind.CustomList, Count = count, Height = Math.Clamp(height, 24, 600), DrawItem = draw, ClickItem = click, HoverItem = hover });

        public void RefreshGameMenu() => ModEntry.Instance.RebuildMenu();

        public void AddGamePage(IManifest mod, string name, string icon)
        {
            var addon = Addons.Get(mod, create: true);
            addon.PageName = string.IsNullOrWhiteSpace(name) ? (addon.Name.Length > 0 ? addon.Name : mod.Name) : name;
            addon.PageIcon = icon ?? "";
        }

        public void AddGameCustom(IManifest mod, int height, Action<SpriteBatch, Microsoft.Xna.Framework.Rectangle, Microsoft.Xna.Framework.Point> draw, Action<int, int>? click, Func<int, int, string?>? hover)
            => Addons.Get(mod).GameRows.Add(new AddonRow { Kind = AddonRowKind.Custom, Height = Math.Clamp(height, 24, 600), Draw = draw, ClickAt = click, HoverAt = hover });

        public void AddGameButtons(IManifest mod, string label, string hint, string[] buttons, Action<int> onClick, Func<Texture2D?>? icon)
            => Addons.Get(mod).GameRows.Add(new AddonRow { Kind = AddonRowKind.Buttons, Label = label, Hint = hint, Choices = buttons, SetInt = onClick, Icon = icon });

        public void AddMonster(IManifest mod, string name, string group, Func<Microsoft.Xna.Framework.Vector2, StardewValley.Monsters.Monster> create, Func<Texture2D?>? icon)
            => ValleyTools.Features.MonstersCatalog.Addon.Add(new ValleyTools.Features.MonsterKind(name, group, "", create,
                IdKey: "addon." + mod.UniqueID.ToLowerInvariant() + "." + name.ToLowerInvariant().Replace(' ', '_')) { Icon = icon, External = true });

        public void AddHireable(IManifest mod, string npcName, string about, string jobs, string weapon, Func<string?>? unavailable,
            Func<StardewValley.GameLocation, Microsoft.Xna.Framework.Vector2, StardewValley.NPC?> summon, Action<StardewValley.NPC> sendOff, Func<StardewValley.NPC, string, bool>? swing)
        {
            // hiring moved to G Squad: pass the character on to it (if it's installed)
            try
            {
                var squad = ModEntry.Instance.Helper.ModRegistry.GetApi<IGSquadHireApi>(ModEntry.GSquadId);
                if (squad != null)
                    squad.AddHireable(mod, npcName, about, jobs, weapon, unavailable, summon, sendOff, swing);
                else
                    ModEntry.Instance.LogOnce("hire-" + mod.UniqueID, $"{mod.Name} offers {npcName} for hire, but hiring is now in G Squad, which isn't installed.", StardewModdingAPI.LogLevel.Info);
            }
            catch (Exception ex)
            {
                ModEntry.Instance.LogOnce("hire-" + mod.UniqueID, $"Couldn't pass {npcName} on to G Squad: {ex.Message}");
            }
        }
    }

    /// <summary>The part of G Squad's API that takes characters offered for hire.</summary>
    public interface IGSquadHireApi
    {
        void AddHireable(IManifest mod, string npcName, string about, string jobs, string weapon, Func<string?>? unavailable,
            Func<StardewValley.GameLocation, Microsoft.Xna.Framework.Vector2, StardewValley.NPC?> summon, Action<StardewValley.NPC> sendOff, Func<StardewValley.NPC, string, bool>? swing);
    }
}
