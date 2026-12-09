using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;

namespace OutfitPerks
{
    /// <summary>The parts of Stardew G-Core's add-on API this mod uses (G-Core 1.2.0 or newer).</summary>
    public interface IStardewGCoreApi
    {
        void RegisterAddon(IManifest mod, string name, string description, Func<Texture2D?>? icon, Action? onSave);
        void AddTitleToggle(IManifest mod, string label, string hint, Func<bool> get, Action<bool> set, Func<Texture2D?>? icon);
        void AddGameSection(IManifest mod, string title);
        void AddGameText(IManifest mod, Func<string> text);
        void AddGameToggle(IManifest mod, string label, string hint, Func<bool> get, Action<bool> set, Func<Texture2D?>? icon);
        void AddGamePage(IManifest mod, string name, string icon);
        void AddGameCustomList(IManifest mod, Func<int> count, int height, Action<int, SpriteBatch, Rectangle, Point> draw, Action<int, int, int>? click, Func<int, int, int, string?>? hover);
        void RefreshGameMenu();
        void AddGameCustom(IManifest mod, int height, Action<SpriteBatch, Rectangle, Point> draw, Action<int, int>? click, Func<int, int, string?>? hover);
    }

    /// <summary>Fear and Hunger 1.0.2 or newer.</summary>
    public interface IFearAndHungerApi
    {
        void SetDrainMultipliers(string source, float hunger, float thirst, float sanity);
    }

    public interface IGenericModConfigMenuApi
    {
        void Register(IManifest mod, Action reset, Action save, bool titleScreenOnly = false);
        void AddBoolOption(IManifest mod, Func<bool> getValue, Action<bool> setValue, Func<string> name, Func<string>? tooltip = null, string? fieldId = null);
    }
}
