using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;

namespace ValleyTools.Features
{
    internal enum HelperRole { Fighter, Miner, Farmhand, Fisher, Forager, Medic, Lumberjack }

    /// <summary>Who each villager is as a helper: two jobs that fit their personality, a weapon and a few lines in their own voice.
    /// Villagers added by other mods get two random jobs (the same ones every time) and the plain lines.</summary>
    internal sealed class HelperProfile
    {
        public string Name = "";
        public HelperRole Main;
        public HelperRole Second;
        /// <summary>Internal weapon name from Data/Weapons.</summary>
        public string Weapon = "Rusty Sword";
        public string About = "";
        public bool Modded;
        public readonly Dictionary<string, string[]> Lines = new();

        public IEnumerable<HelperRole> Roles => this.Main == this.Second ? new[] { this.Main } : new[] { this.Main, this.Second };

        /// <summary>What they say the first time you meet them (on hiring). Profiles can override with an "intro" line.</summary>

        public string Intro(string displayName, string farmer)

        {

            string text = this.Lines.TryGetValue("intro", out var own) && own.Length > 0

                ? own[Game1.random.Next(own.Length)]

                : HelperRoster.Intros.TryGetValue(this.Main, out var byRole) ? byRole : "Hi, I'm {0}. Nice to meet you, {1}!";

            return string.Format(text, displayName, farmer);

        }


        public string Line(string kind)
        {
            if (!this.Lines.TryGetValue(kind, out var options) || options.Length == 0)
                HelperRoster.Generic.TryGetValue(kind, out options);
            return options is { Length: > 0 } ? options[Game1.random.Next(options.Length)] : "";
        }
    }

    internal static class HelperRoster
    {
        public static string RoleName(HelperRole role) => role switch
        {
            HelperRole.Fighter => "Fighter",
            HelperRole.Miner => "Miner",
            HelperRole.Farmhand => "Farmhand",
            HelperRole.Fisher => "Fisher",
            HelperRole.Forager => "Forager",
            HelperRole.Lumberjack => "Lumberjack",
            _ => "Medic",
        };

        public static string RoleWork(HelperRole role) => role switch
        {
            HelperRole.Fighter => "fights monsters near you",
            HelperRole.Miner => "breaks stones and ore",
            HelperRole.Farmhand => "waters, harvests and pulls weeds",
            HelperRole.Fisher => "fishes from the nearest shore",
            HelperRole.Forager => "picks up forage",
            HelperRole.Lumberjack => "chops trees, stumps, logs and twigs",
            _ => "heals you when you're hurt",
        };

        /// <summary>The job's own icon (job_*.png), or an older stand-in if it's missing.</summary>
        public static string JobIcon(HelperRole role)
        {
            string own = "job_" + role.ToString().ToLowerInvariant();
            return ValleyTools.Framework.Ui.Icon(own) != null ? own : RoleIcon(role);
        }

        public static string RoleIcon(HelperRole role) => role switch
        {
            HelperRole.Fighter => "combat",
            HelperRole.Miner => "pickaxe",
            HelperRole.Farmhand => "wateringcan",
            HelperRole.Fisher => "fish",
            HelperRole.Forager => "leaf",
            HelperRole.Lumberjack => "axe",
            _ => "medic",
        };

        /// <summary>Intro lines for the first meeting, by role; {0} is their name, {1} the farmer's.</summary>
        public static readonly Dictionary<HelperRole, string> Intros = new()
        {
            [HelperRole.Fighter] = "Hey! I'm {0}. You're the new farmer, {1}, right?#$b#You need someone who can handle themselves out there? You found them.",
            [HelperRole.Miner] = "Hi there. Name's {0}. So you're {1}, the one who took over the old farm.#$b#Rocks, ore, gems... point me at them and I'll dig.",
            [HelperRole.Farmhand] = "Oh, hello! I'm {0}. You must be {1}. Nice to finally meet you!#$b#Crops need care, and I've got two good hands. Let's get to it.",
            [HelperRole.Fisher] = "Well, hello. I'm {0}. And you're {1}, the new farmer.#$b#Show me some water and I'll show you some fish.",
            [HelperRole.Forager] = "Hi! I'm {0}. You're {1}? Welcome to the valley!#$b#There's so much growing out there if you know where to look. I'll help you find it.",
            [HelperRole.Lumberjack] = "Hey there! I'm {0}. And you must be {1}, the new farmer.#$b#Trees, stumps, old logs... I'll have that land cleared in no time.",
            [HelperRole.Medic] = "Hello, I'm {0}. You must be {1}.#$b#I'll keep an eye on you out there. Try not to get hurt, okay?",
        };

