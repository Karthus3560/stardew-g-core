using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>
    /// With the SDV-Radiance mod installed, its effects lead: where Radiance draws the same thing (water reflections,
    /// puddles, wind, petals, sun rays, fireflies), ours stays away so nothing shows twice. Our saved settings aren't
    /// touched, and an effect that's off in Radiance is ours again. Gusts still knock fruit down.
    /// </summary>
    internal sealed partial class SpecialsModule
    {
        private const string RadianceId = "phuicmt.SDVRadiance";
        private const string RadianceKey = "specials.radiance";

        private static bool radianceInstalled;
        private static object? radianceMod;
        private static System.Reflection.FieldInfo? radianceConfig;
        private static readonly Dictionary<string, Func<object, object?>?> radianceReads = new();

        private static bool leadReflections, leadPuddles, leadWind, leadPetals, leadRays, leadFlies;

        /// <summary>A setting of Radiance's, or null if it can't be read.</summary>
        private static object? RadianceValue(string name)
        {
            if (radianceConfig == null || radianceConfig.GetValue(radianceConfig.IsStatic ? null : radianceMod) is not { } config)
                return null;
            if (!radianceReads.TryGetValue(name, out var read))
                radianceReads[name] = read = config.GetType().GetProperty(name) is { } p ? p.GetValue : null;
            return read?.Invoke(config);
        }

        /// <summary>Which effects Radiance draws now. A switch that can't be read (a later Radiance renamed it) counts as <paramref name="unknown"/>.</summary>
        private static bool RadianceDraws(bool unknown, params string[] switches)
            => switches.All(s => RadianceValue(s) is bool on ? on : unknown);

        private static void UpdateRadiance()
        {
            bool lead = radianceInstalled && Val(RadianceKey, 1) != 0 && RadianceDraws(true, "Enabled");
            leadReflections = lead && RadianceDraws(true, "WaterReflection");
            leadPuddles = lead && RadianceDraws(false, "WetWorldEnabled") && !(RadianceValue("WetWorldPuddles") is float amount && amount <= 0.01f);
            leadWind = lead && RadianceDraws(true, "FoliageSwayEnabled");
            leadPetals = lead && RadianceDraws(true, "ParticlesEnabled", "ParticlePetals");
            leadRays = lead && RadianceDraws(true, "GodRaysSun");
            leadFlies = lead && RadianceDraws(true, "ParticlesEnabled", "ParticleFireflies");
        }

        private void SetupRadiance(Harmony harmony)
        {
            radianceInstalled = Mod.Helper.ModRegistry.IsLoaded(RadianceId);
            if (!radianceInstalled)
                return;
            Mod.Helper.Events.GameLoop.GameLaunched += (_, _) =>
            {
                try
                {
                    var info = Mod.Helper.ModRegistry.Get(RadianceId);
                    radianceMod = info == null ? null : AccessTools.Property(info.GetType(), "Mod")?.GetValue(info);
                    if (radianceMod != null)
                        radianceConfig = AccessTools.Field(radianceMod.GetType(), "_config");
                }
                catch (Exception ex)
                {
                    Monitor.Log($"Couldn't read SDV-Radiance's settings, so G-Core's matching effects stay off while it's installed.\n{ex}", LogLevel.Debug);
                }

                // Radiance's on/off key is F7 too, so opening our menu would switch it off. It already has a check that
                // leaves the key to another mod (QuickSave); this answers it for our menu key as well.
                this.TryPatch(RadianceKey, () => harmony.Patch(
                    AccessTools.Method(radianceMod!.GetType(), "ToggleKeyBelongsToQuickSave"),
                    postfix: new HarmonyMethod(typeof(SpecialsModule), nameof(RadianceKey_Postfix))));
                Monitor.Log("SDV-Radiance found: its effects lead, and G-Core's matching ones stay away (F7 menu > View & Sound > Let Radiance lead).", LogLevel.Info);
            };
            Mod.Helper.Events.GameLoop.UpdateTicking += (_, e) =>
            {
                if (e.IsMultipleOf(15))
                    UpdateRadiance();
            };
        }

        private static void RadianceKey_Postfix(ref bool __result)
        {
            if (!__result && RadianceValue("ToggleKey") is KeybindList theirs)
            {
                var ours = Mod.Config.OpenMenuKey.Keybinds.Where(k => k.IsBound).Select(k => k.ToString()).ToHashSet();
                __result = theirs.Keybinds.Any(k => k.IsBound && ours.Contains(k.ToString()));
            }
        }

        private IEnumerable<MenuOption> RadianceRows()
        {
            if (!radianceInstalled)
                yield break;
            yield return new ToggleOption(RadianceKey, "Let Radiance lead", () => Val(RadianceKey, 1) != 0, v => { Set(RadianceKey, v ? 1 : 0); UpdateRadiance(); })
            {
                Description = "SDV-Radiance is installed. Where it draws the same effect (reflections, puddles, wind, petals, sun rays, fireflies), G-Core's own stays away so nothing shows twice. Those rows go grey below. Wind still drops fruit. Effects you turn off in Radiance (F6) come back from G-Core.",
                Keywords = "radiance shader compatibility lead graphics double reflections puddles wind",
                Icon = "sunrays",
            };
        }
    }
}
