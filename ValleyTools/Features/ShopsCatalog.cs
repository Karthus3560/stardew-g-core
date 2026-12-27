using ValleyTools.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ValleyTools.Features
{
    /// <summary>Friendly names, sections and icons for the game's shop ids. Unknown (modded) ids get a name made from the id.</summary>
    internal static class ShopsCatalog
    {
        public const string Town = "Town shops";
        public const string Farm = "Animals & building";
        public const string Adventure = "Adventure & mining";
        public const string Desert = "Desert";
        public const string Island = "Ginger Island";
        public const string Special = "Special & secret";
        public const string Catalogues = "Catalogues";
        public const string Festivals = "Festivals & events";
        public const string Other = "Modded & other";

        /// <summary>Section order on the page.</summary>
        public static readonly string[] Sections = { Town, Farm, Adventure, Desert, Island, Special, Catalogues, Festivals, Other };

        /// <summary>A known shop: section, display name, owner NPC for the portrait (if any) and the icon used otherwise.</summary>
        public sealed record Info(string Section, string Name, string? Owner, string Icon);

        private static readonly Dictionary<string, Info> Known = new(StringComparer.OrdinalIgnoreCase)
        {
            // town
            ["SeedShop"] = new(Town, "Pierre's General Store", "Pierre", "seedbag"),
            ["Joja"] = new(Town, "JojaMart", null, "joja"),
            ["Saloon"] = new(Town, "Stardrop Saloon", "Gus", "money"),
            ["Blacksmith"] = new(Town, "Clint's Blacksmith", "Clint", "hammer"),
            ["ClintUpgrade"] = new(Town, "Clint's Tool Upgrades", "Clint", "toolbox"),
            ["FishShop"] = new(Town, "Willy's Fish Shop", "Willy", "fish"),
            ["Carpenter"] = new(Town, "Robin's Carpenter Shop", "Robin", "hammer"),
            ["Hospital"] = new(Town, "Harvey's Clinic", "Harvey", "health"),
            ["IceCreamStand"] = new(Town, "Ice Cream Stand", null, "icecream"),
            ["Traveler"] = new(Town, "Traveling Cart", null, "shopbag"),
            ["Bookseller"] = new(Town, "Bookseller", null, "shop_books"),
            ["BooksellerTrade"] = new(Town, "Bookseller (trades)", null, "shop_books"),
            ["LostItems"] = new(Town, "Lost and Found", null, "shop_lost"),
            ["BoxOffice"] = new(Town, "Movie Theater Box Office", null, "cinema"),
            ["Concessions"] = new(Town, "Movie Theater Concessions", null, "shop_cinema"),

            // animals & building
            ["AnimalShop"] = new(Farm, "Marnie's Ranch", "Marnie", "animals"),
            ["PetAdoption"] = new(Farm, "Marnie's Pet Adoption", "Marnie", "petbowl"),

            // adventure
            ["AdventureShop"] = new(Adventure, "Adventurer's Guild", "Marlon", "swordplus"),
            ["AdventureGuildRecovery"] = new(Adventure, "Guild Item Recovery", "Marlon", "chest"),
            ["Dwarf"] = new(Adventure, "Dwarf", "Dwarf", "pickaxe"),

            // desert
            ["Sandy"] = new(Desert, "Sandy's Oasis", "Sandy", "money"),
            ["DesertTrade"] = new(Desert, "Desert Trader", null, "shop_desert"),
            ["Casino"] = new(Desert, "Casino", null, "dice"),

            // island
            ["IslandTrade"] = new(Island, "Island Trader", null, "shop_island"),
            ["ResortBar"] = new(Island, "Island Resort Bar", "Gus", "money"),
            ["VolcanoShop"] = new(Island, "Volcano Dwarf", "Dwarf", "pickaxe"),
            ["QiGemShop"] = new(Island, "Qi's Walnut Room", null, "qiwalnut"),

            // special
            ["ShadowShop"] = new(Special, "Krobus (Sewers)", "Krobus", "ghost"),
            ["HatMouse"] = new(Special, "Hat Mouse", null, "hatmouse"),
            ["Raccoon"] = new(Special, "Raccoon Shop", "Raccoon", "shop_raccoon"),

            // catalogues
            ["Catalogue"] = new(Catalogues, "Wallpaper & Floor Catalogue", null, "catalogue_wall"),
            ["Furniture Catalogue"] = new(Catalogues, "Furniture Catalogue", null, "catalogue_furniture"),
            ["JojaFurnitureCatalogue"] = new(Catalogues, "Joja Catalogue", null, "catalogue_joja"),
            ["WizardFurnitureCatalogue"] = new(Catalogues, "Wizard's Catalogue", null, "catalogue_wizard"),
            ["JunimoFurnitureCatalogue"] = new(Catalogues, "Junimo Catalogue", null, "catalogue_junimo"),
            ["RetroFurnitureCatalogue"] = new(Catalogues, "Retro Catalogue", null, "catalogue_retro"),
            ["TrashFurnitureCatalogue"] = new(Catalogues, "Trash Catalogue", null, "catalogue_trash"),

            // festivals
            ["Festival_EggFestival_Pierre"] = new(Festivals, "Egg Festival (Pierre)", "Pierre", "egg"),
            ["Festival_FlowerDance_Pierre"] = new(Festivals, "Flower Dance (Pierre)", "Pierre", "leaf"),
            ["Festival_Luau_Pierre"] = new(Festivals, "Luau (Pierre)", "Pierre", "sun"),
            ["Festival_DanceOfTheMoonlightJellies_Pierre"] = new(Festivals, "Moonlight Jellies (Pierre)", "Pierre", "moon"),
            ["Festival_StardewValleyFair_StarTokens"] = new(Festivals, "Fair Star Token Shop", null, "shop_startokens"),
            ["Festival_SpiritsEve_Pierre"] = new(Festivals, "Spirit's Eve (Pierre)", "Pierre", "skull"),
            ["Festival_FestivalOfIce_TravelingMerchant"] = new(Festivals, "Festival of Ice Merchant", null, "festival"),
            ["Festival_FeastOfTheWinterStar_Pierre"] = new(Festivals, "Winter Star (Pierre)", "Pierre", "gift"),
            ["Festival_NightMarket_DecorationBoat"] = new(Festivals, "Night Market Decoration Boat", null, "shop_decorboat"),
            ["Festival_NightMarket_MagicBoat_Day1"] = new(Festivals, "Night Market Magic Boat (day 1)", null, "shop_magicboat"),
            ["Festival_NightMarket_MagicBoat_Day2"] = new(Festivals, "Night Market Magic Boat (day 2)", null, "shop_magicboat"),
            ["Festival_NightMarket_MagicBoat_Day3"] = new(Festivals, "Night Market Magic Boat (day 3)", null, "shop_magicboat"),
            ["DesertFestival_EggShop"] = new(Festivals, "Desert Festival Egg Shop", null, "egg"),
        };

        /// <summary>Describe a shop id. <paramref name="dataOwner"/> is the first named owner in the shop data, if any.</summary>
        public static Info Describe(string id, string? dataOwner)
        {
            if (Known.TryGetValue(id, out var info))
                return info;

            // Desert Festival villager stalls: DesertFestival_<Npc>
            const string desertFestival = "DesertFestival_";
            if (id.StartsWith(desertFestival, StringComparison.OrdinalIgnoreCase) && id.Length > desertFestival.Length)
            {
                string npc = id[desertFestival.Length..];
                return new(Festivals, Tr.F($"Desert Festival: {npc}"), dataOwner ?? npc, "festival");
            }

            string section = IsFestival(id) ? Festivals : Other;
            return new(section, NameFromId(id), dataOwner, "shopbag");
        }

        public static bool IsFestival(string id)
            => Known.TryGetValue(id, out var info) ? info.Section == Festivals : id.Contains("Festival", StringComparison.OrdinalIgnoreCase);

        /// <summary>"Author.ModName_CoolShop" or "cool_shop" to "Cool Shop".</summary>
        public static string NameFromId(string id)
        {
            string raw = id.Trim();
            // modded ids often start with the mod's unique id ("Author.Mod_Shop"); keep the part after it
            int us = raw.LastIndexOf('_');
            if (raw.Contains('.') && us > raw.LastIndexOf('.') && us < raw.Length - 1)
                raw = raw[(us + 1)..];
            else if (raw.Contains('.'))
                raw = raw[(raw.LastIndexOf('.') + 1)..];
            if (raw.Length == 0)
                raw = id;

            var sb = new StringBuilder();
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (c is '_' or '-' or '.' or ' ')
                {
                    sb.Append(' ');
                    continue;
                }
                bool boundary = i > 0 && char.IsUpper(c) && (char.IsLower(raw[i - 1]) || (i + 1 < raw.Length && char.IsLower(raw[i + 1]) && char.IsUpper(raw[i - 1])));
                if (boundary)
                    sb.Append(' ');
                sb.Append(c);
            }
            var words = sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(w => char.ToUpperInvariant(w[0]) + w[1..]);
            string name = string.Join(" ", words);
            return name.Length > 0 ? name : id;
        }
    }
}
