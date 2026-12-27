using System;
using System.Collections.Generic;
using System.Linq;

namespace ValleyTools.Framework
{
    /// <summary>
    /// Where rows are shown, separate from which code builds them. Each page's own builder still makes its rows (so
    /// "available" checks, patches and state stay with the feature), and this table moves rows to the page and section
    /// where players look for them. Rows keep their option id, so saved values, favourites, hotkeys and presets are untouched.
    /// </summary>
    internal static class MenuLayout
    {
        /// <summary>One move: rows from page <see cref="From"/> whose id equals <see cref="Match"/> (or starts with it, when it ends in '.')
        /// go under section <see cref="Header"/> of page <see cref="To"/>. A new section is placed before <see cref="Before"/> (a section name),
        /// or at the end of the page. <see cref="Top"/> puts the rows at the start of an existing section.</summary>
        private sealed record Move(string From, string Match, string To, string Header, string? Before = null, bool Top = false);

        /// <summary>Rows that are no longer shown anywhere (duplicates of another row).</summary>
        private static readonly (string Page, string Id)[] Dropped =
        {
        };

        /// <summary>Favourites that pointed at a dropped row now point at the row that stayed.</summary>
        internal static readonly Dictionary<string, string> FavouriteAliases = new()
        {
            ["player.speed"] = "move.speed",
            ["player.magnet"] = "reach.magnet",
            ["specials.morning"] = "time.set",
            ["tp.unlock.skull"] = "player.special.skullkey",
            ["tp.unlock.sewers"] = "player.special.rustykey",
            ["world.pick"] = "world.find",
            ["farm.animals.care"] = "animals.herd",
            ["farm.animals.collect"] = "animals.herd",
            ["fishing.autoreel"] = "fishing.minigame",
            ["fishing.instantcatch"] = "fishing.minigame",
            ["info.birthdays"] = "info.birthdaymsg",
            ["info.birthdaystomorrow"] = "info.birthdaymsg",
            ["qol.world.resetmap"] = "qol.reset.run",
            ["combat.blast"] = "combat.shockwave",
            ["move.minecartany"] = "mail.cartsall",
            ["chests.list"] = "tools.chests",
        };

        /// <summary>Whole sections shown on another page than the one that builds them: section <see cref="Header"/> ("*": all of them, with
        /// <see cref="First"/> as the name for rows above the first section), placed before section <see cref="Before"/> or at the end.
        /// These go in before the single rows below, so a move can add to them.</summary>
        private sealed record Part(string From, string Header, string To, string? Before = null, string? First = null);

        private static readonly Part[] Parts =
        {
            new("player", "Skills", "skills"),
            new("player", "Professions", "skills"),
            new("player", "Masteries", "skills"),
            new("mail", "Minecarts", "movement"),
            new("machines", "*", "items"),
            new("bundles", "*", "progress", Before: "Currencies", First: "Bundles"),
        };

        /// <summary>Pages that are gone, for players whose last page was one of them.</summary>
        internal static string? PageNow(string? id) => id switch { "machines" => "items", "bundles" => "progress", _ => id };

        /// <summary>One section with its heading, or every section for "*".</summary>
        private static List<MenuOption> Section(List<MenuOption> rows, Part part)
        {
            if (part.Header == "*")
            {
                var all = rows.ToList();
                if (part.First != null && all.Count > 0 && all[0] is not HeaderOption)
                    all.Insert(0, new HeaderOption(part.First));
                return all;
            }
            int start = rows.FindIndex(r => r is HeaderOption h && h.Label == part.Header);
            if (start < 0)
                return new();
            int end = rows.FindIndex(start + 1, r => r is HeaderOption);
            return rows.GetRange(start, (end < 0 ? rows.Count : end) - start);
        }

        private static bool StaysHome(string page, MenuOption row)
            => !Dropped.Any(d => d.Page == page && d.Id == row.Id) && !Moves.Any(m => m.From == page && Matches(m.Match, row.Id));

