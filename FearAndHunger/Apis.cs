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

    /// <summary>What other mods can ask Fear and Hunger to do. Get it with
    /// <c>helper.ModRegistry.GetApi&lt;IFearAndHungerApi&gt;("K4rthus.FearAndHunger")</c>.</summary>
    public interface IFearAndHungerApi
    {
        /// <summary>Change how fast hunger, thirst and sanity drain while something is true (an outfit, a buff).
        /// 1 is normal, 0.8 drains 20% slower. Call again with 1, 1, 1 to remove it. <paramref name="source"/> names your modifier.</summary>
        void SetDrainMultipliers(string source, float hunger, float thirst, float sanity);
    }

    public sealed class FearAndHungerApi : IFearAndHungerApi
    {
        public void SetDrainMultipliers(string source, float hunger, float thirst, float sanity)
            => Needs.SetModifier(source ?? "", hunger, thirst, sanity);
    }

    public interface IGenericModConfigMenuApi
    {
        void Register(IManifest mod, Action reset, Action save, bool titleScreenOnly = false);
        void AddSectionTitle(IManifest mod, Func<string> text, Func<string>? tooltip = null);
        void AddBoolOption(IManifest mod, Func<bool> getValue, Action<bool> setValue, Func<string> name, Func<string>? tooltip = null, string? fieldId = null);
        void AddTextOption(IManifest mod, Func<string> getValue, Action<string> setValue, Func<string> name, Func<string>? tooltip = null, string[]? allowedValues = null, Func<string, string>? formatAllowedValue = null, string? fieldId = null);
    }
}
