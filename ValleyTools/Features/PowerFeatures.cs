using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.GameData.Crops;
using StardewValley.Monsters;
using StardewValley.TerrainFeatures;
using StardewValley.Tools;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>The "super powers": tool, reach/aura, combat and movement.</summary>
    internal static class PowerFeatures
    {
        private static readonly string[] AreaNames = { "Normal", "3 x 3", "5 x 5", "7 x 7", "9 x 9" };
        private static CheatSettings S => ModEntry.Instance.Config.Cheats;

        /// <summary>Scythe sweeps leave grass standing.</summary>
        internal const string KeySkipGrass = "tools.skipgrass";
        /// <summary>Artifact and seed spots can be dug without a hoe (scythe sweep or action button).</summary>
        internal const string KeyDigNoHoe = "tools.dignohoe";

        private static bool SkipGrass => S.Get(KeySkipGrass) != 0;
        internal static bool SkipGrassOn => SkipGrass;
        private static bool DigNoHoe => S.Get(KeyDigNoHoe) != 0;

        private static int lastSweepTick = -100;
        private static bool noClipApplied;

        /************ every tick ************/

        public static void Update(uint ticks)
        {
            var s = S;
            var player = Game1.player;
            var location = Game1.currentLocation;
            if (player == null || location == null)
                return;

            if (chainStumps.Count > 0)
                Patches.WhileChaining(ClearChainStumps);
            AutoWork.Update(ticks);

            // infinite water
            if (s.InfiniteWater && player.CurrentTool is WateringCan can && can.WaterLeft < can.waterCanMax)
                can.WaterLeft = can.waterCanMax;

            // no-clip
            if (s.NoClip && !Game1.eventUp)
            {
                player.ignoreCollisions = true;
                noClipApplied = true;
                // never walk off the edge of the map
                var map = player.currentLocation?.Map?.Layers[0];
                if (map != null)
                {
                    float maxX = map.LayerWidth * 64f - 64f, maxY = map.LayerHeight * 64f - 64f;
                    var pos = player.Position;
                    if (pos.X < 0 || pos.Y < 0 || pos.X > maxX || pos.Y > maxY)
                        player.Position = new Vector2(Math.Clamp(pos.X, 0, maxX), Math.Clamp(pos.Y, 0, maxY));
                }
            }
            else if (noClipApplied)
            {
                player.ignoreCollisions = false;
                noClipApplied = false;
            }

            // watering aura (twice a second)
            if (s.WaterAura > 0 && ticks % 30 == 0)
            {
                foreach (var tile in Circle(player.Tile, s.WaterAura))
                {
                    var dirt = location.GetHoeDirtAtTile(tile);
                    if (dirt != null && dirt.state.Value == 0)
                        dirt.state.Value = 1;
                }
            }

            // growth aura (every 2 seconds, one day of growth for watered crops)
            if (s.GrowthAura > 0 && ticks % 120 == 0)
            {
                bool grew = false;
                foreach (var tile in Circle(player.Tile, s.GrowthAura))
                {
                    // wild trees grow one stage at a time, like a day passing
                    if (FarmActions.GrowWildTrees && location.terrainFeatures.TryGetValue(tile, out var tf) && tf is Tree wild
                        && !wild.stump.Value && wild.growthStage.Value < Tree.treeStage)
                    {
                        wild.growthStage.Value++;
                        grew = true;
                        continue;
                    }
                    if (!FarmActions.GrowCrops)
                        continue;
                    var dirt = location.GetHoeDirtAtTile(tile);
                    if (dirt?.crop == null || dirt.crop.dead.Value || dirt.readyForHarvest())
                        continue;
                    dirt.crop.newDay(dirt.isWatered() ? 1 : 0);
                    grew = true;
                    if (Game1.random.NextDouble() < 0.35)
                        location.temporarySprites.Add(new TemporaryAnimatedSprite(10, tile * 64f, Color.LimeGreen * 0.8f, 6, false, 60f) { scale = 0.6f });
                }
                if (grew)
                    Game1.playSound("leafrustle");
            }
        }

        public static IEnumerable<Vector2> Circle(Vector2 center, int radius)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dy = -radius; dy <= radius; dy++)
                {
                    if (dx * dx + dy * dy <= radius * radius + radius)
                        yield return new Vector2(center.X + dx, center.Y + dy);
                }
            }
        }

        /************ tools ************/

        /// <summary>Extra hoe tiles must be empty dirt (or dig spots) so a big hoe never breaks placed things or saplings.</summary>
        public static bool SafeForHoe(GameLocation location, Vector2 tile)
        {
            if (location.objects.TryGetValue(tile, out var obj))
                return obj.QualifiedItemId is "(O)590" or "(O)SeedSpot";
            if (location.terrainFeatures.TryGetValue(tile, out var feature))
                return feature is HoeDirt;
            return !location.resourceClumps.Any(c => c.occupiesTile((int)tile.X, (int)tile.Y));
        }

        public static void ScytheSweep(MeleeWeapon tool, GameLocation location, Farmer who)
        {
            var s = S;
            if (!tool.isScythe() || who == null || !who.IsLocalPlayer || location == null)
                return;
            if (Game1.ticks - lastSweepTick < 15)
                return; // DoDamage runs several times per swing
            lastSweepTick = Game1.ticks;

            int radius = Math.Max(1, s.ScytheRadius);
            AutoWork.AfterSweep(location, who, radius);
            if (s.ScytheRadius <= 0 && !s.ScytheHarvestAll)
                return;
            foreach (var tile in Circle(who.Tile, radius))
            {
                if (location.terrainFeatures.TryGetValue(tile, out var feature))
                {
                    if (feature is HoeDirt dirt && dirt.crop != null && s.ScytheHarvestAll && dirt.readyForHarvest() && dirt.crop.GetHarvestMethod() != HarvestMethod.Scythe)
                    {
                        if (dirt.crop.harvest((int)tile.X, (int)tile.Y, dirt, null, isForcedScytheHarvest: true))
                            dirt.destroyCrop(showAnimation: true);
                    }
                    else if (s.ScytheHarvestAll && feature is Bush bush && bush.readyForHarvest())
                        ShakeBush(bush, tile);
                    else if (((feature is Grass && !SkipGrass) || feature is HoeDirt) && feature.performToolAction(tool, 0, tile))
                        location.terrainFeatures.Remove(tile);
                }

                if (location.objects.TryGetValue(tile, out var obj))
                {
                    if (obj.IsWeeds())
                    {
                        if (obj.performToolAction(tool))
                            location.objects.Remove(tile);
                    }
                    else if (IsDigSpot(obj))
                    {
                        if (DigNoHoe)
                            DigSpot(location, obj, who);
                    }
                    else if (s.ScytheHarvestAll && IsPickupForage(obj))
                    {
                        bool forage = obj.isForage();
                        obj.Quality = location.GetHarvestSpawnedObjectQuality(who, forage, tile);
                        SpecialsModule.MakeDrops(() => Game1.createItemDebris(obj, tile * 64f + new Vector2(32, 32), -1, location));
                        if (forage)
                            location.OnHarvestedForage(who, obj);
                        location.objects.Remove(tile);
                    }
                }
            }

            // berry, tea and modded bushes (large ones sit in their own list)
            if (s.ScytheHarvestAll)
            {
                var near = new HashSet<Vector2>(Circle(who.Tile, radius));
                foreach (var feature in location.largeTerrainFeatures.ToList())
                {
                    if (feature is Bush bush && bush.readyForHarvest() && near.Contains(bush.Tile))
                        ShakeBush(bush, bush.Tile);
                }
            }
        }

        public static bool IsDigSpot(SObject? obj) => obj?.QualifiedItemId is "(O)590" or "(O)SeedSpot";

        /// <summary>Spawned things you could pick up by hand: tagged forage, but also modded forage with other categories. Stones, weeds, twigs, dig spots and placed things are left alone.</summary>
        internal static bool IsPickupForage(SObject obj)
        {
            if (!obj.IsSpawnedObject || obj.bigCraftable.Value || obj is StardewValley.Objects.Chest || obj.questItem.Value)
                return false;
            if (obj.isForage())
                return true;
            return obj.Type is not ("Litter" or "Crafting") && !obj.IsBreakableStone() && !obj.IsWeeds() && !obj.IsTwig() && !IsDigSpot(obj)
                && obj.Category != SObject.litterCategory;
        }

        /// <summary>Shake a ripe bush like the action button does (its own drops, modded bushes included).</summary>
        internal static void ShakeBush(Bush bush, Vector2 tile)
        {
            if (bush.townBush.Value || !bush.inBloom())
                return;
            bush.shake(tile, doEvenIfStillShaking: true);
        }

        /// <summary>Dig an artifact or seed spot exactly as a hoe swing would (same loot, xp and stats).</summary>
        public static void DigSpot(GameLocation location, SObject spot, Farmer who)
        {
            var hoe = ItemRegistry.Create<Hoe>("(T)Hoe");
            hoe.lastUser = who;
            spot.performToolAction(hoe);
        }

        /// <summary>Action button on an artifact or seed spot within reach: dig it without a hoe.</summary>
        public static bool DigByHand(Vector2 tile)
        {
            var player = Game1.player;
            var location = player?.currentLocation;
            if (player == null || location == null || !DigNoHoe)
                return false;
            if (!location.objects.TryGetValue(tile, out var obj) || !IsDigSpot(obj))
                return false;
            float reach = Math.Max(1.5f, S.ReachTiles + 1.5f);
            if (Vector2.Distance(player.Tile, tile) > reach)
                return false;
            DigSpot(location, obj, player);
            return true;
        }

        /// <summary>Trees felled by Chain chop whose stump still has to go: a stump can only be cleared once its tree has landed.</summary>
        private static readonly Dictionary<Tree, (GameLocation Location, Vector2 Tile, Tool Tool, int Day, int Tick)> chainStumps = new();

        /// <summary>Clear the stumps Chain chop left, each with a normal axe hit so drops and XP are the game's own.</summary>
        private static void ClearChainStumps()
        {
            int budget = 8;
            foreach (var (tree, job) in chainStumps.ToArray())
            {
                if (job.Day != Game1.Date.TotalDays)
                {
                    chainStumps.Remove(tree);
                    continue;
                }
                if (job.Location != Game1.currentLocation)
                    continue; // trees only fall while you're there: carry on when you're back
                if (!job.Location.terrainFeatures.TryGetValue(job.Tile, out var there) || there != tree || tree.health.Value <= -99f || tree.tapped.Value)
                {
                    chainStumps.Remove(tree);
                    continue;
                }
                if (tree.falling.Value)
                    continue;
                if (!tree.stump.Value)
                {
                    // the tree you're chopping yourself, not down yet: forget it if you walk away from it
                    if (Game1.ticks - job.Tick > 600)
                        chainStumps.Remove(tree);
                    continue;
                }
                if (budget-- <= 0)
                    return;
                chainStumps.Remove(tree);
                tree.health.Value = 1f;
                if (tree.performToolAction(job.Tool, 0, job.Tile))
                    job.Location.terrainFeatures.Remove(job.Tile);
            }
        }

        private const string KeyChopCount = "tools.chain.count";
        private const string KeyChopRange = "tools.chain.range";
        private const string KeyChopStumps = "tools.chain.stumps";
        private const string KeyChopGap = "tools.chain.gap";

        public static void ChainChop(Tree origin, Tool tool, Vector2 originTile)
        {
            // the limit counts the tree you hit too
            int cap = Math.Max(1, S.Get(KeyChopCount, ChainBreak.DefaultCount)) - 1;
            int range = S.Get(KeyChopRange, ChainBreak.RangeNoLimit);
            if (range >= ChainBreak.RangeNoLimit)
                range = int.MaxValue;
            bool stumps = S.Get(KeyChopStumps, 1) != 0;
            int gap = Math.Clamp(S.Get(KeyChopGap, 2), 1, 6);
            var location = origin.Location ?? Game1.currentLocation;
            if (stumps && !origin.tapped.Value)
                chainStumps[origin] = (location, originTile, tool, Game1.Date.TotalDays, Game1.ticks);
            var visited = new HashSet<Vector2> { originTile };
            var queue = new Queue<Vector2>();
            queue.Enqueue(originTile);
            var targets = new List<(Tree Tree, Vector2 Tile)>();

            while (queue.Count > 0 && targets.Count < cap)
            {
                var current = queue.Dequeue();
                for (int dx = -gap; dx <= gap; dx++)
                {
                    for (int dy = -gap; dy <= gap; dy++)
                    {
                        var tile = new Vector2(current.X + dx, current.Y + dy);
                        if (targets.Count >= cap || Math.Max(Math.Abs(tile.X - originTile.X), Math.Abs(tile.Y - originTile.Y)) > range || !visited.Add(tile))
                            continue;
                        if (location.terrainFeatures.TryGetValue(tile, out var feature) && feature is Tree tree
                            && !tree.stump.Value && !tree.tapped.Value && tree.growthStage.Value >= 5 && tree.health.Value > 0 && !tree.falling.Value)
                        {
                            targets.Add((tree, tile));
                            queue.Enqueue(tile);
                        }
                    }
                }
            }

            foreach (var (tree, tile) in targets)
            {
                tree.health.Value = 1f;
                tree.performToolAction(tool, 0, tile);
                if (stumps)
                    chainStumps[tree] = (location, tile, tool, Game1.Date.TotalDays, Game1.ticks);
            }
        }

        /// <summary>Pick the right tool from the hotbar for what's under the cursor.</summary>
        public static void AutoTool(Vector2 tile)
        {
            var player = Game1.player;
            if (player.UsingTool || player.CurrentItem is not (Tool or null))
                return;
            var want = NeededTool(player.currentLocation, tile, player);
            if (want == null || (player.CurrentItem != null && want(player.CurrentItem)))
                return;
            for (int i = 0; i < Math.Min(12, player.Items.Count); i++)
            {
                if (player.Items[i] != null && want(player.Items[i]))
                {
                    player.CurrentToolIndex = i;
                    return;
                }
            }
        }

        private static Func<Item, bool>? NeededTool(GameLocation loc, Vector2 tile, Farmer player)
        {
            static bool IsScythe(Item i) => i is MeleeWeapon w && w.isScythe();
            static bool IsWeapon(Item i) => i is MeleeWeapon w && !w.isScythe();

            if (loc.characters.Any(c => c is Monster m && !m.IsInvisible && Vector2.Distance(m.Tile, player.Tile) < 3f))
                return IsWeapon;

            if (loc.objects.TryGetValue(tile, out var obj))
            {
                if (obj.IsBreakableStone())
                    return i => i is Pickaxe;
                if (obj.IsTwig())
                    return i => i is Axe;
                if (obj.IsWeeds())
                    return IsScythe;
                if (obj.QualifiedItemId is "(O)590" or "(O)SeedSpot")
                    return i => i is Hoe;
                return null;
            }

            foreach (var clump in loc.resourceClumps)
            {
                if (clump.occupiesTile((int)tile.X, (int)tile.Y))
                    return clump is GiantCrop || clump.parentSheetIndex.Value is 600 or 602 ? i => i is Axe : i => i is Pickaxe;
            }

            if (loc.terrainFeatures.TryGetValue(tile, out var feature))
            {
                switch (feature)
                {
                    case Tree:
                    case FruitTree:
                        return i => i is Axe;
                    case Grass:
                        return IsScythe;
                    case HoeDirt dirt when dirt.crop != null:
                        if (dirt.crop.dead.Value || (dirt.readyForHarvest() && dirt.crop.GetHarvestMethod() == HarvestMethod.Scythe))
                            return IsScythe;
                        if (dirt.needsWatering() && !dirt.isWatered())
                            return i => i is WateringCan;
                        return null;
                }
            }
            return null;
        }

        /************ reach & senses ************/

        /// <summary>Use the action button on a far tile. Returns true if something happened.</summary>
        public static bool Reach(Vector2 tile)
        {
            var player = Game1.player;
            float distance = Vector2.Distance(player.Tile, tile);
            if (distance <= 1.5f || distance > S.ReachTiles + 1.5f)
                return false;
            return player.currentLocation.checkAction(new xTile.Dimensions.Location((int)tile.X, (int)tile.Y), Game1.viewport, player);
        }

        public static void DrawForageSense(SpriteBatch b)
        {
            var location = Game1.currentLocation;
            if (location == null)
                return;
            var view = new Rectangle(0, 0, Game1.viewport.Width, Game1.viewport.Height);
            float pulse = 0.65f + 0.35f * (float)Math.Sin(Game1.currentGameTime.TotalGameTime.TotalMilliseconds / 250.0);

            foreach (var pair in location.objects.Pairs)
            {
                SObject obj = pair.Value;
                bool dig = obj.QualifiedItemId is "(O)590" or "(O)SeedSpot";
                bool forage = obj.IsSpawnedObject && obj.isForage();
                if (!dig && !forage)
                    continue;

                Color color = (dig ? new Color(255, 150, 40) : new Color(120, 230, 90)) * pulse;
                Vector2 screen = Game1.GlobalToLocal(Game1.viewport, pair.Key * 64f + new Vector2(32, 32));
                if (view.Contains((int)screen.X, (int)screen.Y))
                {
                    var box = new Rectangle((int)screen.X - 34, (int)screen.Y - 34, 68, 68);
                    Outline(b, box, color, 4);
                    continue;
                }

                // off screen: arrow on the edge pointing at it
                var center = new Vector2(view.Width / 2f, view.Height / 2f);
                var dir = screen - center;
                if (dir == Vector2.Zero)
                    continue;
                float margin = 48f;
                float scale = Math.Min((center.X - margin) / Math.Abs(dir.X == 0 ? 0.001f : dir.X), (center.Y - margin) / Math.Abs(dir.Y == 0 ? 0.001f : dir.Y));
                var at = center + dir * scale;
                float angle = (float)Math.Atan2(dir.Y, dir.X);
                b.Draw(Game1.mouseCursors, at, Ui.ArrowRight, color, angle, new Vector2(6f, 5.5f), 3f, SpriteEffects.None, 1f);
            }
        }

        private static void Outline(SpriteBatch b, Rectangle r, Color c, int t)
        {
            b.Draw(Game1.staminaRect, new Rectangle(r.X, r.Y, r.Width, t), c);
            b.Draw(Game1.staminaRect, new Rectangle(r.X, r.Bottom - t, r.Width, t), c);
            b.Draw(Game1.staminaRect, new Rectangle(r.X, r.Y, t, r.Height), c);
            b.Draw(Game1.staminaRect, new Rectangle(r.Right - t, r.Y, t, r.Height), c);
        }

        /************ combat ************/

        public static void Shockwave()
        {
            var player = Game1.player;
            var location = player.currentLocation;
            int hit = 0;
            foreach (var monster in location.characters.OfType<Monster>().ToList())
            {
                if (monster.IsInvisible || Vector2.Distance(monster.Tile, player.Tile) > 16f)
                    continue;
                location.temporarySprites.Add(new TemporaryAnimatedSprite(362, 30f, 6, 1, monster.Position, false, false));
                location.damageMonster(monster.GetBoundingBox(), 9999, 9999, false, player, false);
                hit++;
            }
            Game1.flashAlpha = 0.6f;
            Game1.playSound("explosion");
            location.temporarySprites.Add(new TemporaryAnimatedSprite(362, 40f, 6, 1, player.Position + new Vector2(0, -32), false, false) { scale = 2f });
            Game1.showGlobalMessage(hit == 0 ? Tr.T("Shockwave! (no monsters nearby)") : Tr.F($"Shockwave hit {hit} monster{(hit == 1 ? "" : "s")}!"));
        }

        /************ movement ************/

        private static bool Blocked(GameLocation location, Farmer player, Vector2 offset)
        {
            var box = player.GetBoundingBox();
            box.Offset((int)offset.X, (int)offset.Y);
            if (!location.isTileOnMap(new Vector2(box.Center.X / 64, box.Center.Y / 64)))
                return true;
            if (player.ignoreCollisions)
                return false;
            return location.isCollidingPosition(box, Game1.viewport, true, 0, false, player, false, false, false, true);
        }

        public static void Dash(int tiles)
        {
            var player = Game1.player;
            var location = player.currentLocation;
            var dir = player.FacingDirection switch
            {
                0 => new Vector2(0, -1),
                1 => new Vector2(1, 0),
                2 => new Vector2(0, 1),
                _ => new Vector2(-1, 0),
            };
            Vector2 best = Vector2.Zero;
            for (int i = 1; i <= tiles; i++)
            {
                var offset = dir * 64f * i;
                if (Blocked(location, player, offset))
                    break;
                best = offset;
            }
            if (best == Vector2.Zero)
                return;
            location.temporarySprites.Add(new TemporaryAnimatedSprite(362, 25f, 6, 1, player.Position + new Vector2(0, -32), false, false));
            player.Position += best;
            Game1.playSound("dwop");
        }

        public static void TeleportToCursor(Vector2 tile)
        {
            var player = Game1.player;
            var location = player.currentLocation;
            var offset = tile * 64f - player.Position;
            if (Blocked(location, player, offset))
            {
                Game1.playSound("cancel");
                return;
            }
            location.temporarySprites.Add(new TemporaryAnimatedSprite(362, 25f, 6, 1, player.Position + new Vector2(0, -32), false, false));
            player.Position = tile * 64f;
            Game1.playSound("wand");
        }

        public static void WhistleHorse()
        {
            string? error = Utility.GetHorseWarpErrorMessage(Utility.GetHorseWarpRestrictionsForFarmer(Game1.player));
            if (error != null)
            {
                Game1.showRedMessage(error);
                return;
            }
            Game1.playSound("horse_flute");
            Game1.player.team.requestHorseWarpEvent.Fire(Game1.player.UniqueMultiplayerID);
        }

        /************ pages ************/

        public static IEnumerable<MenuOption> BuildTools(ModEntry mod)
        {
            yield return new HeaderOption("Area tools");
            yield return new ChoiceOption("tools.hoe", "Hoe area", AreaNames, () => S.HoeArea, v => S.HoeArea = v)
            { Description = "Every hoe swing tills a square around the target, no charging needed. It skips chests, machines, paths and saplings.", Keywords = "till dig big" };
            yield return new ChoiceOption("tools.water", "Watering can area", AreaNames, () => S.WaterArea, v => S.WaterArea = v)
            { Description = "Every watering can swing waters a square around the target.", Keywords = "water big" };
            yield return new ToggleOption("tools.infwater", "Infinite water", () => S.InfiniteWater, v => S.InfiniteWater = v)
            { Description = "Your watering can never runs dry." };

            yield return new HeaderOption("Scythe");
            yield return new SliderOption("tools.scythe", "Scythe sweep", 0, 15, () => S.ScytheRadius, v => S.ScytheRadius = v, v => v == 0 ? Tr.T("Normal") : Tr.F($"{v} tile radius"))
            { Description = "Each scythe swing cuts grass and weeds and harvests scythe crops in a circle around you.", Keywords = "grass weeds harvest radius" };
            yield return new ToggleOption("tools.scytheall", "Scythe harvests everything", () => S.ScytheHarvestAll, v => S.ScytheHarvestAll = v)
            { Description = "The scythe also harvests hand-picked crops, picks up forage (modded forage too) and shakes ripe bushes in its sweep.", Keywords = "harvest forage crops bushes berries modded" };
            foreach (var row in AutoWork.ScytheRows())
                yield return row;
            yield return new ToggleOption(KeySkipGrass, "Scythe skips grass", () => S.Get(KeySkipGrass) != 0, v => S.Set(KeySkipGrass, v ? 1 : 0))
            { Description = "Scythe swings leave grass standing (save it for hay) but still clear weeds and harvest.", Keywords = "grass hay keep ignore skip" };
            yield return new ToggleOption(KeyDigNoHoe, "Dig spots without a hoe", () => S.Get(KeyDigNoHoe) != 0, v => S.Set(KeyDigNoHoe, v ? 1 : 0))
            { Description = "Artifact spots and seed spots are dug up with the action button (right-click), no hoe needed; with Scythe sweep on, your scythe swing digs them too. Off: they need the hoe, as normal.", Keywords = "artifact spot seed spot dig hoe worms" };

            yield return new HeaderOption("Destruction");
            yield return new ToggleOption("tools.onehit", "One-hit destroy", () => S.OneHitDestroy, v => S.OneHitDestroy = v)
            { Description = "Trees, stumps, logs, boulders, meteorites, rocks and giant crops break in one hit with any tool level.", Keywords = "one hit break rock tree boulder stump" };
            yield return new ToggleOption("tools.tier", "Ignore tool level", () => S.IgnoreToolTier, v => S.IgnoreToolTier = v)
            { Description = "Large stumps, logs and boulders accept any axe or pickaxe, like an iridium one.", Keywords = "iridium upgrade strength" };
            yield return new ToggleOption("tools.chain", "Chain chop", () => S.ChainChop, v => S.ChainChop = v)
            { Description = "Chopping a grown tree fells every tree connected to it. The rows below set how many, how far, and whether the stumps go too. Tapped trees are skipped.", Keywords = "timber forest axe" };
            yield return UnderChop(new SliderOption(KeyChopCount, "Trees per chop", 1, MaxCount / ChainBreak.CountStep, () => Steps(KeyChopCount), v => S.Set(KeyChopCount, v * ChainBreak.CountStep), v => Tr.F($"Up to {v * ChainBreak.CountStep}"))
            { Description = "The most trees one chop fells, the one you hit included. Default: 40.", Keywords = "chain chop amount limit how many trees", Icon = "chopcount" });
            yield return UnderChop(new SliderOption(KeyChopRange, "Chain chop range", 2, ChainBreak.RangeNoLimit, () => S.Get(KeyChopRange, ChainBreak.RangeNoLimit), v => S.Set(KeyChopRange, v), RangeText)
            { Description = "How far from the tree you hit the chain may go. At the end of the slider: no limit, as long as the trees stand close enough together (the row below).", Keywords = "chain chop distance tiles radius how far", Icon = "choprange" });
            yield return UnderChop(new SliderOption(KeyChopGap, "Chain chop gap", 1, 6, () => Math.Clamp(S.Get(KeyChopGap, 2), 1, 6), v => S.Set(KeyChopGap, v), v => v == 1 ? Tr.T("1 tile") : Tr.F($"{v} tiles"))
            { Description = "How far apart two trees may stand for the chain to go from one to the next. Default: 2. In woods where the trees stand 3 to 5 tiles apart, set it higher.", Keywords = "chain chop spacing distance between trees jump aurora vineyard deep woods", Icon = ModEntry.Instance.Icons.ContainsKey("chopgap") ? "chopgap" : "choprange" });
            yield return UnderChop(new ToggleOption(KeyChopStumps, "Chain chop clears stumps", () => S.Get(KeyChopStumps, 1) != 0, v => S.Set(KeyChopStumps, v ? 1 : 0))
            { Description = "Stumps of the trees you chop and the chain fells are cleared once the trees have landed, with their normal wood and XP. Off: the stumps stay for you to chop.", Keywords = "chain chop stump clear remove leave", Icon = "chopstumps" });
            yield return new ToggleOption(ChainBreak.Key, "Chain break", () => ChainBreak.On, v => S.Set(ChainBreak.Key, v ? 1 : 0))
            {
                Description = "Breaking a rock or ore node with your pickaxe also breaks the rocks touching it, and the ones touching those. The rows below set how many, how far, which rocks and what it costs. Drops, XP and ladders are the normal ones. The first rock takes its usual hits, or one with One-hit destroy. Auto-mine keeps breaking one rock at a time. Big boulders are left alone.",
                Keywords = "chain mine rock stone ore node vein pickaxe quarry mines",
                Icon = "chainbreak",
                Available = () => ChainBreak.Working,
            };
            yield return UnderBreak(new SliderOption(ChainBreak.KeyCount, "Rocks per swing", 1, MaxCount / ChainBreak.CountStep, () => Steps(ChainBreak.KeyCount), v => S.Set(ChainBreak.KeyCount, v * ChainBreak.CountStep), v => Tr.F($"Up to {v * ChainBreak.CountStep}"))
            { Description = "The most rocks one swing breaks, the one you hit included. Default: 40.", Keywords = "chain break amount limit how many rocks stones", Icon = "breakcount" });
            yield return UnderBreak(new SliderOption(ChainBreak.KeyRange, "Chain break range", 1, ChainBreak.RangeNoLimit, () => S.Get(ChainBreak.KeyRange, ChainBreak.RangeNoLimit), v => S.Set(ChainBreak.KeyRange, v), RangeText)
            { Description = "How far from the rock you hit the chain may go. At the end of the slider: no limit, as long as the rocks touch.", Keywords = "chain break distance tiles radius how far", Icon = "breakrange" });
            yield return UnderBreak(new ChoiceOption(ChainBreak.KeyKind, "Chain break hits", ChainBreak.Kinds, () => Math.Clamp(S.Get(ChainBreak.KeyKind), 0, ChainBreak.Kinds.Length - 1), v => S.Set(ChainBreak.KeyKind, v))
            { Description = "Everything: any rock. Ore and gems: geode rocks and coal too, plain rocks are left standing. Same kind: hit copper and only the copper joined to it breaks; plain rocks count as one kind.", Keywords = "chain break filter ore vein gem geode node only same type", Icon = "breakkind" });
            yield return UnderBreak(new SliderOption(ChainBreak.KeyEnergy, "Energy per rock", 0, 4, () => (int)Math.Round(Math.Clamp(S.Get(ChainBreak.KeyEnergy), 0, 100) / 25.0), v => S.Set(ChainBreak.KeyEnergy, v * 25), v => v == 0 ? "Free" : $"{v * 25}%")
            { Description = "What each rock after the first costs, as a share of a normal swing. Free: the whole chain takes one swing's energy. Above that, the chain stops when you're nearly out of energy. Your other energy settings still count.", Keywords = "chain break stamina energy cost", Icon = "breakenergy" });

            yield return AutoWork.ClearRow();

            yield return new HeaderOption("Convenience");
            yield return new ToggleOption("tools.auto", "Auto tool", () => S.AutoTool, v => S.AutoTool = v)
            { Description = "When you use a tool, it switches to the right one in your hotbar: pickaxe for rocks, axe for trees, scythe for grass and weeds, can for dry crops, weapon near monsters.", Keywords = "switch swap" };
        }

        /// <summary>The top of the "per swing" sliders. 100 rocks took about 39 ms in one go, 40 about 14 ms, 200 about 56 ms.</summary>
        private const int MaxCount = 100;

        private static int Steps(string key) => Math.Clamp((int)Math.Round(S.Get(key, ChainBreak.DefaultCount) / (double)ChainBreak.CountStep), 1, MaxCount / ChainBreak.CountStep);

        private static string RangeText(int tiles) => tiles >= ChainBreak.RangeNoLimit ? Tr.T("No limit") : tiles == 1 ? Tr.T("1 tile") : Tr.F($"{tiles} tiles");

        private static MenuOption UnderChop(MenuOption row)
        {
            row.ParentOn = () => S.ChainChop;
            row.ParentOffReason = "Chain chop is off";
            return row;
        }

        private static MenuOption UnderBreak(MenuOption row)
        {
            row.ParentOn = () => ChainBreak.Working && ChainBreak.On;
            row.ParentOffReason = "Chain break is off";
            return row;
        }

        public static IEnumerable<MenuOption> BuildReach(ModEntry mod)
        {
            yield return new HeaderOption("Reach");
            yield return new SliderOption("reach.magnet", "Pickup radius", 0, 21, () => mod.Config.Cheats.MagnetTiles, v => mod.Config.Cheats.MagnetTiles = v,
                v => v == 0 ? Tr.T("Normal") : v == 21 ? Tr.T("Whole map") : Tr.F($"+{v} tiles"))
            { Description = "Dropped items fly to you from this far away. At the end of the slider: the whole map.", Keywords = "magnet pickup radius" };
            yield return new SliderOption("reach.reach", "Long reach", 0, 15, () => S.ReachTiles, v => S.ReachTiles = v, v => v == 0 ? Tr.T("Normal") : Tr.F($"{v} tiles"))
            { Description = "Right-click (action) things far away: pick forage, open chests, pet animals, talk to people.", Keywords = "interact distance" };

            yield return AutoWork.ForageRow();

            yield return new HeaderOption("Auras");
            yield return new SliderOption("reach.wateraura", "Watering aura", 0, 10, () => S.WaterAura, v => S.WaterAura = v, v => v == 0 ? Tr.T("Off") : Tr.F($"{v} tile radius"))
            { Description = "Tilled soil around you gets watered as you walk. Other ways: Auto-water every morning (Farm), Onionlings water crops (Onionlings), bigger sprinklers (Farm).", Keywords = "water crops" };
            yield return new SliderOption("reach.growaura", "Growth aura", 0, 10, () => S.GrowthAura, v => S.GrowthAura = v, v => v == 0 ? Tr.T("Off") : Tr.F($"{v} tile radius"))
            { Description = "Crops around you grow one day every 2 seconds while you stand near them.", Keywords = "grow crops fast" };

            yield return new HeaderOption("Senses");
            yield return new ToggleOption("reach.forage", "Forage sense", () => S.ForageSense, v => S.ForageSense = v)
            { Description = "Highlights forage (green) and artifact or seed spots (orange). Arrows on the screen edge point to ones you can't see.", Keywords = "artifact dig spot find" };
        }

        public static IEnumerable<MenuOption> BuildCombat(ModEntry mod)
        {
            yield return new HeaderOption("Damage");
            yield return new ToggleOption("combat.onehit", "One-hit kill", () => S.OneHitKill, v => S.OneHitKill = v)
            { Description = "Every hit you land kills the monster.", Keywords = "kill instakill", Available = () => Patches.IsActive(Patches.Damage) };
            yield return new SliderOption("combat.mult", "Damage multiplier", 1, 20, () => S.DamageMultiplier, v => S.DamageMultiplier = v, v => v == 1 ? "Normal" : $"x{v}")
            { Description = "Multiplies the damage of your weapons, slingshot and bombs.", Keywords = "attack power", Available = () => Patches.IsActive(Patches.Damage) };
            yield return new SliderOption("combat.crit", "Crit chance bonus", 0, 20, () => S.CritChanceBonus / 5, v => S.CritChanceBonus = v * 5, v => v == 0 ? "Normal" : $"+{v * 5}%")
            { Description = "Adds to your critical hit chance.", Keywords = "critical", Available = () => Patches.IsActive(Patches.Damage) };
            yield return new SliderOption("combat.critpow", "Crit power", 4, 20, () => S.CritPowerQuarters, v => S.CritPowerQuarters = v, v => v == 4 ? "Normal" : $"x{v / 4f:0.##}")
            { Description = "Multiplies the damage of critical hits.", Keywords = "critical", Available = () => Patches.IsActive(Patches.Damage) };

            yield return new HeaderOption("Defence & control");
            yield return new ToggleOption("combat.untouchable", "Untouchable", () => S.Untouchable, v => S.Untouchable = v)
            { Description = "Monsters can't hurt you or knock you back at all (stronger than infinite health).", Keywords = "god invincible knockback", Available = () => Patches.IsActive(Patches.Hurt) };

            yield return new HeaderOption("Shockwave");
            yield return new ToggleOption("combat.shockwave", "Shockwave", () => S.Shockwave, v => S.Shockwave = v)
            {
                DynamicLabel = () => Tr.F($"Shockwave ({mod.Config.ShockwaveKey})"),
                Description = "Press the shockwave key to blast every monster within 16 tiles. Change the key in Settings.",
                Keywords = "blast nuke aoe",
            };

            foreach (var row in CombatWorkshop.Build())
                yield return row;
        }

        public static IEnumerable<MenuOption> BuildMovement(ModEntry mod)
        {
            yield return new HeaderOption("Walking");
            yield return new SliderOption("move.speed", "Move speed", 4, 16, () => S.SpeedQuarters, v => S.SpeedQuarters = v, v => $"x{v / 4f:0.##}")
            { Description = "Walk and run faster.", Keywords = "fast run speed" };
            yield return new ToggleOption("move.noclip", "No-clip", () => S.NoClip, v => S.NoClip = v)
            { Description = "Walk through walls, water, fences and furniture. You can still use doors and map exits. Off during cutscenes, and you can't leave the map edge.", Keywords = "ghost walls collision" };

            yield return new HeaderOption("Quick travel");
            yield return new SliderOption("move.dash", "Dash", 0, 10, () => S.DashTiles, v => S.DashTiles = v, v => v == 0 ? Tr.T("Off") : Tr.F($"{v} tiles"))
            {
                DynamicLabel = () => Tr.F($"Dash ({mod.Config.DashKey})"),
                Description = "Press the dash key to blink forward up to this many tiles. It stops at walls unless no-clip is on.",
                Keywords = "blink jump",
            };
            yield return new ToggleOption("move.cursor", "Teleport to cursor", () => S.CursorTeleport, v => S.CursorTeleport = v)
            {
                DynamicLabel = () => Tr.F($"Teleport to cursor ({mod.Config.CursorTeleportKey})"),
                Description = "Press the key to jump to the tile under your mouse cursor.",
                Keywords = "click warp blink",
            };

            yield return new ToggleOption("move.horse", "Horse whistle", () => S.HorseWhistle, v => S.HorseWhistle = v)
            {
                DynamicLabel = () => Tr.F($"Horse whistle ({mod.Config.HorseKey})"),
                Description = "Press the key to call your horse to you, like the horse flute but free.",
                Keywords = "flute summon mount",
            };
        }
    }
}
