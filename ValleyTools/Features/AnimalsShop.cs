using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.GameData.FarmAnimals;
using StardewValley.Menus;
using ValleyTools.Framework;
using SObject = StardewValley.Object;

namespace ValleyTools.Features
{
    /// <summary>Marnie's shop: "Any animal" mode lists every farm animal type as its own entry and sells exactly the one clicked.</summary>
    internal sealed partial class AnimalsModule
    {
        private const string AnyAnimal = "animals.shop.any";
        private const string ShopPrice = "animals.shop.price";
        private static readonly string[] PriceModes = { "Normal", "Free" };

        /// <summary>Price used when an animal has no purchase price and no seller price in its data.</summary>
        private const int FallbackPrice = 500;

        /// <summary>The last stock list built by this mode (to recognise the menu made from it).</summary>
        private static List<SObject>? ourStock;
        /// <summary>Shop menus built from our stock.</summary>
        private static readonly ConditionalWeakTable<PurchaseAnimalsMenu, object> OurMenus = new();
        /// <summary>Shop buttons that show an animal sprite frame instead of shop art; drawn scaled to fit.</summary>
        private static readonly ConditionalWeakTable<ClickableTextureComponent, object> FittedButtons = new();
        private static bool drawingOurShop;

        private static bool ShopActive => On(AnyAnimal) && Context.IsMainPlayer;
        private const string FreeAnimals = "animals.shop.freepatch";
        /// <summary>Free by this page's price choice or by Free shopping.</summary>
        private static bool ShopFree => Val(ShopPrice) == 1 || ItemsModule.FreeShopping;

        /************ patches ************/

        private void PatchShop(Harmony harmony)
        {
            this.TryPatch(FreeAnimals, () => harmony.Patch(
                AccessTools.Constructor(typeof(PurchaseAnimalsMenu), new[] { typeof(List<SObject>), typeof(GameLocation) }),
                prefix: new HarmonyMethod(typeof(AnimalsModule), nameof(FreeAnimals_Prefix)) { priority = Priority.Last }));
            this.TryPatch(AnyAnimal, () =>
            {
                harmony.Patch(
                    AccessTools.Method(typeof(Utility), nameof(Utility.getPurchaseAnimalStock)),
                    postfix: new HarmonyMethod(typeof(AnimalsModule), nameof(Stock_Postfix)));
                harmony.Patch(
                    AccessTools.Constructor(typeof(PurchaseAnimalsMenu), new[] { typeof(List<SObject>), typeof(GameLocation) }),
                    postfix: new HarmonyMethod(typeof(AnimalsModule), nameof(ShopCtor_Postfix)));
                harmony.Patch(
                    AccessTools.Method(typeof(PurchaseAnimalsMenu), nameof(PurchaseAnimalsMenu.receiveLeftClick)),
                    prefix: new HarmonyMethod(typeof(AnimalsModule), nameof(ShopClick_Prefix)),
                    postfix: new HarmonyMethod(typeof(AnimalsModule), nameof(ShopClick_Postfix)));
                harmony.Patch(
                    AccessTools.Method(typeof(PurchaseAnimalsMenu), nameof(PurchaseAnimalsMenu.draw), new[] { typeof(SpriteBatch) }),
                    prefix: new HarmonyMethod(typeof(AnimalsModule), nameof(ShopDraw_Prefix)),
                    finalizer: new HarmonyMethod(typeof(AnimalsModule), nameof(ShopDraw_Finalizer)));
                harmony.Patch(
                    AccessTools.Method(typeof(ClickableTextureComponent), nameof(ClickableTextureComponent.draw),
                        new[] { typeof(SpriteBatch), typeof(Color), typeof(float), typeof(int), typeof(int), typeof(int) }),
                    prefix: new HarmonyMethod(typeof(AnimalsModule), nameof(ButtonDraw_Prefix)));
                harmony.Patch(
                    AccessTools.Method(typeof(FarmAnimal), nameof(FarmAnimal.GetDisplayName)),
                    postfix: new HarmonyMethod(typeof(AnimalsModule), nameof(DisplayName_Postfix)));
                harmony.Patch(
                    AccessTools.Method(typeof(FarmAnimal), nameof(FarmAnimal.GetShopDescription)),
                    postfix: new HarmonyMethod(typeof(AnimalsModule), nameof(ShopDescription_Postfix)));
                harmony.Patch(
                    AccessTools.Method(typeof(IClickableMenu), nameof(IClickableMenu.receiveScrollWheelAction)),
                    postfix: new HarmonyMethod(typeof(AnimalsModule), nameof(ScrollWheel_Postfix)));
            });
        }

        /// <summary>The menu charges what its stock says, so zero that before it's built. Works with and without Any animal.</summary>
        private static void FreeAnimals_Prefix(List<SObject> stock)
        {
            if (stock == null || !Context.IsMainPlayer || !ShopFree)
                return;
            foreach (var entry in stock)
            {
                if (entry != null)
                    entry.Price = 0;
            }
        }