        private static readonly Move[] Moves =
        {
            // Time & Weather: weather now and luck join the weather plan
            new("specials", "specials.raindance.modded", "time", "Weather & luck", Top: true), // first: the rain dance row then goes above it
            new("specials", "specials.raindance", "time", "Weather & luck", Top: true),
            new("specials", "specials.luckyday", "time", "Weather & luck"),

            // Tools & Reach (the old Reach & Aura page is merged in)
            new("specials", "specials.seedburst", "tools", "Area tools"),
            new("specials", "specials.seedburstshape", "tools", "Area tools"),
            new("reach", "reach.", "tools", "Reach & auras", Before: "Convenience"),
            new("farm", "farm.instanttools", "tools", "Convenience"),

            // Combat
            new("specials", "specials.bullettime", "combat", "Defence & control"),
            new("specials", "specials.bulletstrength", "combat", "Defence & control"),
            new("mines", "mines.monsters", "monsters", "Monsters around you", Before: "Spawning"),

            // Progress: permanent unlocks in one place
            new("player", "player.special.", "progress", "Unlocks", Before: "Island parrots"),
            new("teleport", "tp.unlock.", "progress", "Unlocks", Before: "Island parrots"),

            // Info & View
            new("friends", "friends.tastes", "info", "Look closer"),
            new("specials", "specials.photo", "view", "Camera & view"),
            new("specials", "specials.nightvision", "view", "Camera & view"),
            new("specials", "specials.zoom", "view", "Camera & view"),
            new("specials", "specials.radiance", "view", "Camera & view"),
            new("specials", "specials.reflections", "view", "Camera & view"),
            new("specials", "specials.puddles", "view", "Camera & view"),
            new("specials", "specials.wind", "view", "Living world"),
            new("specials", "specials.seasonfx", "view", "Living world"),
            new("specials", "specials.sunrays", "view", "Living world"),
            new("specials", "specials.fireflies", "view", "Living world"),
            new("specials", "specials.fruitfall", "view", "Living world"),
            new("specials", "specials.leaflitter", "view", "Living world"),
            new("specials", "qol.sound.", "view", "Sounds"),
            new("specials", "qol.farm.", "farm", "Farm care"),
            new("specials", "qol.player.", "player", "Comfort"),
            new("specials", "qol.fish.", "fishing", "Legendary fish"),
            new("specials", "qol.shops.", "shops", "At the counter"),
            new("specials", "qol.travel.", "movement", "Map travel"),
            new("specials", "qol.events.", "events", "Festivals"),
            new("specials", "qol.world.", "tools", "Convenience"),
            new("specials", "qol.reset.", "mapreset", "Reset map features"),
            new("specials", "arcade.", "progress", "Arcade cheats"),
            // display-only overlays from other pages
            new("farmextras", "farm.ranges", "view", "Camera & view"),
            new("farmextras", "farm.ranges.", "view", "Camera & view"),
            new("minescombat", "combat.hpbars", "view", "Camera & view"),
            new("minescombat", "combat.bignumbers", "view", "Camera & view"),

            // Shops: price options join the shop settings
            new("shops", "shops.festivals", "shops", "Shop options", Before: "*first"),
            new("shops", "shops.return", "shops", "Shop options", Before: "*first"),
            new("items", "items.freeshop", "shops", "Shop options", Before: "*first"),
            new("items", "items.sellmult", "shops", "Shop options", Before: "*first"),

            // Farm: every building cheat in one section, golden touch with the harvest options
            new("specials", "specials.golden", "farm", "Harvest & water"),
            new("farm", "farm.fruitquality", "farm", "Fruit trees & cave"),
            new("farm", "farm.nocrows", "farm", "Crops"),
            new("world", "world.house", "farm", "Buildings"),
            new("world", "world.buildanywhere", "farm", "Buildings"),
            new("world", "world.freebuild", "farm", "Buildings"),

            // Villagers (the old Friends page) gets the villager controls from World
            new("friends", "friends.mapvillagers", "friends", "Find & control", Before: "Per villager"),
            new("world", "world.none", "friends", "Find & control", Before: "Per villager"),
            new("world", "world.find", "friends", "Find & control", Before: "Per villager"),
            new("world", "world.npc", "friends", "Find & control", Before: "Per villager"),
            new("world", "world.freeze", "friends", "Find & control", Before: "Per villager"),
            new("friends", "friends.trackpick", "friends", "Find & control", Before: "Per villager"),

            // Fishing: junk catches apply to all fishing, not only auto fishing
            new("fishing", "fishing.junk", "fishing", "Catches & treasure", Top: true),

            // rest while sitting (Player) and the jump (Movement) come from the page-less RestJumpModule
            new("restjump", "player.rest", "player", "Survival"),
            new("restjump", "player.restsanity", "player", "Survival"),
            new("restjump", "move.jump", "movement", "Quick travel"),
            new("restjump", "move.jumpheight", "movement", "Quick travel"),

            // farm and animal extras (page-less FarmExtrasModule)
            new("farmextras", "farm.giantchance", "farm", "Crops"),
            new("farmextras", "farm.giantquality", "farm", "Crops"),
            new("farmextras", "farm.replant", "farm", "Harvest & water"),
            new("farmextras", "farm.autowater", "farm", "Harvest & water"),
            new("farmextras", "farm.fences", "farm", "Buildings"),
            new("farmextras", "animals.growup", "animals", "Herd"),
            new("farmextras", "animals.births", "animals", "Herd"),

            // small chores (page-less ChoresModule)
            new("chores", "tools.stamina", "tools", "Convenience"),
            new("chores", "tools.freemiss", "tools", "Convenience"),
            new("chores", "farm.autogates", "farm", "Buildings"),
            new("chores", "animals.autodoors", "animals", "Herd"),

            // mines and combat extras (page-less MinesCombatExtras)
            new("minescombat", "mines.xray", "mines", "Digging & loot"),
            new("minescombat", "mines.automine", "mines", "Digging & loot"),
            new("minescombat", "mines.automine.", "mines", "Digging & loot"),
            new("minescombat", "mines.elevator", "mines", "Floor jump"),
            new("minescombat", "mines.skullwarrior", "mines", "Floor jump"),
            new("minescombat", "mines.peaceful", "monsters", "Monsters around you", Before: "Spawning"),
            new("minescombat", "combat.lifesteal", "combat", "Damage"),
            new("minescombat", "combat.aura", "combat", "Damage"),
            new("combat", "combat.shockwave", "combat", "Damage"),

            // player, movement, chests and romance extras (page-less PlayerExtrasModule, RestJumpModule)
            new("playerextras", "player.buff.", "player", "Buff maker"),
            new("playerextras", "player.autoeat", "player", "Survival"),
            new("playerextras", "move.horsespeed", "movement", "Quick travel"),
            new("playerextras", "move.minecart", "movement", "Minecarts", Top: true),
            new("restjump", "move.doublejump", "movement", "Quick travel"),
            new("restjump", "move.glide", "movement", "Quick travel"),
            new("playerextras", "tools.stash", "items", "Chests", Before: "All machines"),
            new("playerextras", "tools.stashbutton", "items", "Chests", Before: "All machines"),
            new("playerextras", "tools.stashradius", "items", "Chests", Before: "All machines"),
            new("playerextras", "tools.chests", "items", "Chests", Before: "All machines"),
            new("playerextras", "chests.", "items", "Chests", Before: "All machines"),
            new("handy", "chests.", "items", "Chests", Before: "All machines"),
            new("handy", "tools.dragbox", "tools", "Area tools"),
            new("handy", "tailor.pick", "tools", "Convenience"),
            new("playerextras", "friends.romancepick", "friends", "Romance", Before: "Per villager"),
            new("playerextras", "friends.romance", "friends", "Romance", Before: "Per villager"),
            new("playerextras", "friends.kids", "friends", "Romance", Before: "Per villager"),

            // Animals: pet breed joins the other pet options
            new("player", "player.pet.", "animals", "Pets"),

            // Cooking & Crafting
            new("farm", "farm.craftchests", "cooking", "Kitchen"),
            new("farm", "farm.craftchests.", "cooking", "Kitchen"), // its Better Crafting note goes along
        };

