using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Monsters;

namespace ValleyTools.Features
{
    /// <summary>One spawnable monster type.</summary>
    /// <param name="Name">Row label.</param>
    /// <param name="Group">Section header.</param>
    /// <param name="DataKey">Entry the constructor reads from Data/Monsters (row is unavailable if missing).</param>
    /// <param name="Create">Build the monster at a pixel position.</param>
    /// <param name="MineOnly">Only spawn in generated mine levels (the monster rewrites map tiles).</param>
    /// <param name="IdKey">Row id suffix; defaults to the name (modded rows use their data key so ids stay stable).</param>
    internal sealed record MonsterKind(string Name, string Group, string DataKey, Func<Vector2, Monster> Create, bool MineOnly = false, string Keywords = "", string? IdKey = null)
    {
        /// <summary>Row picture for monsters added by other mods (drawn whole).</summary>
        public Func<Microsoft.Xna.Framework.Graphics.Texture2D?>? Icon { get; init; }

        /// <summary>Added by another mod through the API; has no Data/Monsters entry of its own.</summary>
        public bool External { get; init; }

        public string Id => "monsters.spawn." + (this.IdKey ?? this.Name.ToLowerInvariant().Replace(' ', '_'));
    }

    /// <summary>Every monster the game can build, with the constructor arguments the game itself uses.</summary>
    internal static class MonstersCatalog
    {
        public const string Slimes = "Slimes";
        public const string Flyers = "Bats & flyers";
        public const string Cave = "Cave critters";
        public const string Crabs = "Crabs & golems";
        public const string Undead = "Undead & shadows";
        public const string Fire = "Volcano & desert";

        public static readonly string[] Groups = { Slimes, Flyers, Cave, Crabs, Undead, Fire };

        /// <summary>Monsters other mods added through <c>AddMonster</c>, in the order they were added.</summary>
        public static readonly List<MonsterKind> Addon = new();

