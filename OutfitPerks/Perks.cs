using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley.Buffs;

namespace OutfitPerks
{
    /// <summary>Everything a piece of clothing can change. The last three only do something with Fear and Hunger installed
    /// (percent slower drain).</summary>
    internal enum Stat { Farming, Fishing, Foraging, Mining, Luck, Speed, Defense, Attack, Energy, Magnet, Hunger, Thirst, Fear }

    internal sealed class Perk
    {
        public const int Count = 13;
        private readonly float[] values = new float[Count];

        public float this[Stat stat] => this.values[(int)stat];

        public static Perk Of(params (Stat Stat, float Value)[] parts)
        {
            var perk = new Perk();
            foreach (var (stat, value) in parts)
                perk.values[(int)stat] += value;
            return perk;
        }

        /// <summary>This perk plus another one a number of times.</summary>
        public Perk Plus(Perk? other, int times = 1)
        {
            var sum = new Perk();
            for (int i = 0; i < Count; i++)
                sum.values[i] = this.values[i] + (other?.values[i] ?? 0) * times;
            return sum;
        }

        public static bool IsNeed(Stat stat) => stat is Stat.Hunger or Stat.Thirst or Stat.Fear;

        /// <summary>The stats that are set, game ones first. Needs are left out unless Fear and Hunger is there.</summary>
        public IEnumerable<(Stat Stat, float Value)> Parts(bool withNeeds)
        {
            for (int i = 0; i < Count; i++)
                if (this.values[i] != 0 && (withNeeds || !IsNeed((Stat)i)))
                    yield return ((Stat)i, this.values[i]);
        }

        private static string Number(Stat stat, float value) => IsNeed(stat) ? value.ToString("0") : value.ToString("0.##");

        /// <summary>The number on a chip next to the stat icon: "+1" or "-10%".</summary>
        public static string Format(Stat stat, float value)
            => IsNeed(stat) ? Tr.T("-{{value}}%", new { value = Number(stat, value) }) : "+" + Number(stat, value);

        public static string Name(Stat stat) => stat switch
        {
            Stat.Farming => Tr.T("Farming"),
            Stat.Fishing => Tr.T("Fishing"),
            Stat.Foraging => Tr.T("Foraging"),
            Stat.Mining => Tr.T("Mining"),
            Stat.Luck => Tr.T("Luck"),
            Stat.Speed => Tr.T("Speed"),
            Stat.Defense => Tr.T("Defense"),
            Stat.Attack => Tr.T("Attack"),
            Stat.Energy => Tr.T("Max Energy"),
            Stat.Magnet => Tr.T("Magnetism"),
            Stat.Hunger => Tr.T("Hunger"),
            Stat.Thirst => Tr.T("Thirst"),
            Stat.Fear => Tr.T("Fear"),
            _ => stat.ToString(),
        };

        /// <summary>One stat as text: "+1 Farming" or "Hunger -10%".</summary>
        public static string Describe(Stat stat, float value)
            => IsNeed(stat)
                ? Tr.T("{{stat}} -{{value}}%", new { stat = Name(stat), value = Number(stat, value) })
                : Tr.T("+{{value}} {{stat}}", new { stat = Name(stat), value = Number(stat, value) });

        public string Text(bool withNeeds)
            => string.Join(", ", this.Parts(withNeeds).Select(p => Describe(p.Stat, p.Value)));

        public BuffEffects Effects()
        {
            var e = new BuffEffects();
            e.FarmingLevel.Value = this[Stat.Farming];
            e.FishingLevel.Value = this[Stat.Fishing];
            e.ForagingLevel.Value = this[Stat.Foraging];
            e.MiningLevel.Value = this[Stat.Mining];
            e.LuckLevel.Value = this[Stat.Luck];
            e.Speed.Value = this[Stat.Speed];
            e.Defense.Value = this[Stat.Defense];
            e.Attack.Value = this[Stat.Attack];
            e.MaxStamina.Value = this[Stat.Energy];
            e.MagneticRadius.Value = this[Stat.Magnet];
            return e;
        }
    }

    /// <summary>One pair of pants: what it gives alone, and the shirts and hats that make a set with it.</summary>
    internal sealed class Outfit
    {
        public Outfit(Perk basePerk, string? setName = null, Perk? piece = null, string[]? shirts = null, string[]? hats = null)
        {
            this.Base = basePerk;
            this.SetName = setName;
            this.Piece = piece;
            this.Shirts = shirts ?? Array.Empty<string>();
            this.Hats = hats ?? Array.Empty<string>();
        }

        public Perk Base { get; }
        /// <summary>The English set name (an id: never shown as is).</summary>
        public string? SetName { get; }
        /// <summary>The set name in the player's language.</summary>
        public string SetTitle => this.SetName != null ? Tr.T(this.SetName) : "";
        /// <summary>Added once for a matching shirt and once for a matching hat.</summary>
        public Perk? Piece { get; }
        public string[] Shirts { get; }
        public string[] Hats { get; }

