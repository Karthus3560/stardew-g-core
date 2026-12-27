using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using ValleyTools.Framework;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Farm page, "Fruit trees & cave": change Demetrius' cave from fruit bats to mushrooms or back. Nothing in the cave is lost on the way.</summary>
    internal sealed partial class FarmModule
    {
        internal const string CavePrice = "farm.cave.price";

        private const int CaveBats = 1;
        private const int CaveMushrooms = 2;
        private const string MushroomBox = "(BC)128";

        /// <summary>On the cave once it has had its free dehydrator, so swapping back and forth doesn't make more of them.</summary>
        private const string CaveDehydrator = "K4rthus.StardewGCore/CaveDehydrator";

        private static readonly int[] CavePrices = { 0, 2500, 10000, 25000, 50000 };
        private static int CaveSwapPrice => CavePrices[Math.Clamp(Val(CavePrice, 0), 0, CavePrices.Length - 1)];

        private static int CaveNow => Context.IsWorldReady ? Game1.MasterPlayer.caveChoice.Value : 0;

        /// <summary>Swap the cave. Returns the message to show.</summary>
        internal static string SwapCave(int to)
        {
            if (!Context.IsWorldReady || !Context.IsMainPlayer)
                return "Only the host can change the farm cave.";
            if (CaveNow is not (CaveBats or CaveMushrooms))
                return "Demetrius hasn't set up your farm cave yet. He visits once you've earned enough.";
            if (CaveNow == to)
                return to == CaveBats ? "Your cave already has fruit bats." : "Your cave already grows mushrooms.";
            if (Game1.getLocationFromName("FarmCave") is not FarmCave cave)
                return "This farm has no farm cave.";
            if (Game1.eventUp || cave.farmers.Any())
                return "Everyone has to be out of the cave first.";
            int price = CaveSwapPrice;
            if (Game1.player.Money < price)
                return Tr.F($"You need {price}g to swap the cave.");

            int saved = to == CaveMushrooms ? SetUpMushrooms(cave) : TakeMushroomBoxes(cave);
            Game1.player.Money -= price;
            Game1.MasterPlayer.caveChoice.Value = to;
            cave.UpdateReadyFlag();

            string done = to == CaveBats ? "The fruit bats have moved in. They bring fruit overnight." : "The mushroom boxes are in.";
            if (saved == 0)
                return done;
            string what = to == CaveBats ? "The mushrooms that were ready are" : "What was in the way is";
            return Tr.F($"{done} {what} in your backpack, or in Mayor Lewis's Lost and Found box if it didn't fit.");
        }

        /// <summary>Remove the six boxes Demetrius placed (they can't be picked up by hand) and hand over the mushrooms in them.</summary>
        private static int TakeMushroomBoxes(FarmCave cave)
        {
            int saved = 0;
            cave.modData[CaveDehydrator] = "1"; // a mushroom cave came with one; it stays where it is, with whatever is inside
            foreach (var (tile, obj) in cave.objects.Pairs.ToList())
            {
                if (obj.QualifiedItemId != MushroomBox || obj.fragility.Value != 2)
                    continue;
                var inside = obj.heldObject.Value;
                obj.heldObject.Value = null;
                cave.objects.Remove(tile);
                if (inside != null)
                {
                    KeepSafe(inside);
                    saved++;
                }
            }
            return saved;
        }

        /// <summary>Place the six boxes, and the dehydrator the first time, on the game's own spots or the nearest free ones.</summary>
        private static int SetUpMushrooms(FarmCave cave)
        {
            int saved = 0;
            foreach (int y in new[] { 5, 7 })
            {
                foreach (int x in new[] { 4, 6, 8 })
                {
                    var box = ItemRegistry.Create<SObject>(MushroomBox);
                    box.fragility.Value = 2;
                    saved += PlaceInCave(cave, new Vector2(x, y), box);
                }
            }
            if (!cave.modData.ContainsKey(CaveDehydrator))
            {
                cave.modData[CaveDehydrator] = "1";
                saved += PlaceInCave(cave, new Vector2(10, 5), ItemRegistry.Create<SObject>("(BC)Dehydrator"));
            }
            return saved;
        }

        /// <summary>Put something on a cave tile. Fruit lying there is handed to the player; anything the player placed stays, and the nearest free tile is used.</summary>
        private static int PlaceInCave(FarmCave cave, Vector2 wanted, SObject thing)
        {
            int saved = 0;
            if (cave.objects.TryGetValue(wanted, out var there) && there.IsSpawnedObject)
            {
                cave.objects.Remove(wanted);
                there.IsSpawnedObject = false;
                KeepSafe(there);
                saved = 1;
            }
            var back = cave.map.Layers[0];
            var spots = new List<Vector2>();
            for (int x = 1; x < back.LayerWidth - 1; x++)
            {
                for (int y = 1; y < back.LayerHeight - 3; y++)
                    spots.Add(new Vector2(x, y));
            }
            foreach (var tile in spots.OrderBy(t => Vector2.DistanceSquared(t, wanted)))
            {
                if (cave.objects.ContainsKey(tile) || !cave.CanItemBePlacedHere(tile))
                    continue;
                cave.setObject(tile, thing);
                return saved;
            }
            if (thing.QualifiedItemId != MushroomBox) // no room at all: the dehydrator is yours anyway
            {
                KeepSafe(thing);
                saved++;
            }
            return saved;
        }

        /// <summary>Into the backpack, or the Lost and Found box when it's full.</summary>
        private static void KeepSafe(Item item)
        {
            var left = Game1.player.addItemToInventory(item);
            if (left == null)
                return;
            Game1.player.team.returnedDonations.Add(left);
            Game1.player.team.newLostAndFoundItems.Value = true;
        }

        private static IEnumerable<MenuOption> CaveSwapRows()
        {
            yield return new ActionsOption("farm.cave.swap", "Swap farm cave",
                ActionsOption.Do("Fruit bats", () => FarmActions.Notify(SwapCave(CaveBats)), "batFlap"),
                ActionsOption.Do("Mushrooms", () => FarmActions.Notify(SwapCave(CaveMushrooms)), "leafrustle"))
            {
                DynamicLabel = () => CaveNow switch
                {
                    CaveBats => "Swap farm cave (fruit bats)",
                    CaveMushrooms => "Swap farm cave (mushrooms)",
                    _ => "Swap farm cave",
                },
                Description = "Change what Demetrius set up in your farm cave, as often as you like. To fruit bats: the mushroom boxes go and you get the mushrooms in them; the dehydrator stays. To mushrooms: the six boxes come back, and a dehydrator if the cave never had one. Fruit and machines in the cave are kept. Stand outside the cave when you swap.",
                Keywords = "farm cave swap switch change bats mushrooms demetrius boxes dehydrator fruit",
                HostOnly = true,
                Available = () => CaveNow is CaveBats or CaveMushrooms,
                Icon = "caveswap",
            };
            yield return new ChoiceOption(CavePrice, "Cave swap price", new[] { "Free", "2,500g", "10,000g", "25,000g", "50,000g" },
                () => Math.Clamp(Val(CavePrice, 0), 0, CavePrices.Length - 1), v => Set(CavePrice, v))
            {
                Description = "What each cave swap costs you, if you'd rather earn it. Free unless you pick a price.",
                Keywords = "farm cave swap cost price gold",
                HostOnly = true,
                Icon = "caveprice",
            };
        }
    }
}
