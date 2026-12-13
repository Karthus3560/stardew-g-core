using System.Collections.Generic;

namespace ValleyTools.Framework
{
    /// <summary>Which icon (assets/{name}.png) each option row shows. Exact ids win, then the longest matching prefix.</summary>
    internal static class RowIcons
    {
        private static readonly Dictionary<string, string> Exact = new()
        {
            ["player.energy"] = "energy",
            ["player.health"] = "health",
            ["player.restore"] = "potion",
            ["player.speed"] = "speed",
            ["player.magnet"] = "magnet",
            ["player.xp"] = "xp",
            ["player.skill.0"] = "parsnip",
            ["player.skill.1"] = "fish",
            ["player.skill.2"] = "leaf",
            ["player.skill.3"] = "pickaxe",
            ["player.skill.4"] = "combat",
            ["player.skills.max"] = "trophy",
            ["player.money"] = "money",

            ["time.freeze"] = "freeze",
            ["time.speed"] = "timespeed",
            ["time.set"] = "sundial",
            ["time.weather"] = "weather",
            ["time.season"] = "season",
            ["time.day"] = "calendar",
            ["time.year"] = "calendar",

            ["tools.hoe"] = "hoe",
            ["tools.water"] = "wateringcan",
            ["tools.infwater"] = "infwater",
            ["tools.scythe"] = "scythe",
            ["tools.scytheall"] = "wheat",
            ["tools.skipgrass"] = "scytheskipgrass",
            ["tools.dignohoe"] = "dignohoe",
            ["tools.onehit"] = "boulder",
            ["tools.tier"] = "iridium",
            ["tools.chain"] = "falltree",
            ["tools.auto"] = "toolbox",

            ["reach.reach"] = "hand",
            ["reach.wateraura"] = "rainring",
            ["reach.growaura"] = "sprout",
            ["reach.forage"] = "eye",
            ["reach.magnet"] = "magnet",

            ["combat.onehit"] = "skull",
            ["combat.mult"] = "swordplus",
            ["combat.crit"] = "clover",
            ["combat.critpow"] = "critburst",
            ["combat.untouchable"] = "shield",
            ["combat.shockwave"] = "blast",
            ["combat.blast"] = "bomb",

            ["move.noclip"] = "ghost",
            ["move.dash"] = "dash",
            ["move.cursor"] = "cursor",
            ["move.horse"] = "horseshoe",
            ["move.speed"] = "speed",

            ["settings.key"] = "key",
            ["settings.gamebutton"] = "logo",
            ["settings.lastpage"] = "pin",
            ["settings.theme"] = "recipebook",
            ["settings.animations"] = "scroll",
            ["settings.reset"] = "recycle",
            ["settings.preset.new"] = "chest",

            ["tp.save"] = "waypoint",
        };

        private static readonly (string Prefix, string Icon)[] Prefixes =
        {
            ("settings.key.", "key"),
            ("settings.preset.", "scroll"),
            ("tp.wp.", "waypoint"),
            ("tp.loc.", "pin"),
        };

        public static string? For(string id)
        {
            if (Exact.TryGetValue(id, out string? icon))
                return icon;
            foreach (var (prefix, name) in Prefixes)
            {
                if (id.StartsWith(prefix, System.StringComparison.Ordinal))
                    return name;
            }
            return null;
        }
    }
}
