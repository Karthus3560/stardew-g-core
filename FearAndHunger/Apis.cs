using System;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;

namespace FearAndHunger
{
    /// <summary>The parts of Stardew G-Core's add-on API this mod uses.</summary>
    public interface IStardewGCoreApi
    {
        void RegisterAddon(IManifest mod, string name, string description, Func<Texture2D?>? icon, Action? onSave);
        void AddTitleToggle(IManifest mod, string label, string hint, Func<bool> get, Action<bool> set, Func<Texture2D?>? icon);
        void AddTitleChoice(IManifest mod, string label, string hint, string[] choices, Func<int> get, Action<int> set, Func<Texture2D?>? icon);
        void AddTitleButton(IManifest mod, string label, string hint, string buttonText, Action onClick, Func<Texture2D?>? icon);
        void AddGameSection(IManifest mod, string title);
        void AddGameText(IManifest mod, Func<string> text);
        void AddGameButtons(IManifest mod, string label, string hint, string[] buttons, Action<int> onClick, Func<Texture2D?>? icon);
    }

    public interface IGenericModConfigMenuApi
    {
        void Register(IManifest mod, Action reset, Action save, bool titleScreenOnly = false);
        void AddSectionTitle(IManifest mod, Func<string> text, Func<string>? tooltip = null);
        void AddBoolOption(IManifest mod, Func<bool> getValue, Action<bool> setValue, Func<string> name, Func<string>? tooltip = null, string? fieldId = null);
        void AddTextOption(IManifest mod, Func<string> getValue, Action<string> setValue, Func<string> name, Func<string>? tooltip = null, string[]? allowedValues = null, Func<string, string>? formatAllowedValue = null, string? fieldId = null);
    }
}
