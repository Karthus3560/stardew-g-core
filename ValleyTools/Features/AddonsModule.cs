using System;
using System.Collections.Generic;
using System.Linq;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>The F7 tab where add-on mods put their in-game rows. Hidden when no add-on has any.</summary>
    internal sealed class AddonsModule : FeatureModule
    {
        public override string Id => "addons";
        public override string Name => "Add-ons";
        public override string Icon => "toolbox";
        public override bool TopTab => true;

        public override IEnumerable<MenuOption> Build()
        {
            foreach (var addon in Addons.List.Where(a => a.GameRows.Count > 0 && a.PageName == null))
            {
                yield return new HeaderOption(addon.Name);
                foreach (var option in Rows(addon))
                    yield return option;
            }
        }

        /// <summary>The F7 menu rows of one add-on (its section here, or its own tab).</summary>
        public static IEnumerable<MenuOption> Rows(Addon addon)
        {
            {
                int i = 0;
                foreach (var row in addon.GameRows)
                {
                    int index = i++;
                    string id = $"addons.{addon.Mod.UniqueID}.{index}";
                    var a = addon;
                    switch (row.Kind)
                    {
                        case AddonRowKind.Section:
                            yield return new HeaderOption(row.Label);
                            break;
                        case AddonRowKind.Text:
                            yield return new NoteOption(id, "") { DynamicLabel = () => SafeText(a, row) };
                            break;
                        case AddonRowKind.Toggle:
                            yield return new ToggleOption(id, row.Label,
                                () => SafeBool(a, row),
                                v => Addons.SafeRun(a, () => row.SetBool!(v)))
                            {
                                Description = row.Hint,
                                Icon = Addons.IconKey(a, row.Icon, index),
                            };
                            break;
                        case AddonRowKind.Custom:
                            if (row.Draw != null)
                                yield return new CustomOption(id, row.Height, row.Draw, row.ClickAt, row.HoverAt);
                            break;
                        case AddonRowKind.CustomList:
                            if (row.DrawItem != null)
                            {
                                int count = 0;
                                try
                                {
                                    count = Math.Clamp(row.Count?.Invoke() ?? 0, 0, 2000);
                                }
                                catch (Exception ex)
                                {
                                    ModEntry.Instance.LogOnce("count-" + id, $"{a.Name}: couldn't count its list: {ex.Message}");
                                }
                                for (int n = 0; n < count; n++)
                                {
                                    int item = n;
                                    yield return new CustomOption($"{id}.{item}", row.Height,
                                        (b, area, mouse) => row.DrawItem(item, b, area, mouse),
                                        row.ClickItem == null ? null : (x, y) => row.ClickItem(item, x, y),
                                        row.HoverItem == null ? null : (x, y) => row.HoverItem(item, x, y));
                                }
                            }
                            break;
                        case AddonRowKind.Buttons:
                            yield return new ActionsOption(id, row.Label,
                                row.Choices.Select((text, n) => ActionsOption.Do(text, () => Addons.SafeRun(a, () => row.SetInt!(n)))).ToArray())
                            {
                                Description = row.Hint,
                                Icon = Addons.IconKey(a, row.Icon, index),
                            };
                            break;
                    }
                }
            }
        }

        private static string SafeText(Addon addon, AddonRow row)
        {
            try
            {
                return row.Text?.Invoke() ?? "";
            }
            catch
            {
                return "";
            }
        }

        private static bool SafeBool(Addon addon, AddonRow row)
        {
            try
            {
                return row.GetBool?.Invoke() ?? false;
            }
            catch
            {
                return false;
            }
        }
    }
}
