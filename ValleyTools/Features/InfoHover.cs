using System;
using System.Collections.Generic;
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
                this.DescribeMachine(obj);
        }

        /************ crops ************/

        private void DescribeCrop(HoeDirt dirt)
        {
            var crop = dirt.crop;
            this.hoverTitle = CropName(crop);
            var lines = new List<string>();
            if (crop.dead.Value)
            {
                lines.Add("Dead");
            }
            else
            {
                int days = DaysUntilReady(crop);
                lines.Add(days <= 0 ? "Ready" : days == 1 ? "Ready tomorrow" : $"Ready in {days} days");
                var data = crop.GetData();
                if (data == null || data.NeedsWatering)
                    lines.Add(dirt.isWatered() ? "Watered today" : "Not watered today");
                if (data != null && data.RegrowDays > 0)
                    lines.Add($"Regrows every {data.RegrowDays} day{(data.RegrowDays == 1 ? "" : "s")}");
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
            return string.IsNullOrWhiteSpace(name) ? "Crop" : name;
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
        }

        private static string TimeLeft(SObject machine)
        {
            if (machine.readyForHarvest.Value || machine.MinutesUntilReady <= 0)
                return "Ready";
            if (machine is Cask cask && cask.agingRate.Value > 0)
            {
                int days = (int)Math.Ceiling(cask.daysToMature.Value / cask.agingRate.Value);
                return days <= 1 ? "Iridium quality tomorrow" : $"Iridium quality in {days} days";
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
                return "Tomorrow";
            int after = minutes - untilMorning;
            int day = 1 + (after - 1) / 1600;
            if (after - (day - 1) * 1600 > 1200)
                day++;
            return day == 1 ? "Tomorrow" : $"In {day} days";
        }
    }
}