        public static readonly Dictionary<string, string[]> Generic = new()
        {
            ["hire"] = new[] { "Alright, let's get to work!", "Happy to help.", "Where do we start?" },
            ["bye"] = new[] { "That's my shift done. See you!", "Good work today. I'm heading home." },
            ["fight"] = new[] { "Take that!", "Stay back!", "Got it!" },
            ["mine"] = new[] { "This one's cracking.", "Found some ore!" },
            ["farm"] = new[] { "These look thirsty.", "Harvest time!" },
            ["fish"] = new[] { "Something's biting!", "Got one!" },
            ["forage"] = new[] { "Ooh, what's this?", "Here, for you." },
            ["heal"] = new[] { "Hold still, let me patch you up." },
            ["full"] = new[] { "Your bag's full. I'll hold on to this." },
            ["nochest"] = new[] { "No chest around here. I'll keep it for now." },
            ["rare"] = new[] { "Whoa, look at this one!" },
            ["levelup"] = new[] { "I'm getting really good at this!", "Practice makes perfect!", "Feeling stronger already!" },
            ["chop"] = new[] { "Timber!", "Nice, solid wood.", "That one's coming down." },
            ["talk"] = new[] { "What's up?", "Need something?" },
            ["awesome"] = new[] { "Did you see that?!", "Now THAT'S how it's done!", "Oh yeah, I'm good at this.", "Ha! Nailed it!" },
        };

        private static HelperProfile P(string name, HelperRole main, HelperRole second, string weapon, string about, params (string Kind, string[] Lines)[] lines)
        {
            var p = new HelperProfile { Name = name, Main = main, Second = second, Weapon = weapon, About = about };
            foreach (var (kind, text) in lines)
                p.Lines[kind] = text;
            return p;
        }

