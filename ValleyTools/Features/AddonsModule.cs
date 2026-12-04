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
            foreach (var addon in Addons.List.Where(a => a.GameRows.Count > 0))
            {
                yield return new HeaderOption(addon.Name);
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
