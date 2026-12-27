using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Characters;
using StardewValley.Menus;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools.Features
{
    /// <summary>Friends page: hearts, gift limits, no decay and gift tastes on hover.</summary>
    internal sealed partial class FriendsModule : FeatureModule
    {
        private const string GiftsAnyDay = "friends.giftsanyday";
        private const string NoDecay = "friends.nodecay";
        private const string Tastes = "friends.tastes";
        private const int PointsPerHeart = 250;

        private static FriendsModule instance = null!;

        /// <summary>Loved/liked gift names per NPC and taste field, built once per session from the gift taste data.</summary>
        private static readonly Dictionary<string, string> lovedCache = new();

        public override string Id => "friends";
        public override string Name => "Villagers";
        public override string Icon => "villagers";

        public FriendsModule()
        {
            instance = this;
        }

        /************ patches ************/

        public override void Patch(Harmony harmony)
        {
            this.TryPatch(NoDecay, () => harmony.Patch(
                AccessTools.Method(typeof(Farmer), nameof(Farmer.changeFriendship)),
                prefix: new HarmonyMethod(typeof(FriendsModule), nameof(ChangeFriendship_Prefix))));
            this.TryPatch(NoDecay + ".animals", () =>
            {
                var keep = (prefix: new HarmonyMethod(typeof(FriendsModule), nameof(AnimalDay_Prefix)), postfix: new HarmonyMethod(typeof(FriendsModule), nameof(AnimalDay_Postfix)));
                harmony.Patch(AccessTools.Method(typeof(FarmAnimal), nameof(FarmAnimal.dayUpdate)), prefix: keep.prefix, postfix: keep.postfix);
                harmony.Patch(AccessTools.Method(typeof(Pet), nameof(Pet.dayUpdate)), prefix: new HarmonyMethod(typeof(FriendsModule), nameof(PetDay_Prefix)), postfix: new HarmonyMethod(typeof(FriendsModule), nameof(PetDay_Postfix)));
            });
            this.PatchVillagerMap(harmony);
        }

        /// <summary>Skip any friendship loss while "Hearts never go down" is on.</summary>
        /// <summary>Farm animals and pets lose friendship overnight when left alone: give it back while hearts never go down.</summary>
        private static void AnimalDay_Prefix(FarmAnimal __instance, out int __state) => __state = __instance.friendshipTowardFarmer.Value;

        private static void AnimalDay_Postfix(FarmAnimal __instance, int __state)
        {
            if (On(NoDecay) && __instance.friendshipTowardFarmer.Value < __state)
                __instance.friendshipTowardFarmer.Value = __state;
        }

        private static void PetDay_Prefix(Pet __instance, out int __state) => __state = __instance.friendshipTowardFarmer.Value;

        private static void PetDay_Postfix(Pet __instance, int __state)
        {
            if (On(NoDecay) && __instance.friendshipTowardFarmer.Value < __state)
                __instance.friendshipTowardFarmer.Value = __state;
        }

        private static bool ChangeFriendship_Prefix(int amount)
        {
            bool skip = false;
            if (amount < 0 && On(NoDecay))
                Guard(instance, NoDecay, () => skip = true);
            return !skip;
        }

        /************ hooks ************/

        public override void Update(uint ticks)
        {
            if (ticks % 10 != 0 || !On(GiftsAnyDay) || Game1.player == null)
                return;
            foreach (var friendship in Game1.player.friendshipData.Values)
            {
                if (friendship == null)
                    continue;
                if (friendship.GiftsToday != 0)
                    friendship.GiftsToday = 0;
                if (friendship.GiftsThisWeek > 1)
                    friendship.GiftsThisWeek = 1;
            }
        }

        public override void RenderedHud(SpriteBatch b)
        {
            DrawTracked(b);
            if (!On(Tastes) || !Context.IsPlayerFree || Game1.currentLocation == null)
                return;
            var npc = NpcUnderCursor();
            if (npc == null)
                return;

            var lines = new List<string>();
            var held = Game1.player.ActiveObject;
            if (held != null && held.canBeGivenAsGift())
                lines.Add($"{held.DisplayName}: {TasteText(npc.getGiftTasteForThisItem(held))}");
            else
                lines.Add(Game1.parseText(Tr.T("Loves: ") + LovedGifts(npc), Game1.smallFont, 440));

            if (Game1.player.friendshipData.TryGetValue(npc.Name, out var friendship) && !On(GiftsAnyDay))
                lines.Add(Tr.F($"Gifts this week: {friendship.GiftsThisWeek}/2") + (friendship.GiftsToday > 0 ? Tr.T(" (given today)") : ""));

            int hearts = (friendship?.Points ?? 0) / PointsPerHeart;
            string title = Tr.F($"{npc.displayName}  {hearts}/{Utility.GetMaximumHeartsForCharacter(npc)} hearts");
            IClickableMenu.drawHoverText(b, string.Join("\n", lines), Game1.smallFont, boldTitleText: title);
        }

        /************ rows ************/

        public override IEnumerable<MenuOption> Build()
        {
            yield return new HeaderOption("Friendship");
            yield return new ActionsOption("friends.max", "Every villager", Do("Max hearts", () =>
            {
                int n = 0;
                foreach (var npc in Villagers())
                {
                    SetHearts(npc, Utility.GetMaximumHeartsForCharacter(npc));
                    n++;
                }
                Game1.addHUDMessage(new HUDMessage(Tr.F($"Max hearts with {n} villagers.")) { noIcon = true });
            }, "give_gift"))
            {
                Description = "Raises every villager you can befriend to their highest heart level (8 for singles you aren't dating).",
                Keywords = "hearts friendship max all villagers",
                Icon = "health",
            };
            yield return Toggle(GiftsAnyDay, "Gift any day", "No daily or weekly gift limit: give as many gifts as you like.",
                "gift limit weekly daily", icon: "gift");
            yield return Toggle(NoDecay, "Hearts never go down", "Friendship never drops, not from ignoring people nor from bad gifts. Your spouse, pets and farm animals keep theirs too (for animals and pets, any loss during the day is given back overnight).",
                "decay friendship loss", icon: "shield", available: () => this.IsPatched(NoDecay));
            yield return Toggle(Tastes, "Gift tastes on hover", "Point at a villager to see how they feel about the item you hold, or what they love.",
                "gift taste love like hover tooltip", icon: "eye");
            foreach (var row in TodayRows())
                yield return row;
            yield return this.VillagerMapRow();
            yield return this.MapMarksRow();

            yield return new HeaderOption("Per villager");
            if (!Context.IsWorldReady)
            {
                yield return new NoteOption("friends.none", "Load a save to see villagers.");
                yield break;
            }
            foreach (var npc in Villagers().OrderBy(n => n.displayName, StringComparer.CurrentCultureIgnoreCase))
            {
                string name = npc.Name;
                yield return new StepperOption($"friends.npc.{name}", npc.displayName, () => HeartsText(name), d => StepHearts(name, d))
                {
                    Description = Tr.F($"{npc.displayName}: add or remove one heart.\nLoves: {LovedGifts(npc)}\nLikes: {TasteNames(npc, 3)}"),
                    Keywords = "hearts friendship villager " + name,
                    Icon = "portrait:" + name,
                    IconSize = 64,
                    CustomLabel = (b, area, enabled) => DrawHearts(b, area, npc, enabled),
                };
            }
        }

        /************ helpers ************/

        /// <summary>Villagers that can be befriended, once each.</summary>
        private static List<NPC> Villagers()
        {
            var list = new List<NPC>();
            var seen = new HashSet<string>();
            Utility.ForEachVillager(npc =>
            {
                try
                {
                    if (npc is not Child && npc.CanSocialize && seen.Add(npc.Name))
                        list.Add(npc);
                }
                catch
                {
                    // skip NPCs with broken data
                }
                return true;
            });

            // characters from other mods who aren't in the world right now (they only turn up in some places),
            // once you've met them: a stand-in so their hearts can still be shown and set
            if (Game1.characterData != null)
            {
                foreach (var pair in Game1.characterData)
                {
                    try
                    {
                        if (seen.Contains(pair.Key) || !Game1.player.friendshipData.ContainsKey(pair.Key)
                            || pair.Value.CanSocialize == "FALSE" || pair.Value.Age == StardewValley.GameData.Characters.NpcAge.Child)
                            continue;
                        if (!standIns.TryGetValue(pair.Key, out var standIn))
                        {
                            standIn = new NPC { Name = pair.Key };
                            standIn.displayName = StardewValley.TokenizableStrings.TokenParser.ParseText(pair.Value.DisplayName) is { Length: > 0 } shown ? shown : pair.Key;
                            standIns[pair.Key] = standIn;
                        }
                        seen.Add(pair.Key);
                        list.Add(standIn);
                    }
                    catch
                    {
                        // skip characters with broken data
                    }
                }
            }
            return list;
        }

        private static readonly Dictionary<string, NPC> standIns = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>The villager in the world, or the stand-in for a modded one who's away.</summary>
        private static NPC? Find(string name) => Game1.getCharacterFromName(name) ?? (standIns.TryGetValue(name, out var s) ? s : null);

        /// <summary>The social page's heart row: full red hearts up to the current level, empty ones after.</summary>
        private static void DrawHearts(SpriteBatch b, Rectangle area, NPC npc, bool enabled)
        {
            int max = Utility.GetMaximumHeartsForCharacter(npc);
            int points = Game1.player.friendshipData.TryGetValue(npc.Name, out var f) ? f.Points : 0;
            int hearts = Math.Min(max, points / PointsPerHeart);
            if (max <= 0)
                return;
            // 7x6 heart sprites; shrink the scale (and wrap to two rows) so they always fit the space
            int perRow = max > 10 ? (max + 1) / 2 : max;
            int rows = (max + perRow - 1) / perRow;
            float scale = Math.Clamp(area.Width / (perRow * 8f), 2f, 4f);
            int step = (int)(8 * scale);
            int rowH = (int)(7 * scale);
            int top = area.Center.Y - rows * rowH / 2;
            for (int i = 0; i < max; i++)
            {
                var src = i < hearts ? new Rectangle(211, 428, 7, 6) : new Rectangle(218, 428, 7, 6);
                var pos = new Vector2(area.X + i % perRow * step, top + i / perRow * rowH);
                b.Draw(Game1.mouseCursors, pos, src, enabled ? Color.White : Color.Gray * 0.7f, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
            }
        }

        private static string HeartsText(string name)
        {
            var npc = Find(name);
            if (npc == null)
                return "-";
            int points = Game1.player.friendshipData.TryGetValue(name, out var f) ? f.Points : 0;
            return $"{points / PointsPerHeart} / {Utility.GetMaximumHeartsForCharacter(npc)}";
        }

        private static void StepHearts(string name, int direction)
        {
            var npc = Find(name);
            if (npc == null)
                return;
            int points = Game1.player.friendshipData.TryGetValue(name, out var f) ? f.Points : 0;
            SetHearts(npc, points / PointsPerHeart + direction);
        }

        /// <summary>Set the local player's hearts directly (bypasses the "never go down" guard on purpose).</summary>
        private static void SetHearts(NPC npc, int hearts)
        {
            int max = Utility.GetMaximumHeartsForCharacter(npc);
            hearts = Math.Clamp(hearts, 0, max);
            var data = Game1.player.friendshipData;
            if (!data.TryGetValue(npc.Name, out var friendship))
            {
                friendship = new Friendship();
                data[npc.Name] = friendship;
            }
            friendship.Points = hearts * PointsPerHeart;
        }

        private static NPC? NpcUnderCursor()
        {
            var cursor = Mod.Helper.Input.GetCursorPosition().AbsolutePixels;
            var point = new Point((int)cursor.X, (int)cursor.Y);
            foreach (var npc in Game1.currentLocation.characters)
            {
                if (npc == null || !npc.IsVillager || npc.Sprite == null)
                    continue;
                int w = npc.Sprite.SpriteWidth * 4;
                int h = npc.Sprite.SpriteHeight * 4;
                var body = new Rectangle((int)npc.Position.X, (int)npc.Position.Y + 64 - h, w, h);
                if ((body.Contains(point) || npc.GetBoundingBox().Contains(point)) && npc.CanReceiveGifts())
                    return npc;
            }
            return null;
        }

        private static string TasteText(int taste) => taste switch
        {
            NPC.gift_taste_love or NPC.gift_taste_stardroptea => "loves it!",
            NPC.gift_taste_like => "likes it",
            NPC.gift_taste_dislike => "dislikes it",
            NPC.gift_taste_hate => "hates it!",
            _ => "neutral",
        };

        private static string LovedGifts(NPC npc) => TasteNames(npc, 1);

        /// <summary>Item names from one field of the NPC's gift tastes (1 = loved, 3 = liked), short and cached.</summary>
        private static string TasteNames(NPC npc, int field)
        {
            string key = npc.Name + "/" + field;
            if (lovedCache.TryGetValue(key, out var cached))
                return cached;
            string text = "?";
            try
            {
                if (Game1.NPCGiftTastes.TryGetValue(npc.Name, out var raw))
                {
                    string[] parts = raw.Split('/');
                    if (parts.Length > field)
                    {
                        var names = parts[field]
                            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                            .Where(id => !id.StartsWith('-'))
                            .Select(id => ItemRegistry.GetData(id)?.DisplayName)
                            .Where(n => !string.IsNullOrWhiteSpace(n))
                            .Distinct()
                            .ToList();
                        if (names.Count > 0)
                            text = names.Count > 6 ? string.Join(", ", names.Take(6)) + Tr.F($" +{names.Count - 6} more") : string.Join(", ", names);
                    }
                }
            }
            catch
            {
                // leave "?"
            }
            lovedCache[key] = text;
            return text;
        }
    }
}
