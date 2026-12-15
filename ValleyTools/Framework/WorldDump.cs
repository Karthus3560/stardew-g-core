using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValley.GameData.Shops;

namespace ValleyTools.Framework
{
    /// <summary>Console command gcore_dumpworld: writes every location, NPC, event and shop the loaded game knows (vanilla and modded) to world_dump.json in the mod folder, for compatibility work.</summary>
    internal static class WorldDump
    {
        public static void Run(IModHelper helper, IMonitor log)
        {
            if (!Context.IsWorldReady)
            {
                log.Log("Load a save first.", LogLevel.Info);
                return;
            }

            var locations = new List<object>();
            var events = new List<object>();
            foreach (var loc in Features.TeleportFeatures.AllLocations())
            {
                try
                {
                    var tile = Features.TeleportFeatures.EntryTile(loc);
                    locations.Add(new
                    {
                        Name = loc.NameOrUniqueName,
                        Display = loc.DisplayName,
                        Shown = Features.TeleportFeatures.SafeName(loc),
                        Backstage = Features.TeleportFeatures.IsBackstage(loc.NameOrUniqueName),
                        InTeleportList = Features.TeleportFeatures.IsReachable(loc),
                        Width = loc.Map?.Layers[0].LayerWidth ?? 0,
                        Height = loc.Map?.Layers[0].LayerHeight ?? 0,
                        loc.IsOutdoors,
                        WarpsTo = loc.warps.Select(w => w.TargetName).Distinct().ToList(),
                        Arrival = new[] { tile.X, tile.Y },
                        ArrivalOk = Features.TeleportFeatures.TryEntryTile(loc, out _),
                        Npcs = loc.characters.Where(c => c.IsVillager).Select(c => c.Name).ToList(),
                    });
                }
                catch (Exception ex)
                {
                    locations.Add(new { Name = loc.NameOrUniqueName, Error = ex.Message });
                }

                try
                {
                    if (Game1.content.DoesAssetExist<Dictionary<string, string>>("Data\\Events\\" + loc.Name)
                        && Game1.content.Load<Dictionary<string, string>>("Data\\Events\\" + loc.Name) is { } evs)
                    {
                        foreach (var key in evs.Keys)
                        {
                            string[] parts = key.Split('/');
                            events.Add(new { Location = loc.Name, Id = parts[0], Conditions = string.Join("/", parts.Skip(1)) });
                        }
                    }
                }
                catch { /* some maps have no events file */ }
            }

            var npcs = Game1.characterData.Select(p => new
            {
                Name = p.Key,
                Display = StardewValley.TokenizableStrings.TokenParser.ParseText(p.Value.DisplayName ?? p.Key),
                p.Value.CanBeRomanced,
                Social = p.Value.CanSocialize ?? "",
                Home = p.Value.Home?.FirstOrDefault()?.Location ?? "",
                Birthday = p.Value.BirthSeason is { } s ? $"{s} {p.Value.BirthDay}" : "",
                Live = Game1.getCharacterFromName(p.Key)?.currentLocation?.Name ?? "",
            }).ToList();

            var shops = DataLoader.Shops(Game1.content).Select(p => new
            {
                Id = p.Key,
                Owners = p.Value.Owners?.Select(o => o.Name).ToList() ?? new List<string>(),
                Items = p.Value.Items?.Count ?? 0,
            }).ToList();

            var findList = Features.WorldVillagers.Refresh().Select(p => new { Id = p.Name, Shown = p.Display }).ToList();
            string file = "world_dump.json";
            helper.Data.WriteJsonFile(file, new { Generated = DateTime.Now, Locations = locations, Npcs = npcs, Events = events, Shops = shops, FindVillager = findList });
            log.Log($"World dump: {locations.Count} locations, {npcs.Count} NPCs, {events.Count} events, {shops.Count} shops -> {System.IO.Path.Combine(helper.DirectoryPath, file)}", LogLevel.Info);
        }
    }
}