        /// <summary>Replace the stock with one unlocked entry per animal type.</summary>
        private static void Stock_Postfix(GameLocation location, ref List<SObject> __result)
        {
            if (!ShopActive)
                return;
            List<SObject>? stock = null;
            Guard(instance, AnyAnimal, () => stock = BuildStock(location));
            if (stock is { Count: > 0 })
            {
                ourStock = stock;
                __result = stock;
            }
        }

        private static List<SObject> BuildStock(GameLocation location)
        {
            var list = new List<SObject>();
            foreach (var (id, data) in Game1.farmAnimalData)
            {
                if (data == null)
                    continue;
                int price = ShopFree ? 0 : BasePrice(id, data);
                var entry = new SObject("100", 1, isRecipe: false, price)
                {
                    Name = id,
                    Type = HasHouseFor(location, data.House) ? null : Tr.F($"Build a home for it first ({data.House})."),
                };
                list.Add(entry);
            }
            return list;
        }

        /// <summary>The data price; for variants sold only through another entry (brown chicken...), that entry's price; else half the sell price.</summary>
        private static int BasePrice(string id, FarmAnimalData data)
        {
            if (data.PurchasePrice >= 0)
                return data.PurchasePrice;
            foreach (var other in Game1.farmAnimalData.Values)
            {
                if (other?.PurchasePrice >= 0 && other.AlternatePurchaseTypes?.Any(a => a?.AnimalIds?.Contains(id) == true) == true)
                    return other.PurchasePrice;
            }
            return data.SellPrice > 0 ? data.SellPrice / 2 : FallbackPrice;
        }

        /// <summary>Whether the location has any animal building this house type can live in (size and upgrade level ignored; room is checked when placing).</summary>
        private static bool HasHouseFor(GameLocation location, string? house)
        {
            if (location == null || string.IsNullOrEmpty(house))
                return true;
            return location.buildings.Any(b => b.GetIndoors() is AnimalHouse && b.GetData()?.ValidOccupantTypes?.Contains(house) == true);
        }

        /// <summary>Mark our menu; give art-less animals a frame of their own sprite.</summary>
        private static void ShopCtor_Postfix(PurchaseAnimalsMenu __instance, List<SObject> stock)
        {
            if (stock == null || !ReferenceEquals(stock, ourStock))
                return;
            ourStock = null;
            Guard(instance, AnyAnimal, () =>
            {
                OurMenus.AddOrUpdate(__instance, true);
                foreach (var button in __instance.animalsToPurchase)
                {
                    if (!Game1.farmAnimalData.TryGetValue(button.hoverText, out var data) || data == null || data.ShopTexture != null)
                        continue;
                    try
                    {
                        string? path = data.Texture;
                        if (string.IsNullOrEmpty(path))
                            continue;
                        var texture = Game1.content.Load<Texture2D>(path);
                        int w = data.SpriteWidth > 0 ? data.SpriteWidth : 16;
                        int h = data.SpriteHeight > 0 ? data.SpriteHeight : 16;
                        button.texture = texture;
                        button.sourceRect = new Rectangle(0, 0, Math.Min(w, texture.Width), Math.Min(h, texture.Height));
                        FittedButtons.AddOrUpdate(button, true);
                    }
                    catch (Exception ex)
                    {
                        Monitor.Log($"Any animal: no sprite for '{button.hoverText}': {ex.Message}", LogLevel.Trace);
                    }
                }
            });
        }

        private static void ShopClick_Prefix(PurchaseAnimalsMenu __instance, out FarmAnimal? __state)
        {
            __state = __instance.animalBeingPurchased;
        }

        /// <summary>After a purchase click, undo the random variant roll and apply the price mode.</summary>
        private static void ShopClick_Postfix(PurchaseAnimalsMenu __instance, FarmAnimal? __state)
        {
            var menu = __instance;
            if (!OurMenus.TryGetValue(menu, out _) || !ShopActive)
                return;
            var bought = menu.animalBeingPurchased;
            if (bought == null || ReferenceEquals(bought, __state))
                return;
            Guard(instance, AnyAnimal, () =>
            {
                int i = menu.clickedAnimalButton;
                if (i < 0 || i >= menu.animalsToPurchase.Count)
                    return;
                string wanted = menu.animalsToPurchase[i].hoverText;
                if (bought.type.Value != wanted && Game1.farmAnimalData.ContainsKey(wanted))
                    menu.animalBeingPurchased = new FarmAnimal(wanted, bought.myID.Value, bought.ownerID.Value);
                if (ShopFree)
                    menu.priceOfAnimal = 0;
            });
        }