        public static readonly IReadOnlyList<MonsterKind> All = new List<MonsterKind>
        {
            // slimes (GreenSlime picks its colour from the mine level)
            new("Green Slime", Slimes, "Green Slime", p => new GreenSlime(p, 0)),
            new("Frost Jelly", Slimes, "Frost Jelly", p => new GreenSlime(p, 40), Keywords: "blue slime"),
            new("Red Sludge", Slimes, "Sludge", p => new GreenSlime(p, 80), Keywords: "slime"),
            new("Purple Sludge", Slimes, "Sludge", p => new GreenSlime(p, 121), Keywords: "slime skull cavern"),
            new("Tiger Slime", Slimes, "Tiger Slime", p => Make(new GreenSlime(p, 0), s => s.makeTigerSlime())),
            new("Prismatic Slime", Slimes, "Green Slime", p => Make(new GreenSlime(p, 0), s => s.makePrismatic()), Keywords: "rainbow jelly"),
            new("Big Slime", Slimes, "Big Slime", p => new BigSlime(p, 0)),
            new("Big Frost Slime", Slimes, "Big Slime", p => new BigSlime(p, 40)),
            new("Big Red Slime", Slimes, "Big Slime", p => new BigSlime(p, 80)),

            // bats and flyers
            new("Bat", Flyers, "Bat", p => new Bat(p, 0)),
            new("Frost Bat", Flyers, "Frost Bat", p => new Bat(p, 40)),
            new("Lava Bat", Flyers, "Lava Bat", p => new Bat(p, 80)),
            new("Iridium Bat", Flyers, "Iridium Bat", p => new Bat(p, 171)),
            new("Haunted Skull", Flyers, "Lava Bat", p => new Bat(p, 77377)),
            new("Cave Fly", Flyers, "Fly", p => new Fly(p)),
            new("Mutant Fly", Flyers, "Fly", p => new Fly(p, hard: true)),
            new("Ghost", Flyers, "Ghost", p => new Ghost(p)),
            new("Carbon Ghost", Flyers, "Carbon Ghost", p => new Ghost(p, "Carbon Ghost")),
            new("Putrid Ghost", Flyers, "Putrid Ghost", p => new Ghost(p, "Putrid Ghost")),
            new("Blue Squid", Flyers, "Blue Squid", p => new BlueSquid(p)),
            new("Squid Kid", Flyers, "Squid Kid", p => new SquidKid(p)),

            // cave critters
            new("Cave Bug", Cave, "Bug", p => new Bug(p, 0)),
            new("Armored Bug", Cave, "Bug", p => new Bug(p, 121)),
            new("Assassin Bug", Cave, "Bug", p => new Bug(p, Game1.random.Next(4), "Assassin Bug")),
            new("Grub", Cave, "Grub", p => new Grub(p)),
            new("Mutant Grub", Cave, "Grub", p => new Grub(p, hard: true)),
            new("Spider", Cave, "Spider", p => new Leaper(p), Keywords: "leaper"),
            new("Dust Sprite", Cave, "Dust Spirit", p => new DustSpirit(p, true), Keywords: "dust spirit soot"),
            new("Duggy", Cave, "Duggy", p => new Duggy(p), MineOnly: true),
            new("Magma Duggy", Cave, "Magma Duggy", p => new Duggy(p, true), MineOnly: true),
            new("Metal Head", Cave, "Metal Head", p => new MetalHead(p, 0)),
            new("Serpent", Cave, "Serpent", p => new Serpent(p)),
            new("Royal Serpent", Cave, "Royal Serpent", p => new Serpent(p, "Royal Serpent")),

            // crabs and golems
            new("Rock Crab", Crabs, "Rock Crab", p => new RockCrab(p)),
            new("Lava Crab", Crabs, "Lava Crab", p => new RockCrab(p, "Lava Crab")),
            new("Iridium Crab", Crabs, "Iridium Crab", p => new RockCrab(p, "Iridium Crab")),
            new("Truffle Crab", Crabs, "Truffle Crab", p => new RockCrab(p, "Truffle Crab")),
            new("Stick Bug", Crabs, "Rock Crab", p => Make(new RockCrab(p), c => c.makeStickBug())),
            new("Stone Golem", Crabs, "Stone Golem", p => new RockGolem(p, alreadySpawned: true)),
            new("Wilderness Golem", Crabs, "Wilderness Golem", p => new RockGolem(p, Game1.player.CombatLevel)),

            // undead and shadows
            new("Skeleton", Undead, "Skeleton", p => new Skeleton(p, false)),
            new("Skeleton Mage", Undead, "Skeleton", p => new Skeleton(p, true)),
            new("Mummy", Undead, "Mummy", p => new Mummy(p)),
            new("Shadow Brute", Undead, "Shadow Brute", p => new ShadowBrute(p)),
            new("Shadow Shaman", Undead, "Shadow Shaman", p => new ShadowShaman(p)),
            new("Shadow Sniper", Undead, "Shadow Sniper", p => new Shooter(p, "Shadow Sniper")),

            // volcano and desert
            new("Magma Sprite", Fire, "Magma Sprite", p => new Bat(p, -555)),
            new("Magma Sparker", Fire, "Magma Sparker", p => new Bat(p, -556)),
            new("False Magma Cap", Fire, "False Magma Cap", p => new RockCrab(p, "False Magma Cap"), Keywords: "mushroom"),
            new("Hot Head", Fire, "Hot Head", p => new HotHead(p)),
            new("Dwarvish Sentry", Fire, "Dwarvish Sentry", p => new DwarvishSentry(p)),
            new("Pepper Rex", Fire, "Pepper Rex", p => new DinoMonster(p), Keywords: "dinosaur dino"),
        };

        private static T Make<T>(T monster, Action<T> setup)
        {
            setup(monster);
            return monster;
        }

        /// <summary>Whether the game's monster data has the entry this kind needs (mods can remove entries).</summary>
        public static bool HasData(MonsterKind kind)
        {
            if (kind.External)
                return true;
            try
            {
                return DataLoader.Monsters(Game1.content).ContainsKey(kind.DataKey);
            }
            catch
            {
                return false;
            }
        }
    }
}
