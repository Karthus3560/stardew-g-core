using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using StardewModdingAPI;

namespace ValleyTools.Framework
{
    /// <summary>
    /// Reads and changes the settings of a Content Patcher pack (an expansion such as Stardew Valley Expanded) the way
    /// Generic Mod Config Menu does, but without needing it: the value is set on Content Patcher's own config field, then
    /// Content Patcher saves the pack's config.json and re-applies the pack's patches. Everything goes through reflection,
    /// so if a Content Patcher update changes its insides this simply reports "not available" instead of breaking.
    /// </summary>
    /// <summary>Somewhere an expansion keeps its settings: a Content Patcher pack, or a C# mod's own config.</summary>
    internal interface IExpansionSettings
    {
        bool Has(string key);
        string? Get(string key);
        void Set(string key, string value);
        /// <summary>For a setting that holds a list ("EmperorDuck, LadyShebaCat"): whether this value is in it.</summary>
        bool Contains(string key, string value);
        void SetContains(string key, string value, bool on);
        void Save();
    }

    internal sealed class ContentPackSettings : IExpansionSettings
    {
        private readonly object mod;          // Content Patcher's ModEntry
        private readonly object pack;         // its LoadedContentPack for this pack
        private readonly IDictionary config;  // setting name -> ConfigField
        private readonly MethodInfo fromValue;
        private readonly MethodInfo onChanged;

        private ContentPackSettings(object mod, object pack, IDictionary config, MethodInfo fromValue, MethodInfo onChanged)
        {
            this.mod = mod;
            this.pack = pack;
            this.config = config;
            this.fromValue = fromValue;
            this.onChanged = onChanged;
        }

        /// <summary>Set once something changed; <see cref="Save"/> then applies it.</summary>
        public bool Dirty { get; private set; }

        /// <summary>The settings of the content pack with this id, or null when Content Patcher or the pack isn't there.</summary>
        public static ContentPackSettings? For(IModHelper helper, string packId, IMonitor monitor)
        {
            try
            {
                var info = helper.ModRegistry.Get("Pathoschild.ContentPatcher");
                var mod = info?.GetType().GetProperty("Mod", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(info);
                if (mod == null)
                    return null;
                const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                if (mod.GetType().GetField("ContentPacks", any)?.GetValue(mod) is not IEnumerable packs)
                    return null;
                foreach (object pack in packs)
                {
                    var manifest = pack.GetType().GetProperty("Manifest")?.GetValue(pack) as IManifest;
                    if (!string.Equals(manifest?.UniqueID, packId, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (pack.GetType().GetProperty("Config")?.GetValue(pack) is not IDictionary config)
                        return null;
                    var sets = mod.GetType().Assembly.GetType("ContentPatcher.Framework.InvariantSets");
                    var fromValue = sets?.GetMethods(BindingFlags.Static | BindingFlags.Public)
                        .FirstOrDefault(m => m.Name == "FromValue" && m.GetParameters() is { Length: 1 } p && p[0].ParameterType == typeof(string));
                    var onChanged = mod.GetType().GetMethod("OnContentPackConfigChanged", any);
                    if (fromValue == null || onChanged == null)
                        return null;
                    return new ContentPackSettings(mod, pack, config, fromValue, onChanged);
                }
            }
            catch (Exception ex)
            {
                monitor.Log($"Couldn't read the settings of {packId}: {ex.Message}", LogLevel.Trace);
            }
            return null;
        }

        public bool Has(string key) => this.config.Contains(key);

        /// <summary>The current value ("true", "default"...), or null when the pack has no such setting.</summary>
        public string? Get(string key)
        {
            var field = this.config.Contains(key) ? this.config[key] : null;
            if (field?.GetType().GetProperty("Value")?.GetValue(field) is IEnumerable<string> value)
                return value.FirstOrDefault();
            return null;
        }

        /// <summary>The values the pack allows for a setting, in the pack's own order.</summary>
        public string[] Allowed(string key)
        {
            var field = this.config.Contains(key) ? this.config[key] : null;
            return field?.GetType().GetProperty("AllowValues")?.GetValue(field) is IEnumerable<string> values ? values.ToArray() : Array.Empty<string>();
        }

        public bool GetBool(string key) => string.Equals(this.Get(key), "true", StringComparison.OrdinalIgnoreCase);

        public void Set(string key, string value)
        {
            var field = this.config.Contains(key) ? this.config[key] : null;
            if (field == null || string.Equals(this.Get(key), value, StringComparison.OrdinalIgnoreCase))
                return;
            field.GetType().GetMethod("SetValue")!.Invoke(field, new[] { this.fromValue.Invoke(null, new object[] { value }) });
            this.Dirty = true;
        }

        public void SetBool(string key, bool value) => this.Set(key, value ? "true" : "false");

        public bool Contains(string key, string value)
        {
            var field = this.config.Contains(key) ? this.config[key] : null;
            return field?.GetType().GetProperty("Value")?.GetValue(field) is IEnumerable<string> values
                && values.Contains(value, StringComparer.OrdinalIgnoreCase);
        }

        public void SetContains(string key, string value, bool on)
        {
            var field = this.config.Contains(key) ? this.config[key] : null;
            object? current = field?.GetType().GetProperty("Value")?.GetValue(field);
            if (field == null || current == null || this.Contains(key, value) == on)
                return;
            var change = current.GetType().GetMethod(on ? "GetWith" : "GetWithout", new[] { typeof(string) });
            if (change == null)
                return;
            field.GetType().GetMethod("SetValue")!.Invoke(field, new[] { change.Invoke(current, new object[] { value }) });
            this.Dirty = true;
        }

        /// <summary>Write config.json and re-apply the pack's patches (Content Patcher's own "config changed" step).</summary>
        public void Save()
        {
            if (!this.Dirty)
                return;
            this.onChanged.Invoke(this.mod, new[] { this.pack });
            this.Dirty = false;
        }
    }
}
