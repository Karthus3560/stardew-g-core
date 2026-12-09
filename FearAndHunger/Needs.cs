using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Characters;
using StardewValley.Locations;
using StardewValley.Monsters;
using SObject = StardewValley.Object;

namespace FearAndHunger
{
    /// <summary>
    /// Hunger, thirst and sanity (0-100), kept on the player so they save with the farm.
    ///
    /// Balance (Normal), per in-game day of about 20 hours awake:
    ///   hunger  -0.5 every 10 min (about -60 a day, -12 overnight): two or three real meals a day
    ///   thirst  -0.7 every 10 min (about -85 a day, -18 overnight): a full bottle (3 sips) plus a drink or two
    ///   sanity  -0.15 every 10 min by day, more at night, in the mines, hungry, thirsty or hurt (about -20 to -35 a day).
    ///           It only comes back from rest (sleep, sitting, home), food, clean water, people and animals.
    ///           Someone who eats, drinks, talks to a few people and sleeps stays above 60. Neglect it for two or three days
    ///           and the monsters come.
    /// </summary>
    internal static class Needs
    {
        private const string Key = "K4rthus.FearAndHunger/";
        public static float Hunger = 100, Thirst = 100, Sanity = 100;

        private static ModConfig C => ModEntry.Instance.Config;

        /// <summary>Drain multipliers other mods set through the API (clothing perks and the like), by source name.</summary>
        private static readonly Dictionary<string, (float h, float t, float s)> Modifiers = new(StringComparer.OrdinalIgnoreCase);

        public static void SetModifier(string source, float hunger, float thirst, float sanity)
        {
            if (hunger == 1f && thirst == 1f && sanity == 1f)
                Modifiers.Remove(source);
            else
                Modifiers[source] = (Math.Clamp(hunger, 0.1f, 3f), Math.Clamp(thirst, 0.1f, 3f), Math.Clamp(sanity, 0.1f, 3f));
        }

        private static float HungerMult => Modifiers.Values.Aggregate(1f, (a, m) => a * m.h);
        private static float ThirstMult => Modifiers.Values.Aggregate(1f, (a, m) => a * m.t);
        private static float SanityMult => Modifiers.Values.Aggregate(1f, (a, m) => a * m.s);

        public static void Load()
        {
            Hunger = Read("Hunger");
            Thirst = Read("Thirst");
            Sanity = Read("Sanity");
            NewDay();
        }

