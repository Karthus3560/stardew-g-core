using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.TerrainFeatures;
using StardewValley.Tools;
using ValleyTools.Framework;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Hold the key, drag a box, and the tool or item in your hand works every tile in it, one after another, from where you stand.</summary>
    internal sealed partial class HandyModule
    {
        private const string DragKey = "tools.dragbox";
        private const int MaxSide = 30;   // tiles
        private const int Pace = 4;       // ticks between two tiles
        private const int MaxHits = 60;   // on one tree, rock or boulder

        private static readonly PerScreen<bool> screenDragging = new();
        private static bool dragging { get => screenDragging.Value; set => screenDragging.Value = value; }
        private static readonly PerScreen<Point> screenDragFrom = new();
        private static Point dragFrom { get => screenDragFrom.Value; set => screenDragFrom.Value = value; }
        private static readonly PerScreen<Point> screenDragTo = new();
        private static Point dragTo { get => screenDragTo.Value; set => screenDragTo.Value = value; }
        private static readonly PerScreen<List<Vector2>> screenTodo = new(() => new List<Vector2>());
        private static List<Vector2> todo => screenTodo.Value;
        private static readonly PerScreen<GameLocation?> screenDragPlace = new();
        private static GameLocation? dragPlace { get => screenDragPlace.Value; set => screenDragPlace.Value = value; }
        private static readonly PerScreen<Item?> screenDragItem = new();
        private static Item? dragItem { get => screenDragItem.Value; set => screenDragItem.Value = value; }
        private static readonly PerScreen<int> screenDragTotal = new();
        private static int dragTotal { get => screenDragTotal.Value; set => screenDragTotal.Value = value; }
        private static readonly PerScreen<int> screenDragHits = new();
        private static int dragHits { get => screenDragHits.Value; set => screenDragHits.Value = value; }
        private static readonly PerScreen<int> screenDragWaits = new();
        private static int dragWaits { get => screenDragWaits.Value; set => screenDragWaits.Value = value; }

        /// <summary>A box is being worked: area tools keep to its tiles.</summary>
        internal static bool Working { get; private set; }

        internal static bool Busy => dragging || todo.Count > 0;

        /************ input ************/

        private static void DragPressed(ButtonPressedEventArgs e)
        {
            if (todo.Count > 0 && (e.Button is SButton.MouseRight or SButton.Escape || Mod.Config.DragKey.JustPressed()))
            {
                Mod.Helper.Input.Suppress(e.Button);
                StopDrag();
                return;
            }
            if (e.Button != SButton.MouseLeft || !On(DragKey) || dragging || !Mod.Config.DragKey.IsDown() || !Context.IsPlayerFree
                || Game1.player.UsingTool || Game1.player.isRidingHorse() || !CanWorkWith(Game1.player.CurrentItem))
                return;
            var ui = new Point(Game1.getMouseX(ui_scale: true), Game1.getMouseY(ui_scale: true));
            if (Game1.onScreenMenus.Any(m => m.isWithinBounds(ui.X, ui.Y)))
                return; // the toolbar and the clock stay clickable
            Mod.Helper.Input.Suppress(e.Button);
            StopDrag();
            dragging = true;
            dragPlace = Game1.currentLocation;
            dragItem = Game1.player.CurrentItem;
            dragFrom = dragTo = CursorTile;
        }

        private static Point CursorTile => new((Game1.viewport.X + Game1.getMouseX(ui_scale: false)) / 64, (Game1.viewport.Y + Game1.getMouseY(ui_scale: false)) / 64);

        /// <summary>The click we took from the game stays marked until the button is let go.</summary>
        private static bool ButtonHeld => Mod.Helper.Input.IsSuppressed(SButton.MouseLeft);

        private static void StopDrag()
        {
            dragging = false;
            todo.Clear();
            dragTotal = dragHits = dragWaits = 0;
        }

        private static Rectangle DragBox()
        {
            int x2 = Math.Clamp(dragTo.X, dragFrom.X - MaxSide + 1, dragFrom.X + MaxSide - 1), y2 = Math.Clamp(dragTo.Y, dragFrom.Y - MaxSide + 1, dragFrom.Y + MaxSide - 1);
            return new Rectangle(Math.Min(dragFrom.X, x2), Math.Min(dragFrom.Y, y2), Math.Abs(x2 - dragFrom.X) + 1, Math.Abs(y2 - dragFrom.Y) + 1);
        }

        private static bool Interrupted
            => !On(DragKey) || Game1.activeClickableMenu != null || Game1.eventUp || Game1.player.passedOut || !ReferenceEquals(Game1.currentLocation, dragPlace) || Game1.fadeToBlack
                || !ReferenceEquals(Game1.player.CurrentItem, dragItem);

        private static void UpdateDrag(uint ticks)
        {
            if (!Busy)
                return;
            if (Interrupted)
            {
                StopDrag();
                return;
            }
            if (dragging)
            {
                dragTo = CursorTile;
                if (!ButtonHeld)
                    StartWork(DragBox());
                return;
            }
            if (ticks % Pace == 0 && !Game1.paused && !Game1.player.UsingTool)
                WorkNext();
        }

        /// <summary>Row by row, back and forth, starting at the side nearest to the player.</summary>
        internal static void StartWork(Rectangle box)
        {
            StopDrag();
            dragPlace = Game1.currentLocation;
            dragItem = Game1.player.CurrentItem;
            var rows = Enumerable.Range(box.Y, box.Height);
            if (Game1.player.TilePoint.Y > box.Center.Y)
                rows = rows.Reverse();
            bool right = Game1.player.TilePoint.X <= box.Center.X;
            foreach (int y in rows)
            {
                var row = Enumerable.Range(box.X, box.Width).Select(x => new Vector2(x, y));
                todo.AddRange(right ? row : row.Reverse());
                right = !right;
            }
            dragTotal = todo.Count;
        }

        /************ work ************/

        private static bool CanWorkWith(Item? item) => item switch
        {
            Axe or Pickaxe or Hoe or WateringCan => true,
            MeleeWeapon weapon => weapon.isScythe(),
            Tool => false,
            SObject obj => !obj.bigCraftable.Value && obj is not StardewValley.Objects.Furniture,
            _ => false,
        };

        /// <summary>Things that may be put down over a whole area: seeds, saplings, fertilizer, floors, fences and grass.</summary>
        private static bool CanLay(SObject item)
            => item.Category is SObject.SeedsCategory or SObject.fertilizerCategory || item is Fence || SObject.isWildTreeSeed(item.QualifiedItemId)
                || item.QualifiedItemId is "(O)297" or "(O)BlueGrassStarter" || Flooring.GetFloorPathItemLookup().ContainsKey(item.ItemId) || item.IsFenceItem();

        private static void WorkNext()
        {
            var who = Game1.player;
            if (who.CurrentItem is Tool && who.Stamina <= 5f)
            {
                StopDrag();
                Game1.showRedMessage(Tr.T("Stopped: you're low on energy."));
                return;
            }
            Working = true;
            try
            {
                while (todo.Count > 0)
                {
                    var tile = todo[0];
                    switch (Work(Game1.currentLocation, tile, who))
                    {
                        case Step.Nothing:
                            todo.RemoveAt(0);
                            dragHits = 0;
                            continue;
                        case Step.Done:
                            todo.RemoveAt(0);
                            dragHits = 0;
                            break;
                        case Step.Again:
                            if (++dragHits >= MaxHits)
                            {
                                todo.RemoveAt(0);
                                dragHits = 0;
                            }
                            break;
                        case Step.Later: // a tree is still falling: come back for its stump
                            todo.RemoveAt(0);
                            if (++dragWaits < 400)
                                todo.Add(tile);
                            dragHits = 0;
                            break;
                        case Step.Stop:
                            StopDrag();
                            break;
                    }
                    return;
                }
                StopDrag();
            }
            finally
            {
                Working = false;
            }
        }

        private enum Step { Nothing, Done, Again, Later, Stop }

        private static Step Work(GameLocation location, Vector2 tile, Farmer who)
        {
            switch (who.CurrentItem)
            {
                case Axe or Pickaxe:
                    return Break(location, tile, (Tool)who.CurrentItem, who);
                case Hoe hoe:
                    if (location.terrainFeatures.ContainsKey(tile) || location.objects.TryGetValue(tile, out var spot) && spot.QualifiedItemId is not ("(O)590" or "(O)SeedSpot")
                        || !PowerFeatures.SafeForHoe(location, tile) || location.IsTileOccupiedBy(tile, CollisionMask.All & ~CollisionMask.Objects, CollisionMask.Characters | CollisionMask.Farmers)
                        || location.doesTileHaveProperty((int)tile.X, (int)tile.Y, "Diggable", "Back") == null && !FarmModule.CanTillHere(location, tile))
                        return Step.Nothing;
                    Use(hoe, location, tile, who);
                    return Step.Done;
                case WateringCan can:
                    var soil = location.GetHoeDirtAtTile(tile);
                    if (soil == null || soil.state.Value != HoeDirt.dry)
                        return Step.Nothing;
                    if (can.WaterLeft <= 0 && !can.IsBottomless && !S.InfiniteWater)
                    {
                        Game1.showRedMessage(Game1.content.LoadString("Strings\\StringsFromCSFiles:WateringCan.cs.14335"));
                        return Step.Stop;
                    }
                    Use(can, location, tile, who);
                    return Step.Done;
                case MeleeWeapon scythe:
                    return Cut(location, tile, scythe, who);
                case SObject item:
                    return Lay(location, tile, item, who);
                default:
                    return Step.Stop;
            }
        }

        private static void Use(Tool tool, GameLocation location, Vector2 tile, Farmer who)
        {
            int power = who.toolPower.Value;
            who.toolPower.Value = 0;
            tool.lastUser = who;
            tool.swingTicker++; // logs and boulders count one hit per swing
            try
            {
                Patches.WhileChaining(() => tool.DoFunction(location, (int)tile.X * 64 + 32, (int)tile.Y * 64 + 32, 1, who));
            }
            finally
            {
                who.toolPower.Value = power;
            }
        }

        /// <summary>Axe: trees, stumps, logs and twigs. Pickaxe: stones, ore and boulders. Never fruit trees, tapped trees or things someone placed.</summary>
        private static Step Break(GameLocation location, Vector2 tile, Tool tool, Farmer who)
        {
            bool axe = tool is Axe;
            Func<float>? health = null;
            if (location.objects.TryGetValue(tile, out var obj))
            {
                if (obj.owner.Value != 0 || location.terrainFeatures.ContainsKey(tile) || !(axe ? obj.IsTwig() : obj.IsBreakableStone()))
                    return Step.Nothing;
                health = () => location.objects.TryGetValue(tile, out var now) && ReferenceEquals(now, obj) ? obj.MinutesUntilReady : -1;
            }
            else if (axe && location.terrainFeatures.TryGetValue(tile, out var feature))
            {
                if (feature is not Tree tree || tree.tapped.Value)
                    return Step.Nothing;
                if (tree.falling.Value)
                    return Step.Later;
                health = () => location.terrainFeatures.TryGetValue(tile, out var now) && ReferenceEquals(now, tree) ? tree.health.Value + (tree.stump.Value ? 0 : 100) : -1;
            }
            else if (location.resourceClumps.FirstOrDefault(c => c.occupiesTile((int)tile.X, (int)tile.Y)) is { } clump && clump is not GiantCrop
                && axe == (clump.parentSheetIndex.Value is ResourceClump.stumpIndex or ResourceClump.hollowLogIndex) && (S.IgnoreToolTier || tool.UpgradeLevel >= LevelFor(clump)))
                health = () => location.resourceClumps.Contains(clump) ? clump.health.Value : -1;
            if (health == null)
                return Step.Nothing;

            float before = health();
            Use(tool, location, tile, who);
            float after = health();
            if (after < 0)
                return Step.Done;
            return Math.Abs(after - before) < 0.001f && dragHits >= 2 ? Step.Nothing : Step.Again; // too weak a tool leaves it alone after a few tries
        }

        /// <summary>The tool level a log or boulder needs; below it the game only shows a message.</summary>
        private static int LevelFor(ResourceClump clump) => clump.parentSheetIndex.Value switch
        {
            ResourceClump.stumpIndex => 1,
            ResourceClump.hollowLogIndex or ResourceClump.boulderIndex => 2,
            ResourceClump.meteoriteIndex or ResourceClump.quarryBoulderIndex => 3,
            _ => 0,
        };

        private static Step Cut(GameLocation location, Vector2 tile, MeleeWeapon scythe, Farmer who)
        {
            scythe.lastUser = who;
            if (location.objects.TryGetValue(tile, out var obj))
            {
                if (!obj.IsWeeds() || !obj.performToolAction(scythe))
                    return Step.Nothing;
                location.objects.Remove(tile);
                return Step.Done;
            }
            if (!location.terrainFeatures.TryGetValue(tile, out var feature))
                return Step.Nothing;
            if (feature is Grass grass)
            {
                if (PowerFeatures.SkipGrassOn)
                    return Step.Nothing;
                if (grass.performToolAction(scythe, 0, tile))
                {
                    location.terrainFeatures.Remove(tile);
                    return Step.Done;
                }
                return Step.Again;
            }
            if (feature is not HoeDirt { crop: { } crop } dirt)
                return Step.Nothing;
            if (crop.dead.Value || dirt.readyForHarvest() && (crop.GetHarvestMethod() == StardewValley.GameData.Crops.HarvestMethod.Scythe || scythe.ItemId == "66"))
            {
                dirt.performToolAction(scythe, 0, tile);
                return Step.Done;
            }
            if (dirt.readyForHarvest() && S.ScytheHarvestAll)
            {
                if (crop.harvest((int)tile.X, (int)tile.Y, dirt, null, isForcedScytheHarvest: true))
                    dirt.destroyCrop(showAnimation: true);
                return Step.Done;
            }
            return Step.Nothing;
        }

        private static Step Lay(GameLocation location, Vector2 tile, SObject item, Farmer who)
        {
            if (location.objects.TryGetValue(tile, out var machine) && machine.GetMachineData() != null)
            {
                if (machine.heldObject.Value != null || machine.MinutesUntilReady > 0)
                    return Step.Nothing;
                who.ignoreItemConsumptionThisFrame = false;
                bool give = machine.performObjectDropInAction(item, probe: false, who, returnFalseIfItemConsumed: true);
                if (give && !who.ignoreItemConsumptionThisFrame)
                    who.reduceActiveItemByOne();
                return machine.heldObject.Value != null || give ? Step.Done : Step.Nothing;
            }
            if (!CanLay(item) || Utility.isPlacementForbiddenHere(location) || !item.isPlaceable() || !item.canBePlacedHere(location, tile))
                return Step.Nothing;
            if (!item.placementAction(location, (int)tile.X * 64 + 32, (int)tile.Y * 64 + 32, who))
                return Step.Nothing;
            if (!ItemsModule.KeepsSeed(item))
                who.reduceActiveItemByOne();
            return Step.Done;
        }

        /************ drawing ************/

        private static void DrawDrag(SpriteBatch b)
        {
            if (!Busy || !ReferenceEquals(Game1.currentLocation, dragPlace))
                return;
            if (!dragging)
            {
                foreach (var tile in todo)
                {
                    var at = Game1.GlobalToLocal(Game1.viewport, tile * 64f);
                    if (at.X > -64 && at.Y > -64 && at.X < Game1.viewport.Width && at.Y < Game1.viewport.Height)
                        Ui.Fill(b, new Rectangle((int)at.X, (int)at.Y, 64, 64), Color.White * 0.12f);
                }
                return;
            }
            var box = DragBox();
            var corner = Game1.GlobalToLocal(Game1.viewport, new Vector2(box.X, box.Y) * 64f);
            var area = new Rectangle((int)corner.X, (int)corner.Y, box.Width * 64, box.Height * 64);
            Ui.Fill(b, area, Color.White * 0.18f);
            foreach (var edge in new[] { new Rectangle(area.X, area.Y, area.Width, 4), new Rectangle(area.X, area.Bottom - 4, area.Width, 4), new Rectangle(area.X, area.Y, 4, area.Height), new Rectangle(area.Right - 4, area.Y, 4, area.Height) })
                Ui.Fill(b, edge, Color.White * 0.9f);
            string text = $"{box.Width} x {box.Height}";
            Utility.drawTextWithShadow(b, text, Game1.dialogueFont, new Vector2(Math.Max(8, area.Center.X - Game1.dialogueFont.MeasureString(text).X / 2f), Math.Max(8, area.Y - 56)), Color.White);
        }

        private IEnumerable<MenuOption> DragRows()
        {
            yield return new ToggleOption(DragKey, "Drag a box to work", () => On(DragKey), v => Set(DragKey, v))
            {
                DynamicLabel = () => Tr.F($"Drag a box to work ({Mod.Config.DragKey})"),
                Description = Tr.F($"Hold the key and drag with the left button: the axe, pickaxe, hoe, watering can or scythe in your hand works every tile in the box, up to {MaxSide} by {MaxSide}, from where you stand. Seeds, saplings, fertilizer, floors and fences are laid down, and machines are filled with what you hold. Normal energy, drops and XP. Fruit trees, tapped trees and things you placed are never broken. Right-click or the key again stops it."),
                Keywords = "drag area box select tool hoe water chop mine plant fertilize floor fill machines",
                Icon = IconOr("dragbox", "hoe"),
            };
        }
    }
}
