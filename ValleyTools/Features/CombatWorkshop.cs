using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;
using StardewValley.Enchantments;
using StardewValley.Objects;
using StardewValley.Tools;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools.Features
{
    /// <summary>Combat page "workshop": edit the held weapon's enchantments and forges, and join two rings.</summary>
    internal static class CombatWorkshop
    {
        private const string KeyStack = "combat.enchstack";

        private static readonly string[] AddModes = { "Replace", "Stack" };

        /// <summary>Gem forges in the order the forge menu lists them, with the gem that makes each.</summary>
        private static readonly (string Gem, Func<BaseEnchantment> Make, Type Type)[] Forges =
        {
            ("(O)64", () => new RubyEnchantment(), typeof(RubyEnchantment)),
            ("(O)62", () => new AquamarineEnchantment(), typeof(AquamarineEnchantment)),
            ("(O)70", () => new JadeEnchantment(), typeof(JadeEnchantment)),
            ("(O)66", () => new AmethystEnchantment(), typeof(AmethystEnchantment)),
            ("(O)68", () => new TopazEnchantment(), typeof(TopazEnchantment)),
            ("(O)60", () => new EmeraldEnchantment(), typeof(EmeraldEnchantment)),
        };

        private static CheatSettings S => ModEntry.Instance.Config.Cheats;

        // picker state (only lives while the game runs)
        private static int enchantPick;
        private static int ringA;
        private static int ringB = 1;

        public static IEnumerable<MenuOption> Build()
        {
            var player = Game1.player;
            if (player == null)
                yield break;

            yield return new HeaderOption("Weapon workshop");
            if (player.CurrentTool is not Tool tool)
            {
                yield return new NoteOption("combat.ws.none", "Hold a weapon (or tool) and reopen this page to edit it.");
            }
            else
            {
                foreach (var row in BuildEnchantments(player, tool))
                    yield return row;
                if (tool is MeleeWeapon weapon && !weapon.isScythe())
                {
                    foreach (var row in BuildForges(player, weapon))
                        yield return row;
                }
            }

            foreach (var row in BuildRings(player))
                yield return row;
        }

        /************ enchantments ************/

        private static bool IsMain(BaseEnchantment e) => !e.IsForge() && !e.IsSecondaryEnchantment();

        private static IEnumerable<MenuOption> BuildEnchantments(Farmer player, Tool tool)
        {
            yield return new NoteOption("combat.ws.tool", Tr.F($"Editing: {tool.DisplayName} (the item in your hand)"));

            var current = tool.enchantments.Where(IsMain).ToList();
            for (int i = 0; i < current.Count; i++)
            {
                var ench = current[i];
                yield return new ActionsOption($"combat.ws.has{i}", ench.GetDisplayName(), Do("Remove", () =>
                {
                    if (!tool.enchantments.Contains(ench))
                        return;
                    if (player.CurrentTool == tool)
                        ench.OnUnequip(player);
                    tool.RemoveEnchantment(ench);
                    Done(player, Tr.F($"Removed {ench.GetDisplayName()}."));
                }, "trashcan"))
                {
                    Description = "An enchantment on this item. Remove takes it off.",
                    Keywords = "enchant remove",
                    Icon = "item:(O)74",
                    IconSize = 40,
                };
            }

            // every enchantment the game knows for this item, including ones mods register
            var options = BaseEnchantment.GetAvailableEnchantments().Where(e => e != null && IsMain(e) && e.CanApplyTo(tool)).ToList();
            if (options.Count == 0)
            {
                yield return new NoteOption("combat.ws.noench", "No enchantments fit this item.");
                yield break;
            }

            string[] names = options.Select(e => e.GetDisplayName()).ToArray();
            yield return new ChoiceOption("combat.ws.pick", "Enchantment", names, () => Math.Clamp(enchantPick, 0, names.Length - 1), v => enchantPick = v)
            {
                Description = "The enchantment to put on the item in your hand. The list covers every enchantment that fits it.",
                Keywords = "enchant prismatic shard",
                Icon = "item:(O)74",
            };
            yield return new ChoiceOption(KeyStack, "When adding", AddModes, () => Math.Clamp(S.Get(KeyStack), 0, 1), v => S.Set(KeyStack, v))
            {
                Description = "Replace swaps out the current enchantment, like the forge does. Stack keeps it, so the item can hold several.",
                Keywords = "multiple enchantments",
                Icon = "swordplus",
            };
            yield return new ActionsOption("combat.ws.add", "Add enchantment", new Act(() => "Add", () =>
            {
                var proto = options[Math.Clamp(enchantPick, 0, options.Count - 1)];
                if (tool.enchantments.Any(e => e.GetType() == proto.GetType()))
                {
                    Game1.showRedMessage(Tr.T("It already has that enchantment."));
                    return;
                }
                var ench = proto.GetOne();
                if (S.Get(KeyStack) == 1)
                {
                    tool.enchantments.Add(ench);
                    ench.ApplyTo(tool, player);
                }
                else
                {
                    if (player.CurrentTool == tool)
                    {
                        foreach (var old in tool.enchantments.Where(IsMain).ToList())
                            old.OnUnequip(player);
                    }
                    tool.AddEnchantment(ench);
                }
                Done(player, Tr.F($"Added {ench.GetDisplayName()}."));
            }, null, "discoverMineral"))
            {
                Description = "Puts the chosen enchantment on the item in your hand.",
                Keywords = "enchant add",
                Icon = "star",
            };
        }

        /************ forges ************/

        private static IEnumerable<MenuOption> BuildForges(Farmer player, MeleeWeapon weapon)
        {
            yield return new NoteOption("combat.ws.forgenote", Tr.F($"Forges: up to {weapon.GetMaxForges()} gem levels in total, as at the forge."));
            foreach (var (gem, make, type) in Forges)
            {
                string name = ItemRegistry.GetData(gem)?.DisplayName ?? gem;
                yield return new StepperOption($"combat.ws.forge.{type.Name}", Tr.F($"{name} forge"), () => Level(weapon, type).ToString(), dir =>
                {
                    if (dir > 0)
                    {
                        if (weapon.GetTotalForgeLevels() >= weapon.GetMaxForges())
                        {
                            Game1.showRedMessage(Tr.T("No forge slots left on this weapon."));
                            return;
                        }
                        weapon.AddEnchantment(make());
                    }
                    else
                        Lower(player, weapon, type);
                })
                {
                    Description = "Gem forge levels on the held weapon. Each level adds that gem's bonus.",
                    Keywords = "forge gem ruby aquamarine jade amethyst topaz emerald",
                    Icon = "item:" + gem,
                };
            }

            if (weapon.isGalaxyWeapon())
            {
                yield return new StepperOption("combat.ws.galaxysoul", "Galaxy Soul forges", () => $"{Level(weapon, typeof(GalaxySoulEnchantment))} / 3", dir =>
                {
                    if (dir > 0)
                    {
                        string before = weapon.QualifiedItemId;
                        weapon.Forge(ItemRegistry.Create("(O)896"));
                        if (weapon.QualifiedItemId != before)
                            Done(player, Tr.F($"It became the {weapon.DisplayName}!"));
                    }
                    else
                        Lower(player, weapon, typeof(GalaxySoulEnchantment));
                })
                {
                    Description = "Galaxy Soul forges on a galaxy weapon. The third one turns it into its Infinity weapon (you can't undo that here).",
                    Keywords = "galaxy soul infinity blade gavel dagger forge",
                    Icon = "item:(O)896",
                };
            }
        }

        private static int Level(Tool tool, Type type) => tool.enchantments.Where(e => e.GetType() == type).Sum(e => e.GetLevel());

        private static void Lower(Farmer player, Tool tool, Type type)
        {
            var ench = tool.enchantments.FirstOrDefault(e => e.GetType() == type);
            if (ench == null)
                return;
            if (ench.GetLevel() > 1)
                ench.SetLevel(tool, ench.GetLevel() - 1);
            else
            {
                if (player.CurrentTool == tool)
                    ench.OnUnequip(player);
                tool.RemoveEnchantment(ench);
            }
        }

        /************ rings ************/

        private static IEnumerable<MenuOption> BuildRings(Farmer player)
        {
            yield return new HeaderOption("Ring fusion");
            var rings = player.Items.OfType<Ring>().Where(r => r is not CombinedRing).ToList();
            if (rings.Count < 2)
            {
                yield return new NoteOption("combat.ws.norings", "Carry two different rings in your bag to fuse them.");
                yield break;
            }

            string[] names = rings.Select((r, i) => Tr.F($"{r.DisplayName} (slot {player.Items.IndexOf(r) + 1})")).ToArray();
            yield return new ChoiceOption("combat.ws.ringa", "First ring", names, () => Math.Clamp(ringA, 0, names.Length - 1), v => ringA = v)
            {
                Description = "One of the two rings to fuse (from your bag).",
                Keywords = "ring combine fuse",
                Icon = "item:(O)880",
            };
            yield return new ChoiceOption("combat.ws.ringb", "Second ring", names, () => Math.Clamp(ringB, 0, names.Length - 1), v => ringB = v)
            {
                Description = "The other ring to fuse.",
                Keywords = "ring combine fuse",
                Icon = "item:(O)880",
            };
            yield return new ActionsOption("combat.ws.fuse", "Fuse rings", Do("Fuse", () =>
            {
                var a = rings[Math.Clamp(ringA, 0, rings.Count - 1)];
                var b = rings[Math.Clamp(ringB, 0, rings.Count - 1)];
                if (ReferenceEquals(a, b) || !a.CanCombine(b))
                {
                    Game1.showRedMessage(Tr.T("Pick two different rings."));
                    return;
                }
                if (!player.Items.Contains(a) || !player.Items.Contains(b))
                    return;

                var fused = a.Combine(b);
                RemoveOne(player, a);
                RemoveOne(player, b);
                player.addItemToInventoryBool(fused);
                Done(player, Tr.F($"Fused into {fused.DisplayName}."));
            }, "discoverMineral"))
            {
                Description = "Joins the two rings into one, like the forge does but free. The forge can split them again.",
                Keywords = "ring combine fuse forge",
                Icon = "item:(O)880",
            };
        }

        private static void RemoveOne(Farmer player, Item item)
        {
            if (item.Stack > 1)
                item.Stack--;
            else
                player.removeItemFromInventory(item);
        }

        /************ helpers ************/

        private static void Done(Farmer player, string message)
        {
            player.ReequipEnchantments();
            Game1.addHUDMessage(new HUDMessage(message, HUDMessage.newQuest_type) { timeLeft = 1800 });
            ModEntry.Instance.RebuildMenu();
        }
    }
}
