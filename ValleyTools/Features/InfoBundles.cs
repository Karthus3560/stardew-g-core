using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Info page: "Needed for: bundle" note when hovering an item in the inventory or a chest.</summary>
    internal sealed partial class InfoModule
    {
        /// <summary>One still-missing bundle slot.</summary>
        private sealed record BundleNeed(string Bundle, string? QualifiedId, int Category, int Quality);

        /// <summary>Missing slots of unfinished bundles, read once per opened menu (and each new day).</summary>
        private List<BundleNeed> bundleNeeds = new();
        private IClickableMenu? bundleCacheMenu;
        /// <summary>Note text per item (qualified id + quality), cached for the open menu.</summary>
        private readonly Dictionary<string, string> bundleNotes = new();

        private void ReadBundleNeeds(IClickableMenu menu)
        {
            this.bundleCacheMenu = menu;
            this.bundleNotes.Clear();
            this.bundleNeeds = new List<BundleNeed>();
            // nothing to hint once the Community Center is done or the player sided with Joja
            if (Game1.MasterPlayer.mailReceived.Contains("ccIsComplete") || Game1.MasterPlayer.mailReceived.Contains("JojaMember"))
                return;
            foreach (var bundle in BundleInfo.ReadAll())
            {
                if (bundle.Complete)
                    continue;
                foreach (var slot in bundle.Ingredients)
                {
                    if (slot.Done)
                        continue;
                    if (int.TryParse(slot.Id, out int n) && n < 0)
                    {
                        if (n != -1) // -1 is gold, not an item
                            this.bundleNeeds.Add(new BundleNeed(bundle.Name, null, n, slot.Quality));
                        continue;
                    }
                    this.bundleNeeds.Add(new BundleNeed(bundle.Name, ItemRegistry.QualifyItemId(slot.Id) ?? slot.Id, 0, slot.Quality));
                }
            }
        }

        private string NoteFor(Item item)
        {
            var bundles = new List<string>();
            bool lowQuality = false;
            foreach (var need in this.bundleNeeds)
            {
                bool match = need.QualifiedId != null ? need.QualifiedId == item.QualifiedItemId : item.Category == need.Category;
                if (!match || bundles.Contains(need.Bundle))
                    continue;
                if (item.Quality < need.Quality)
                {
                    lowQuality = true;
                    continue;
                }
                bundles.Add(need.Bundle);
            }
            if (bundles.Count > 0)
                return Tr.T("Needed for: ") + string.Join(", ", bundles.Take(3)) + (bundles.Count > 3 ? $" +{bundles.Count - 3}" : "");
            return lowQuality ? "Needed for a bundle (higher quality)" : "";
        }
    }
}
