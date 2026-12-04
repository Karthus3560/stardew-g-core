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

        private void DrawBundleHint(SpriteBatch b)
        {
            var menu = Game1.activeClickableMenu;
            if (menu == null || Game1.eventUp)
                return;
            Item? item = menu switch
            {
                GameMenu game => (game.GetCurrentPage() as InventoryPage)?.hoveredItem,
                MenuWithInventory inv => inv.hoveredItem,
                _ => null,
            };
            if (item == null)
                return;

            if (!ReferenceEquals(menu, this.bundleCacheMenu))
                this.ReadBundleNeeds(menu);
            if (this.bundleNeeds.Count == 0)
                return;

            string key = item.QualifiedItemId + "#" + item.Quality;
            if (!this.bundleNotes.TryGetValue(key, out var note))
                this.bundleNotes[key] = note = this.NoteFor(item);
            if (note.Length == 0)
                return;

            // small box just above the cursor, so it never covers the game's own tooltip (which opens below-right)
            var font = Game1.smallFont;
            Vector2 size = font.MeasureString(note);
            int width = (int)size.X + 32;
            int height = (int)size.Y + 24;
            int mx = Game1.getMouseX(), my = Game1.getMouseY();
            int x = Math.Clamp(mx + 32, 0, Math.Max(0, Game1.uiViewport.Width - width));
            int y = Math.Max(0, my - height - 8);
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60), x, y, width, height, Color.White, 1f, drawShadow: true);
            Utility.drawTextWithShadow(b, note, font, new Vector2(x + 16, y + 14), Game1.textColor);
            menu.drawMouse(b);
        }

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
                return "Needed for: " + string.Join(", ", bundles.Take(3)) + (bundles.Count > 3 ? $" +{bundles.Count - 3}" : "");
            return lowQuality ? "Needed for a bundle (higher quality)" : "";
        }
    }
}
