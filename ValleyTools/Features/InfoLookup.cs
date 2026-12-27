using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Characters;
using StardewValley.GameData.Crops;
using StardewValley.GameData.FruitTrees;
using StardewValley.GameData.Machines;
using StardewValley.Locations;
using StardewValley.Menus;
using StardewValley.Monsters;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;
using ValleyTools.Framework;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>
    /// Info page: Lookup. Point at almost anything (an item in a menu or the toolbar, a villager, an animal, a pet,
    /// a monster, a crop, a tree or a machine) and press the Lookup key: a window opens with everything worth knowing.
    /// Items and villagers in the lists can be clicked to look them up too.
    /// </summary>
    internal sealed partial class InfoModule
    {
        private const string KeyLookup = "info.lookup";

        private static bool LookupOn => Val(KeyLookup, 1) != 0;

        private void HookLookup()
        {
            Mod.Helper.Events.Input.ButtonPressed += (_, e) =>
            {
                if (!Context.IsWorldReady || !LookupOn || !Mod.Config.LookupKey.IsBound || !Mod.Config.LookupKey.JustPressed())
                    return;
                if (Game1.activeClickableMenu is LookupMenu open)
                {
                    Mod.Helper.Input.SuppressActiveKeybinds(Mod.Config.LookupKey);
                    open.exitThisMenu();
                    return;
                }
                if (Game1.keyboardDispatcher?.Subscriber != null)
                    return; // typing in a text box
                LookupPage? page = null;
                var menu = Game1.activeClickableMenu;
                this.SafeDraw("magnifier", () => page = menu != null ? MenuTarget(menu) : this.WorldTarget());
                if (page == null)
                {
                    if (menu == null)
                        Game1.addHUDMessage(new HUDMessage(Tr.T("Nothing to look up there.")) { noIcon = true });
                    return;
                }
                Mod.Helper.Input.SuppressActiveKeybinds(Mod.Config.LookupKey);
                Game1.activeClickableMenu = new LookupMenu(page, menu);
            };
        }

        private ToggleOption LookupRow()
            => new(KeyLookup, "Lookup", () => LookupOn, v => Set(KeyLookup, v))
            {
                DynamicLabel = () => Mod.Config.LookupKey.IsBound ? $"{Tr.T("Lookup")} ({Mod.Config.LookupKey})" : "Lookup",
                Description = "Point at an item, a villager, an animal, a pet, a monster, a crop, a tree or a machine and press the Lookup key (L at first; change it in Settings). It also works on people in the Social tab and on items inside bundles. A window shows everything worth knowing: gift tastes, birthdays, hearts, events, prices, recipes and where to learn them, what machines make, where fish bite, what monsters drop. Click any item or villager in it to look that up too.",
                Keywords = "lookup look up anything info details gift taste birthday recipe machine monster drop fish where wiki",
                Icon = "magnifier",
            };

        /************ finding the target ************/

        private static LookupPage? MenuTarget(StardewValley.Menus.IClickableMenu menu)
        {
            int mx = Game1.getMouseX(ui_scale: true), my = Game1.getMouseY(ui_scale: true);
            if (menu is GameMenu game && game.GetCurrentPage() is SocialPage social)
            {
                for (int i = social.slotPosition; i < social.slotPosition + 5 && i < social.SocialEntries.Count && i < social.sprites.Count; i++)
                {
                    // each person's row is the full width of the page
                    var portrait = social.sprites[i].bounds;
                    if (new Rectangle(social.xPositionOnScreen, portrait.Y - 4, social.width, 112).Contains(mx, my))
                        return social.SocialEntries[i].Character is NPC npc ? NpcPage(npc) : null;
                }
                return null;
            }
            if (menu is ProfileMenu profile)
            {
                if (profile.Current?.Character is NPC shown)
                    return profile.hoveredItem is Item liked ? ItemPage(liked) : NpcPage(shown);
                return null;
            }
            if (menu is JunimoNoteMenu note)
                return (note.hoveredItem ?? BundleHovered(note)) is { } wanted ? ItemPage(wanted) : null;
            var (item, _) = MenuHoveredItem(menu);
            return item != null ? ItemPage(item) : null;
        }

        private LookupPage? WorldTarget()
        {
            var bar = ToolbarHoveredItem();
            if (bar != null)
                return ItemPage(bar);

            var location = Game1.currentLocation;
            if (location == null)
                return null;
            var cursor = Mod.Helper.Input.GetCursorPosition();
            bool mouse = Game1.wasMouseVisibleThisFrame;
            Vector2 tile = mouse ? cursor.Tile : cursor.GrabTile;
            Vector2 px = mouse ? cursor.AbsolutePixels : tile * 64 + new Vector2(32, 32);

            // characters first: they stand in front of everything
            Character? best = null;
            float bestDist = float.MaxValue;
            void Consider(Character c, Rectangle area)
            {
                if (!area.Contains((int)px.X, (int)px.Y))
                    return;
                float d = Vector2.Distance(px, area.Center.ToVector2());
                if (d < bestDist)
                {
                    best = c;
                    bestDist = d;
                }
            }
            foreach (var npc in location.characters)
            {
                var box = npc.GetBoundingBox();
                int tall = npc is Monster ? Math.Max(64, npc.Sprite?.SpriteHeight * 4 ?? 64) : 128;
                Consider(npc, new Rectangle(box.Center.X - 36, box.Bottom - tall - 8, 72, tall + 16));
            }
            foreach (var animal in location.animals.Values)
            {
                var box = animal.GetBoundingBox();
                box.Inflate(24, 40);
                Consider(animal, box);
            }
            switch (best)
            {
                case FarmAnimal animal: return AnimalPage(animal);
                case Monster monster: return MonsterPage(monster);
                case Pet pet: return PetPage(pet);
                case Horse horse: return HorsePage(horse);
                case NPC npc when npc.IsVillager: return NpcPage(npc);
            }

            location.objects.TryGetValue(tile, out SObject? obj);
            if (obj == null && location.objects.TryGetValue(tile + new Vector2(0, 1), out var below) && below.bigCraftable.Value)
                obj = below;
            if (obj is IndoorPot pot)
            {
                if (pot.hoeDirt.Value?.crop != null)
                    return this.CropPage(pot.hoeDirt.Value);
                if (pot.bush.Value != null)
                    return this.BushPage(pot.bush.Value) ?? ItemPage(pot);
                return ItemPage(pot);
            }
            if (obj != null)
                return obj.heldObject.Value != null && obj.heldObject.Value is not Chest && (obj.bigCraftable.Value || obj is CrabPot)
                    ? this.MachinePage(obj)
                    : ItemPage(obj);
            var furniture = location.GetFurnitureAt(tile);
            if (furniture != null)
                return ItemPage(furniture);

            if (location.terrainFeatures.TryGetValue(tile, out var feature))
            {
                switch (feature)
                {
                    case HoeDirt dirt when dirt.crop != null: return this.CropPage(dirt);
                    case FruitTree fruit: return this.FruitTreePage(fruit);
                    case Tree tree: return this.TreePage(tree);
                }
            }
            var spot = new Rectangle((int)tile.X * 64 + 32, (int)tile.Y * 64 + 32, 1, 1);
            foreach (var large in location.largeTerrainFeatures)
            {
                if (large is Bush bush && large.getBoundingBox().Intersects(spot))
                    return this.BushPage(bush);
            }
            return null;
        }

        /************ shared bits ************/

        private static LookupChip ItemChip(Item item, string? name = null, bool faded = false)
            => new(name ?? item.DisplayName, Item: item, Open: () => ItemPage(item), Owned: InBackpack(item.QualifiedItemId) > 0, Faded: faded);

        private static LookupChip? ItemChip(string? id, string? name = null)
        {
            if (string.IsNullOrWhiteSpace(id))
                return null;
            try
            {
                var item = ItemRegistry.Create(id, allowNull: true);
                return item == null ? null : ItemChip(item, name);
            }
            catch
            {
                return null;
            }
        }

        private static LookupChip NpcChip(NPC npc, string? extra = null)
            => new(extra == null ? npc.displayName : $"{npc.displayName} {extra}", Npc: npc, Open: () => NpcPage(npc));

        private static int InBackpack(string qualifiedId)
            => Game1.player.Items.Where(i => i?.QualifiedItemId == qualifiedId).Sum(i => i.Stack);

        private static string Plural(int n, string one, string many) => n == 1 ? $"1 {one}" : $"{n:N0} {many}";


        /// <summary>The (title, lines) the hover tooltip code writes, without disturbing the live tooltip.</summary>
        private (string? Title, string[] Lines) Capture(Action describe)
        {
            var (t, x) = (this.hoverTitle, this.hoverText);
            this.hoverTitle = this.hoverText = null;
            try
            {
                describe();
                return (this.hoverTitle, (this.hoverText ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries));
            }
            finally
            {
                this.hoverTitle = t;
                this.hoverText = x;
            }
        }

        private static string SeasonsText(IEnumerable<Season>? seasons)
        {
            var list = seasons?.Select(s => Utility.getSeasonNameFromNumber((int)s)).ToList();
            return list == null || list.Count == 0 ? "" : list.Count == 4 ? Tr.T("All year") : string.Join(", ", list);
        }

        /************ items ************/

        private static LookupPage ItemPage(Item item)
        {
            var page = new LookupPage { Title = item.DisplayName, Item = item.getOne() };
            var obj = item as SObject;
            string category = item.getCategoryName();
            page.Subtitle = !string.IsNullOrWhiteSpace(category) ? category : obj?.bigCraftable.Value == true ? Tr.T("Craftable") : item.TypeDefinitionId switch
            {
                "(F)" => Tr.T("Furniture"),
                "(H)" => Tr.T("Hat"),
                "(S)" or "(P)" => Tr.T("Clothing"),
                "(B)" => Tr.T("Boots"),
                "(W)" => Tr.T("Weapon"),
                "(T)" => Tr.T("Tool"),
                _ => "",
            };
            string description = "";
            try
            {
                description = item.getDescription()?.Replace("\n", " ").Trim() ?? "";
            }
            catch
            {
                // some modded items throw without a world context
            }
            page.Add("About", description, "info");

            // money
            if (obj != null && obj.canBeShipped())
            {
                // prices from a plain copy, so the quality of the one you point at doesn't skew them
                var plain = (SObject)obj.getOne();
                plain.Quality = 0;
                int each = plain.sellToStorePrice();
                if (each > 0)
                {
                    string text = $"{each:N0}g";
                    if (QualityMatters(obj))
                    {
                        var parts = new List<string>();
                        foreach (var (q, name) in new[] { (1, "silver"), (2, "gold"), (4, "iridium") })
                        {
                            var copy = (SObject)obj.getOne();
                            copy.Quality = q;
                            parts.Add($"{copy.sellToStorePrice():N0}g {Tr.T(name)}");
                        }
                        text += "  (" + string.Join(", ", parts) + ")";
                    }
                    page.Add("Sells for", text, "sellprice");
                }
            }
            if (obj != null && obj.Edibility != -300)
            {
                int energy = obj.staminaRecoveredOnConsumption(), health = obj.healthRecoveredOnConsumption();
                if (energy != 0 || health != 0)
                    page.Add("Eating it", energy < 0 ? $"{energy} {Tr.T("energy")} ({Tr.T("don't eat it")})" : $"+{energy} {Tr.T("energy")}, +{health} {Tr.T("health")}", "energy");
            }

            // seeds and saplings
            if (obj != null)
                AddGrowInfo(page, obj);

            // fish
            if (obj != null && obj.Category == SObject.FishCategory)
                AddFishInfo(page, obj);

            // recipes
            AddRecipes(page, item);

            // machines
            AddMachines(page, item);

            // gift tastes
            if (item.canBeGivenAsGift())
                AddTastes(page, item);

            // collections
            var notes = new List<string>();
            if (obj != null)
            {
                if (LibraryMuseum.IsItemSuitableForDonation(item.QualifiedItemId))
                    notes.Add(Tr.T("The museum wants this"));
                else if (Game1.getLocationFromName("ArchaeologyHouse") is LibraryMuseum museum && museum.museumPieces.Values.Contains(item.ItemId))
                    notes.Add(Tr.T("Donated to the museum"));
                if (obj.countsForShippedCollection())
                    notes.Add(Game1.player.basicShipped.TryGetValue(item.ItemId, out int shipped) ? $"{Tr.T("Shipped")} {shipped:N0}x" : Tr.T("Never shipped"));
                if (obj.Category == SObject.FishCategory && Game1.player.fishCaught.TryGetValue(item.QualifiedItemId, out int[]? caught) && caught.Length > 0)
                    notes.Add($"{Tr.T("Caught")} {caught[0]:N0}x" + (caught.Length > 1 && caught[1] > 0 ? Tr.F($", {Tr.T("biggest")} {caught[1]} in") : ""));
                if (Game1.player.recipesCooked.TryGetValue(item.ItemId, out int cooked) && cooked > 0)
                    notes.Add($"{Tr.T("Cooked")} {cooked:N0}x");
            }
            page.Add("Collections", string.Join(" · ", notes), "museummark");
            page.Add("Bundles", BundlesNeeding(item), "bundle");
            page.Add("You have", OwnedText(item), "chest");
            return page;
        }

        private static bool QualityMatters(SObject obj)
            => !obj.bigCraftable.Value && obj.Category is SObject.VegetableCategory or SObject.FruitsCategory or SObject.flowersCategory
                or SObject.GreensCategory or SObject.FishCategory or SObject.EggCategory or SObject.MilkCategory
                or SObject.sellAtPierresAndMarnies or SObject.artisanGoodsCategory or SObject.CookingCategory;

        private static void AddGrowInfo(LookupPage page, SObject obj)
        {
            if (obj.Category == SObject.SeedsCategory && Crop.TryGetData(obj.ItemId, out CropData? crop) && crop != null)
            {
                var chip = ItemChip(crop.HarvestItemId);
                if (chip != null)
                    page.Add("Grows into", new[] { chip }, "sprout");
                int days = crop.DaysInPhase?.Sum() ?? 0;
                string text = $"{Plural(days, Tr.T("day"), Tr.T("days"))}";
                if (crop.RegrowDays > 0)
                    text += $", {Tr.T("then every")} {Plural(crop.RegrowDays, Tr.T("day"), Tr.T("days"))}";
                string seasons = SeasonsText(crop.Seasons);
                if (seasons.Length > 0)
                    text += $" · {seasons}";
                if (crop.IsRaised)
                    text += $" · {Tr.T("grows on a trellis")}";
                page.Add("Growing", text, "seedprice");
            }
            else if (FruitTree.TryGetData(obj.ItemId, out FruitTreeData? tree) && tree != null)
            {
                var chips = tree.Fruit?.Select(f => ItemChip(f.ItemId)).Where(c => c != null).Select(c => c!).ToList() ?? new();
                page.Add("Fruit", chips, "sprout");
                page.Add("Growing", $"{Tr.T("Mature in 28 days")} · {SeasonsText(tree.Seasons)}", "treeinfo");
            }

            // the harvest itself: what it grows from, and when
            var seeds = SeedsFor(obj);
            var saplings = SaplingsFor(obj);
            if (seeds.Count > 0 || saplings.Count > 0)
            {
                page.Add("Grows from", seeds.Select(s => ItemChip(s.SeedId)).Concat(saplings.Select(s => ItemChip(s.SaplingId))).Where(c => c != null).Select(c => c!), "seedbag");
                var seasons = seeds.SelectMany(s => s.Data.Seasons ?? new()).Concat(saplings.SelectMany(s => s.Data.Seasons ?? new())).Distinct().OrderBy(s => (int)s);
                page.Add("Seasons", SeasonsText(seasons), "season");
            }
            page.Add("Wild", string.Join(" · ", ForageText(obj)), "leaf");
            var animals = AnimalsGiving(obj);
            if (animals.Count > 0)
                page.Add("From animals", string.Join(", ", animals), "animals");
        }

        private static void AddFishInfo(LookupPage page, SObject fish)
        {
            var places = FishPlaces(fish);
            var f = FishFields(fish.ItemId);
            if (f != null)
            {
                if (ArgUtility.Get(f, 1) == "trap")
                    page.Add("Catch it", Tr.T("In a crab pot") + " · " + (ArgUtility.Get(f, 4) == "ocean" ? Tr.T("sea water") : Tr.T("fresh water")), "fish");
                else if (f.Length > 7)
                {
                    page.Add("Catch it", $"{FishTimes(f)} · {FishWeather(f)}", "fish");
                    page.Add("Difficulty", FishDifficulty(f), "bobberbar");
                }
            }
            page.Add("Seasons", FishSeasons(places), "season");
            page.Add("Where", PlacesText(fish, places, 12), "pin");
            if (f != null && f.Length > 12 && places.Count > 0)
                page.Add("Better odds", string.Join(" · ", FishTips(fish, f, places[0].Spawn)), "targetbait");
        }

        private static readonly Dictionary<int, string> AnyOf = new()
        {
            [-4] = "Any fish",
            [-5] = "Any egg",
            [-6] = "Any milk",
            [-777] = "Any wild seeds",
            [-75] = "Any vegetable",
            [-79] = "Any fruit",
            [-81] = "Any forage",
            [-80] = "Any flower",
            [-2] = "Any gem",
            [-12] = "Any mineral",
            [-26] = "Any artisan good",
        };

        private static void AddRecipes(LookupPage page, Item item)
        {
            var usedIn = new List<LookupChip>();
            var madeFrom = new List<LookupChip>();
            foreach (bool cooking in new[] { true, false })
            {
                var all = cooking ? CraftingRecipe.cookingRecipes : CraftingRecipe.craftingRecipes;
                var known = cooking ? Game1.player.cookingRecipes : Game1.player.craftingRecipes;
                foreach (string name in all.Keys)
                {
                    CraftingRecipe recipe;
                    try
                    {
                        recipe = new CraftingRecipe(name, cooking);
                    }
                    catch
                    {
                        continue;
                    }
                    bool learned = known.ContainsKey(name);
                    // the recipe makes this item
                    // craftable machines share numbers with objects (the Mayonnaise Machine is 24, like Parsnip), so qualify by the recipe's own type
                    if (recipe.itemToProduce.Any(id => (recipe.bigCraftable ? "(BC)" + id : ItemRegistry.QualifyItemId(id)) == item.QualifiedItemId))
                    {
                        foreach (var (id, count) in recipe.recipeList)
                        {
                            string suffix = count > 1 ? $" x{count}" : "";
                            if (int.TryParse(id, out int cat) && cat < 0)
                                madeFrom.Add(new LookupChip(Tr.T(AnyOf.TryGetValue(cat, out var any) ? any : "Any item of that kind") + suffix));
                            else if (ItemChip(id) is { } chip)
                                madeFrom.Add(chip with { Name = chip.Name + suffix });
                        }
                        if (!learned && page.Fields.All(f => f.Label != "Recipe"))
                        {
                            page.Add("Recipe", Tr.T("You haven't learned this recipe yet."), "recipebook");
                            if (!NoSpoilers)
                            {
                                var sources = RecipeSources(name, cooking);
                                page.Add("Learn it", sources.Count > 0 ? string.Join(" · ", sources) : Tr.T("The game's data doesn't say. It may come from a quest or another mod."), "scroll");
                            }
                        }
                    }
                    // the recipe needs this item
                    if (item is SObject && item.TypeDefinitionId == "(O)" && recipe.recipeList.Keys.Any(id => id == item.ItemId || (int.TryParse(id, out int c) && c < 0 && c == item.Category)))
                    {
                        Item? product = null;
                        try
                        {
                            product = recipe.createItem();
                        }
                        catch
                        {
                            // broken modded recipe
                        }
                        if (product != null && usedIn.All(u => u.Item?.QualifiedItemId != product.QualifiedItemId))
                            usedIn.Add(ItemChip(product, faded: !learned));
                    }
                }
            }
            page.Add("Made from", madeFrom, "chestcraft");
            page.Add("Used in", usedIn.OrderBy(c => c.Faded).ThenBy(c => c.Name), "cookpot");
        }

        private static bool Matches(Item item, MachineOutputTriggerRule trigger)
        {
            if (!trigger.Trigger.HasFlag(MachineOutputTrigger.ItemPlacedInMachine))
                return false;
            if (!string.IsNullOrWhiteSpace(trigger.RequiredItemId) && ItemRegistry.QualifyItemId(trigger.RequiredItemId) != item.QualifiedItemId)
                return false;
            if (trigger.RequiredTags != null)
            {
                foreach (string tag in trigger.RequiredTags)
                {
                    bool not = tag.StartsWith('!');
                    if (item.HasContextTag(not ? tag[1..] : tag) == not)
                        return false;
                }
            }
            // rules that only rule things out (the Seed Maker's) check the item in code, so they don't count here
            return !string.IsNullOrWhiteSpace(trigger.RequiredItemId) || trigger.RequiredTags?.Any(t => !t.StartsWith('!')) == true;
        }

        private static void AddMachines(LookupPage page, Item item)
        {
            var goesInto = new List<LookupChip>();
            foreach (var (machineId, machine) in DataLoader.Machines(Game1.content))
            {
                if (machine.OutputRules == null)
                    continue;
                bool into = machine.OutputRules.Any(rule => rule.Triggers != null && rule.Triggers.Any(t => Matches(item, t)));
                if (into && ItemChip(machineId) is { } chip)
                    goesInto.Add(chip);
            }
            // what each machine makes from it, best price first
            var becomes = item is SObject ? ArtisanResults(item) : new List<ArtisanResult>();
            page.Add("Turns into", becomes.Select(r => ItemChip(r.OutputId, $"{(r.Need > 1 ? $"x{r.Need} " : "")}{r.Machine}: {(r.Stack > 1 ? $"{r.Stack} " : "")}{r.Output}, {r.Price * r.Stack:N0}g"))
                .Where(c => c != null).Select(c => c! with { Wide = true }), "keg");
            page.Add("Goes into", goesInto, "keg");

            // the machines that make it, each with what to put in
            foreach (var made in MachinesMaking(item))
            {
                if (ItemChip(made.MachineId) is not { } machine)
                    continue;
                page.Add("Made in", new[] { machine }.Concat(made.From.Take(18)).Concat(made.Also), "machines", more: Math.Max(0, made.From.Count - 18));
            }
        }

        /// <summary>Every villager who can take gifts, by how they feel about this item. Shared with the crafting menu's gift tastes.</summary>
        internal static Dictionary<int, List<NPC>> TastesByVillager(Item item)
        {
            var byTaste = new Dictionary<int, List<NPC>>();
            Utility.ForEachVillager(npc =>
            {
                try
                {
                    if (!npc.CanReceiveGifts())
                        return true;
                    int taste = npc.getGiftTasteForThisItem(item);
                    if (!byTaste.TryGetValue(taste, out var list))
                        byTaste[taste] = list = new List<NPC>();
                    if (list.All(n => n.Name != npc.Name))
                        list.Add(npc);
                }
                catch
                {
                    // modded villager without gift data
                }
                return true;
            });
            return byTaste;
        }

        private static void AddTastes(LookupPage page, Item item)
        {
            var byTaste = TastesByVillager(item).ToDictionary(p => p.Key, p => p.Value.Select(n => NpcChip(n)).ToList());
            foreach (var (taste, label) in new[] { (NPC.gift_taste_love, "Loved by"), (NPC.gift_taste_like, "Liked by"), (NPC.gift_taste_dislike, "Disliked by"), (NPC.gift_taste_hate, "Hated by") })
            {
                if (byTaste.TryGetValue(taste, out var list))
                    page.Add(label, list.OrderBy(c => c.Name), taste == NPC.gift_taste_love ? "heartfill" : taste == NPC.gift_taste_like ? "gift" : "gifttaste");
            }
        }

        private static string BundlesNeeding(Item item)
        {
            if (Game1.MasterPlayer.mailReceived.Contains("ccIsComplete") || Game1.MasterPlayer.mailReceived.Contains("JojaMember"))
                return "";
            var names = new List<string>();
            foreach (var bundle in BundleInfo.ReadAll())
            {
                if (bundle.Complete)
                    continue;
                foreach (var slot in bundle.Ingredients)
                {
                    if (slot.Done)
                        continue;
                    bool match = int.TryParse(slot.Id, out int n) && n < 0
                        ? n != -1 && item.Category == n
                        : (ItemRegistry.QualifyItemId(slot.Id) ?? slot.Id) == item.QualifiedItemId;
                    if (!match || names.Contains(bundle.Name))
                        continue;
                    names.Add(slot.Quality > 0 ? $"{bundle.Name} ({Tr.T(slot.Quality switch { 1 => "silver", 2 => "gold", _ => "iridium" })}+)" : bundle.Name);
                }
            }
            return names.Count == 0 ? "" : $"{Tr.T("Still needed for")}: {string.Join(", ", names)}";
        }

        private static string OwnedText(Item item)
        {
            int bag = InBackpack(item.QualifiedItemId);
            int chests = 0;
            var seen = new HashSet<object>();
            Utility.ForEachLocation(location =>
            {
                foreach (var (_, chest, _) in PlayerExtrasModule.ChestsIn(location))
                {
                    var items = chest.GetItemsForPlayer();
                    if (seen.Add(items))
                        chests += items.Where(i => i?.QualifiedItemId == item.QualifiedItemId).Sum(i => i.Stack);
                }
                return true;
            });
            if (bag == 0 && chests == 0)
                return "";
            return $"{bag:N0} {Tr.T("in your backpack")}, {chests:N0} {Tr.T("in chests")}";
        }

        /************ villagers ************/

        private static readonly Dictionary<string, (int Day, List<SObject> Loves, List<SObject> Likes)> tasteCache = new();

        private static LookupPage NpcPage(NPC npc)
        {
            var page = new LookupPage { Title = npc.displayName, Portrait = npc };
            var friendship = Game1.player.friendshipData.TryGetValue(npc.Name, out var f) ? f : null;
            page.Subtitle = friendship?.IsMarried() == true ? Tr.T(npc.Gender == Gender.Female ? "Your wife" : npc.Gender == Gender.Male ? "Your husband" : "Your spouse")
                : friendship?.IsDating() == true ? Tr.T("Dating")
                : npc.datable.Value ? Tr.T("Single") : Tr.T("Villager");

            if (npc.Birthday_Season != null && npc.Birthday_Day > 0)
            {
                string when = $"{Utility.getSeasonNameFromNumber(Utility.getSeasonNumber(npc.Birthday_Season))} {npc.Birthday_Day}";
                if (npc.isBirthday())
                    when += $" ({Tr.T("today!")})";
                page.Add("Birthday", when, "birthdaymsg");
            }
            if (friendship != null)
            {
                int max = friendship.IsMarried() ? 14 : npc.datable.Value && !friendship.IsDating() ? 8 : 10;
                int points = friendship.Points;
                int hearts = Math.Min(max, points / 250);
                string text = $"{hearts}/{max} {Tr.T("hearts")}";
                if (hearts < max)
                    text += $"  ({250 - points % 250} {Tr.T("points to the next heart")})";
                page.Add("Friendship", text, "heartfill");
                var today = new List<string>
                {
                    friendship.TalkedToToday ? Tr.T("Talked today") : Tr.T("Not talked to today"),
                    $"{Tr.T("Gifts this week")}: {friendship.GiftsThisWeek}/2",
                };
                if (friendship.GiftsToday > 0)
                    today.Add(Tr.T("Got a gift today"));
                page.Add("Today", string.Join(" · ", today), "bestfriend");
            }
            else
                page.Add("Friendship", Tr.T("You haven't met yet."), "heartfill");
            if (npc.currentLocation != null)
                page.Add("Now at", npc.currentLocation.DisplayName, "pin");
            if (FriendsModule.DayPlansOn && npc.IsVillager)
                page.Add("Today's plan", FriendsModule.PlanText(npc), "villagermap");
            bool firstEvent = true;
            foreach (string line in EventsModule.EventsOf(npc, NoSpoilers))
            {
                page.Add(firstEvent ? "Events" : "", line, firstEvent ? "events" : null);
                firstEvent = false;
            }

            if (npc.CanReceiveGifts())
            {
                var (loves, likes) = Tastes(npc);
                page.Add("Loves", loves.Select(i => ItemChip(i)).OrderByDescending(c => c.Owned).ThenBy(c => c.Name), "heartfill");
                page.Add("Likes", likes.Select(i => ItemChip(i)).OrderByDescending(c => c.Owned).ThenBy(c => c.Name), "gift", cap: 40);
            }
            return page;
        }

        private static (List<SObject> Loves, List<SObject> Likes) Tastes(NPC npc)
        {
            int day = Game1.Date.TotalDays;
            if (tasteCache.TryGetValue(npc.Name, out var cached) && cached.Day == day)
                return (cached.Loves, cached.Likes);
            var loves = new List<SObject>();
            var likes = new List<SObject>();
            var names = new HashSet<string>();
            foreach (var (id, data) in Game1.objectData)
            {
                if (data.Type is "Litter" or "Quest" or "asdf" or "interactive" || data.Category == SObject.junkCategory)
                    continue;
                try
                {
                    if (ItemRegistry.Create("(O)" + id, allowNull: true) is not SObject obj || !obj.canBeGivenAsGift() || !names.Add(obj.DisplayName))
                        continue;
                    int taste = npc.getGiftTasteForThisItem(obj);
                    if (taste == NPC.gift_taste_love)
                        loves.Add(obj);
                    else if (taste == NPC.gift_taste_like)
                        likes.Add(obj);
                }
                catch
                {
                    // modded object that can't be built here
                }
            }
            tasteCache[npc.Name] = (day, loves, likes);
            return (loves, likes);
        }

        /************ animals ************/

        private static void DrawSprite(SpriteBatch b, Rectangle box, Texture2D? texture, Rectangle source)
        {
            if (texture == null || source.Width <= 0 || source.Height <= 0)
                return;
            float scale = Math.Min((box.Width - 8f) / source.Width, (box.Height - 8f) / source.Height);
            int w = (int)(source.Width * scale), h = (int)(source.Height * scale);
            b.Draw(texture, new Rectangle(box.X + (box.Width - w) / 2, box.Y + (box.Height - h) / 2, w, h), source, Color.White);
        }

        private static LookupPage AnimalPage(FarmAnimal animal)
        {
            var data = animal.GetAnimalData();
            var page = new LookupPage
            {
                Title = animal.displayName,
                Subtitle = animal.displayType,
                Picture = (b, box) => DrawSprite(b, box, animal.Sprite?.Texture, new Rectangle(0, 0, animal.Sprite?.SpriteWidth ?? 16, animal.Sprite?.SpriteHeight ?? 16)),
            };
            int age = animal.age.Value;
            int mature = data?.DaysToMature ?? 0;
            page.Add("Age", animal.isAdult() ? Plural(age, Tr.T("day old"), Tr.T("days old")) : $"{Plural(age, Tr.T("day old"), Tr.T("days old"))}, {Tr.T("grown up in")} {Plural(Math.Max(1, mature - age), Tr.T("day"), Tr.T("days"))}", "time");
            int points = animal.friendshipTowardFarmer.Value;
            page.Add("Friendship", $"{points / 200}/5 {Tr.T("hearts")}", "heartfill");
            page.Add("Mood", $"{animal.happiness.Value * 100 / 255}%", "happyanimal");
            var today = new List<string>
            {
                animal.wasPet.Value ? Tr.T("Petted today") : Tr.T("Not petted today"),
                animal.fullness.Value >= 200 ? Tr.T("Has eaten") : Tr.T("Hungry"),
            };
            page.Add("Today", string.Join(" · ", today), "petpet");
            if (animal.isAdult() && data?.ProduceItemIds?.Count > 0)
            {
                var chips = data.ProduceItemIds.Select(p => ItemChip(p.ItemId)).Where(c => c != null).Select(c => c!).ToList();
                page.Add("Produces", chips, "egg");
                if (!string.IsNullOrWhiteSpace(animal.currentProduce.Value))
                    page.Add("Ready now", new[] { ItemChip(animal.currentProduce.Value) }.Where(c => c != null).Select(c => c!), "egg");
            }
            if (animal.home != null)
                page.Add("Lives in", animal.home.GetIndoors()?.DisplayName ?? animal.home.buildingType.Value, "animals");
            page.Add("Sells for", $"{animal.getSellPrice():N0}g", "sellprice");
            return page;
        }

        private static LookupPage PetPage(Pet pet)
        {
            var page = new LookupPage
            {
                Title = pet.displayName,
                Subtitle = TeleportFeatures.Prettify(pet.petType.Value ?? "Pet"),
                Picture = (b, box) => DrawSprite(b, box, pet.Sprite?.Texture, new Rectangle(0, 0, pet.Sprite?.SpriteWidth ?? 32, pet.Sprite?.SpriteHeight ?? 32)),
            };
            int points = pet.friendshipTowardFarmer.Value;
            page.Add("Friendship", $"{points / 100}/10 {Tr.T("hearts")}", "heartfill");
            bool petted = pet.lastPetDay.TryGetValue(Game1.player.UniqueMultiplayerID, out int last) && last == Game1.Date.TotalDays;
            page.Add("Today", petted ? Tr.T("Petted today") : Tr.T("Not petted today"), "petpet");
            return page;
        }

        private static LookupPage HorsePage(Horse horse)
        {
            var page = new LookupPage
            {
                Title = string.IsNullOrWhiteSpace(horse.displayName) ? Tr.T("Horse") : horse.displayName,
                Subtitle = Tr.T("Horse"),
                Picture = (b, box) => DrawSprite(b, box, horse.Sprite?.Texture, new Rectangle(0, 0, 32, 32)),
            };
            page.Add("Rider", horse.rider?.Name ?? Tr.T("Nobody"), "horseshoe");
            return page;
        }

        /************ monsters ************/

        private static LookupPage MonsterPage(Monster monster)
        {
            var page = new LookupPage
            {
                Title = monster.displayName,
                Subtitle = Tr.T("Monster"),
                Picture = (b, box) => DrawSprite(b, box, monster.Sprite?.Texture, new Rectangle(0, 0, monster.Sprite?.SpriteWidth ?? 16, monster.Sprite?.SpriteHeight ?? 24)),
            };
            page.Add("Health", $"{monster.Health:N0} / {monster.MaxHealth:N0}", "heartfill");
            page.Add("Hits for", $"{monster.DamageToFarmer} · {Tr.T("defense")} {monster.resilience.Value}", "swordplus");
            page.Add("XP", $"{monster.ExperienceGained} {Tr.T("combat XP")}", "xp");
            var drops = new List<LookupChip>();
            var data = Game1.content.Load<Dictionary<string, string>>("Data\\Monsters");
            if (data.TryGetValue(monster.Name, out string? raw))
            {
                var fields = raw.Split('/');
                if (fields.Length > 6)
                {
                    var parts = fields[6].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    for (int i = 0; i + 1 < parts.Length; i += 2)
                    {
                        string id = parts[i].StartsWith('-') ? parts[i][1..] : parts[i];
                        if (!double.TryParse(parts[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double chance))
                            continue;
                        var chip = ItemChip(id);
                        if (chip != null && drops.All(d => d.Item?.QualifiedItemId != chip.Item?.QualifiedItemId))
                            drops.Add(chip with { Name = $"{chip.Name} ({Math.Min(100, chance * 100):0.#}%)" });
                    }
                }
            }
            page.Add("Drops", drops, "monsterloot");
            page.Add("You've slain", Plural(Game1.stats.getMonstersKilled(monster.Name), Tr.T("of these"), Tr.T("of these")), "skull");
            return page;
        }

        /************ crops, trees, machines ************/

        private LookupPage CropPage(HoeDirt dirt)
        {
            var crop = dirt.crop;
            var (title, lines) = this.Capture(() => this.DescribeCrop(dirt));
            var page = new LookupPage { Title = title ?? CropName(crop), Subtitle = Tr.T("Crop"), Icon = "sprout" };
            var harvest = ItemChip(crop.forageCrop.Value ? null : crop.indexOfHarvest.Value);
            if (harvest?.Item != null)
                page.Item = harvest.Item;
            page.Add("Now", string.Join(" · ", lines.Select(Tr.T)), "sprout");
            var data = crop.GetData();
            if (data != null)
            {
                string seasons = SeasonsText(data.Seasons);
                if (seasons.Length > 0)
                    page.Add("Seasons", seasons, "season");
            }
            if (dirt.fertilizer.Value is { Length: > 0 } fert)
            {
                var chips = FarmModule.ExtraFertilizers(dirt).Append(fert).Select(id => ItemChip(id)!).Where(c => c != null).ToArray();
                if (chips.Length > 0)
                    page.Add("Fertilizer", chips, "tr_fertilizer");
            }
            if (harvest != null)
                page.Add("Harvest", new[] { harvest }, "giantcrop");
            var seed = ItemChip(crop.netSeedIndex.Value);
            if (seed != null)
                page.Add("Seed", new[] { seed }, "seedbag");
            return page;
        }

        private LookupPage FruitTreePage(FruitTree tree)
        {
            var (title, lines) = this.Capture(() => this.DescribeFruitTree(tree));
            var page = new LookupPage { Title = title ?? Tr.T("Fruit tree"), Subtitle = Tr.T("Fruit tree"), Icon = "treeinfo" };
            page.Add("Now", string.Join(" · ", lines.Select(Tr.T)), "treeinfo");
            try
            {
                var data = tree.GetData();
                if (data != null)
                {
                    page.Add("Seasons", SeasonsText(data.Seasons), "season");
                    page.Add("Fruit", data.Fruit?.Select(f => ItemChip(f.ItemId)).Where(c => c != null).Select(c => c!) ?? Enumerable.Empty<LookupChip>(), "sprout");
                }
            }
            catch
            {
                // modded tree without data
            }
            var sapling = ItemChip("(O)" + tree.treeId.Value);
            if (sapling != null)
                page.Add("Sapling", new[] { sapling }, "seedbag");
            return page;
        }

        private LookupPage TreePage(Tree tree)
        {
            var (title, lines) = this.Capture(() => this.DescribeTree(tree));
            var page = new LookupPage { Title = Tr.T(title ?? "Tree"), Subtitle = Tr.T("Tree"), Icon = "treeinfo" };
            page.Add("Now", string.Join(" · ", lines.Select(Tr.T)), "treeinfo");
            try
            {
                var data = tree.GetData();
                if (data != null)
                {
                    var seed = ItemChip(data.SeedItemId);
                    if (seed != null)
                        page.Add("Seed", new[] { seed }, "seedbag");
                    if (data.TapItems?.Count > 0)
                        page.Add("Tapper gives", data.TapItems.Select(t => ItemChip(t.ItemId)).Where(c => c != null).Select(c => c!), "keg");
                }
            }
            catch
            {
                // modded tree without data
            }
            return page;
        }

        private LookupPage? BushPage(Bush bush)
        {
            var (title, lines) = this.Capture(() => this.DescribeBush(bush));
            if (title == null)
                return null;
            var page = new LookupPage { Title = title, Subtitle = Tr.T("Bush"), Icon = "treeinfo" };
            page.Add("Now", string.Join(" · ", lines.Select(Tr.T)), "treeinfo");
            if (bush.size.Value == Bush.greenTeaBush && !bush.modData.ContainsKey(CustomBushKey))
            {
                var leaves = ItemChip("(O)815");
                if (leaves != null)
                    page.Add("Gives", new[] { leaves }, "sprout");
            }
            return page;
        }

        private LookupPage MachinePage(SObject machine)
        {
            var (title, lines) = this.Capture(() => this.DescribeMachine(machine));
            var page = new LookupPage { Title = title ?? machine.DisplayName, Subtitle = Tr.T("Machine"), Item = machine.getOne() };
            var product = machine.heldObject.Value;
            if (product != null)
                page.Add("Making", new[] { ItemChip(product, product.Stack > 1 ? $"{product.DisplayName} x{product.Stack}" : null) }, "keg");
            page.Add("Ready", string.Join(" · ", lines.Skip(1).Select(Tr.T)), "time");
            page.Add("The machine", new[] { ItemChip(machine.getOne()) }, "machines");
            return page;
        }
    }
}