        private static void ShopDraw_Prefix(PurchaseAnimalsMenu __instance)
        {
            drawingOurShop = OurMenus.TryGetValue(__instance, out _);
        }

        private static Exception? ShopDraw_Finalizer(Exception? __exception)
        {
            drawingOurShop = false;
            return __exception;
        }

        /// <summary>Draw a sprite-frame button scaled to fit its 128x64 slot.</summary>
        private static bool ButtonDraw_Prefix(ClickableTextureComponent __instance, SpriteBatch b, Color c, float layerDepth)
        {
            if (!drawingOurShop || !FittedButtons.TryGetValue(__instance, out _))
                return true;
            bool handled = false;
            var button = __instance;
            Guard(instance, AnyAnimal, () =>
            {
                if (button.visible && button.texture != null)
                {
                    var src = button.sourceRect;
                    float fit = Math.Min(button.bounds.Width / (float)src.Width, button.bounds.Height / (float)src.Height);
                    float scale = fit * (button.scale / Math.Max(0.01f, button.baseScale));
                    var center = new Vector2(button.bounds.Center.X, button.bounds.Center.Y);
                    var origin = new Vector2(src.Width / 2f, src.Height / 2f);
                    if (button.drawShadow)
                        Utility.drawWithShadow(b, button.texture, center, src, c, 0f, origin, scale, flipped: false, layerDepth);
                    else
                        b.Draw(button.texture, center, src, c, 0f, origin, scale, SpriteEffects.None, layerDepth);
                }
                handled = true;
            });
            return !handled;
        }

        /// <summary>In our shop, show each variant's own name ("Brown Chicken", not "Chicken").</summary>
        private static void DisplayName_Postfix(string id, bool forShop, ref string __result)
        {
            if (!drawingOurShop || !forShop || !instance.IsPatched(AnyAnimal))
                return;
            if (Game1.farmAnimalData.TryGetValue(id, out var data) && data?.DisplayName != null)
                __result = StardewValley.TokenizableStrings.TokenParser.ParseText(data.DisplayName) ?? __result;
        }

        /// <summary>In our shop, animals without a shop text borrow their parent entry's, else get a short line (the hover box needs text).</summary>
        private static void ShopDescription_Postfix(string id, ref string __result)
        {
            if (!drawingOurShop || !string.IsNullOrWhiteSpace(__result) || !instance.IsPatched(AnyAnimal))
                return;
            string? text = null;
            foreach (var other in Game1.farmAnimalData.Values)
            {
                if (other?.ShopDescription != null && other.AlternatePurchaseTypes?.Any(a => a?.AnimalIds?.Contains(id) == true) == true)
                {
                    text = StardewValley.TokenizableStrings.TokenParser.ParseText(other.ShopDescription);
                    break;
                }
            }
            if (string.IsNullOrWhiteSpace(text))
            {
                string house = Game1.farmAnimalData.TryGetValue(id, out var data) ? data?.House ?? "?" : "?";
                text = Tr.F($"Lives in: {house}.");
            }
            __result = text!;
        }

        /// <summary>Mouse wheel scrolls our (longer) shop list.</summary>
        private static void ScrollWheel_Postfix(IClickableMenu __instance, int direction)
        {
            if (__instance is not PurchaseAnimalsMenu menu || direction == 0 || !OurMenus.TryGetValue(menu, out _))
                return;
            Guard(instance, AnyAnimal, () =>
            {
                if (menu.onFarm || menu.freeze || menu.scrollRows <= 0)
                    return;
                int before = menu.currentScroll;
                menu.Scroll(direction > 0 ? -1 : 1);
                if (menu.currentScroll != before)
                    Game1.playSound("shwip");
            });
        }

        /************ rows ************/

        private IEnumerable<MenuOption> ShopRows()
        {
            yield return new HeaderOption("Marnie's shop");
            yield return Toggle(AnyAnimal, "Any animal",
                "Marnie's shop lists every farm animal type and colour on its own (blue, golden and void chickens, dinosaur, ostrich, animals from other mods...), unlocked. You get exactly the one you click. It still needs a coop or barn with room.",
                "marnie shop buy purchase animal chicken blue golden void brown white duck rabbit dinosaur ostrich cow goat sheep pig unlock",
                hostOnly: true, icon: "animals", available: () => this.IsPatched(AnyAnimal));
            yield return new ChoiceOption(ShopPrice, "Animal price", PriceModes, () => Math.Clamp(Val(ShopPrice), 0, PriceModes.Length - 1), v => Set(ShopPrice, v))
            {
                Description = "Normal: the usual price (variants only sold by chance cost the same as their base animal). Free: no charge, with or without Any animal. Free shopping makes them free too.",
                Keywords = "marnie shop animal price free cost gold",
                HostOnly = true,
                Icon = "money",
                Available = () => this.IsPatched(FreeAnimals),
            };
        }
    }
}