        private static readonly Dictionary<string, HelperProfile> Known = new[]
        {
            P("Abigail", HelperRole.Fighter, HelperRole.Miner, "Pirate's Sword", "Loves a fight and a dark cave.",
                ("hire", new[] { "Adventure time? I'm in!" }), ("fight", new[] { "Ha! Is that all you've got?", "Come on, monsters!" }),
                ("mine", new[] { "Maybe there's an amethyst in here." }), ("bye", new[] { "That was fun. Call me when something needs smashing!" })),
            P("Alex", HelperRole.Fighter, HelperRole.Farmhand, "Wood Club", "Strong, eager and loves a workout.",
                ("hire", new[] { "Sure, I could use the workout." }), ("fight", new[] { "Too slow!", "Touchdown!" }),
                ("farm", new[] { "Heavy lifting? Leave it to me." }), ("bye", new[] { "Good practice. Later!" })),
            P("Elliott", HelperRole.Fisher, HelperRole.Forager, "Elf Blade", "Patient by the sea, poetic about everything.",
                ("hire", new[] { "A day of honest work may inspire a chapter." }), ("fish", new[] { "Ah, the tide is generous today." }),
                ("forage", new[] { "A small treasure from the earth." }), ("bye", new[] { "The day ends like a closing stanza. Farewell." })),
            P("Emily", HelperRole.Forager, HelperRole.Miner, "Crystal Dagger", "Can feel the energy of every gem.",
                ("hire", new[] { "Ooh, I sense good energy for this!" }), ("forage", new[] { "This one practically glows!" }),
                ("mine", new[] { "Crystals! They're singing to me." }), ("bye", new[] { "Thanks for the lovely day! Stay sparkly." })),
            P("Haley", HelperRole.Forager, HelperRole.Farmhand, "Wooden Blade", "Has an eye for pretty things, not for dirt.",
                ("hire", new[] { "Fine, but don't expect me to get muddy." }), ("forage", new[] { "Okay, this is actually pretty." }),
                ("farm", new[] { "Ew... okay, I'm doing it." }), ("bye", new[] { "My nails survived. I'm going home." })),
            P("Harvey", HelperRole.Medic, HelperRole.Forager, "Wooden Blade", "Keeps you healthy and knows his herbs.",
                ("hire", new[] { "As long as you promise to stay safe." }), ("heal", new[] { "Hold still. Let me have a look at you." }),
                ("forage", new[] { "This herb has medicinal uses." }), ("bye", new[] { "Get some rest tonight. Doctor's orders." })),
            P("Leah", HelperRole.Forager, HelperRole.Lumberjack, "Forest Sword", "At home in the woods and the garden.",
                ("hire", new[] { "I'd love to spend a day outside." }), ("forage", new[] { "The valley always has something to share." }),
                ("farm", new[] { "There's something calming about tending plants." }), ("bye", new[] { "That was refreshing. See you around." })),
            P("Maru", HelperRole.Miner, HelperRole.Farmhand, "Iron Dirk", "Treats every rock and crop like an experiment.",
                ("hire", new[] { "Field work! I'll take notes." }), ("mine", new[] { "Fascinating mineral structure." }),
                ("farm", new[] { "Optimal watering complete." }), ("bye", new[] { "Great data today. Let's do it again!" })),
            P("Penny", HelperRole.Farmhand, HelperRole.Forager, "Wooden Blade", "Gentle, careful and patient.",
                ("hire", new[] { "Let's take it one step at a time." }), ("farm", new[] { "There we go, nice and gentle." }),
                ("forage", new[] { "Look, I found something!" }), ("bye", new[] { "That was nice. Thank you for having me." })),
            P("Sam", HelperRole.Fighter, HelperRole.Fisher, "Steel Falchion", "All energy, all the time.",
                ("hire", new[] { "Yeah! Let's do this!" }), ("fight", new[] { "Rock and roll!" }),
                ("fish", new[] { "Whoa, I got one!" }), ("bye", new[] { "Awesome day. Later!" })),
            P("Sebastian", HelperRole.Fighter, HelperRole.Miner, "Shadow Dagger", "Quiet, and happiest somewhere dark.",
                ("hire", new[] { "...Sure. Better than being cooped up." }), ("fight", new[] { "Get out of here." }),
                ("mine", new[] { "It's quiet down here. I like it." }), ("bye", new[] { "I'm heading back. That wasn't bad." })),
            P("Shane", HelperRole.Farmhand, HelperRole.Lumberjack, "Kudgel", "Grumbles, but works hard. Loves animals.",
                ("hire", new[] { "Yeah, yeah. I'll help. Don't make it weird." }), ("farm", new[] { "...The chickens would like it here." }),
                ("fish", new[] { "Huh. Caught something." }), ("bye", new[] { "I'm done. ...Thanks, I guess." })),
            P("Krobus", HelperRole.Fighter, HelperRole.Miner, "Shadow Dagger", "A loyal friend from the shadows.",
                ("hire", new[] { "I will help, friend." }), ("fight", new[] { "Shadows, be gone!" }),
                ("mine", new[] { "The stone speaks to me." }), ("bye", new[] { "I return to the shadows now. Farewell." })),
            // everyone else in town
            P("Willy", HelperRole.Fisher, HelperRole.Forager, "Cutlass", "The best fisherman in the valley.",
                ("hire", new[] { "Aye, let's see what's bitin' today." }), ("fish", new[] { "Heh! She's a beauty.", "Patience, lad. Patience." }),
                ("rare", new[] { "In all my years... look at that one!" }), ("intro", new[] { "Ahoy there! Name's Willy. You must be {1}, the new farmer.#$b#Never met someone who'd pay to fish with an old sea dog. Let's go!" }), ("awesome", new[] { "Ha-ha! That one's goin' on the wall!" }), ("bye", new[] { "Back to the shop with me. Tight lines!" })),
            P("Clint", HelperRole.Miner, HelperRole.Fighter, "Iron Edge", "Knows every ore by its sound.",
                ("hire", new[] { "Uh... sure. I know my way around a rock." }), ("intro", new[] { "Uh... hi. I'm Clint. The blacksmith.#$b#You're {1}, right? ...Okay. Let's go break some rocks." }), ("mine", new[] { "Good ore in this one.", "Heh. Copper." }),
                ("bye", new[] { "Gotta get back to the forge. ...See you." })),
            P("Robin", HelperRole.Lumberjack, HelperRole.Farmhand, "Wood Club", "Handy with every tool there is.",
                ("hire", new[] { "Happy to lend a hand!" }), ("chop", new[] { "Timber!", "Good wood for a new house, this." }), ("farm", new[] { "There! Neat and tidy." }),
                ("bye", new[] { "That was a good day's work. Bye now!" })),
            P("Linus", HelperRole.Forager, HelperRole.Fisher, "Wooden Blade", "Lives off the land and knows its gifts.",
                ("hire", new[] { "The wild has plenty to share. I'll show you." }), ("forage", new[] { "A gift from the mountains." }),
                ("bye", new[] { "Thank you for the company. I'll head back to my tent." })),
            P("Kent", HelperRole.Fighter, HelperRole.Lumberjack, "Steel Smallsword", "A soldier who still keeps watch.",
                ("hire", new[] { "Reporting for duty." }), ("intro", new[] { "Kent. Pleased to meet you, {1}.#$b#I don't say no to honest work. Lead the way." }), ("awesome", new[] { "Still got it." }), ("fight", new[] { "Target down.", "Stay behind me." }),
                ("bye", new[] { "Mission complete. I'm heading home." })),
            P("Marnie", HelperRole.Farmhand, HelperRole.Forager, "Wood Club", "Warm-hearted and great with crops and critters.",
                ("hire", new[] { "Oh, I'd be glad to help, dear." }), ("farm", new[] { "These are coming along nicely!" }),
                ("bye", new[] { "Time to check on my animals. Bye, dear!" })),
            P("Lewis", HelperRole.Farmhand, HelperRole.Forager, "Wood Club", "Proud of his garden, and of the town.",
                ("hire", new[] { "A mayor should help his townsfolk!" }), ("farm", new[] { "Hm, not bad. Not bad at all." }),
                ("bye", new[] { "Town business awaits. Good work today!" })),
            P("Pierre", HelperRole.Farmhand, HelperRole.Forager, "Wooden Blade", "Knows every seed he's ever sold.",
                ("hire", new[] { "Seeing my seeds grow? I'm in!" }), ("farm", new[] { "My seeds, your soil. Perfect!" }),
                ("bye", new[] { "Back to the store. Come buy some seeds!" })),
            P("Caroline", HelperRole.Farmhand, HelperRole.Forager, "Wooden Blade", "Loves her garden and a good tea leaf.",
                ("hire", new[] { "A day outdoors sounds lovely." }), ("bye", new[] { "Thanks, that was nice. Bye!" })),
            P("Jodi", HelperRole.Farmhand, HelperRole.Forager, "Wooden Blade", "Organized and tireless.",
                ("hire", new[] { "Sure, let's make it quick and tidy!" }), ("bye", new[] { "The boys need dinner. Bye!" })),
            P("Gus", HelperRole.Forager, HelperRole.Fisher, "Wood Club", "Always on the lookout for good ingredients.",
                ("hire", new[] { "Fresh ingredients? Count me in!" }), ("forage", new[] { "Ooh, this would make a fine soup." }),
                ("bye", new[] { "The saloon calls. See you later!" })),
            P("Demetrius", HelperRole.Forager, HelperRole.Miner, "Iron Dirk", "Studies everything he picks up.",
                ("hire", new[] { "Excellent. A chance for field research." }), ("forage", new[] { "A fine specimen." }),
                ("bye", new[] { "I have samples to analyze. Good day." })),
            P("Evelyn", HelperRole.Farmhand, HelperRole.Forager, "Wooden Blade", "Has kept the town's flowers for decades.",
                ("hire", new[] { "Oh, how sweet of you to ask, dearie." }), ("bye", new[] { "Time for my tea, dearie." })),
            P("George", HelperRole.Fisher, HelperRole.Farmhand, "Wood Club", "Grumpy, but knows a thing or two.",
                ("hire", new[] { "Hmph. Fine. Don't rush me." }), ("bye", new[] { "My show's on. I'm going home." })),
            P("Pam", HelperRole.Fisher, HelperRole.Forager, "Wood Club", "Fishes the river when the bus isn't running.",
                ("hire", new[] { "Sure, kid. Let's go." }), ("fish", new[] { "Hah! Got a big one." }),
                ("bye", new[] { "Alright, I'm off. See ya." })),
            P("Wizard", HelperRole.Fighter, HelperRole.Forager, "Wicked Kris", "Fights with strange forces.",
                ("hire", new[] { "The spirits approve. I will aid you." }), ("intro", new[] { "So. The farmer {1}. I have foreseen this meeting.#$b#I am M. Rasmodius. My power is yours... for today." }), ("awesome", new[] { "Behold!" }), ("fight", new[] { "Begone!", "Return to the void!" }),
                ("bye", new[] { "My tower calls. Farewell." })),
            P("Leo", HelperRole.Forager, HelperRole.Fisher, "Wooden Blade", "Grew up on the island; knows its secrets.",
                ("hire", new[] { "Okay! I can help!" }), ("bye", new[] { "I'm going back to my birds. Bye!" })),
            P("Dwarf", HelperRole.Miner, HelperRole.Fighter, "Dwarf Sword", "Born in the mines.",
                ("hire", new[] { "Hm. You are strange. But I will dig." }), ("bye", new[] { "Back to the dark. Goodbye." })),
        }.ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);