        public bool HasSet => this.SetName != null && this.Piece != null;
    }

    internal static class Outfits
    {
        private static (Stat, float) F(float v) => (Stat.Farming, v);
        private static (Stat, float) Fi(float v) => (Stat.Fishing, v);
        private static (Stat, float) Fo(float v) => (Stat.Foraging, v);
        private static (Stat, float) Mi(float v) => (Stat.Mining, v);
        private static (Stat, float) L(float v) => (Stat.Luck, v);
        private static (Stat, float) Sp(float v) => (Stat.Speed, v);
        private static (Stat, float) D(float v) => (Stat.Defense, v);
        private static (Stat, float) A(float v) => (Stat.Attack, v);
        private static (Stat, float) E(float v) => (Stat.Energy, v);
        private static (Stat, float) Mg(float v) => (Stat.Magnet, v);
        private static (Stat, float) H(float v) => (Stat.Hunger, v);
        private static (Stat, float) T(float v) => (Stat.Thirst, v);
        private static (Stat, float) Fe(float v) => (Stat.Fear, v);

        private static readonly string[] PrismaticShirts = { "1223", "1998", "1999", "1997" };

        /// <summary>The game's own pants by item id. Shirt and hat ids are the game's too.</summary>
        private static readonly Dictionary<string, Outfit> Known = new()
        {
            // Farmer Pants + overalls, work shirts + Straw Hat, Cowboy Hat
            ["0"] = new(Perk.Of(F(1), H(10)), Tr.N("Farmer"), Perk.Of(F(1), H(5)),
                new[] { "1000", "1007", "1216", "1217", "1266", "1268", "1292", "1205", "1029" }, new[] { "4", "0" }),
            // Shorts + Sports Shirt, Track Jacket, Tunnelers Jersey + Sports Cap, Cool Cap, Trucker Hat
            ["1"] = new(Perk.Of(Sp(0.5f), T(10)), Tr.N("Sporty"), Perk.Of(Sp(0.25f), E(20)),
                new[] { "1209", "1164", "1180" }, new[] { "SportsCap", "20", "16" }),
            // Dress + Oasis Gown, Fancy Red Blouse, Purple Blouse, Bridal Shirt + Tiara, Bridal Veil, Plum Chapeau
            ["2"] = new(Perk.Of(L(1), Fe(10)), Tr.N("Elegant"), Perk.Of(L(1), Fe(5)),
                new[] { "1171", "1035", "1197", "1265" }, new[] { "26", "69", "7" }),
            // Skirt + Leafy Top, Green Tunic, Lime Green Tunic, Morel Shirt + Forager's Hat, Daisy, Mushroom Cap
            ["3"] = new(Perk.Of(Fo(1), H(5), T(5)), Tr.N("Forager"), Perk.Of(Fo(1), H(5)),
                new[] { "1187", "1034", "1042", "1257" }, new[] { "90", "29", "42" }),
            // Pleated Skirt + Letterman Jacket, Shirt And Tie, Neat Bow Shirt, Cardigan + bows, Pageboy Cap
            ["4"] = new(Perk.Of(E(30), Fe(5)), Tr.N("Scholar"), Perk.Of(E(20), Fe(5)),
                new[] { "1137", "1123", "1087", "1173", "1218" }, new[] { "12", "14", "AbigailsBow", "PageboyCap" }),
            // Dinosaur Pants + Caveman Shirt, Relic Shirt, Antiquity Shirt + Dinosaur Hat, Hair Bone
            ["5"] = new(Perk.Of(D(3), Fe(15)), Tr.N("Dinosaur"), Perk.Of(D(2), A(1)),
                new[] { "1156", "1244", "1227" }, new[] { "43", "49" }),
            // Grass Skirt + Bikini Top, Island Bikini, Tropical Sunrise Shirt + Tropiclip, Totem Mask
            ["6"] = new(Perk.Of(Fo(2), H(15)), Tr.N("Island"), Perk.Of(Fo(1), T(5)),
                new[] { "1134", "1297", "1296" }, new[] { "13", "44" }),
            // Luau Skirt + Vacation Shirt, Sunset Shirt, Ocean Shirt, Shirt O' The Sea + Watermelon Band, Sunglasses, Sombrero
            ["7"] = new(Perk.Of(Fi(1), T(15)), Tr.N("Beach"), Perk.Of(Fi(1), T(5)),
                new[] { "1204", "1212", "1193", "1214" }, new[] { "30", "88", "3" }),
            // Genie Pants + Arcane Shirt, Emily's Magic Shirt, Toga Shirt + turbans, Arcane Hat
            ["8"] = new(Perk.Of(L(2), Fe(20)), Tr.N("Genie"), Perk.Of(L(1), Mg(32)),
                new[] { "1215", "1127", "1199" }, new[] { "64", "65", "72", "74", "60" }),
            // Tight Pants + breastplates, gis, Studded Vest + helmets
            ["9"] = new(Perk.Of(A(2), H(5)), Tr.N("Fighter"), Perk.Of(A(2), D(1)),
                new[] { "1148", "1149", "1150", "1151", "1165", "1166", "1169" }, new[] { "50", "51", "93", "75" }),
            // Baggy Pants + Excavator Shirt, Blacksmith Apron, Dirt Shirt, Oil Stained Shirt + Hard Hat, Dwarf Helm, pans
            ["10"] = new(Perk.Of(Mg(64), H(10)), Tr.N("Miner"), Perk.Of(Mi(1), T(5)),
                new[] { "1208", "1172", "1275", "1256" }, new[] { "27", "46", "71", "SteelPanHat", "GoldPanHat", "IridiumPanHat" }),
            // Simple Dress + Chef Coat, Sauce-Stained Shirt, Mint Blouse + Chef Hat, Blue Bonnet, Spotted Headscarf
            ["11"] = new(Perk.Of(F(1), Fo(1), Fe(5)), Tr.N("Homestead"), Perk.Of(E(20), H(5)),
                new[] { "1213", "1236", "1002" }, new[] { "61", "6", "52" }),
            // Relaxed Fit Pants + hoodies, Turtleneck, flannels, Goodnight Shirt + beanies, Earmuffs
            ["12"] = new(Perk.Of(E(50), Fe(10)), Tr.N("Cozy"), Perk.Of(E(20), Fe(10)),
                new[] { "1160", "1161", "1162", "1178", "1154", "1251", "1253", "1255", "1188" }, new[] { "53", "54", "11" }),
            // Relaxed Fit Shorts + Fishing Vest, fish shirts + Fishing Hat, Sou'wester, Bucket Hat, Sailor's Cap
            ["13"] = new(Perk.Of(Fi(2), T(20)), Tr.N("Angler"), Perk.Of(Fi(1), L(1)),
                new[] { "1157", "1158", "1250", "1286", "1276" }, new[] { "55", "28", "BucketHat", "17" }),
            // Polka Dot Shorts + Polka Dot Shirt, White Dot Shirt, Jester Shirt, Tie Dye Shirt + Polka Bow, Party Hats, Jester Hat
            ["14"] = new(Perk.Of(L(1), Sp(0.25f), Fe(15)), Tr.N("Party"), Perk.Of(Sp(0.25f), Fe(5)),
                new[] { "1272", "1273", "1192", "1143" }, new[] { "22", "57", "58", "59", "JesterHat" }),
            // Trimmed Lucky Purple Shorts + Mayoral Suspenders + Governor's Hat, Leprechaun Hat, Lucky Bow
            ["15"] = new(Perk.Of(L(3), Fe(25)), Tr.N("Mayor"), Perk.Of(L(1), Fe(5)),
                new[] { "1017" }, new[] { "GovernorsHat", "LeprechuanHat", "21" }),
            // Prismatic Pants + Prismatic Shirts, Magic Sprinkle Shirt + Star Helmet, Infinity Crown, Living Hat
            ["998"] = new(Perk.Of(F(1), Fi(1), Fo(1), Mi(1), H(10), T(10), Fe(10)), Tr.N("Prismatic"), Perk.Of(L(1), E(20)),
                PrismaticShirts, new[] { "87", "InfinityCrown", "40" }),
            // Prismatic Genie Pants + the same shirts + Magic Turban, Infinity Crown
            ["999"] = new(Perk.Of(L(2), Sp(1), H(15), T(15), Fe(15)), Tr.N("Prismatic Genie"), Perk.Of(L(1), Mg(32)),
                PrismaticShirts, new[] { "74", "InfinityCrown" }),
        };

