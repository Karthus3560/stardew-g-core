using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>
    /// Letter paper: every sender writes on their own design (Clint, Lewis, the shops, the guild, Willy, villagers...),
    /// and letters from modded people and shops share one "modded" design.
    /// </summary>
    internal sealed partial class MailModule
    {
        private const string KeyPaper = "mail.paper";
        private const string LettersAsset = "Mods/K4rthus.StardewGCore/Letters";

        /// <summary>The designs, in the order they sit in assets/letters.png (3 by 3, 320x180 each).</summary>
        internal static class Paper
        {
            public const string Clint = "clint";
            public const string Town = "town";
            public const string Shop = "shop";
            public const string Friend = "friend";
            public const string LostFound = "lost";
            public const string Guild = "guild";
            public const string Modded = "modded";
            public const string Post = "post";
            public const string Ocean = "ocean";

            public static readonly string[] All = { Clint, Town, Shop, Friend, LostFound, Guild, Modded, Post, Ocean };
        }

        private static readonly HashSet<string> VanillaPeople = new(StringComparer.OrdinalIgnoreCase)
        {
            "Abigail", "Alex", "Caroline", "Clint", "Demetrius", "Dwarf", "Elliott", "Emily", "Evelyn", "George", "Gus", "Haley",
            "Harvey", "Jas", "Jodi", "Kent", "Krobus", "Leah", "Leo", "Lewis", "Linus", "Marnie", "Maru", "Pam", "Penny", "Pierre",
            "Robin", "Sam", "Sandy", "Sebastian", "Shane", "Vincent", "Willy", "Wizard", "Marlon", "Gunther", "Morris", "Mister Qi", "Birdie",
        };

        private static readonly Dictionary<string, string> ShopPaper = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Blacksmith"] = Paper.Clint,
            ["ClintUpgrade"] = Paper.Clint,
            ["AdventureShop"] = Paper.Guild,
            ["AdventureGuildRecovery"] = Paper.Guild,
            ["FishShop"] = Paper.Ocean,
            ["Shop_Island"] = Paper.Ocean,
            ["IslandTrade"] = Paper.Ocean,
            ["VolcanoShop"] = Paper.Clint,
        };

        /// <summary>The paper a villager writes on.</summary>
        private static string PaperOf(NPC? npc)
        {
            if (npc == null)
                return Paper.Post;
            return npc.Name switch
            {
                "Clint" => Paper.Clint,
                "Lewis" => Paper.Town,
                "Marlon" or "Gil" => Paper.Guild,
                "Willy" => Paper.Ocean,
                _ => VanillaPeople.Contains(npc.Name) ? Paper.Friend : Paper.Modded,
            };
        }

        /// <summary>The paper a shop writes on.</summary>
        private static string PaperOfShop(string shopId)
        {
            if (ShopPaper.TryGetValue(shopId, out string? paper))
                return paper;
            return ShopsCatalog.Describe(shopId, null).Section == ShopsCatalog.Other ? Paper.Modded : Paper.Shop;
        }

        /// <summary>The letter text with its paper set, or as it is if fancy paper is off.</summary>
        private static string OnPaper(string text, string? paper)
        {
            if (Val(KeyPaper, 1) == 0 || string.IsNullOrEmpty(paper))
                return text;
            int index = Array.IndexOf(Paper.All, paper);
            return index < 0 ? text : $"[letterbg {LettersAsset} {index}]" + text;
        }

        private void PatchPaper()
        {
            Mod.Helper.Events.Content.AssetRequested += (_, e) =>
            {
                if (e.NameWithoutLocale.IsEquivalentTo(LettersAsset))
                    e.LoadFrom(BuildLetterSheet, AssetLoadPriority.Exclusive);
            };
        }

        /// <summary>
        /// The game's letter sheet layout: designs 0-3 on the first row, the item frames under them (24px each),
        /// then rows of four from y 204. Our designs come from assets/letters.png, the frame from the game's own sheet.
        /// </summary>
        private static Texture2D BuildLetterSheet()
        {
            var source = Mod.Helper.ModContent.Load<Texture2D>("assets/letters.png");
            int count = Paper.All.Length;
            int rows = (count + 3) / 4;
            var sheet = new Texture2D(Game1.graphics.GraphicsDevice, 1280, 204 + (rows - 1) * 180);
            var blank = new Color[sheet.Width * sheet.Height];
            sheet.SetData(blank);

            var paper = new Color[320 * 180];
            for (int i = 0; i < count; i++)
            {
                var from = new Rectangle(i % 3 * 320, i / 3 * 180, 320, 180);
                if (from.Bottom > source.Height || from.Right > source.Width)
                    continue;
                source.GetData(0, from, paper, 0, paper.Length);
                var to = new Rectangle(i % 4 * 320, i < 4 ? 0 : 204 + (i / 4 - 1) * 180, 320, 180);
                sheet.SetData(0, to, paper, 0, paper.Length);
            }

            // the frame around attached items
            var frame = new Color[24 * 24];
            var vanilla = Game1.content.Load<Texture2D>("LooseSprites\\letterBG");
            vanilla.GetData(0, new Rectangle(0, 180, 24, 24), frame, 0, frame.Length);
            for (int i = 0; i < count; i++)
                sheet.SetData(0, new Rectangle(i * 24, 180, 24, 24), frame, 0, frame.Length);
            return sheet;
        }

        private IEnumerable<MenuOption> PaperRows()
        {
            yield return new ToggleOption(KeyPaper, "Letter paper", () => Val(KeyPaper, 1) != 0, v => Set(KeyPaper, v ? 1 : 0))
            {
                Description = "Each sender writes on their own paper: Clint, Lewis, the shops, the Adventurer's Guild, Willy, villagers and the post office. Modded people and shops share one design.",
                Keywords = "letter paper design mail look",
                Icon = "mailpaper",
            };
        }
    }
}
