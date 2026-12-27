using System.Collections.Generic;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Better Crafting (Nexus 11115) opens its own crafting and cooking menus in place of the game's,
    /// so G-Core's Crafting Menu page and Craft from farm chests don't reach them. G-Core never changes its settings;
    /// these rows only say who is in charge.</summary>
    internal static class BetterCraftingNote
    {
        internal const string Id = "leclair.bettercrafting";

        internal static bool Installed => ModEntry.Instance.Helper.ModRegistry.IsLoaded(Id);

        internal static IEnumerable<MenuOption> Rows(string id, string what)
        {
            if (!Installed)
                yield break;
            yield return new NoteOption(id + ".bc1", what);
            yield return new NoteOption(id + ".bc2", "Remove it or turn off its menu to get ours back.");
        }
    }
}
