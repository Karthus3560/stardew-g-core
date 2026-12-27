using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Crafting Menu page: its rows, next to the preview.</summary>
    internal sealed partial class CraftMenuModule
    {
        private static bool showCooking, showEvery;

        /// <summary>The recipe picked in the preview (its key), for the rows that move, pin or hide it.</summary>
        private static string? picked;

        private static string previewTab = AllTab;

        /// <summary>Goes up with every change the preview has to show.</summary>
        private static int changes;

        private static string RecipeName(string key)
        {
            try
            {
                return new CraftingRecipe(key[2..], key.StartsWith("c:", StringComparison.Ordinal)).DisplayName;
            }
            catch
            {
                return key[2..];
            }
        }

        /// <summary>The recipes the page is about: the ones you know, or every one in the game.</summary>
        private static List<string> NamesNow(bool cooking)
            => AllNames(cooking).Where(n => showEvery || (cooking ? Game1.player.cookingRecipes : Game1.player.craftingRecipes).ContainsKey(n)).ToList();

        private static void Changed(bool rebuild = false)
        {
            changes++;
            if (rebuild)
                Mod.RebuildMenu();
        }

        private static bool AnyOn() => On(KeyCraft) || On(KeyCook);
        private static bool HasPick() => picked != null;

        private static ChoiceOption Choice(string key, string label, string[] choices, int fallback, string description, string keywords, string icon)
            => new(key, label, choices, () => Math.Clamp(Val(key, fallback), 0, choices.Length - 1), v => Set(key, v))
            {
                Description = description,
                Keywords = keywords,
                Icon = icon,
                ParentOn = AnyOn,
            };

        public override IEnumerable<MenuOption> Build()
        {
            bool Works() => this.IsPatched(LayoutPatch);

            yield return new HeaderOption("Tidy menu");
            foreach (var row in BetterCraftingNote.Rows("craftmenu", "Better Crafting is in charge of this menu."))
                yield return row;
            yield return Toggle(KeyCraft, "Craft menu", "Sorts the game's crafting menu into groups with tabs, labels and a search. Recipes from other mods are always shown, at worst under Other. Off: the game's own menu.", "organise sort crafting menu groups categories tidy better crafting", icon: "craftmenu", available: Works);
            yield return Toggle(KeyCook, "Cook menu", "The same for the kitchen and Cook anywhere. Dishes are grouped by what they do for you, and the ones you haven't learned come last.", "organise sort cooking kitchen dishes buffs", icon: "cookpot", available: Works);
            yield return new ChoiceOption("craftmenu.show", "Preview", MenuNames, () => showCooking ? 1 : 0, v =>
            {
                showCooking = v == 1;
                previewTab = AllTab;
                picked = null;
                Changed(true);
            })
            {
                Description = "Which menu the preview and the group rows below show.",
                Icon = "eye",
                NoStar = true,
            };
            yield return new ChoiceOption("craftmenu.every", "Recipes in the preview", PreviewModes, () => showEvery ? 1 : 0, v =>
            {
                showEvery = v == 1;
                Changed(true);
            })
            {
                Description = "Preview only the recipes you know, or every recipe in the game, so you can sort the ones you'll learn later too. This doesn't change the menu in the game.",
                Icon = "recipebook",
                NoStar = true,
            };

            yield return new ActionsOption("craftmenu.edit", "Arrange", ActionsOption.Do("Full size", CraftMenuEditor.Open, "bigSelect"))
            {
                Description = "Opens the preview as big as the real menu, to drag recipes and tabs around, pin and hide. Closing it brings you back here.",
                Keywords = "edit drag move preview big",
                Icon = "craftorder",
                Available = () => Context.IsWorldReady,
            };

            yield return new HeaderOption("Look");
            yield return Choice(KeyTabs, "Group tabs", TabModes, TabsBeside, "One tab for each group. Beside the menu: down the left edge of the window. If the screen has no room there, they go in the menu's top row.", "categories tabs side", "crafttabs");
            yield return new ChoiceOption(KeySet, "Tab set", SetModes, () => TabSet, v =>
            {
                UseSet(v);
                previewTab = AllTab;
                Changed(true);
            })
            {
                Description = "How many tabs the crafting menu has. Recipes sort themselves into the tabs you keep: with 7 tabs, chests go under Machines, food under Combat & Rings, lights under Decor & Signs and totems under Other. 5 tabs also puts fishing under Farming and fences and paths under Decor & Signs. My own lets you choose below. Cooking has 5 tabs in every set except My own.",
                Keywords = "preset fewer less tabs categories custom choose filter",
                Icon = "crafttabs",
                ParentOn = AnyOn,
            };
            yield return Choice(KeyLabels, "Group labels", LabelModes, LabelsNewRow, "Show each group's icon in front of its recipes when you look at all recipes. \"Icon, new row\" also starts every group on its own row: tidier, with a few more pages.", "categories headers icons", "craftlabels");
            yield return Choice(KeyCells, "Cell style", CellModes, CellsColours, "What's behind each recipe: nothing (like the game), an inventory slot, or the group's colour.", "background colour slots", "craftcells");
            yield return new ToggleOption(KeySearch, "Search", () => Val(KeySearch, 1) != 0, v => Set(KeySearch, v))
            {
                Description = "A button in the crafting menu that searches all your recipes by name.",
                Keywords = "find filter",
                Icon = "search",
                ParentOn = AnyOn,
            };
            yield return Choice(KeyOpen, "Opens on", OpenModes, 0, "The tab you see when you open the menu: all recipes, or the one you used last.", "remember tab", "cg_all");

            bool cooking = showCooking;
            if (TabSet == OwnSet)
            {
                yield return new HeaderOption("My own tabs");
                foreach (var group in OrderedGroups(cooking).Where(g => g.Id != UnknownGroup && g.Id != LastGroup(cooking)))
                {
                    string id = group.Id;
                    yield return new ToggleOption("craftmenu.owntab." + id, group.Name, () => HasTab(id), on =>
                    {
                        Layout.OwnTabs = true;
                        Layout.NoTab.Remove(id);
                        if (!on)
                            Layout.NoTab.Add(id);
                        previewTab = AllTab;
                        Changed(true);
                    })
                    {
                        Description = HasTab(id) ? "This group has its own tab. Turn it off and its recipes move under the nearest group that has one." : $"{Tr.T("No tab of its own. Its recipes are now under:")} {Tr.T(FindGroup(TabOf(id, cooking), cooking).Name)}",
                        Keywords = "tab group category",
                        Icon = group.Icon,
                        NoStar = true,
                        ParentOn = AnyOn,
                    };
                }
            }

            foreach (var row in this.ExtraRows())
                yield return row;

            yield return new HeaderOption("Order");
            yield return Choice(KeySort, "Recipe order", SortModes, 0, "The order inside each group. My order is yours: drag recipes in the preview, or use the Its place buttons below.", "sort small big name most used custom", "craftorder");
            yield return Choice(KeyReady, "Ready to craft", ReadyModes, 0, "Recipes you have the materials for can come first in their group, or be the only ones shown. Sorted again each time you open the menu or switch tabs.", "can craft now available materials", "craftready");

            if (!Context.IsWorldReady)
            {
                yield return new NoteOption("craftmenu.noworld", "Load a save to see the preview and arrange your recipes.");
                yield break;
            }

            var entries = Entries(NamesNow(cooking), cooking);
            var groups = OrderedGroups(cooking).Where(g => g.Id != UnknownGroup && HasTab(g.Id)).ToList();

            foreach (var row in this.PickedRows(entries, groups, cooking))
                yield return row;

            yield return new HeaderOption("Group order");
            foreach (var group in groups)
            {
                string id = group.Id;
                int count = entries.Count(e => e.Group == id);
                yield return new ActionsOption("craftmenu.group." + id, group.Name,
                    ActionsOption.Do("Up", () => ShiftGroup(id, -1, cooking)),
                    ActionsOption.Do("Down", () => ShiftGroup(id, 1, cooking)),
                    ActionsOption.Do("Show", () => ShowTab(id)))
                {
                    DynamicLabel = () => $"{Tr.T(group.Name)} ({count})",
                    Description = "Move this group up or down, or show it in the preview. You can drag the tabs in the preview too.",
                    Keywords = "category order",
                    Icon = group.Icon,
                    NoStar = true,
                };
            }

            yield return new HeaderOption("Hidden recipes");
            var hidden = Layout.Hidden.Where(k => k.StartsWith(cooking ? "c:" : "r:", StringComparison.Ordinal) && AllNames(cooking).Contains(k[2..])).ToList();
            if (hidden.Count == 0)
                yield return new NoteOption("craftmenu.nohidden", "Nothing is hidden.");
            else
            {
                yield return new ActionsOption("craftmenu.unhideall", "All hidden recipes", ActionsOption.Do("Show again", () =>
                {
                    Layout.Hidden.RemoveAll(hidden.Contains);
                    Changed(true);
                }))
                {
                    Description = "Puts every hidden recipe back in the menu.",
                    Icon = "cg_hidden",
                    NoStar = true,
                };
                foreach (string key in hidden)
                {
                    yield return new ActionsOption("craftmenu.hidden." + key, RecipeName(key), ActionsOption.Do("Show again", () =>
                    {
                        SetHidden(key, false);
                        Changed(true);
                    }))
                    {
                        Description = "Puts this recipe back in the menu.",
                        Icon = "item:" + new CraftingRecipe(key[2..], cooking).GetItemData(useFirst: true).QualifiedItemId,
                        NoStar = true,
                    };
                }
            }

            yield return new HeaderOption("Start over");
            yield return new ActionsOption("craftmenu.reset", "My layout", ActionsOption.Do("Reset", ResetLayout, "trashcan"))
            {
                Description = "Forgets your own tabs, group order, moved recipes and My order, for crafting and cooking. Pinned and hidden recipes stay.",
                Keywords = "default reset clear",
                Icon = "craftorder",
                NoStar = true,
            };
        }

        /// <summary>The rows that change one recipe, so nothing needs dragging (controllers).</summary>
        private IEnumerable<MenuOption> PickedRows(List<Entry> entries, List<Group> groups, bool cooking)
        {
            var keys = groups.SelectMany(g => Sorted(entries.Where(e => e.Group == g.Id), Val(KeySort), false)).Select(e => e.Key).ToArray();
            string pickFirst = Tr.T("pick a recipe first");

            yield return new HeaderOption("Picked recipe");
            yield return new ActionsOption("craftmenu.pick", "None picked",
                ActionsOption.Do("Previous", () => Pick(keys, -1)),
                ActionsOption.Do("Next", () => Pick(keys, 1)))
            {
                DynamicLabel = () => picked != null ? RecipeName(picked) : "None picked",
                Description = "Click a recipe in the preview to pick it, or step through them with these buttons. The rows below change the picked recipe.",
                Keywords = "recipe select",
                Icon = "hammer",
                NoStar = true,
            };
            yield return new ChoiceOption("craftmenu.pickgroup", "Its group", groups.Select(g => g.Name).ToArray(),
                () => picked == null ? -1 : groups.FindIndex(g => g.Id == GroupOf(new CraftingRecipe(picked[2..], cooking), cooking)),
                v =>
                {
                    MoveToGroup(picked!, groups[v].Id, cooking);
                    CraftMenuPreview.Reveal = true;
                    Changed(true);
                })
            {
                Description = "Move the picked recipe to another group. In the preview you can also drop it on a group's tab.",
                Keywords = "move category",
                Icon = "crafttabs",
                NoStar = true,
                ParentOn = HasPick,
                ParentOffReason = pickFirst,
            };
            yield return new ActionsOption("craftmenu.pickplace", "Its place",
                ActionsOption.Do("Earlier", () => Nudge(-1, cooking)),
                ActionsOption.Do("Later", () => Nudge(1, cooking)))
            {
                Description = "Move the picked recipe one place in its group. This switches Recipe order to My order.",
                Keywords = "move order sort",
                Icon = "craftorder",
                NoStar = true,
                ParentOn = HasPick,
                ParentOffReason = pickFirst,
            };
            yield return new ActionsOption("craftmenu.pickpin", "Pin or hide",
                new ActionsOption.Act(() => picked != null && Layout.Pinned.Contains(picked) ? "Unpin" : "Pin", () =>
                {
                    TogglePin(picked!);
                    Changed();
                }),
                new ActionsOption.Act(() => picked != null && Layout.Hidden.Contains(picked) ? "Show again" : "Hide", () =>
                {
                    SetHidden(picked!, !Layout.Hidden.Contains(picked!));
                    Changed(true);
                }))
            {
                Description = "Pinned recipes come first and get their own tab. You can also pin in the crafting menu: point at a recipe and press P. Hidden recipes are left out until you bring them back below. You don't forget them.",
                Keywords = "favourite pin hide remove",
                Icon = "cg_pinned",
                NoStar = true,
                ParentOn = HasPick,
                ParentOffReason = pickFirst,
            };
        }

        private static void ShowTab(string id)
        {
            previewTab = id;
            Changed();
        }

        private static void Pick(string[] keys, int step)
        {
            if (keys.Length == 0)
                return;
            int at = picked == null ? -1 : Array.IndexOf(keys, picked);
            picked = keys[at < 0 ? (step > 0 ? 0 : keys.Length - 1) : (at + step + keys.Length) % keys.Length];
            CraftMenuPreview.Reveal = true;
            Changed();
        }

        private static void Nudge(int step, bool cooking)
        {
            if (picked == null)
                return;
            var entries = Entries(NamesNow(cooking), cooking);
            string? group = entries.FirstOrDefault(e => e.Key == picked)?.Group;
            if (group == null)
                return;
            var list = Sorted(entries.Where(e => e.Group == group && !e.Hidden), Val(KeySort), false).Select(e => e.Key).ToList();
            int at = list.IndexOf(picked), to = at + step;
            if (at < 0 || to < 0 || to >= list.Count)
                return;
            MoveNextTo(picked, list[to], group, after: step > 0, cooking);
            CraftMenuPreview.Reveal = true;
            Changed();
        }

        private static void ShiftGroup(string id, int step, bool cooking)
        {
            var ids = OrderedGroups(cooking).Where(g => g.Id != UnknownGroup && HasTab(g.Id)).Select(g => g.Id).ToList();
            int to = ids.IndexOf(id) + step;
            if (to < 0 || to >= ids.Count)
                return;
            MoveGroup(id, ids[to], cooking);
            Changed(true);
        }

        private static void ResetLayout()
        {
            Layout.Groups.Clear();
            Layout.Order.Clear();
            Layout.Moved.Clear();
            Layout.NoTab.Clear();
            Layout.OwnTabs = false;
            if (TabSet == OwnSet)
                Set(KeySet, 0);
            if (Val(KeySort) == MyOrder)
                Set(KeySort, 0);
            Changed(true);
        }
    }
}
