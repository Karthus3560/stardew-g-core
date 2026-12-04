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
                C().CursorTeleportKey = fresh.CursorTeleportKey;
                C().HorseKey = fresh.HorseKey;
                C().ShowGameMenuButton = fresh.ShowGameMenuButton;
                C().RememberLastPage = fresh.RememberLastPage;
                C().Title = new TitleOptions();
            }, save: mod.SaveConfig);

            api.AddParagraph(m, () => T("Cheats and features live in the Stardew G-Core menu (F7 by default). These are the general settings."));
            api.AddSectionTitle(m, () => T("Keys"));
            api.AddKeybindList(m, () => C().OpenMenuKey, v => C().OpenMenuKey = v, () => T("Open menu key"));
            api.AddKeybindList(m, () => C().ShockwaveKey, v => C().ShockwaveKey = v, () => T("Shockwave key"));
            api.AddKeybindList(m, () => C().DashKey, v => C().DashKey = v, () => T("Dash key"));
            api.AddKeybindList(m, () => C().CursorTeleportKey, v => C().CursorTeleportKey = v, () => T("Teleport-to-cursor key"));
            api.AddKeybindList(m, () => C().HorseKey, v => C().HorseKey = v, () => T("Horse whistle key"));

            api.AddSectionTitle(m, () => T("Menu"));
            api.AddBoolOption(m, () => C().ShowGameMenuButton, v => C().ShowGameMenuButton = v, () => T("Button in game menu"),
                () => T("A Stardew G-Core button in the game's own menu."));
            api.AddBoolOption(m, () => C().RememberLastPage, v => C().RememberLastPage = v, () => T("Remember last page"));

            api.AddSectionTitle(m, () => T("Title screen"));
            api.AddBoolOption(m, () => C().Title.SkipIntro, v => C().Title.SkipIntro = v, () => T("Skip the intro"),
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
