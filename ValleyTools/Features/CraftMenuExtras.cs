using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;
using ValleyTools.Framework;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Extras for the game's crafting and cooking pages, with or without the tidy menu:
    /// craft an amount you pick (Shift + right-click), recycle crafted items, and gift tastes in the recipe tooltip.
    /// Mouse and keyboard only; nothing here changes what a controller does.</summary>
    internal sealed partial class CraftMenuModule
    {
        internal const string KeyBulk = "craftmenu.bulk", KeyRecycle = "craftmenu.recycle", KeyTastes = "craftmenu.tastes", KeyTastesKnown = "craftmenu.tastesknown";
        private const string ExtrasPatch = "craftmenu.extras";
        private const int TastesOff = 0, TastesAlways = 1, TastesShift = 2;
        private const int ValuableGold = 1000;
        private static readonly string[] TasteModes = { "Off", "Always", "While Shift is held" };
        private static readonly string[] KnownModes = { "Everyone", "Only what you've found out" };

        private static MethodInfo? clickRecipe, containerContents;

        private void PatchExtras(Harmony harmony)
        {
            this.TryPatch(ExtrasPatch, () =>
            {
                var type = typeof(CraftingPage);
                clickRecipe = AccessTools.Method(type, "clickCraftingRecipe") ?? throw new InvalidOperationException("CraftingPage.clickCraftingRecipe not found.");
                containerContents = AccessTools.Method(type, "getContainerContents") ?? throw new InvalidOperationException("CraftingPage.getContainerContents not found.");
                harmony.Patch(AccessTools.Method(type, nameof(CraftingPage.receiveRightClick)), prefix: new HarmonyMethod(typeof(CraftMenuModule), nameof(ExtrasRightClick_Prefix)) { priority = Priority.High });
                harmony.Patch(AccessTools.Method(type, nameof(CraftingPage.receiveLeftClick)), prefix: new HarmonyMethod(typeof(CraftMenuModule), nameof(ExtrasLeftClick_Prefix)) { priority = Priority.High });
                harmony.Patch(AccessTools.Method(type, nameof(CraftingPage.draw), new[] { typeof(SpriteBatch) }), postfix: new HarmonyMethod(typeof(CraftMenuModule), nameof(ExtrasDraw_Postfix)));
            });
        }

        private IEnumerable<MenuOption> ExtraRows()
        {
            bool works() => this.IsPatched(ExtrasPatch);
            yield return new HeaderOption("Extras");
            yield return new ToggleOption(KeyBulk, "Craft an amount", () => Val(KeyBulk, 1) != 0, v => Set(KeyBulk, v))
            {
                Description = "Shift + right-click a recipe to type or pick how many to make, with the total materials it takes. The most you can pick counts your backpack and every chest the menu uses, farm chests too. The game's own Shift-click (5) and Ctrl + Shift-click (25) still work.",
                Keywords = "bulk shift many amount batch craft multiple",
                Icon = "craftbulk",
                Available = works,
            };
            yield return new ToggleOption(KeyRecycle, "Recycling", () => On(KeyRecycle), v => Set(KeyRecycle, v))
            {
                Description = "A recycle button above the crafting menu's trash can. Drop a crafted item on it to get back what the recipe costs now (after Crafting cost and Crafting batch). Nothing comes back with Free crafting. Quest items, bars, anything holding something and recipes that take \"any\" of a kind can't be recycled. Asks first for things worth 1,000g or more.",
                Keywords = "recycle uncraft dismantle salvage refund materials",
                Icon = "craftrecycle",
                Available = works,
            };
            yield return new ChoiceOption(KeyTastes, "Gift tastes", TasteModes, () => Math.Clamp(Val(KeyTastes, TastesAlways), 0, TasteModes.Length - 1), v => Set(KeyTastes, v))
            {
                Description = "Who loves and who likes what a recipe makes, in a box beside its tooltip. Uses the same gift data as Lookup.",
                Keywords = "gift tastes loves likes villagers present tooltip",
                Icon = "crafttastes",
                Available = works,
            };
            yield return new ChoiceOption(KeyTastesKnown, "Gift tastes shown", KnownModes, () => Math.Clamp(Val(KeyTastesKnown), 0, KnownModes.Length - 1), v => Set(KeyTastesKnown, v))
            {
                Description = "Everyone: every villager's taste, like Lookup. Only what you've found out: the tastes you've learned by giving gifts, the same as the game's gift log.",
                Keywords = "spoilers discovered known gift log",
                Icon = "crafttastes",
                Available = () => works() && Val(KeyTastes, TastesAlways) != TastesOff,
            };
        }

        /************ craft an amount ************/

        private static (ClickableTextureComponent Button, CraftingRecipe Recipe)? RecipeAt(CraftingPage page, int x, int y)
        {
            if (page.currentCraftingPage < 0 || page.currentCraftingPage >= page.pagesOfCraftingRecipes.Count)
                return null;
            foreach (var pair in page.pagesOfCraftingRecipes[page.currentCraftingPage])
            {
                if (pair.Key.containsPoint(x, y, 4) && !pair.Key.hoverText.Equals("ghosted"))
                    return (pair.Key, pair.Value);
            }
            return null;
        }

        internal static IList<Item> Contents(CraftingPage page) => containerContents?.Invoke(page, null) as IList<Item> ?? new List<Item>();

        /// <summary>How many times the recipe can be made from the backpack and the page's chests.</summary>
        internal static int MostCrafts(CraftingPage page, CraftingRecipe recipe)
        {
            if (CookingModule.IsFreeFor(recipe.isCookingRecipe))
                return 999;
            int most = recipe.getCraftableCount(Contents(page));
            return Math.Clamp(most, 0, 999);
        }

        private static bool ExtrasRightClick_Prefix(CraftingPage __instance, int x, int y)
        {
            if (Val(KeyBulk, 1) == 0 || Game1.options.gamepadControls || !Game1.oldKBState.IsKeyDown(Keys.LeftShift) && !Game1.oldKBState.IsKeyDown(Keys.RightShift))
                return true;
            bool used = false;
            Guard(instance, ExtrasPatch, () =>
            {
                if (RecipeAt(__instance, x, y) is not { } hit)
                    return;
                used = true;
                int most = MostCrafts(__instance, hit.Recipe);
                if (most <= 0)
                {
                    Game1.playSound("cancel");
                    return;
                }
                Game1.activeClickableMenu.SetChildMenu(new CraftAmountMenu(__instance, hit.Button, hit.Recipe, most)); // on top, so the page keeps its chests and closes as usual
                Game1.playSound("bigSelect");
            });
            return !used;
        }

        /// <summary>Make the recipe up to <paramref name="times"/> times. What doesn't fit on the cursor goes into the backpack.</summary>
        internal static int CraftTimes(CraftingPage page, ClickableTextureComponent button, CraftingRecipe recipe, int times)
        {
            int made = 0;
            for (int i = 0; i < times; i++)
            {
                if (!CookingModule.IsFreeFor(recipe.isCookingRecipe) && !recipe.doesFarmerHaveIngredientsInInventory(Contents(page)))
                    break;
                if (page.heldItem != null && !CanTakeMore(page.heldItem, recipe))
                {
                    if (!Game1.player.couldInventoryAcceptThisItem(page.heldItem))
                        break;
                    var rest = Game1.player.addItemToInventory(page.heldItem);
                    page.heldItem = rest;
                    if (rest != null)
                        break;
                }
                var before = page.heldItem;
                int stack = before?.Stack ?? 0;
                clickRecipe!.Invoke(page, new object[] { button, made == 0 });
                if (page.heldItem == before && (page.heldItem?.Stack ?? 0) == stack)
                    break; // the game refused, e.g. a different quality on the cursor
                made++;
            }
            if (page.heldItem != null && Game1.player.couldInventoryAcceptThisItem(page.heldItem))
                page.heldItem = Game1.player.addItemToInventory(page.heldItem);
            return made;
        }

        private static bool CanTakeMore(Item held, CraftingRecipe recipe)
        {
            var one = recipe.createItem();
            return held.Name == one.Name && held.getOne().canStackWith(one.getOne()) && held.Stack + recipe.numberProducedPerCraft - 1 < held.maximumStackSize();
        }

        /// <summary>A small window to pick an amount, with the total materials it takes.</summary>
        private sealed class CraftAmountMenu : IClickableMenu
        {
            private readonly CraftingPage page;
            private readonly ClickableTextureComponent button;
            private readonly CraftingRecipe recipe;
            private readonly int most;
            private int amount = 1;
            private bool typed;
            private readonly ClickableTextureComponent minus, plus, ok, cancel;
            private readonly ClickableComponent max;

            public CraftAmountMenu(CraftingPage page, ClickableTextureComponent button, CraftingRecipe recipe, int most)
                : base(Game1.uiViewport.Width / 2 - 320, Game1.uiViewport.Height / 2 - 200, 640, 400)
            {
                this.page = page;
                this.button = button;
                this.recipe = recipe;
                this.most = most;
                int x = this.xPositionOnScreen, y = this.yPositionOnScreen;
                this.minus = new ClickableTextureComponent(new Rectangle(x + 40, y + 96, 48, 44), Game1.mouseCursors, new Rectangle(177, 345, 7, 8), 6f);
                this.plus = new ClickableTextureComponent(new Rectangle(x + 220, y + 96, 48, 44), Game1.mouseCursors, new Rectangle(184, 345, 7, 8), 6f);
                this.max = new ClickableComponent(new Rectangle(x + 290, y + 92, 100, 52), "max");
                this.ok = new ClickableTextureComponent(new Rectangle(x + this.width - 140, y + this.height - 84, 64, 64), Game1.mouseCursors, Game1.getSourceRectForStandardTileSheet(Game1.mouseCursors, 46), 1f);
                this.cancel = new ClickableTextureComponent(new Rectangle(x + this.width - 72, y + this.height - 84, 64, 64), Game1.mouseCursors, Game1.getSourceRectForStandardTileSheet(Game1.mouseCursors, 47), 1f);
            }

            private void Close()
            {
                this.GetParentMenu()?.SetChildMenu(null);
            }

            private void Change(int by)
            {
                int was = this.amount;
                this.amount = Math.Clamp(this.amount + by, 1, this.most);
                if (was != this.amount)
                    Game1.playSound("smallSelect");
            }

            public override void receiveLeftClick(int x, int y, bool playSound = true)
            {
                bool shift = Game1.oldKBState.IsKeyDown(Keys.LeftShift) || Game1.oldKBState.IsKeyDown(Keys.RightShift);
                if (this.minus.containsPoint(x, y))
                    this.Change(shift ? -10 : -1);
                else if (this.plus.containsPoint(x, y))
                    this.Change(shift ? 10 : 1);
                else if (this.max.containsPoint(x, y))
                    this.Change(this.most);
                else if (this.ok.containsPoint(x, y))
                    this.Craft();
                else if (this.cancel.containsPoint(x, y) || !this.isWithinBounds(x, y))
                    this.Close();
            }

            public override void receiveRightClick(int x, int y, bool playSound = true) => this.Close();

            public override void receiveScrollWheelAction(int direction) => this.Change(direction > 0 ? 1 : -1);

            public override void receiveKeyPress(Keys key)
            {
                int digit = key is >= Keys.D0 and <= Keys.D9 ? key - Keys.D0 : key is >= Keys.NumPad0 and <= Keys.NumPad9 ? key - Keys.NumPad0 : -1;
                if (digit >= 0)
                {
                    // the first digit replaces the number, the next ones add to it
                    this.amount = Math.Clamp((this.typed ? this.amount * 10 : 0) + digit, 1, this.most);
                    this.typed = digit > 0 || this.typed;
                    Game1.playSound("smallSelect");
                }
                else if (key == Keys.Back)
                {
                    this.amount = Math.Max(1, this.amount / 10);
                    this.typed = this.amount > 1;
                }
                else if (key == Keys.Escape || Game1.options.doesInputListContain(Game1.options.menuButton, key))
                    this.Close();
                else if (key == Keys.Enter)
                    this.Craft();
                else if (key is Keys.Up or Keys.Right or Keys.Add or Keys.OemPlus)
                    this.Change(1);
                else if (key is Keys.Down or Keys.Left or Keys.Subtract or Keys.OemMinus)
                    this.Change(-1);
            }

            private void Craft()
            {
                this.Close();
                int made = 0;
                Guard(instance, ExtrasPatch, () => made = CraftTimes(this.page, this.button, this.recipe, this.amount));
                if (made < this.amount)
                    Game1.showRedMessage(string.Format(Tr.T("Made {0} of {1}: no more room or materials."), made, this.amount));
            }

            public override void draw(SpriteBatch b)
            {
                b.Draw(Game1.fadeToBlackRect, Game1.graphics.GraphicsDevice.Viewport.Bounds, Color.Black * 0.4f);
                Game1.drawDialogueBox(this.xPositionOnScreen - 16, this.yPositionOnScreen - 96, this.width + 32, this.height + 112, false, true);
                int x = this.xPositionOnScreen + 24, y = this.yPositionOnScreen;
                var made = this.recipe.createItem();
                made.drawInMenu(b, new Vector2(x + 8, y - 8), 0.8f);
                string title = Ui.Fit(string.Format(Tr.T("Make {0}"), this.recipe.DisplayName), this.width - 120);
                Utility.drawTextWithShadow(b, title, Game1.dialogueFont, new Vector2(x + 80, y + 4), Game1.textColor);

                this.minus.draw(b);
                this.plus.draw(b);
                string count = this.amount.ToString();
                var size = Game1.dialogueFont.MeasureString(count);
                Utility.drawTextWithShadow(b, count, Game1.dialogueFont, new Vector2(this.xPositionOnScreen + 154 - size.X / 2, y + 96), Game1.textColor);
                IClickableMenu.drawTextureBox(b, Game1.mouseCursors, new Rectangle(432, 439, 9, 9), this.max.bounds.X, this.max.bounds.Y, this.max.bounds.Width, this.max.bounds.Height, Color.White, 4f, false);
                string maxText = string.Format(Tr.T("Max {0}"), this.most);
                var maxSize = Game1.smallFont.MeasureString(maxText);
                float maxScale = Math.Min(1f, (this.max.bounds.Width - 12) / maxSize.X);
                b.DrawString(Game1.smallFont, maxText, new Vector2(this.max.bounds.Center.X - maxSize.X * maxScale / 2, this.max.bounds.Center.Y - maxSize.Y * maxScale / 2), Game1.textColor, 0f, Vector2.Zero, maxScale, SpriteEffects.None, 1f);

                int ly = y + 158;
                int makes = this.amount * this.recipe.numberProducedPerCraft;
                Utility.drawTextWithShadow(b, Ui.Fit(string.Format(Tr.T("Makes {0}. Takes:"), makes), this.width - 60), Game1.smallFont, new Vector2(x, ly), Game1.textColor);
                ly += 36;
                bool free = CookingModule.IsFreeFor(this.recipe.isCookingRecipe);
                var stock = this.page == null ? new List<Item>() : Contents(this.page);
                foreach (var part in this.recipe.recipeList.Take(4))
                {
                    int need = free ? 0 : part.Value * this.amount;
                    int have = Game1.player.getItemCount(part.Key) + Game1.player.getItemCountInList(stock, part.Key);
                    string line = Ui.Fit(string.Format(Tr.T("{0} {1} (you have {2})"), need, this.recipe.getNameFromIndex(part.Key), have), this.width - 84);
                    Utility.drawTextWithShadow(b, line, Game1.smallFont, new Vector2(x + 12, ly), have >= need ? Game1.textColor : Color.Red);
                    ly += 32;
                }
                if (this.recipe.recipeList.Count > 4)
                    Utility.drawTextWithShadow(b, "...", Game1.smallFont, new Vector2(x + 12, ly), Game1.textColor);
                this.ok.draw(b);
                this.cancel.draw(b);
                this.drawMouse(b);
            }
        }

        /************ recycling ************/

        private static Rectangle RecycleButton(CraftingPage page)
            => page.trashCan == null ? Rectangle.Empty : new Rectangle(page.trashCan.bounds.X + 4, page.trashCan.bounds.Y - 72, 56, 56);

        private static bool RecycleShown(CraftingPage page) => On(KeyRecycle) && !page.cooking && page.trashCan != null && instance.IsPatched(ExtrasPatch);

        private static bool ExtrasLeftClick_Prefix(CraftingPage __instance, int x, int y)
        {
            if (!RecycleShown(__instance) || !RecycleButton(__instance).Contains(x, y))
                return true;
            Guard(instance, ExtrasPatch, () =>
            {
                if (__instance.heldItem == null)
                {
                    Game1.showRedMessage(Tr.T("Pick up a crafted item, then click the recycle button."));
                    return;
                }
                TryRecycle(__instance);
            });
            return false;
        }

        /// <summary>The recipe that makes this item, if the player knows it and it can be undone exactly.</summary>
        internal static (CraftingRecipe? Recipe, string? Why) RecycleRecipe(Item item)
        {
            if (item is SObject { questItem.Value: true } || item is Tool || item.specialItem)
                return (null, "Quest and special items can't be recycled.");
            if (item is Chest chest && chest.Items.Any(i => i != null) || item is SObject { heldObject.Value: not null } || item is StorageFurniture furniture && furniture.heldItems.Any(i => i != null))
                return (null, "Empty it first: things holding something can't be recycled.");
            if (item.Category == SObject.metalResources)
                return (null, "Bars can't be recycled: most are smelted, not crafted.");
            foreach (string name in Game1.player.craftingRecipes.Keys)
            {
                CraftingRecipe recipe;
                try { recipe = new CraftingRecipe(name, false); }
                catch { continue; }
                if (recipe.GetItemData(useFirst: true)?.QualifiedItemId != item.QualifiedItemId)
                    continue;
                if (recipe.recipeList.Keys.Any(id => id.StartsWith("-") || ItemRegistry.GetData(ItemRegistry.QualifyItemId(id) ?? id) == null))
                    return (null, "This recipe takes \"any\" of a kind, so there's no exact way back.");
                return (recipe, null);
            }
            return (null, "No crafting recipe you know makes this.");
        }

        private static void TryRecycle(CraftingPage page)
        {
            var item = page.heldItem!;
            var (recipe, why) = RecycleRecipe(item);
            if (recipe == null)
            {
                Game1.showRedMessage(Tr.T(why!));
                Game1.playSound("cancel");
                return;
            }
            if (CookingModule.IsFreeFor(false))
            {
                Game1.showRedMessage(Tr.T("Free crafting is on, so this costs nothing and there's nothing to give back."));
                Game1.playSound("cancel");
                return;
            }
            // never more than the cheapest way you ever made it, so a big batch or a low cost can't turn into extra materials
            var (percent, most) = CheapCraft(item.QualifiedItemId);
            int per = Math.Max(Math.Max(1, recipe.numberProducedPerCraft), most), now = CookingModule.CraftPercent;
            if (percent < now)
                foreach (string id in recipe.recipeList.Keys.ToList())
                    recipe.recipeList[id] = recipe.recipeList[id] * percent / now;
            int batches = item.Stack / per;
            if (batches <= 0)
            {
                Game1.showRedMessage(string.Format(Tr.T("This recipe makes {0} at a time: recycle {0} together."), per));
                Game1.playSound("cancel");
                return;
            }
            int worth = (item is SObject o ? o.sellToStorePrice() : item.salePrice()) * batches * per;
            if (worth >= ValuableGold)
            {
                var window = Game1.activeClickableMenu;
                string ask = string.Format(Tr.T("Recycle {0} {1} (worth {2}g)?"), batches * per, item.DisplayName, Utility.getNumberWithCommas(worth));
                window.SetChildMenu(new ConfirmationDialog(ask, _ =>
                {
                    window.SetChildMenu(null);
                    Guard(instance, ExtrasPatch, () => Recycle(page, item, recipe, batches, per));
                }, _ => window.SetChildMenu(null)));
                return;
            }
            Recycle(page, item, recipe, batches, per);
        }

        /// <summary>On the farmer, per item: "lowest cost in percent:most made per craft", only once it was made cheaper than normal.</summary>
        private const string CheapKey = "K4rthus.StardewGCore/CheapCraft.";

        private static (int Percent, int Per) CheapCraft(string itemId)
            => Game1.player.modData.TryGetValue(CheapKey + itemId, out string? text) && text.Split(':') is { Length: 2 } parts
                && int.TryParse(parts[0], out int percent) && int.TryParse(parts[1], out int per) ? (percent, per) : (100, 1);

        /// <summary>Remember a craft made with a lower cost or a bigger batch than normal.</summary>
        internal static void NoteCheapCraft(CraftingRecipe recipe)
        {
            if (recipe.isCookingRecipe || CookingModule.CraftPercent >= 100 && !CookingModule.CraftBatched || recipe.GetItemData(useFirst: true)?.QualifiedItemId is not { } id)
                return;
            var (percent, per) = CheapCraft(id);
            Game1.player.modData[CheapKey + id] = $"{Math.Min(percent, CookingModule.CraftPercent)}:{Math.Max(per, recipe.numberProducedPerCraft)}";
        }

        /// <summary>Give back the recipe's current materials once per batch, never more.</summary>
        internal static void Recycle(CraftingPage page, Item item, CraftingRecipe recipe, int batches, int per)
        {
            if (page.heldItem != item || item.Stack < batches * per)
                return;
            item.Stack -= batches * per;
            if (item.Stack <= 0)
                page.heldItem = null;
            bool dropped = false;
            foreach (var part in recipe.recipeList)
            {
                int total = part.Value * batches;
                while (total > 0)
                {
                    var back = ItemRegistry.Create(ItemRegistry.QualifyItemId(part.Key) ?? part.Key, 1);
                    int n = Math.Min(total, back.maximumStackSize());
                    back.Stack = n;
                    total -= n;
                    var rest = Game1.player.addItemToInventory(back);
                    if (rest != null)
                    {
                        Game1.createItemDebris(rest, Game1.player.getStandingPosition(), Game1.player.FacingDirection);
                        dropped = true;
                    }
                }
            }
            Game1.playSound("trashcan");
            if (dropped)
                Game1.showGlobalMessage(Tr.T("Your backpack is full: the rest is on the ground."));
        }

        /************ gift tastes ************/

        private static readonly Dictionary<string, (List<string> Loves, List<string> Likes)> tasteCache = new();
        private static int tasteDay = -1;

        internal static (List<string> Loves, List<string> Likes) TastesFor(Item item, bool knownOnly)
        {
            if (tasteDay != Game1.Date.TotalDays)
            {
                tasteCache.Clear();
                tasteDay = Game1.Date.TotalDays;
            }
            string key = item.QualifiedItemId + (knownOnly ? "|k" : "|a");
            if (tasteCache.TryGetValue(key, out var cached))
                return cached;
            var byTaste = InfoModule.TastesByVillager(item);
            List<string> Names(int taste) => byTaste.TryGetValue(taste, out var list)
                ? list.Where(n => !knownOnly || Game1.player.hasGiftTasteBeenRevealed(n, item.ItemId)).Select(n => n.displayName).Distinct().OrderBy(n => n).ToList()
                : new List<string>();
            var result = (Names(NPC.gift_taste_love), Names(NPC.gift_taste_like));
            tasteCache[key] = result;
            return result;
        }

        private static void ExtrasDraw_Postfix(CraftingPage __instance, SpriteBatch b)
        {
            if (!instance.IsPatched(ExtrasPatch))
                return;
            Guard(instance, ExtrasPatch, () =>
            {
                if (Game1.activeClickableMenu?.GetChildMenu() != null)
                    return;
                if (RecycleShown(__instance))
                {
                    var r = RecycleButton(__instance);
                    bool hover = r.Contains(Game1.getMouseX(), Game1.getMouseY());
                    Ui.IconAt(b, Mod.Icons.ContainsKey("craftrecycle") ? "craftrecycle" : "craftcost", r.X, r.Y, r.Width, hover ? Color.White : Color.White * 0.85f);
                    if (hover)
                    {
                        string tip = __instance.heldItem == null ? Tr.T("Recycle: drop a crafted item here")
                            : RecycleRecipe(__instance.heldItem).Recipe is { } rr ? string.Format(Tr.T("Recycle: get back {0}"), string.Join(", ", rr.recipeList.Select(p => $"{p.Value * (__instance.heldItem.Stack / Math.Max(1, rr.numberProducedPerCraft))} {rr.getNameFromIndex(p.Key)}")))
                            : Tr.T(RecycleRecipe(__instance.heldItem).Why!);
                        IClickableMenu.drawHoverText(b, Game1.parseText(tip, Game1.smallFont, 420), Game1.smallFont);
                    }
                }
                DrawTastes(__instance, b);
            });
        }

        private static void DrawTastes(CraftingPage page, SpriteBatch b)
        {
            int mode = Val(KeyTastes, TastesAlways);
            if (mode == TastesOff || page.hoverRecipe == null || page.heldItem != null)
                return;
            if (mode == TastesShift && !(Game1.oldKBState.IsKeyDown(Keys.LeftShift) || Game1.oldKBState.IsKeyDown(Keys.RightShift)))
                return;
            var item = page.hoverRecipe.createItem();
            if (item == null)
                return;
            var (loves, likes) = TastesFor(item, Val(KeyTastesKnown) == 1);
            if (loves.Count == 0 && likes.Count == 0)
                return;
            const int wrap = 360;
            var lines = new List<(string Text, Color Color)>();
            void Add(string label, List<string> names, Color color)
            {
                if (names.Count == 0)
                    return;
                foreach (string line in Game1.parseText($"{Tr.T(label)}: {string.Join(", ", names)}", Game1.smallFont, wrap).Split('\n'))
                    lines.Add((line, color));
            }
            Add("Loved by", loves, new Color(160, 30, 60));
            Add("Liked by", likes, new Color(30, 100, 40));
            int lineH = (int)Game1.smallFont.MeasureString("Ag").Y;
            int w = (int)lines.Max(l => Game1.smallFont.MeasureString(l.Text).X) + 40;
            int h = lines.Count * lineH + 36;
            int mx = Game1.getMouseX(), my = Game1.getMouseY();
            // the game's recipe tooltip sits to the right of the cursor: this box goes to its left
            int x = mx - w - 24;
            if (x < 8)
                x = Math.Min(mx + 48, Game1.uiViewport.Width - w - 8);
            int y = Math.Clamp(my + 24, 8, Math.Max(8, Game1.uiViewport.Height - h - 8));
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60), x, y, w, h, Color.White, 1f, true);
            int ty = y + 18;
            foreach (var (text, color) in lines)
            {
                b.DrawString(Game1.smallFont, text, new Vector2(x + 20, ty), color);
                ty += lineH;
            }
        }
    }
}
