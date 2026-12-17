using System;
using System.Globalization;
using System.Reflection;
using StardewModdingAPI;

namespace ValleyTools.Framework
{
    /// <summary>
    /// The settings of a C# mod that keeps them in one config object (such as Ridgeside Village's <c>ModEntry.Config</c>).
    /// A change is set on that object, which the mod reads, and saved with the mod's own <c>Helper.WriteConfig</c>: the
    /// same two steps its Generic Mod Config Menu page takes. Through reflection, so a mod update that moves things just
    /// means "not available".
    /// </summary>
    internal sealed class ModConfigSettings : IExpansionSettings
    {
        private readonly IModHelper modHelper;
        private readonly FieldInfo? field;
        private readonly PropertyInfo? property;
        private readonly object? owner;
        private readonly Action? refresh;

        private ModConfigSettings(IModHelper modHelper, FieldInfo? field, PropertyInfo? property, object? owner, Action? refresh)
        {
            this.modHelper = modHelper;
            this.field = field;
            this.property = property;
            this.owner = owner;
            this.refresh = refresh;
        }

        public bool Dirty { get; private set; }

        private object? Config => this.field != null ? this.field.GetValue(this.owner) : this.property?.GetValue(this.owner);

        /// <param name="modId">The mod's UniqueID.</param>
        /// <param name="typeName">The class holding the config, e.g. "RidgesideVillage.ModEntry".</param>
        /// <param name="memberName">The field or property holding the config, e.g. "Config".</param>
        /// <param name="refreshMethod">A method with no arguments on the mod that applies a changed config (what its own GMCM
        /// page calls after saving, e.g. Tractor Mod's "UpdateConfig"), or null when the mod reads its config live.</param>
        public static ModConfigSettings? For(IModHelper helper, string modId, string typeName, string memberName, IMonitor monitor, string? refreshMethod = null)
        {
            try
            {
                var info = helper.ModRegistry.Get(modId);
                if (info?.GetType().GetProperty("Mod", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(info) is not IMod mod)
                    return null;
                var type = mod.GetType().Assembly.GetType(typeName);
                if (type == null)
                    return null;
                const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                var field = type.GetField(memberName, any);
                var property = field == null ? type.GetProperty(memberName, any) : null;
                bool isStatic = field?.IsStatic ?? property?.GetMethod?.IsStatic ?? false;
                object? owner = isStatic ? null : type.IsInstanceOfType(mod) ? mod : null;
                if (field == null && property == null || !isStatic && owner == null)
                    return null;
                Action? refresh = null;
                if (refreshMethod != null)
                {
                    if (mod.GetType().GetMethod(refreshMethod, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, Type.EmptyTypes) is not { } method)
                        return null; // the mod changed: saving without applying would leave the game out of step
                    refresh = () => method.Invoke(mod, null);
                }
                var settings = new ModConfigSettings(mod.Helper, field, property, owner, refresh);
                return settings.Config != null ? settings : null;
            }
            catch (Exception ex)
            {
                monitor.Log($"Couldn't read the settings of {modId}: {ex.Message}", LogLevel.Trace);
                return null;
            }
        }

        /// <summary>A setting of the config: a public field (as in Ridgeside) or a public read/write property. A dotted key
        /// such as "StandardAttachments.Axe.CutBushes" reaches into nested settings.</summary>
        private (Type Type, Func<object?> Get, Action<object> Set)? Setting(string key)
        {
            object? config = this.Config;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;
            string[] parts = key.Split('.');
            for (int i = 0; i < parts.Length - 1 && config != null; i++)
            {
                var type = config.GetType();
                config = type.GetField(parts[i], flags)?.GetValue(config) ?? type.GetProperty(parts[i], flags)?.GetValue(config);
            }
            if (config == null)
                return null;
            key = parts[^1];
            if (config.GetType().GetField(key, flags) is { IsInitOnly: false } f)
                return (f.FieldType, () => f.GetValue(config), v => f.SetValue(config, v));
            if (config.GetType().GetProperty(key, flags) is { CanRead: true, CanWrite: true } p)
                return (p.PropertyType, () => p.GetValue(config), v => p.SetValue(config, v));
            return null;
        }

        public bool Has(string key) => this.Setting(key) != null;

        public string? Get(string key)
        {
            object? value = this.Setting(key)?.Get();
            return value switch
            {
                null => null,
                bool b => b ? "true" : "false",
                IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
                _ => value.ToString(),
            };
        }

        public void Set(string key, string value)
        {
            if (this.Setting(key) is not { } setting || string.Equals(this.Get(key), value, StringComparison.OrdinalIgnoreCase))
                return;
            object converted = setting.Type == typeof(bool)
                ? string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
                : setting.Type.IsEnum
                    ? Enum.Parse(setting.Type, value, ignoreCase: true)
                    : Convert.ChangeType(value, setting.Type, CultureInfo.InvariantCulture);
            setting.Set(converted);
            this.Dirty = true;
        }

        public bool Contains(string key, string value) => false;

        public void SetContains(string key, string value, bool on) { }

        public void Save()
        {
            if (!this.Dirty || this.Config is not { } config)
                return;
            typeof(IModHelper).GetMethod(nameof(IModHelper.WriteConfig))!.MakeGenericMethod(config.GetType()).Invoke(this.modHelper, new[] { config });
            this.Dirty = false;
            this.refresh?.Invoke();
        }
    }
}
