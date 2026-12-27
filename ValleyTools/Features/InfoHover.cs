using ValleyTools.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Info page: crop and machine tooltips in the world.</summary>
    internal sealed partial class InfoModule
    {
        /// <summary>Tooltip for the tile under the cursor; rebuilt when the tile changes and twice a second.</summary>
        private string? hoverTitle;
        private string? hoverText;
        private Vector2 hoverTile = new(-1, -1);
        private GameLocation? hoverLocation;

        private void UpdateHover(uint ticks)
        {
            if (!Context.IsPlayerFree || Game1.eventUp || Game1.currentLocation == null)
            {
                this.hoverTitle = this.hoverText = null;
                return;
            }
            var cursor = Mod.Helper.Input.GetCursorPosition();
            Vector2 tile = Game1.wasMouseVisibleThisFrame ? cursor.Tile : cursor.GrabTile;
            if (tile == this.hoverTile && ReferenceEquals(Game1.currentLocation, this.hoverLocation) && ticks % 30 != 0)
                return;
            this.hoverTile = tile;
            this.hoverLocation = Game1.currentLocation;
            this.hoverTitle = this.hoverText = null;
            this.SafeDraw("hover lookup", () => this.LookUp(Game1.currentLocation, tile));
        }

        private void DrawHover(SpriteBatch b)
        {
            if (this.hoverTitle == null || !Context.IsPlayerFree || Game1.eventUp)
                return;
            this.SafeDraw("hover tooltip", () => IClickableMenu.drawHoverText(b, this.hoverText ?? "", Game1.smallFont, boldTitleText: this.hoverTitle));
        }

        private void LookUp(GameLocation location, Vector2 tile)
        {
            location.objects.TryGetValue(tile, out SObject? obj);
            // big craftables are two tiles tall: pointing at the top half means the object is one tile lower
            if (obj == null && location.objects.TryGetValue(tile + new Vector2(0, 1), out var below) && below.bigCraftable.Value)
                obj = below;

            if (On(KeyCrops))
            {
                HoeDirt? dirt = obj is IndoorPot pot ? pot.hoeDirt.Value
                    : location.terrainFeatures.TryGetValue(tile, out var feature) ? feature as HoeDirt
                    : null;
                if (dirt?.crop != null)
                {
                    this.DescribeCrop(dirt);
                    return;
                }
            }

            if (On(KeyMachines) && obj != null && obj is not IndoorPot)
            {
                this.DescribeMachine(obj);
                if (this.hoverTitle != null)
                    return;
            }

            if (On(KeyTrash) && TrashCanAt(location, tile) is { } canId)
            {
                this.DescribeTrashCan(location, canId);
                return;
            }

            if (Val(KeyTrees, 1) != 0)
            {
                Bush? potBush = (obj as IndoorPot)?.bush.Value;
                if (potBush != null)
                    this.DescribeBush(potBush);
                else if (location.terrainFeatures.TryGetValue(tile, out var tf) && tf is FruitTree fruit)
                    this.DescribeFruitTree(fruit);
                else if (location.terrainFeatures.TryGetValue(tile, out tf) && tf is Tree tree)
                    this.DescribeTree(tree);
                else
                {
                    var spot = new Rectangle((int)tile.X * 64 + 32, (int)tile.Y * 64 + 32, 1, 1);
                    foreach (var feature in location.largeTerrainFeatures)
                    {
                        if (feature is Bush bush && feature.getBoundingBox().Intersects(spot))
                        {
                            this.DescribeBush(bush);
                            break;
                        }
                    }
                }
            }
        }

        /************ prices ************/

        private static bool ShowPrices => Val(KeyPrices, 1) != 0;

        /// <summary>"Sells for 120g" for one of the item, with your professions counted; null if it can't be sold.</summary>
        private static string? PriceLine(string? itemId, int stack = 1)
        {
            if (!ShowPrices || string.IsNullOrWhiteSpace(itemId))
                return null;
            try
            {
                if (ItemRegistry.Create(itemId, 1, allowNull: true) is not SObject item)
                    return null;
                int each = item.sellToStorePrice();
                if (each <= 0)
                    return null;
                return stack > 1 ? Tr.F($"Sells for {each}g each ({each * stack}g)") : Tr.F($"Sells for {each}g");
            }
            catch
            {
                return null;
            }
        }

        /************ trees and bushes ************/

        private static readonly string[] TreeStages = { "Seed", "Sprout", "Sapling", "Bush", "Young tree", "Tree" };

        private void DescribeTree(Tree tree)
        {
            string? seedId = null;
            try
            {
                seedId = tree.GetData()?.SeedItemId;
            }
            catch
            {
                // modded tree without data
            }
            string seedName = seedId != null ? ItemRegistry.GetData(seedId)?.DisplayName ?? "" : "";
            this.hoverTitle = tree.treeType.Value switch
            {
                Tree.bushyTree => Tr.T("Oak tree"),
                Tree.leafyTree => Tr.T("Maple tree"),
                Tree.pineTree => Tr.T("Pine tree"),
                Tree.mahoganyTree => Tr.T("Mahogany tree"),
                Tree.mushroomTree => Tr.T("Mushroom tree"),
                Tree.palmTree or Tree.palmTree2 => Tr.T("Palm tree"),
                _ => seedName.Length > 0 ? Tr.F($"Tree ({seedName})") : Tr.T("Tree"),
            };
            var lines = new List<string>();
            if (tree.stump.Value)
                lines.Add(Tr.T("Stump"));
            else
            {
                int stage = Math.Clamp(tree.growthStage.Value, 0, TreeStages.Length - 1);
                lines.Add(stage >= Tree.treeStage ? Tr.T("Fully grown") : Tr.F($"{TreeStages[stage]} (stage {stage + 1} of {Tree.treeStage + 1})"));
                if (tree.fertilized.Value)
                    lines.Add(Tr.T("Fertilized"));
                if (tree.tapped.Value)
                    lines.Add(Tr.T("Tapped"));
                if (tree.hasSeed.Value && stage >= Tree.treeStage)
                    lines.Add(Tr.T("Has a seed to shake"));
            }
            this.hoverText = string.Join("\n", lines);
        }

        private void DescribeFruitTree(FruitTree tree)
        {
            string? sapling = ItemRegistry.GetData("(O)" + tree.treeId.Value)?.DisplayName;
            string? fruitId = null;
            try
            {
                fruitId = tree.GetData()?.Fruit?.FirstOrDefault()?.ItemId;
            }
            catch
            {
                // modded tree without data
            }
            string? fruitName = fruitId != null ? ItemRegistry.GetData(fruitId)?.DisplayName : null;
            this.hoverTitle = fruitName != null ? Tr.F($"{fruitName} tree") : sapling?.Replace(" Sapling", " tree") ?? Tr.T("Fruit tree");
            var lines = new List<string>();
            if (tree.stump.Value)
                lines.Add(Tr.T("Stump"));
            else
            {
                int days = tree.daysUntilMature.Value;
                if (tree.growthStage.Value < FruitTree.treeStage && days > 0)
                    lines.Add(days == 1 ? Tr.T("Mature tomorrow") : Tr.F($"Mature in {days} days"));
                else
                {
                    // fruit gets better each year after the tree matures
                    int age = -Math.Min(0, days);
                    string quality = age >= 336 ? "Iridium" : age >= 224 ? "Gold" : age >= 112 ? "Silver" : "Normal";
                    int next = age >= 336 ? 0 : 112 - age % 112;
                    lines.Add(next > 0 ? Tr.F($"{quality} fruit ({next} days to the next quality)") : Tr.F($"{quality} fruit"));
                    lines.Add(tree.fruit.Count > 0 ? Tr.F($"{tree.fruit.Count} fruit on the tree") : tree.IsInSeasonHere() ? Tr.T("In season") : Tr.T("Out of season"));
                }
                string? price = PriceLine(fruitId);
                if (price != null)
                    lines.Add(price);
            }
            this.hoverText = string.Join("\n", lines);
        }

        private const string CustomBushKey = "furyx639.CustomBush/Id";

        private void DescribeBush(Bush bush)
        {
            // only planted bushes: tea and modded bushes that work like it; wild berry bushes are left out
            if (bush.size.Value != Bush.greenTeaBush)
                return;
            bool custom = bush.modData.TryGetValue(CustomBushKey, out string? customId) && !string.IsNullOrWhiteSpace(customId);
            string name = Tr.T("Tea bush");
            string? productId = "(O)815";
            if (custom)
            {
                name = ItemRegistry.GetData(customId)?.DisplayName ?? TeleportFeatures.Prettify(customId!);
                productId = null;
            }
            this.hoverTitle = name;
            var lines = new List<string>();
            int age = bush.getAge();
            if (!custom && age < 20)
                lines.Add(20 - age == 1 ? Tr.T("Mature tomorrow") : Tr.F($"Mature in {20 - age} days"));
            else if (bush.tileSheetOffset.Value == 1)
                lines.Add(Tr.T("Ready to pick"));
            else if (!custom)
                lines.Add(bush.IsSheltered() || bush.Location?.IsGreenhouse == true ? Tr.T("Leaves on days 22-28 (any season here)") : Tr.T("Leaves on days 22-28"));
            else
                lines.Add(Tr.F($"{age} days old"));
            string? price = PriceLine(productId);
            if (price != null)
                lines.Add(price);
            this.hoverText = string.Join("\n", lines);
        }

        /************ crops ************/

        private void DescribeCrop(HoeDirt dirt)
        {
            var crop = dirt.crop;
            this.hoverTitle = CropName(crop);
            var lines = new List<string>();
            if (crop.dead.Value)
            {
                lines.Add(Tr.T("Dead"));
            }
            else
            {
                int days = DaysUntilReady(crop);
                lines.Add(days <= 0 ? Tr.T("Ready") : days == 1 ? Tr.T("Ready tomorrow") : Tr.F($"Ready in {days} days"));
                var data = crop.GetData();
                if (data == null || data.NeedsWatering)
                    lines.Add(dirt.isWatered() ? Tr.T("Watered today") : Tr.T("Not watered today"));
                if (data != null && data.RegrowDays > 0)
                    lines.Add(Tr.F($"Regrows every {data.RegrowDays} day{(data.RegrowDays == 1 ? "" : "s")}"));
                string? price = PriceLine(crop.forageCrop.Value ? null : crop.indexOfHarvest.Value);
                if (price != null)
                    lines.Add(price);
            }
            this.hoverText = string.Join("\n", lines);
        }

        private static string CropName(Crop crop)
        {
            string? id = crop.indexOfHarvest.Value;
            if (crop.forageCrop.Value)
                id = crop.whichForageCrop.Value == "2" ? "(O)829" : "(O)399";
            string? name = string.IsNullOrWhiteSpace(id) ? null : ItemRegistry.GetData(id)?.DisplayName;
            if (string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(crop.netSeedIndex.Value))
                name = ItemRegistry.GetData(crop.netSeedIndex.Value)?.DisplayName;
            return string.IsNullOrWhiteSpace(name) ? Tr.T("Crop") : name;
        }

        /// <summary>Days until harvest, mirroring the game's own growth rules (0 = ready now).</summary>
        private static int DaysUntilReady(Crop crop)
        {
            var phases = crop.phaseDays;
            int last = phases.Count - 1;
            if (crop.currentPhase.Value >= last)
                return crop.fullyGrown.Value ? Math.Max(0, crop.dayOfCurrentPhase.Value) : 0;
            int days = 0;
            for (int i = crop.currentPhase.Value; i < last; i++)
                days += Math.Max(0, phases[i]);
            return Math.Max(1, days - crop.dayOfCurrentPhase.Value);
        }

        /************ machines ************/

        private void DescribeMachine(SObject machine)
        {
            var product = machine.heldObject.Value;
            if (product == null || product is Chest || !(machine.bigCraftable.Value || machine is CrabPot))
                return;
            this.hoverTitle = machine.DisplayName;
            string what = product.Stack > 1 ? $"{product.DisplayName} x{product.Stack}" : product.DisplayName;
            this.hoverText = what + "\n" + TimeLeft(machine);
            string? price = PriceLine(product.QualifiedItemId, product.Stack);
            if (price != null && product.Quality == 0)
                this.hoverText += "\n" + price;
        }

        private static string TimeLeft(SObject machine)
        {
            if (machine.readyForHarvest.Value || machine.MinutesUntilReady <= 0)
                return Tr.T("Ready");
            if (machine is Cask cask && cask.agingRate.Value > 0)
            {
                int days = (int)Math.Ceiling(cask.daysToMature.Value / cask.agingRate.Value);
                return days <= 1 ? Tr.T("Iridium quality tomorrow") : Tr.F($"Iridium quality in {days} days");
            }

            int minutes = machine.MinutesUntilReady;
            int leftToday = Utility.ConvertTimeToMinutes(2600) - Utility.ConvertTimeToMinutes(Game1.timeOfDay);
            if (minutes <= leftToday)
            {
                int h = minutes / 60, m = minutes % 60;
                return h == 0 ? $"{m}m" : m == 0 ? $"{h}h" : $"{h}h {m}m";
            }
            // game days are 1600 minutes long here (the night counts 400 minutes, from 2am to 6am)
            int untilMorning = Utility.CalculateMinutesUntilMorning(Game1.timeOfDay);
            if (minutes <= untilMorning)
                return Tr.T("Tomorrow");
            int after = minutes - untilMorning;
            int day = 1 + (after - 1) / 1600;
            if (after - (day - 1) * 1600 > 1200)
                day++;
            return day == 1 ? Tr.T("Tomorrow") : Tr.F($"In {day} days");
        }
    }
}
