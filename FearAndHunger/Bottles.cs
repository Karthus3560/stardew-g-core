using System.Collections.Generic;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.GameData.Objects;
using StardewValley.GameData.Shops;
using SObject = StardewValley.Object;

namespace FearAndHunger
{
    /// <summary>
    /// The water bottle. One item per fill level: empty, clean 3/3..1/3, dirty 3/3..1/3.
    /// Each sip moves it down one level; filling at clean water always gives a full clean bottle
    /// (the dirty water is simply rinsed out), filling at outside water gives a full dirty one.
    /// </summary>
    internal static class Bottles
    {
        public const string Prefix = "K4rthus.FearAndHunger_";
        public const string Empty = Prefix + "Bottle";
        public static string Clean(int sips) => Prefix + "CleanWater" + sips;
        public static string Dirty(int sips) => Prefix + "DirtyWater" + sips;
        private const string Texture = "Mods/K4rthus.FearAndHunger/Items";

        public static void OnAssetRequested(object? sender, AssetRequestedEventArgs e)
        {
            if (e.NameWithoutLocale.IsEquivalentTo(Texture))
                e.LoadFromModFile<Microsoft.Xna.Framework.Graphics.Texture2D>("assets/items.png", AssetLoadPriority.Exclusive);
            else if (e.NameWithoutLocale.IsEquivalentTo("Data/Objects"))
                e.Edit(asset =>
                {
                    var data = asset.AsDictionary<string, ObjectData>().Data;
                    // Name stays English (it's the internal name); DisplayName and Description are translated.
                    // ModEntry reloads Data/Objects when the language changes, so these follow it.
                    data[Empty] = Item("Water Bottle", Tr.T("Water Bottle"), Tr.T("An empty bottle. Fill it at a well, a sink or any water (outside water isn't clean)."), 0, -300, false, 1);
                    for (int sips = 3; sips >= 1; sips--)
                    {
                        string left = sips == 3 ? Tr.T("Full") : Tr.T("{{sips}}/3 left", new { sips });
                        data[Clean(sips)] = Item("Clean Water", Tr.T("Clean Water"), Tr.T("Fresh, clean water. ({{left}})", new { left }), 4 - sips, 1, true, 5);
                        data[Dirty(sips)] = Item("Dirty Water", Tr.T("Dirty Water"), Tr.T("Murky water from outside. It quenches thirst, but it does something to your mind. ({{left}})", new { left }), 7 - sips, 1, true, 1);
                    }
                });
            else if (e.NameWithoutLocale.IsEquivalentTo("Data/Shops"))
                e.Edit(asset =>
                {
                    var shops = asset.AsDictionary<string, ShopData>().Data;
                    if (shops.TryGetValue("SeedShop", out var pierre))
                        pierre.Items.Insert(0, new ShopItemData { Id = Empty, ItemId = "(O)" + Empty, Price = 2 });
                });
        }

        private static ObjectData Item(string name, string displayName, string desc, int sprite, int edibility, bool drink, int price) => new()
        {
            Name = name,
            DisplayName = displayName,
            Description = desc,
            Type = "Basic",
            Category = 0,
            Price = price,
            Texture = Texture,
            SpriteIndex = sprite,
            Edibility = edibility,
            IsDrink = drink,
            ContextTags = new List<string> { "fh_bottle" },
            ExcludeFromRandomSale = true,
            ExcludeFromShippingCollection = true,
        };

        public static bool IsBottle(Item? item) => item is SObject && item.ItemId.StartsWith(Prefix);

        public static bool IsWater(SObject o, out bool clean)
        {
            clean = o.ItemId.StartsWith(Prefix + "CleanWater");
            return clean || o.ItemId.StartsWith(Prefix + "DirtyWater");
        }

        public static SObject Make(string id, int count = 1) => (SObject)ItemRegistry.Create("(O)" + id, count);

        public static void Give(SObject item)
        {
            if (!Game1.player.addItemToInventoryBool(item))
                Game1.createItemDebris(item, Game1.player.getStandingPosition(), Game1.player.FacingDirection);
        }

        /// <summary>After a sip, hand back the same bottle one level lower.</summary>
        public static void AfterDrink(SObject o)
        {
            if (!IsWater(o, out bool clean))
                return;
            int sips = o.ItemId[^1] - '0';
            Give(Make(sips > 1 ? (clean ? Clean(sips - 1) : Dirty(sips - 1)) : Empty));
        }

        /// <summary>Action button while holding a bottle: fill it if the player faces water.</summary>
        public static bool TryFill(Vector2 cursorTile)
        {
            var who = Game1.player;
            if (!IsBottle(who.CurrentItem))
                return false;
            var loc = who.currentLocation;
            foreach (var tile in new[] { cursorTile, who.GetGrabTile() })
            {
                int x = (int)tile.X, y = (int)tile.Y;
                if (Utility.distance(x, who.Tile.X, y, who.Tile.Y) > 2.5f)
                    continue;
                bool fountain = IsFountain(loc, x, y);
                bool rain = !fountain && loc.IsOutdoors && loc.IsRainingHere() && !loc.isWaterTile(x, y) && !loc.CanRefillWateringCanOnTile(x, y);
                if (!fountain && !rain && !loc.CanRefillWateringCanOnTile(x, y))
                    continue;
                bool clean = fountain || rain || !loc.isWaterTile(x, y);
                var held = (SObject)who.CurrentItem;
                string id = clean ? Clean(3) : Dirty(3);
                if (held.ItemId == id)
                {
                    if (rain)
                        return false; // let them drink it

                    Game1.showRedMessage(Tr.T("It's already full."));
                    return true;
                }
                who.Items[who.CurrentToolIndex] = Make(id, held.Stack);
                Game1.playSound("slosh");
                string msg = fountain ? Tr.T("Filled at the fountain. Clean water.")
                    : rain ? Tr.T("You caught some rain. Clean water.")
                    : clean ? Tr.T("Filled with clean water.")
                    : Tr.T("Filled with outside water. It doesn't look clean...");
                Game1.addHUDMessage(new HUDMessage(msg, HUDMessage.newQuest_type));
                return true;
            }
            return false;
        }

        /// <summary>The town fountain: its water is animated tiles on the Buildings/Front layer in Town (the river is on Back).</summary>
        private static bool IsFountain(GameLocation loc, int x, int y)
        {
            if (loc.Name != "Town" || loc.Map == null)
                return false;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    foreach (string layer in new[] { "Buildings", "Front" })
                    {
                        var l = loc.Map.GetLayer(layer);
                        int tx = x + dx, ty = y + dy;
                        if (l == null || tx < 0 || ty < 0 || tx >= l.LayerWidth || ty >= l.LayerHeight)
                            continue;
                        if (l.Tiles[tx, ty] is xTile.Tiles.AnimatedTile && !loc.isWaterTile(tx, ty))
                            return true;
                    }
            return false;
        }

        public static void GiveStarter()
        {
            if (Needs.Flag("GotBottle") || !ModEntry.Instance.Config.StartWithBottle)
                return;
            Needs.SetFlag("GotBottle");
            Give(Make(Clean(3)));
            Game1.addHUDMessage(new HUDMessage(Tr.T("You have a water bottle. Clean water: a well, a sink, the town fountain, or rain."), HUDMessage.newQuest_type));
        }
    }
}
