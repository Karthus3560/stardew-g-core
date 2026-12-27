using System;
using System.Collections.Generic;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Inventories;
using StardewValley.Locations;
using StardewValley.Objects;

namespace ValleyTools.Features
{
    /// <summary>Crafting and cooking also pull materials from every chest on the farm and inside farm buildings.</summary>
    internal static partial class FarmActions
    {
        /// <summary>Build the material container list for a crafting page: the game's own containers first, then every farm chest not already in it.</summary>
        public static List<IInventory> WithFarmChests(List<IInventory>? existing, GameLocation? here = null)
        {
            var result = existing != null ? new List<IInventory>(existing) : new List<IInventory>();
            var seen = new HashSet<IInventory>(ReferenceEqualityComparer.Instance);
            foreach (var inv in result)
            {
                if (inv != null)
                    seen.Add(inv);
            }
            var playerItems = Game1.player.Items;
            seen.Add(playerItems);

            void Add(Chest? chest)
            {
                if (chest == null)
                    return;
                var mutex = chest.GetMutex();
                if (mutex.IsLocked() && !mutex.IsLockHeld())
                    return; // someone else has it open
                var items = chest.GetItemsForPlayer(); // the shared inventory for Junimo and other global chests
                if (items != null && seen.Add(items))
                    result.Add(items);
            }

            void AddFrom(GameLocation location)
            {
                foreach (var obj in location.objects.Values)
                {
                    if (obj is Chest chest && (IsStorageChest(chest) || (chest.playerChest.Value && chest.SpecialChestType == Chest.SpecialChestTypes.JunimoChest)))
                        Add(chest); // all Junimo chests share one inventory, added once
                }
            }

            // a Workbench or kitchen first uses the chests in its own place, wherever that is
            if (here != null)
            {
                Add(here.GetFridge(false));
                AddFrom(here);
            }

            Utility.ForEachLocation(location =>
            {
                try
                {
                    if (!(location is FarmHouse || IsFarmPlace(location)))
                        return true;
                    if (location is FarmHouse house)
                        Add(house.fridge.Value);
                    AddFrom(location);
                }
                catch (Exception ex)
                {
                    Monitor.Log($"Craft from chests skipped {location.NameOrUniqueName}: {ex.Message}", LogLevel.Trace);
                }
                return true;
            });
            return result;
        }
    }
}