        private static readonly string[] ModdedWeapons = { "Steel Smallsword", "Silver Saber", "Cutlass", "Wood Club", "Iron Dirk", "Forest Sword", "Pirate's Sword" };
        private static readonly HelperRole[] ModdedRoles = { HelperRole.Fighter, HelperRole.Miner, HelperRole.Farmhand, HelperRole.Fisher, HelperRole.Forager, HelperRole.Lumberjack };
        private static readonly Dictionary<string, HelperProfile> Modded = new(StringComparer.OrdinalIgnoreCase);

        private static bool IsVanillaName(string name) => Known.ContainsKey(name);

        /// <summary>A character another mod offers for hire through the API (it may not be in the world until it's hired).</summary>
        internal sealed class ExternalHelper
        {
            public string ModId = "";
            public HelperProfile Profile = null!;
            public Func<string?>? Unavailable;
            public Func<GameLocation, Microsoft.Xna.Framework.Vector2, NPC?> Summon = null!;
            public Action<NPC> SendOff = null!;
            public Func<NPC, string, bool>? Swing;
        }

        internal static readonly Dictionary<string, ExternalHelper> External = new(StringComparer.OrdinalIgnoreCase);

        internal static void AddExternal(StardewModdingAPI.IManifest mod, string name, string about, string jobs, string weapon, Func<string?>? unavailable,
            Func<GameLocation, Microsoft.Xna.Framework.Vector2, NPC?> summon, Action<NPC> sendOff, Func<NPC, string, bool>? swing)
        {
            if (string.IsNullOrWhiteSpace(name) || summon == null || sendOff == null)
                return;
            var roles = (jobs ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(j => Enum.TryParse<HelperRole>(j, true, out var r) ? r : (HelperRole?)null).Where(r => r != null).Select(r => r!.Value).ToList();
            if (roles.Count == 0)
                roles.Add(HelperRole.Fighter);
            External[name] = new ExternalHelper
            {
                ModId = mod.UniqueID,
                Profile = new HelperProfile
                {
                    Name = name,
                    Main = roles[0],
                    Second = roles.Count > 1 ? roles[1] : roles[0],
                    Weapon = string.IsNullOrWhiteSpace(weapon) ? "Wood Club" : weapon,
                    About = string.IsNullOrWhiteSpace(about) ? $"From {mod.Name}." : about,
                    Modded = true,
                },
                Unavailable = unavailable,
                Summon = summon,
                SendOff = sendOff,
                Swing = swing,
            };
            ModEntry.Instance.Monitor.Log($"Hire Help: {mod.Name} offers {name} for hire.", StardewModdingAPI.LogLevel.Trace);
        }

        public static HelperProfile For(string name)
        {
            if (External.TryGetValue(name, out var external))
                return external.Profile;
            if (Known.TryGetValue(name, out var known))
                return known;
            if (Modded.TryGetValue(name, out var cached))
                return cached;
            // the same "random" jobs every time for this name
            int seed = 17;
            foreach (char c in name)
                seed = seed * 31 + c;
            var random = new Random(seed);
            int a = random.Next(ModdedRoles.Length), b = (a + 1 + random.Next(ModdedRoles.Length - 1)) % ModdedRoles.Length;
            var p = new HelperProfile
            {
                Name = name,
                Main = ModdedRoles[a],
                Second = ModdedRoles[b],
                Weapon = ModdedWeapons[random.Next(ModdedWeapons.Length)],
                About = Game1.characterData != null && Game1.characterData.ContainsKey(name) && !IsVanillaName(name) ? "From another mod: jobs picked at random." : "Jobs picked at random.",
                Modded = true,
            };
            Modded[name] = p;
            return p;
        }
    }
}