        public static void Save()
        {
            if (!Context.IsWorldReady)
                return;
            Game1.player.modData[Key + "Hunger"] = Hunger.ToString("0.##", CultureInfo.InvariantCulture);
            Game1.player.modData[Key + "Thirst"] = Thirst.ToString("0.##", CultureInfo.InvariantCulture);
            Game1.player.modData[Key + "Sanity"] = Sanity.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static float Read(string name)
            => Game1.player.modData.TryGetValue(Key + name, out string v) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? Math.Clamp(f, 0, 100) : 100;

        public static bool Flag(string name) => Game1.player.modData.ContainsKey(Key + name);
        public static void SetFlag(string name) => Game1.player.modData[Key + name] = "1";

        public static void AddHunger(float v) => Hunger = Math.Clamp(Hunger + v, 0, 100);
        public static void AddThirst(float v) => Thirst = Math.Clamp(Thirst + v, 0, 100);
        public static void AddSanity(float v) => Sanity = Math.Clamp(Sanity + v, 0, 100);

        /// <summary>How fast you can move: full speed down to 40% sanity, then down to half speed at 0%.</summary>
        public static float SpeedFactor
            => !C.Enabled || !C.Sanity || !C.FearSlows || Sanity >= 40 ? 1f : 0.5f + 0.5f * (Sanity / 40f);

        /************ every 10 minutes ************/

        public static void Tick()
        {
            var p = Game1.player;
            var loc = Game1.currentLocation;
            float rate = C.Rate;
            float h0 = Hunger, t0 = Thirst, s0 = Sanity;

            if (C.Thirst)
                AddThirst(-0.7f * rate * (loc is Desert || Game1.currentSeason == "summer" ? 1.25f : 1f) * ThirstMult);
            if (C.Hunger)
                AddHunger(-0.5f * rate * HungerMult);

            if (C.Sanity)
            {
                float drain = 0.15f;
                if (Game1.timeOfDay >= 2000)
                    drain += 0.2f;
                if (Game1.timeOfDay >= 2400)
                    drain += 0.15f;
                if (loc is MineShaft or VolcanoDungeon || loc?.Name is "SkullCave" or "Cellar" or "Sewer" or "BugLand")
                    drain += 0.3f;
                if (loc?.IsOutdoors == true && (Game1.isRaining || Game1.isLightning))
                    drain += Game1.isLightning ? 0.2f : 0.1f;
                if (C.Hunger && Hunger < 20)
                    drain += 0.25f;
                if (C.Thirst && Thirst < 20)
                    drain += 0.3f;
                if (p.health < p.maxHealth / 4)
                    drain += 0.2f;
                drain *= rate * SanityMult;

                // rest
                float calm = 0;
                if (loc is FarmHouse && Game1.timeOfDay < 2000)
                    calm += 0.35f;
                if (p.IsSitting())
                    calm += 0.5f;
                if (C.Comfort)
                    calm += CompanyNearby();
                AddSanity(calm - drain);
            }

            // starving or parched hurts, and can kill
            if (C.Hunger && Hunger <= 0)
            {
                p.Stamina = Math.Max(0, p.Stamina - 4);
                p.health = Math.Max(0, p.health - 2);
            }
            if (C.Thirst && Thirst <= 0)
            {
                p.Stamina = Math.Max(0, p.Stamina - 6);
                p.health = Math.Max(0, p.health - 3);
            }

            Warn(h0, Hunger, C.Hunger, Tr.T("You're getting hungry."), Tr.T("You're starving! Eat something."));
            Warn(t0, Thirst, C.Thirst, Tr.T("You're thirsty."), Tr.T("You're parched! Find water."));
            if (C.Sanity)
            {
                SanityWarn(s0, 70, Tr.T("Something feels... off. Eat, rest, see people."));
                SanityWarn(s0, 50, Tr.T("You feel watched."));
                SanityWarn(s0, 30, Tr.T("They're coming for you. Get home, eat, talk to someone."));
                SanityWarn(s0, 10, Tr.T("You can barely move for fear."));
            }
        }

        private static void Warn(float before, float now, bool on, string low, string critical)
        {
            if (!on)
                return;
            if (before >= 25 && now < 25)
                Game1.addHUDMessage(new HUDMessage(low, HUDMessage.error_type));
            else if (before >= 10 && now < 10)
                Game1.addHUDMessage(new HUDMessage(critical, HUDMessage.error_type));
        }

        private static void SanityWarn(float before, float at, string text)
        {
            if (before >= at && Sanity < at)
                Game1.addHUDMessage(new HUDMessage(text, HUDMessage.error_type));
        }

        /************ company ************/

        private static bool Social(NPC n) => n is not Monster && n.IsVillager && n.CanSocialize && !n.IsInvisible;

        private static bool Close(Farmer p, Friendship f, string name) => p.spouse == name || f.IsDating() || f.IsMarried() || f.IsRoommate();

        /// <summary>Being near people (more if it's someone you love), your pet or your animals, every 10 minutes.</summary>
        private static float CompanyNearby()
        {
            var p = Game1.player;
            var loc = p.currentLocation;
            if (loc == null)
                return 0;
            float gain = 0;
            var people = loc.characters.Where(Social).Where(n => Vector2.Distance(n.Tile, p.Tile) <= 4).ToList();
            if (people.Count > 0)
            {
                bool loved = people.Any(n => p.friendshipData.TryGetValue(n.Name, out var f) && Close(p, f, n.Name));
                gain += loved ? 0.6f : 0.35f;
                if (people.Count >= 3)
                    gain += 0.1f;   // a crowd at the saloon
            }
            if (loc.characters.OfType<Pet>().Any(pet => Vector2.Distance(pet.Tile, p.Tile) <= 4))
                gain += 0.4f;
            if (loc.animals.Values.Any(a => Vector2.Distance(a.Tile, p.Tile) <= 3))
                gain += 0.15f;
            return gain;
        }

        private static readonly HashSet<string> talkedToday = new();
        private static readonly HashSet<string> pettedToday = new();

        public static void NewDay()
        {
            talkedToday.Clear();
            pettedToday.Clear();
            if (!Context.IsWorldReady)
                return;
            // anything already done today (e.g. after loading mid-day) doesn't count twice
            foreach (var pair in Game1.player.friendshipData.Pairs)
                if (pair.Value.TalkedToToday)
                    talkedToday.Add(pair.Key);
        }

        /// <summary>Talking to someone, petting your pet or an animal: a little lift. Checked about once a second.</summary>
        public static void CheckCompany()
        {
            if (!C.Sanity || !C.Comfort)
                return;
            var p = Game1.player;
            foreach (var pair in p.friendshipData.Pairs)
            {
                if (!pair.Value.TalkedToToday || !talkedToday.Add(pair.Key))
                    continue;
                float lift = Close(p, pair.Value, pair.Key) ? 7 : 4;
                AddSanity(lift);
                if (Sanity < 95)
                    Game1.addHUDMessage(HUDMessage.ForCornerTextbox(Tr.T("Talking to {{name}} calms you (+{{lift}} sanity).", new { name = NameOf(pair.Key), lift = lift.ToString("0") })));
            }
            var loc = p.currentLocation;
            if (loc == null)
                return;
            int today = Game1.Date.TotalDays;
            foreach (var pet in loc.characters.OfType<Pet>())
                if (pet.lastPetDay.TryGetValue(p.UniqueMultiplayerID, out int day) && day == today && pettedToday.Add("pet:" + pet.petId.Value))
                {
                    AddSanity(5);
                    Game1.addHUDMessage(HUDMessage.ForCornerTextbox(Tr.T("{{name}} makes you feel safe (+5 sanity).", new { name = pet.displayName })));
                }
            foreach (var a in loc.animals.Values)
                if (a.wasPet.Value && pettedToday.Add("animal:" + a.myID.Value) && pettedToday.Count(x => x.StartsWith("animal:")) <= 8)
                    AddSanity(1.5f);
        }

        private static string NameOf(string npc) => Game1.getCharacterFromName(npc)?.displayName ?? npc;

        /************ sleep ************/

        public static void Overnight(bool passedOut)
        {
            float rate = C.Rate;
            if (C.Hunger)
                AddHunger(-12 * rate);
            if (C.Thirst)
                AddThirst(-18 * rate);
            if (C.Sanity)
                AddSanity(passedOut ? 10 : 45 + (Game1.player.spouse != null ? 5 : 0));
        }

        /************ food ************/

        private static readonly string[] Watery =
            { "Soup", "Juice", "Ice Cream", "Melon", "Smoothie", "Tea", "Milk", "Stew", "Chowder", "Bisque", "Punch", "Wine", "Beer", "Mead", "Coffee", "Cola", "Sauce", "Salad", "Pudding", "Ale", "Espresso", "Hotpot" };

        /// <summary>Foods that do more than fill you: (sanity, extra hunger, extra thirst).</summary>
        private static readonly Dictionary<string, (float s, float h, float t)> Special = new(StringComparer.OrdinalIgnoreCase)
        {
            // warm drinks
            ["Coffee"] = (6, 0, 10), ["Triple Shot Espresso"] = (10, 0, 10), ["Green Tea"] = (8, 0, 15), ["Ginger Ale"] = (6, 0, 10),
            ["Hot Pepper"] = (-1, 0, -4),
            // comfort food and sweets
            ["Chocolate Cake"] = (9, 0, 0), ["Pink Cake"] = (9, 0, 0), ["Cookie"] = (6, 0, 0), ["Cookies"] = (6, 0, 0),
            ["Ice Cream"] = (8, 0, 6), ["Blackberry Cobbler"] = (8, 0, 0), ["Rhubarb Pie"] = (8, 0, 0), ["Pumpkin Pie"] = (8, 0, 0),
            ["Cranberry Sauce"] = (6, 0, 4), ["Poppyseed Muffin"] = (7, 0, 0), ["Plum Pudding"] = (8, 0, 4), ["Rice Pudding"] = (7, 0, 4),
            ["Fruit Salad"] = (7, 0, 8), ["Maple Bar"] = (7, 0, 0), ["Banana Pudding"] = (7, 0, 4), ["Mango Sticky Rice"] = (7, 0, 0),
            // hearty meals
            ["Complete Breakfast"] = (8, 10, 0), ["Farmer's Lunch"] = (7, 10, 0), ["Survival Burger"] = (5, 8, 0), ["Pizza"] = (8, 6, 0),
            ["Hashbrowns"] = (5, 4, 0), ["Pancakes"] = (6, 4, 0), ["Spaghetti"] = (6, 6, 0), ["Lucky Lunch"] = (7, 6, 0),
            ["Roots Platter"] = (6, 6, 0), ["Super Meal"] = (8, 10, 0), ["Fish Taco"] = (6, 4, 0), ["Sashimi"] = (3, 0, 0),
            ["Eggplant Parmesan"] = (6, 6, 0), ["Lasagna"] = (7, 8, 0), ["Fried Mushroom"] = (4, 2, 0), ["Squid Ink Ravioli"] = (8, 6, 0),
            // soups and stews: warm, and they quench
            ["Parsnip Soup"] = (6, 0, 12), ["Pumpkin Soup"] = (7, 0, 12), ["Tom Kha Soup"] = (7, 0, 14), ["Fish Stew"] = (7, 4, 12),
            ["Bean Hotpot"] = (6, 4, 10), ["Chowder"] = (6, 0, 12), ["Lobster Bisque"] = (8, 0, 12), ["Cheese Cauliflower"] = (5, 4, 0),
            ["Soup of the Day"] = (6, 0, 12), ["Ginger Soup"] = (7, 0, 12), ["Moss Soup"] = (2, 0, 10),
            // a drink with friends
            ["Beer"] = (5, 0, 8), ["Pale Ale"] = (5, 0, 8), ["Mead"] = (6, 0, 8), ["Wine"] = (6, 0, 6),
            // rare things that clear the head
            ["Life Elixir"] = (30, 0, 10), ["Magic Rock Candy"] = (25, 0, 0), ["Stardrop Tea"] = (50, 10, 20), ["Muscle Remedy"] = (6, 0, 5),
            // things no one should eat
            ["Strange Bun"] = (-8, 0, 0), ["Seafoam Pudding"] = (4, 0, 4), ["Void Egg"] = (-10, 0, 0), ["Void Mayonnaise"] = (-12, 0, 0),
        };

        /// <summary>
        /// What eating or drinking this does: (hunger, thirst, sanity, note). Works for any food, modded too:
        ///   hunger  from the energy it gives (30%), or from its price if it gives none
        ///   thirst  drinks (IsDrink) 20-30 by price, soups/sauces/juices 12, fruit 6
        ///   sanity  cooked dishes 3 + price/60 (up to +8) + quality, everything else 1 + price/150 (up to +4);
        ///           sweets and baked goods +2; a hand-tuned list for the vanilla favourites on top
        /// </summary>
        public static (float h, float t, float s, string? note) Effect(SObject o)
        {
            if (Bottles.IsWater(o, out bool clean))
                return (0, 22, clean ? 3 : -6, clean ? null : Tr.T("That water tasted wrong..."));

            bool poison = o.Edibility < 0;
            int energy = Math.Max(0, o.staminaRecoveredOnConsumption());
            int price = Math.Max(0, o.Price);
            bool drink = Game1.objectData.TryGetValue(o.ItemId, out var data) && data.IsDrink;
            bool watery = Watery.Any(w => o.Name.Contains(w, StringComparison.OrdinalIgnoreCase)) || o.HasContextTag("food_soup") || o.HasContextTag("food_sauce");
            bool sweet = o.HasContextTag("food_sweet") || o.HasContextTag("food_bakery");
            bool known = Special.TryGetValue(o.Name, out var bonus);

            if (poison && bonus.s >= 0)
                return (0, drink ? 5 : 0, -6, Tr.T("Your stomach turns. So does your mind."));

            float h = energy > 0
                ? Math.Clamp(energy * (drink ? 0.08f : 0.3f), drink ? 0 : 2, 60)
                : drink ? 0 : Math.Clamp(price * 0.06f, 1, 30);
            float t = drink ? 20 + Math.Min(10, price / 40f) : watery ? 12 : o.Category == SObject.FruitsCategory ? 6 : 0;
            float s = o.Category == SObject.CookingCategory
                ? 3 + Math.Min(8, price / 60f) + o.Quality
                : 1 + Math.Min(4, price / 150f) + o.Quality * 0.5f;
            if (sweet && !known)
                s += 2;
            return (h + bonus.h, t + bonus.t, s + bonus.s, null);
        }

        /// <summary>Something was eaten or drunk.</summary>
        public static void Ate(SObject o)
        {
            var (h, t, s, note) = Effect(o);
            if (C.Hunger)
                AddHunger(h);
            if (C.Thirst)
                AddThirst(t);
            if (C.Sanity)
            {
                AddSanity(s);
                if (note != null)
                    Game1.addHUDMessage(new HUDMessage(note, HUDMessage.error_type));
                else if (s >= 8)
                    Game1.addHUDMessage(HUDMessage.ForCornerTextbox(Tr.T("{{food}} settles your nerves (+{{sanity}} sanity).", new { food = o.DisplayName, sanity = s.ToString("0") })));
            }
        }

        /// <summary>"Hunger +12  Thirst +5  Sanity +4" for a tooltip, or null for things you can't eat.</summary>
        public static string? Describe(Item? item)
        {
            if (item is not SObject o || (o.Edibility == -300 && !Bottles.IsWater(o, out _)))
                return null;
            var (h, t, s, _) = Effect(o);
            var parts = new List<string>();
            void Add(bool on, string name, float v)
            {
                if (on && Math.Abs(v) >= 0.5f)
                    parts.Add($"{name} {(v > 0 ? "+" : "")}{v:0}");
            }
            Add(C.Hunger, Tr.T("Hunger"), h);
            Add(C.Thirst, Tr.T("Thirst"), t);
            Add(C.Sanity, Tr.T("Sanity"), s);
            return parts.Count == 0 ? null : string.Join("   ", parts);
        }
    }
}