        /// <summary>For pants the table doesn't know (other mods, newer game versions): no set, and always the same perk for the same item.</summary>
        private static readonly Outfit[] Pool =
        {
            new(Perk.Of(Mi(1), H(10))),
            new(Perk.Of(A(1), Fe(10))),
            new(Perk.Of(D(2), Fe(5), H(5))),
            new(Perk.Of(A(2), T(10))),
            new(Perk.Of(D(1), E(20), T(5))),
            new(Perk.Of(Mi(2), T(15))),
            new(Perk.Of(E(40), T(10))),
            new(Perk.Of(Mg(32), Sp(0.25f), H(5))),
            new(Perk.Of(Fi(1), Fo(1), T(10))),
            new(Perk.Of(F(2), H(20))),
        };

        public static Outfit For(string pantsId)
        {
            if (Known.TryGetValue(pantsId, out var outfit))
                return outfit;
            int hash = 17;
            foreach (char c in pantsId)
                hash = unchecked(hash * 31 + c);
            return Pool[(int)((uint)hash % (uint)Pool.Length)];
        }

        /// <summary>Every set a shirt or hat belongs to (pants id and outfit).</summary>
        public static IEnumerable<(string PantsId, Outfit Outfit)> SetsWith(string itemId, bool hat)
            => Known.Where(p => p.Value.HasSet && (hat ? p.Value.Hats : p.Value.Shirts).Contains(itemId)).Select(p => (p.Key, p.Value));
    }
}