        private static bool Matches(string match, string id)
            => match.EndsWith(".", StringComparison.Ordinal) ? id.StartsWith(match, StringComparison.Ordinal) : id == match;

        /// <summary>The rows page <paramref name="pageId"/> shows: its own rows minus those moved away, plus those moved in.</summary>
        /// <param name="raw">Every page's own builder by page id, including pages that are no longer shown.</param>
        public static IEnumerable<MenuOption> Rows(string pageId, IReadOnlyDictionary<string, Func<IEnumerable<MenuOption>>> raw)
        {
            var rows = raw.TryGetValue(pageId, out var own) ? own().ToList() : new List<MenuOption>();

            // 1. take out what is shown elsewhere (or nowhere)
            foreach (var part in Parts.Where(p => p.From == pageId))
            {
                var gone = Section(rows, part);
                rows.RemoveAll(gone.Contains);
            }
            rows.RemoveAll(r => !StaysHome(pageId, r));

            // 2. bring in what belongs here, in table order
            var cache = new Dictionary<string, List<MenuOption>>();
            List<MenuOption> SourceRows(string from)
            {
                if (!cache.TryGetValue(from, out var list))
                    cache[from] = list = raw.TryGetValue(from, out var build) ? build().ToList() : new List<MenuOption>();
                return list;
            }
            foreach (var part in Parts.Where(p => p.To == pageId))
            {
                var incoming = Section(SourceRows(part.From), part).Where(r => StaysHome(part.From, r)).ToList();
                int at = part.Before == null ? -1 : rows.FindIndex(r => r is HeaderOption h && h.Label == part.Before);
                rows.InsertRange(at < 0 ? rows.Count : at, incoming);
            }
            foreach (var move in Moves.Where(m => m.To == pageId))
            {
                var incoming = SourceRows(move.From).Where(r => r is not HeaderOption && Matches(move.Match, r.Id)
                    && !Dropped.Any(d => d.Page == move.From && d.Id == r.Id)).ToList(); // a dropped row stays dropped after a move
                if (incoming.Count > 0)
                    Insert(rows, move, incoming);
            }

            // 3. drop sections left empty
            return WithoutEmptySections(rows);
        }

        private static void Insert(List<MenuOption> rows, Move move, List<MenuOption> incoming)
        {
            int header = rows.FindIndex(r => r is HeaderOption h && h.Label == move.Header);
            if (header < 0)
            {
                int at = rows.Count;
                if (move.Before == "*first")
                    at = 0;
                else if (move.Before != null)
                {
                    int before = rows.FindIndex(r => r is HeaderOption h && h.Label == move.Before);
                    if (before >= 0)
                        at = before;
                }
                rows.Insert(at, new HeaderOption(move.Header));
                rows.InsertRange(at + 1, incoming);
                return;
            }

            if (move.Top)
            {
                rows.InsertRange(header + 1, incoming);
                return;
            }
            int end = rows.FindIndex(header + 1, r => r is HeaderOption);
            rows.InsertRange(end < 0 ? rows.Count : end, incoming);
        }

        private static List<MenuOption> WithoutEmptySections(List<MenuOption> rows)
        {
            var result = new List<MenuOption>(rows.Count);
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i] is HeaderOption && (i + 1 >= rows.Count || rows[i + 1] is HeaderOption))
                    continue;
                result.Add(rows[i]);
            }
            return result;
        }
    }
}
