using System;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;

namespace ValleyTools.Framework
{
    /// <summary>The part of Generic Mod Config Menu's API this mod uses.</summary>
    public interface IGenericModConfigMenuApi
    {
        void Register(IManifest mod, Action reset, Action save, bool titleScreenOnly = false);
        void AddSectionTitle(IManifest mod, Func<string> text, Func<string>? tooltip = null);
        void AddParagraph(IManifest mod, Func<string> text);
        void AddBoolOption(IManifest mod, Func<bool> getValue, Action<bool> setValue, Func<string> name, Func<string>? tooltip = null, string? fieldId = null);
        void AddTextOption(IManifest mod, Func<string> getValue, Action<string> setValue, Func<string> name, Func<string>? tooltip = null, string[]? allowedValues = null, Func<string, string>? formatAllowedValue = null, string? fieldId = null);
        void AddKeybindList(IManifest mod, Func<KeybindList> getValue, Action<KeybindList> setValue, Func<string> name, Func<string>? tooltip = null, string? fieldId = null);
    }

    /// <summary>Adds Stardew G-Core' general settings to Generic Mod Config Menu, if it's installed. Cheats stay in the F7 menu.</summary>
    internal static class ConfigMenu
    {
        public static void Register(ModEntry mod)
        {
            var api = mod.Helper.ModRegistry.GetApi<IGenericModConfigMenuApi>("spacechase0.GenericModConfigMenu");
            if (api == null)
                return;
            var m = mod.ModManifest;
            ModConfig C() => mod.Config;
            string T(string s) => Tr.T(s);
            api.Register(m, reset: () =>
            {
                var fresh = new ModConfig();
                C().OpenMenuKey = fresh.OpenMenuKey;
                C().ShockwaveKey = fresh.ShockwaveKey;
                C().DashKey = fresh.DashKey;
                C().JumpKey = fresh.JumpKey;
                C().CursorTeleportKey = fresh.CursorTeleportKey;
                C().HorseKey = fresh.HorseKey;
                C().StashKey = fresh.StashKey;
                C().ChestsKey = fresh.ChestsKey;
                C().MinecartKey = fresh.MinecartKey;
                C().DragKey = fresh.DragKey;
                C().LookupKey = fresh.LookupKey;
                C().EventSkipKey = fresh.EventSkipKey;
                C().EventStopKey = fresh.EventStopKey;
                C().PhoneKey = fresh.PhoneKey;
                C().ShowGameMenuButton = fresh.ShowGameMenuButton;
                C().RememberLastPage = fresh.RememberLastPage;
                C().MenuTheme = fresh.MenuTheme;
                C().MenuAnimations = fresh.MenuAnimations;
                C().Title = new TitleOptions();
            }, save: mod.SaveConfig);

            api.AddParagraph(m, () => T("Cheats and features live in the Stardew G-Core menu (F7 by default). These are the general settings."));
            api.AddSectionTitle(m, () => T("Keys"));
            api.AddKeybindList(m, () => C().OpenMenuKey, v => C().OpenMenuKey = v, () => T("Open menu key"));
            api.AddKeybindList(m, () => C().ShockwaveKey, v => C().ShockwaveKey = v, () => T("Shockwave key"));
            api.AddKeybindList(m, () => C().DashKey, v => C().DashKey = v, () => T("Dash key"));
            api.AddKeybindList(m, () => C().JumpKey, v => C().JumpKey = v, () => T("Jump key"));
            api.AddKeybindList(m, () => C().CursorTeleportKey, v => C().CursorTeleportKey = v, () => T("Teleport-to-cursor key"));
            api.AddKeybindList(m, () => C().HorseKey, v => C().HorseKey = v, () => T("Horse whistle key"));
            api.AddKeybindList(m, () => C().StashKey, v => C().StashKey = v, () => T("Stash to chests key"));
            api.AddKeybindList(m, () => C().ChestsKey, v => C().ChestsKey = v, () => T("All chests key"));
            api.AddKeybindList(m, () => C().DragKey, v => C().DragKey = v, () => T("Drag a box key"));
            api.AddKeybindList(m, () => C().MinecartKey, v => C().MinecartKey = v, () => T("Minecart key"));
            api.AddKeybindList(m, () => C().LookupKey, v => C().LookupKey = v, () => T("Lookup key"));
            api.AddKeybindList(m, () => C().EventSkipKey, v => C().EventSkipKey = v, () => T("Skip event key"));
            api.AddKeybindList(m, () => C().EventStopKey, v => C().EventStopKey = v, () => T("Stop stuck event key"));
            api.AddKeybindList(m, () => C().PhoneKey, v => C().PhoneKey = v, () => T("Pocket phone key"));

            api.AddSectionTitle(m, () => T("Menu"));
            api.AddBoolOption(m, () => C().ShowGameMenuButton, v => C().ShowGameMenuButton = v, () => T("Button in game menu"),
                () => T("A Stardew G-Core button in the game's own menu."));
            api.AddBoolOption(m, () => C().RememberLastPage, v => C().RememberLastPage = v, () => T("Remember last page"));
            string[] themes = { "0", "1" };
            string[] themeNames = { "Classic", "Book" };
            api.AddTextOption(m, () => Math.Clamp(C().MenuTheme, 0, 1).ToString(), v => C().MenuTheme = int.Parse(v), () => T("Menu style"),
                () => T("Classic is the game-style window; Book shows the menu as an open almanac."), themes, v => T(themeNames[int.Parse(v)]));
            api.AddBoolOption(m, () => C().MenuAnimations, v => C().MenuAnimations = v, () => T("Page-turn animation"),
                () => T("Play a short page turn when you switch pages (Book style only)."));

            api.AddSectionTitle(m, () => T("Title screen"));
            api.AddBoolOption(m, () => C().Title.ShowButton, v => C().Title.ShowButton = v, () => T("Settings button on title screen"),
                () => T("Show Stardew G-Core's Settings button above the title buttons. These title options stay here and on the G-Core Settings page."));
            api.AddBoolOption(m, () => C().Title.SkipIntro, v => { C().Title.SkipIntro = v; StardewValley.Menus.TitleMenu.SkipSplashScreens = v || TitleScreen.GameSkipSplash; }, () => T("Skip the intro"),
                () => T("Go straight to the title buttons when the game starts."));
            api.AddBoolOption(m, () => C().Title.QuietTitle, v => C().Title.QuietTitle = v, () => T("Quiet title screen"),
                () => T("No music on the title screen."));
            string[] speeds = { "0", "1", "2", "3" };
            string[] names = { "Normal", "x2", "x4", "x8" };
            api.AddTextOption(m, () => Math.Clamp(C().Title.FastLoading, 0, 3).ToString(), v => C().Title.FastLoading = int.Parse(v), () => T("Loading speed"),
                () => T("Loads saves faster. If a save loads oddly, use Normal."), speeds, v => T(names[int.Parse(v)]));
        }
    }
}
