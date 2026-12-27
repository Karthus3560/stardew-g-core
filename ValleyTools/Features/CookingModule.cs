using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Inventories;
using StardewValley.Menus;
using StardewValley.Objects;
using ValleyTools.Framework;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Cooking page: dish quality, free cooking, a kitchen anywhere and a browser for every cooking and crafting recipe.</summary>
    internal sealed class CookingModule : FeatureModule
    {
        private const string QualityPatch = "cooking.qualitypatch";
        private const string FreePatch = "cooking.freepatch";

        /// <summary>0 = game rules, 1 = silver, 2 = gold, 3 = iridium, 4 = lucky.</summary>
        private const string KeyQuality = "cooking.quality";
        private const string KeyFree = "cooking.free";
        private const string KeyFreeCraft = "cooking.freecraft";
        /// <summary>Crafting materials needed: 0 = all, then steps of <see cref="CraftCosts"/>.</summary>
        private const string KeyCraftCost = "cooking.craftcost";
        /// <summary>How many a craft makes: 0 = the usual, then <see cref="CraftBatches"/>.</summary>
        private const string KeyCraftBatch = "cooking.craftbatch";
        private const string RecipePatch = "cooking.recipepatch";
        /// <summary>0 = cooking, 1 = crafting, 2 = both.</summary>
        private const string KeyList = "cooking.list";
        /// <summary>0 = all, 1 = known, 2 = not known.</summary>
        private const string KeyKnown = "cooking.known";

        /// <summary>Player mod data listing the recipes this menu taught ("c:Name" or "r:Name", '/'-separated).</summary>
        private const string LearnedKey = "ValleyTools.Cooking.Learned";

        private static readonly string[] QualityModes = { "Normal", "Silver", "Gold", "Iridium", "Lucky" };
        private static readonly int[] CraftCosts = { 100, 75, 50, 25 };
        private static readonly int[] CraftBatches = { 1, 2, 3, 5 };
        private static readonly string[] ListModes = { "Cooking", "Crafting", "Both" };
        private static readonly string[] KnownModes = { "All", "Known", "Not known" };

        private static CookingModule instance = null!;

        /// <summary>The cooking page currently creating a dish (set only during a click).</summary>
        private static CraftingPage? cookingPage;

        public override string Id => "cooking";
        public override string Name => "Cooking & Crafting";
        public override string Icon => IconOr("cookpot", "potion");

        public CookingModule()
        {
            instance = this;
        }

        private static string IconOr(string wanted, string fallback)
            => Mod.Icons.ContainsKey(wanted) ? wanted : fallback;

        /************ hooks ************/

        public override void Patch(Harmony harmony)
        {
            this.TryPatch(QualityPatch, () =>
            {
                var click = AccessTools.Method(typeof(CraftingPage), "clickCraftingRecipe")
                    ?? throw new InvalidOperationException("CraftingPage.clickCraftingRecipe not found.");
                harmony.Patch(click,
                    prefix: new HarmonyMethod(typeof(CookingModule), nameof(Click_Prefix)),
                    finalizer: new HarmonyMethod(typeof(CookingModule), nameof(Click_Finalizer)));
                harmony.Patch(AccessTools.Method(typeof(CraftingRecipe), nameof(CraftingRecipe.createItem)),
                    postfix: new HarmonyMethod(typeof(CookingModule), nameof(CreateItem_Postfix)));
            });

            this.TryPatch(RecipePatch, () => harmony.Patch(
                AccessTools.Constructor(typeof(CraftingRecipe), new[] { typeof(string), typeof(bool) }),
                postfix: new HarmonyMethod(typeof(CookingModule), nameof(Recipe_Postfix))));

            this.TryPatch(FreePatch, () =>
            {
                harmony.Patch(AccessTools.Method(typeof(CraftingRecipe), nameof(CraftingRecipe.doesFarmerHaveIngredientsInInventory)),
                    postfix: new HarmonyMethod(typeof(CookingModule), nameof(HasIngredients_Postfix)));
                harmony.Patch(AccessTools.Method(typeof(CraftingRecipe), nameof(CraftingRecipe.consumeIngredients)),
                    prefix: new HarmonyMethod(typeof(CookingModule), nameof(Consume_Prefix)));
            });
        }

        public override IEnumerable<MenuOption> Build()
        {
            yield return new HeaderOption("Kitchen");
            yield return new ActionsOption("cooking.kitchen", "Cook anywhere", ActionsOption.Do("Open kitchen", OpenKitchen, "bigSelect"))
            {
                Description = "Opens the cooking menu wherever you are. Uses your backpack plus the fridge and mini-fridges where you stand. In single player your house's fridges are always included.",
                Keywords = "kitchen stove oven fridge remote cook",
                Icon = IconOr("cookpot", "potion"),
                Available = () => Context.IsWorldReady,
            };
            yield return new ChoiceOption(KeyQuality, "Dish quality", QualityModes, () => Math.Clamp(Val(KeyQuality), 0, QualityModes.Length - 1), v => Set(KeyQuality, v))
            {
                Description = "Quality of the dishes you cook. Normal: game rules (Qi Seasoning still works). Lucky: every dish rolls Silver, Gold or Iridium, with better odds on lucky days and with higher skills. A dish you're already holding keeps its quality so new ones stack.",
                Keywords = "quality star iridium gold silver food dish seasoning",
                Icon = IconOr("dishquality", "star"),
                Available = () => this.IsPatched(QualityPatch),
            };
            yield return Toggle(KeyFree, "Free cooking", "Cook any recipe you know without having or using its ingredients.", "no ingredients free food", icon: IconOr("freecook", "gift"), available: () => this.IsPatched(FreePatch));
            yield return Toggle(KeyFreeCraft, "Free crafting", "Craft any recipe you know without having or using its materials.", "no materials free craft", icon: "hammer", available: () => this.IsPatched(FreePatch));

            yield return new ChoiceOption(KeyCraftCost, "Crafting cost", CraftCosts.Select(c => c + "%").ToArray(), () => Math.Clamp(Val(KeyCraftCost), 0, CraftCosts.Length - 1), v => Set(KeyCraftCost, v))
            {
                Description = "How much of each material a craft takes, rounded up and never less than one. Works on every crafting recipe, from other mods too. Cooking stays the same.",
                Keywords = "cheaper recipes materials bombs half price",
                Icon = "craftcost",
                Available = () => this.IsPatched(RecipePatch),
            };
            yield return new ChoiceOption(KeyCraftBatch, "Crafting batch", CraftBatches.Select(c => "x" + c).ToArray(), () => Math.Clamp(Val(KeyCraftBatch), 0, CraftBatches.Length - 1), v => Set(KeyCraftBatch, v))
            {
                Description = "How many you get from one craft for the same materials, like x5 bait or bombs. Rings and other things that don't stack stay at one.",
                Keywords = "more bigger batch multiply fertilizer bait bombs",
                Icon = "craftbatch",
                Available = () => this.IsPatched(RecipePatch),
            };

            yield return new HeaderOption("Recipes");
            if (!Context.IsWorldReady)
            {
                yield return new NoteOption("cooking.noworld", "Load a save to see your recipes.");
                yield break;
            }

            yield return new NoteOption("cooking.summary", "")
            {
                DynamicLabel = Summary,
            };
            yield return new ActionsOption("cooking.learnall", "Learn all recipes",
                ActionsOption.Do("Cooking", () => LearnAll(cooking: true), "newRecipe"),
                ActionsOption.Do("Crafting", () => LearnAll(cooking: false), "newRecipe"))
            {
                Description = "Teaches you every cooking or every crafting recipe in the game (mod recipes included).",
                Keywords = "unlock all recipes learn cookbook",
                Icon = IconOr("recipebook", "scroll"),
            };
            yield return new ActionsOption("cooking.forgetlearned", "Undo learned here", ActionsOption.Do("Forget", ForgetLearned, "trashcan"))
            {
                DynamicLabel = () => Tr.F($"Undo learned here ({LearnedHere().Count})"),
                Description = "Forgets only the recipes this menu taught you (single rows and Learn all). Recipes you learned in the game are kept.",
                Keywords = "forget reset recipes undo",
                Icon = IconOr("recipebook", "scroll"),
            };
            yield return new ChoiceOption(KeyList, "Recipes in this list", ListModes, () => Math.Clamp(Val(KeyList), 0, ListModes.Length - 1), v => { Set(KeyList, v); Mod.RebuildMenu(); })
            {
                Description = "Which recipe list appears below.",
                Keywords = "filter recipes list",
                Icon = "search",
            };
            yield return new ChoiceOption(KeyKnown, "Which recipes", KnownModes, () => Math.Clamp(Val(KeyKnown), 0, KnownModes.Length - 1), v => { Set(KeyKnown, v); Mod.RebuildMenu(); })
            {
                Description = "Show all recipes, only the ones you know, or only the ones you don't know yet.",
                Keywords = "filter known unknown missing",
                Icon = "eye",
            };

            int list = Val(KeyList);
            if (list == 0 || list == 2)
            {
                yield return new HeaderOption("Cooking recipes");
                foreach (var row in RecipeRows(cooking: true))
                    yield return row;
            }
            if (list == 1 || list == 2)
            {
                yield return new HeaderOption("Crafting recipes");
                foreach (var row in RecipeRows(cooking: false))
                    yield return row;
            }
        }

        /************ recipe browser ************/

        private static StardewValley.Network.NetStringDictionary<int, Netcode.NetInt> Known(bool cooking)
            => cooking ? Game1.player.cookingRecipes : Game1.player.craftingRecipes;

        private static Dictionary<string, string> AllRecipes(bool cooking)
            => (cooking ? CraftingRecipe.cookingRecipes : CraftingRecipe.craftingRecipes) ?? new Dictionary<string, string>();

        private static string Summary()
        {
            if (!Context.IsWorldReady)
                return "";
            int cookKnown = AllRecipes(true).Keys.Count(k => Game1.player.cookingRecipes.ContainsKey(k));
            int craftKnown = AllRecipes(false).Keys.Count(k => Game1.player.craftingRecipes.ContainsKey(k));
            return Tr.F($"You know {cookKnown}/{AllRecipes(true).Count} cooking and {craftKnown}/{AllRecipes(false).Count} crafting recipes.");
        }

        private static IEnumerable<MenuOption> RecipeRows(bool cooking)
        {
            int known = Val(KeyKnown);
            var entries = new List<(CraftingRecipe Recipe, string ItemId, string Icon)>();
            foreach (string name in AllRecipes(cooking).Keys)
            {
                bool isKnown = Known(cooking).ContainsKey(name);
                if ((known == 1 && !isKnown) || (known == 2 && isKnown))
                    continue;
                try
                {
                    var recipe = new CraftingRecipe(name, cooking);
                    if (recipe.name != name)
                        continue; // broken data: the game swapped in a fallback recipe
                    var data = recipe.GetItemData(useFirst: true);
                    entries.Add((recipe, recipe.getIndexOfMenuView(), "item:" + data.QualifiedItemId));
                }
                catch (Exception ex)
                {
                    Monitor.Log($"Skipped recipe '{name}': {ex.Message}", LogLevel.Trace);
                }
            }

            if (entries.Count == 0)
            {
                yield return new NoteOption("cooking.none." + (cooking ? "c" : "r"), "No recipes here.");
                yield break;
            }

            foreach (var (recipe, itemId, icon) in entries.OrderBy(e => e.Recipe.DisplayName, StringComparer.CurrentCultureIgnoreCase))
            {
                string name = recipe.name;
                string display = recipe.DisplayName;
                yield return new ToggleOption($"cooking.recipe.{(cooking ? "c" : "r")}.{name}", display,
                    () => Context.IsWorldReady && Known(cooking).ContainsKey(name),
                    v => SetKnown(cooking, name, v))
                {
                    DynamicLabel = () => display + CountText(cooking, name, itemId),
                    Description = Describe(recipe, cooking),
                    Keywords = "recipe " + (cooking ? "cooking food dish" : "crafting craft") + " " + name,
                    Icon = icon,
                };
            }
        }

        /// <summary>" (cooked 3x)" style suffix, or empty.</summary>
        private static string CountText(bool cooking, string name, string itemId)
        {
            if (!Context.IsWorldReady)
                return "";
            int count = 0;
            if (cooking)
                Game1.player.recipesCooked.TryGetValue(itemId, out count);
            else
                Game1.player.craftingRecipes.TryGetValue(name, out count);
            return count > 0 ? $"  ({(cooking ? "cooked" : "made")} {count}x)" : "";
        }

        private static string Describe(CraftingRecipe recipe, bool cooking)
        {
            var parts = recipe.recipeList.Select(p => $"{p.Value} {recipe.getNameFromIndex(p.Key)}");
            string needs = string.Join(", ", parts);
            string makes = recipe.numberProducedPerCraft > 1 ? Tr.F($" Makes {recipe.numberProducedPerCraft}.") : "";
            string how = UnlockHint(recipe.name, cooking);
            return Tr.F($"Needs: {needs}.{makes}{how}\nCheck to learn it, uncheck to forget it.");
        }

        /// <summary>Plain hint for how the game normally teaches the recipe.</summary>
        private static string UnlockHint(string name, bool cooking)
        {
            if (!AllRecipes(cooking).TryGetValue(name, out string? raw))
                return "";
            string condition = ArgUtility.Get(raw.Split('/'), cooking ? 3 : 4) ?? "";
            if (condition == "default")
                return " Known from the start.";
            if (CraftingRecipe.TryParseLevelRequirement(name, raw, cooking, out int skill, out int level, logErrors: false))
            {
                string skillName = Farmer.getSkillDisplayNameFromIndex(skill);
                return Tr.F($" Learned at {skillName} level {level}.");
            }
            string[] words = ArgUtility.SplitBySpace(condition);
            if (words.Length >= 3 && words[0] == "f")
                return Tr.F($" Learned from {words[1]} at {words[2]} hearts.");
            return "";
        }

        private static void SetKnown(bool cooking, string name, bool learn)
        {
            if (!Context.IsWorldReady)
                return;
            var known = Known(cooking);
            var learned = LearnedHere();
            string tag = (cooking ? "c:" : "r:") + name;
            if (learn)
            {
                if (known.TryAdd(name, 0))
                    learned.Add(tag);
            }
            else
            {
                known.Remove(name);
                learned.Remove(tag);
            }
            SaveLearned(learned);
        }

        private static void LearnAll(bool cooking)
        {
            if (!Context.IsWorldReady)
                return;
            var known = Known(cooking);
            var learned = LearnedHere();
            int added = 0;
            foreach (string name in AllRecipes(cooking).Keys)
            {
                if (known.TryAdd(name, 0))
                {
                    learned.Add((cooking ? "c:" : "r:") + name);
                    added++;
                }
            }
            SaveLearned(learned);
            Game1.addHUDMessage(new HUDMessage(added > 0 ? Tr.F($"Learned {added} {(cooking ? "cooking" : "crafting")} recipes.") : Tr.T("You already know them all."), HUDMessage.newQuest_type));
        }

        private static void ForgetLearned()
        {
            if (!Context.IsWorldReady)
                return;
            int removed = 0;
            foreach (string tag in LearnedHere())
            {
                if (tag.Length < 3)
                    continue;
                bool cooking = tag[0] == 'c';
                if (Known(cooking).Remove(tag[2..]))
                    removed++;
            }
            SaveLearned(new HashSet<string>());
            Game1.addHUDMessage(new HUDMessage(Tr.F($"Forgot {removed} recipes."), HUDMessage.error_type));
            Mod.RebuildMenu();
        }

        private static HashSet<string> LearnedHere()
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (Context.IsWorldReady && Game1.player.modData.TryGetValue(LearnedKey, out string? raw) && !string.IsNullOrEmpty(raw))
            {
                foreach (string tag in raw.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                    set.Add(tag);
            }
            return set;
        }

        private static void SaveLearned(HashSet<string> set)
        {
            if (set.Count == 0)
                Game1.player.modData.Remove(LearnedKey);
            else
                Game1.player.modData[LearnedKey] = string.Join("\n", set);
        }

        /************ cook anywhere ************/

        private static void OpenKitchen()
        {
            if (!Context.IsWorldReady)
                return;
            var player = Game1.player;
            var here = player.currentLocation;

            // fridges where you stand are locked like the game does (their locks only tick in the current location)
            var local = here != null ? Fridges(here) : new List<Chest>();
            // your house's fridges from afar: single player only, where nobody else can open them at the same time
            var remote = new List<Chest>();
            var home = Utility.getHomeOfFarmer(player);
            if (!Context.IsMultiplayer && home != null && home != here)
                remote.AddRange(Fridges(home).Where(c => !local.Contains(c)));

            Game1.activeClickableMenu?.exitThisMenu(false);
            new MultipleMutexRequest(local.Select(f => f.mutex).ToList(), request =>
            {
                var containers = new List<IInventory>();
                foreach (var chest in local.Concat(remote))
                    containers.Add(chest.Items);
                int w = 800 + IClickableMenu.borderWidth * 2;
                int h = 600 + IClickableMenu.borderWidth * 2;
                Vector2 pos = Utility.getTopLeftPositionForCenteringOnScreen(w, h);
                Game1.activeClickableMenu = new CraftingPage((int)pos.X, (int)pos.Y, w, h, cooking: true, standaloneMenu: true, containers)
                {
                    exitFunction = request.ReleaseLocks,
                };
            }, _ => Game1.showRedMessage(Game1.content.LoadString("Strings\\UI:Kitchen_InUse")));
        }

        /// <summary>The fridge and mini-fridges in a location.</summary>
        private static List<Chest> Fridges(GameLocation place)
        {
            var fridges = new List<Chest>();
            var fridge = place.GetFridge();
            if (fridge != null)
                fridges.Add(fridge);
            foreach (SObject obj in place.objects.Values)
            {
                if (obj is Chest chest && chest.bigCraftable.Value && chest.fridge.Value && !fridges.Contains(chest))
                    fridges.Add(chest);
            }
            return fridges;
        }

        /************ patches ************/

        private static void Click_Prefix(CraftingPage __instance)
        {
            cookingPage = __instance.cooking ? __instance : null;
        }

        private static Exception? Click_Finalizer(Exception? __exception)
        {
            cookingPage = null;
            return __exception;
        }

        private static void CreateItem_Postfix(CraftingRecipe __instance, Item __result)
        {
            var page = cookingPage;
            if (page == null || !__instance.isCookingRecipe || __result is not SObject)
                return;
            int mode = Val(KeyQuality);
            if (mode <= 0)
                return;
            Guard(instance, QualityPatch, () =>
            {
                int quality = mode switch
                {
                    1 => SObject.medQuality,
                    2 => SObject.highQuality,
                    3 => SObject.bestQuality,
                    _ => RollLucky(),
                };
                // match a dish already in hand so the new one stacks with it
                if (mode == 4 && page.heldItem is SObject held && held.QualifiedItemId == __result.QualifiedItemId && held.Quality > 0)
                    quality = held.Quality;
                __result.Quality = quality;
            });
        }

        /// <summary>Crafting cost and batch: change the recipe as it's read, so the menu, its tooltips and the craft all agree.</summary>
        private static void Recipe_Postfix(CraftingRecipe __instance)
        {
            int cost = Val(KeyCraftCost), batch = Val(KeyCraftBatch);
            if (__instance.isCookingRecipe || (cost <= 0 && batch <= 0))
                return;
            Guard(instance, RecipePatch, () =>
            {
                int percent = CraftCosts[Math.Clamp(cost, 0, CraftCosts.Length - 1)];
                if (percent < 100)
                {
                    foreach (string id in __instance.recipeList.Keys.ToList())
                        __instance.recipeList[id] = Math.Max(1, (__instance.recipeList[id] * percent + 99) / 100);
                }
                int times = CraftBatches[Math.Clamp(batch, 0, CraftBatches.Length - 1)];
                if (times > 1 && __instance.GetItemData(useFirst: true)?.QualifiedItemId is { } made && ItemRegistry.Create(made, 1, allowNull: true) is { } item && item.maximumStackSize() > 1)
                    __instance.numberProducedPerCraft *= times;
            });
        }

        /// <summary>Silver, gold or iridium; odds grow with overall skill level, luck buffs and daily luck.</summary>
        private static int RollLucky()
        {
            var player = Game1.player;
            double skill = Math.Clamp(player.Level / 25.0, 0, 1);
            double luck = player.DailyLuck + 0.02 * player.LuckLevel;
            double iridium = Math.Clamp(0.05 + 0.15 * skill + luck, 0.02, 0.5);
            double gold = Math.Clamp(0.30 + 0.25 * skill + luck, 0.15, 0.8);
            double roll = Game1.random.NextDouble();
            if (roll < iridium)
                return SObject.bestQuality;
            if (roll < iridium + gold)
                return SObject.highQuality;
            return SObject.medQuality;
        }

        /// <summary>Free cooking/crafting applies only inside a crafting or cooking menu.</summary>
        /// <summary>Whether recipes on a crafting page need no materials, also while that page is still being made.</summary>
        internal static bool IsFreeFor(bool cooking) => instance.IsPatched(FreePatch) && On(cooking ? KeyFree : KeyFreeCraft);

        private static bool IsFree(CraftingRecipe recipe)
        {
            var menu = Game1.activeClickableMenu;
            if (recipe.isCookingRecipe)
                return On(KeyFree) && menu is CraftingPage;
            return On(KeyFreeCraft) && (menu is CraftingPage || menu is GameMenu);
        }

        private static void HasIngredients_Postfix(CraftingRecipe __instance, ref bool __result)
        {
            if (__result || !(On(KeyFree) || On(KeyFreeCraft)))
                return;
            bool free = false;
            Guard(instance, FreePatch, () => free = IsFree(__instance));
            if (free)
                __result = true;
        }

        /// <summary>What a craft costs right now, in percent.</summary>
        internal static int CraftPercent => CraftCosts[Math.Clamp(Val(KeyCraftCost), 0, CraftCosts.Length - 1)];
        internal static bool CraftBatched => Val(KeyCraftBatch) > 0;

        private static bool Consume_Prefix(CraftingRecipe __instance)
        {
            CraftMenuModule.NoteCheapCraft(__instance);
            if (!(On(KeyFree) || On(KeyFreeCraft)))
                return true;
            bool free = false;
            Guard(instance, FreePatch, () => free = IsFree(__instance));
            return !free;
        }
    }
}
