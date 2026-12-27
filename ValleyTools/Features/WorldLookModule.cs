using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.TerrainFeatures;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>
    /// World Look page: the player picks how each kind of tree looks from a set of themes, and sees it at once. Only the picture
    /// is swapped, and only while a tree draws itself: the tree, its fruit and the save are never touched, so "Original" is
    /// always the game's (or another mod's) own look. Pictures and frames live in <see cref="TreeArt"/>.
    /// </summary>
    internal sealed partial class WorldLookModule : FeatureModule
    {
        public override string Id => "worldlook";
        public override string Name => "World Look";
        public override string Icon => Mod.Icons.ContainsKey("tabworldlook") ? "tabworldlook" : "falltree";

        private const string TreePatch = "worldlook.trees";
        private const string FruitPatch = "worldlook.fruit";
        private const string AllKey = "worldlook.all";
        private const string StillKey = "worldlook.still"; // 0 = the trees move
        private static bool Moving => Val(StillKey) == 0;

        /// <summary>Saved as the position in this list (0 = the game's own look): only add at the end.</summary>
        internal static readonly string[] Themes = { "Original", "Deepwood", "Hollowmere", "Honeywood", "Lullaby", "Otherworld Grove", "Windborne" };
        private static readonly string[] AllChoices = Themes.Append("Mixed").ToArray();

        /// <summary>One kind of tree. <see cref="GameId"/>: the fruit tree's sapling id or the wild tree's type. <see cref="Row"/>: its row on the game's fruit tree sheet (-1 for wild trees).</summary>
        internal sealed record Kind(string Key, string Label, string GameId, int Row, string Icon);

        internal static readonly Kind[] Kinds =
        {
            new("apple", "Apple tree", "633", 5, "item:(O)613"),
            new("apricot", "Apricot tree", "629", 1, "item:(O)634"),
            new("banana", "Banana tree", "69", 7, "item:(O)91"),
            new("cherry", "Cherry tree", "628", 0, "item:(O)638"),
            new("mango", "Mango tree", "835", 8, "item:(O)834"),
            new("orange", "Orange tree", "630", 2, "item:(O)635"),
            new("peach", "Peach tree", "631", 3, "item:(O)636"),
            new("pomegranate", "Pomegranate tree", "632", 4, "item:(O)637"),
            new("oak", "Oak tree", Tree.bushyTree, -1, "item:(O)309"),
            new("maple", "Maple tree", Tree.leafyTree, -1, "item:(O)310"),
            new("pine", "Pine tree", Tree.pineTree, -1, "item:(O)311"),
            new("mahogany", "Mahogany tree", Tree.mahoganyTree, -1, "item:(O)292"),
            new("mystic", "Mystic tree", Tree.mysticTree, -1, "item:(O)MysticTreeSeed"),
        };

        private static readonly Dictionary<string, int> FruitIndex = Enumerable.Range(0, Kinds.Length).Where(i => Kinds[i].Row >= 0).ToDictionary(i => Kinds[i].GameId);
        private static readonly Dictionary<string, int> WildIndex = Enumerable.Range(0, Kinds.Length).Where(i => Kinds[i].Row < 0).ToDictionary(i => Kinds[i].GameId);

        /// <summary>The theme each kind shows now, read from the settings every tick so drawing doesn't have to look them up.</summary>
        private static readonly int[] picks = new int[Kinds.Length];
        private static bool anyPick, moving;

        private static WorldLookModule instance = null!;

        public WorldLookModule()
        {
            instance = this;
        }

        private static string KeyOf(Kind kind) => "worldlook.tree." + kind.Key;

        private static int PickOf(Kind kind)
        {
            int v = Val(KeyOf(kind));
            return v > 0 && v < Themes.Length ? v : 0;
        }

        /************ hooks ************/

        public override void Patch(Harmony harmony)
        {
            this.TryPatch(TreePatch, () => PatchTrees(harmony));
            // without this the fruit just hangs at the game's own spots
            this.TryPatch(FruitPatch, () => harmony.Patch(AccessTools.Method(typeof(FruitTree), nameof(FruitTree.draw), new[] { typeof(SpriteBatch) }),
                transpiler: new HarmonyMethod(typeof(WorldLookModule), nameof(FruitDraw_Transpiler)), postfix: new HarmonyMethod(typeof(WorldLookModule), nameof(FruitDraw_Postfix))));
        }

        private static void PatchTrees(Harmony harmony)
        {
            var first = new HarmonyMethod(typeof(WorldLookModule), nameof(Tree_Prefix)) { priority = Priority.First };
            harmony.Patch(AccessTools.Method(typeof(Tree), nameof(Tree.draw), new[] { typeof(SpriteBatch) }), prefix: first, finalizer: new HarmonyMethod(typeof(WorldLookModule), nameof(Tree_Finalizer)));
            var fruit = new HarmonyMethod(typeof(WorldLookModule), nameof(FruitTree_Prefix)) { priority = Priority.First };
            harmony.Patch(AccessTools.Method(typeof(FruitTree), nameof(FruitTree.draw), new[] { typeof(SpriteBatch) }), prefix: fruit, finalizer: new HarmonyMethod(typeof(WorldLookModule), nameof(FruitTree_Finalizer)));
        }

        public override void Update(uint ticks) => Refresh();

        /// <summary>Take over the settings. Runs between frames, so pictures no longer needed can be let go here.</summary>
        internal static void Refresh()
        {
            bool changed = false;
            anyPick = false;
            for (int i = 0; i < Kinds.Length; i++)
            {
                int pick = PickOf(Kinds[i]);
                changed |= picks[i] != pick;
                picks[i] = pick;
                anyPick |= pick != 0;
            }
            moving = Moving;
            if (changed)
                TreeArt.Changed(picks);
        }

        /// <summary>Swap the picture for this one draw. The old one comes back in the finalizer, even when drawing fails.</summary>
        private static void Tree_Prefix(Tree __instance, out Lazy<Texture2D>? __state)
        {
            Lazy<Texture2D>? before = null;
            if (anyPick && WildIndex.TryGetValue(__instance.treeType.Value ?? "", out int i) && picks[i] != 0)
            {
                Guard(instance, TreePatch, () =>
                {
                    _ = __instance.texture.Value; // the game picks the season's sheet (and its name) on first use
                    bool grown = __instance.growthStage.Value >= Tree.treeStage && !__instance.stump.Value && !__instance.falling.Value;
                    int frame = !grown ? TreeArt.NotStanding : moving ? TreeArt.Frame(picks[i], i, __instance.Tile) : TreeArt.Still;
                    if (TreeArt.Wild(picks[i], __instance.TextureName, frame) is { } look)
                    {
                        before = __instance.texture;
                        __instance.texture = look;
                    }
                });
            }
            __state = before;
        }

        private static void Tree_Finalizer(Tree __instance, Lazy<Texture2D>? __state)
        {
            if (__state != null)
                __instance.texture = __state;
        }

        /// <summary>The kind of the fruit tree that is drawing itself with our picture right now, or -1.</summary>
        private static int dressed = -1;

        /// <summary>This fruit tree is being drawn with one of our looks, which hangs the fruit itself.</summary>
        internal static bool HangsFruit => dressed >= 0 && instance.IsPatched(FruitPatch);

        /// <summary>The game hangs fruit at spots made for its own trees. For ours it draws none, and the postfix does it.</summary>
        private static IEnumerable<CodeInstruction> FruitDraw_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var list = instructions.ToList();
            int done = 0;
            for (int i = 1; i < list.Count; i++)
            {
                if (list[i].operand is System.Reflection.MethodInfo { Name: "get_Count" } && list[i - 1].operand is System.Reflection.FieldInfo { Name: nameof(FruitTree.fruit) })
                {
                    list.Insert(i + 1, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(WorldLookModule), nameof(ShownFruit))));
                    done++;
                }
            }
            if (done == 0)
                throw new InvalidOperationException("fruit not found in FruitTree.draw");
            return list;
        }

        private static int ShownFruit(int count) => HangsFruit ? 0 : count;

        private static void FruitDraw_Postfix(FruitTree __instance, SpriteBatch spriteBatch, bool __runOriginal)
        {
            if (!__runOriginal || !HangsFruit || __instance.fruit.Count == 0 || __instance.growthStage.Value < FruitTree.treeStage || __instance.stump.Value || __instance.falling.Value)
                return;
            Guard(instance, FruitPatch, () =>
            {
                var tile = __instance.Tile;
                float depth = __instance.getBoundingBox().Bottom / 10000f + 0.002f - tile.X / 1000000f;
                var spots = TreeArt.FruitSpots(dressed, (int)__instance.GetCosmeticSeason());
                for (int i = 0; i < __instance.fruit.Count && i < spots.Length; i++)
                {
                    var data = ItemRegistry.GetDataOrErrorItem(__instance.struckByLightningCountdown.Value > 0 ? "(O)382" : __instance.fruit[i].QualifiedItemId);
                    int x = __instance.flipped.Value ? 32 - spots[i].X : spots[i].X;
                    var at = new Vector2(tile.X * 64f - 64f + x * 4, tile.Y * 64f - 256f + spots[i].Y * 4);
                    spriteBatch.Draw(data.GetTexture(), Game1.GlobalToLocal(Game1.viewport, at), data.GetSourceRect(), Color.White, 0f, Vector2.Zero, 4f, SpriteEffects.None, depth);
                }
            });
        }

        private static void FruitTree_Prefix(FruitTree __instance, out Texture2D? __state)
        {
            Texture2D? before = null;
            dressed = -1;
            if (anyPick && FruitIndex.TryGetValue(__instance.treeId.Value ?? "", out int i) && picks[i] != 0)
            {
                Guard(instance, TreePatch, () =>
                {
                    // a mod that gives this tree its own sheet lays it out its own way
                    if (__instance.texture == null || !TreeArt.SameName(__instance.textureName, FruitTree.DefaultTextureName) || __instance.GetSpriteRowNumber() != Kinds[i].Row)
                        return;
                    bool grown = __instance.growthStage.Value >= FruitTree.treeStage && !__instance.stump.Value && !__instance.falling.Value;
                    int frame = !grown ? TreeArt.NotStanding : moving ? TreeArt.Frame(picks[i], i, __instance.Tile) : TreeArt.Still;
                    if (TreeArt.Fruit(picks, frame) is { } look)
                    {
                        before = __instance.texture;
                        __instance.texture = look;
                        dressed = i;
                    }
                });
            }
            __state = before;
        }

        private static void FruitTree_Finalizer(FruitTree __instance, Texture2D? __state)
        {
            dressed = -1;
            if (__state != null)
                __instance.texture = __state;
        }

        /************ page ************/

        public override IPreviewPanel? CreatePreview() => new TreePreview();

        private bool Works() => this.IsPatched(TreePatch);

        /// <summary>The theme every tree shows, or the "Mixed" entry.</summary>
        private static int AllPick()
        {
            int first = PickOf(Kinds[0]);
            return Kinds.All(k => PickOf(k) == first) ? first : Themes.Length;
        }

        private static void SetAll(int theme)
        {
            for (int i = 0; i < Kinds.Length; i++)
                Set(KeyOf(Kinds[i]), theme < Themes.Length ? theme : 1 + (i * 5 + Game1.random.Next(Themes.Length - 1)) % (Themes.Length - 1));
        }

        public override IEnumerable<MenuOption> Build()
        {
            yield return new HeaderOption("Trees (experimental)");
            yield return new ChoiceOption(AllKey, "Every tree", AllChoices, AllPick, SetAll)
            {
                Description = "One look for every tree. Deepwood: old forest. Hollowmere: spooky. Honeywood: soft and warm. Lullaby: pastel dream. Otherworld Grove: magic. Windborne: windy green. Mixed: a surprise for each tree. Only you see it, and your trees, fruit and save stay the same.",
                Keywords = "world look trees theme skin horror spooky halloween magic pastel retexture sprite style appearance",
                Icon = "lookall",
                Available = this.Works,
            };
            yield return new ToggleOption("worldlook.move", "Moving trees", () => Moving, v => Set(StillKey, !v))
            {
                Description = "Trees with a new look sway and glow. Switch it off for still trees, or on a slow PC.",
                Keywords = "animated animation sway wind trees still performance",
                Icon = "lookmove",
                Available = this.Works,
            };
            yield return new HeaderOption("Fruit trees");
            foreach (var kind in Kinds.Where(k => k.Row >= 0))
                yield return this.KindRow(kind);
            yield return new HeaderOption("Wild trees");
            foreach (var kind in Kinds.Where(k => k.Row < 0))
                yield return this.KindRow(kind);
            yield return new NoteOption("worldlook.note", "World Look is experimental, so things may change. Palm trees, mushroom trees, green rain trees and trees from other mods keep their own look.");
        }

        private ChoiceOption KindRow(Kind kind) => new(KeyOf(kind), kind.Label, Themes, () => PickOf(kind), v => Set(KeyOf(kind), v))
        {
            Description = "How this kind of tree looks everywhere. You can also click the tree in the picture.",
            Keywords = "world look tree theme skin sprite horror spooky magic " + kind.Key,
            Icon = kind.Icon,
            Available = this.Works,
        };
    }
}
