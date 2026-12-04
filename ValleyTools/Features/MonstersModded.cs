using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Monsters;

namespace ValleyTools.Features
{
    /// <summary>
    /// Monsters added to Data/Monsters by other mods. Content packs usually add a data entry plus a texture at
    /// Characters/Monsters/&lt;key&gt;, which the base <see cref="Monster"/> constructor loads by name. Each entry is
    /// built with a vanilla class whose name-based constructor fits (ghost, crab, serpent, sniper), otherwise the
    /// plain monster (or a ghost for flying entries, since the plain class doesn't draw gliders).
    /// The list is built once and rebuilt only after Data/Monsters or a monster texture is invalidated.
    /// </summary>
    internal static class MonstersModded
    {
        public const string Group = "From other mods";

        /// <summary>Every key in the vanilla Data/Monsters (1.6.15), so edits to vanilla entries don't show up here.</summary>
        private static readonly HashSet<string> VanillaKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            "Green Slime", "Dust Spirit", "Bat", "Frost Bat", "Lava Bat", "Iridium Bat", "Stone Golem", "Wilderness Golem",
            "Iridium Golem", "Grub", "Fly", "Frost Jelly", "Sludge", "Shadow Guy", "Ghost", "Carbon Ghost", "Duggy",
            "Rock Crab", "Truffle Crab", "Lava Crab", "Iridium Crab", "Fireball", "Squid Kid", "Skeleton Warrior", "Crow",
            "Frog", "Cat", "Shadow Brute", "Shadow Shaman", "Skeleton", "Skeleton Mage", "Metal Head", "Spiker", "Bug",
            "Mummy", "Big Slime", "Serpent", "Pepper Rex", "Tiger Slime", "Lava Lurk", "Hot Head", "Magma Sprite",
            "Magma Duggy", "Magma Sparker", "False Magma Cap", "Dwarvish Sentry", "Putrid Ghost", "Shadow Sniper",
            "Spider", "Royal Serpent", "Blue Squid",
        };

        private static IReadOnlyList<MonsterKind>? cache;
        private static bool hooked;

        /// <summary>Drop the cached list when monster data or textures change.</summary>
        public static void Hook(IModHelper helper)
        {
            if (hooked)
                return;
            hooked = true;
            helper.Events.Content.AssetsInvalidated += OnAssetsInvalidated;
        }

        private static void OnAssetsInvalidated(object? sender, AssetsInvalidatedEventArgs e)
        {
            if (cache == null)
                return;
            foreach (var name in e.NamesWithoutLocale)
            {
                if (name.IsEquivalentTo("Data/Monsters") || name.StartsWith("Characters/Monsters/", allowPartialWord: true, allowSubfolder: true))
                {
                    cache = null;
                    return;
                }
            }
        }

        /// <summary>The modded monsters, built on first use; null until a save is loaded (the trial build needs the world).</summary>
        public static IReadOnlyList<MonsterKind>? All(IMonitor monitor)
        {
            if (cache != null)
                return cache;
            if (!Context.IsWorldReady)
                return null;
            try
            {
                cache = Scan(monitor);
            }
            catch (Exception ex)
            {
                monitor.Log($"Couldn't read monsters added by other mods.\n{ex}", LogLevel.Warn);
                cache = Array.Empty<MonsterKind>();
            }
            return cache;
        }

        private static List<MonsterKind> Scan(IMonitor monitor)
        {
            var covered = new HashSet<string>(VanillaKeys, StringComparer.OrdinalIgnoreCase);
            foreach (var kind in MonstersCatalog.All)
                covered.Add(kind.DataKey);

            var found = new List<MonsterKind>();
            foreach (var (key, raw) in DataLoader.Monsters(Game1.content))
            {
                if (string.IsNullOrWhiteSpace(key) || covered.Contains(key) || raw == null)
                    continue;
                string[] fields = raw.Split('/');
                if (fields.Length < 15)
                {
                    monitor.Log($"Skipped modded monster '{key}': its data has {fields.Length} fields, 15 needed.", LogLevel.Trace);
                    continue;
                }
                if (!TextureLoads(key))
                {
                    monitor.Log($"Skipped modded monster '{key}': no texture at Characters/Monsters/{key}.", LogLevel.Trace);
                    continue;
                }

                bool glider = bool.TryParse(fields[4].Trim(), out bool g) && g;
                var (create, family) = PickClass(key, glider);
                try
                {
                    // a trial build catches bad numbers in the data before the row is shown
                    create(Vector2.Zero);
                }
                catch (Exception ex)
                {
                    monitor.Log($"Skipped modded monster '{key}': it couldn't be built.\n{ex.Message}", LogLevel.Trace);
                    continue;
                }

                string label = fields[14].Trim();
                if (label.Length == 0)
                    label = key;
                found.Add(new MonsterKind(label, Group, key, create,
                    Keywords: $"modded mod {key} {family}",
                    IdKey: "mod." + key.ToLowerInvariant().Replace(' ', '_')));
            }

            // same label twice: add the data key so rows can be told apart
            foreach (var dupes in found.GroupBy(k => k.Name, StringComparer.OrdinalIgnoreCase).Where(grp => grp.Count() > 1).ToList())
            {
                foreach (var kind in dupes.ToList())
                {
                    int i = found.IndexOf(kind);
                    found[i] = kind with { Name = $"{kind.Name} ({kind.DataKey})" };
                }
            }

            found.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            if (found.Count > 0)
                monitor.Log($"Found {found.Count} monster(s) from other mods: {string.Join(", ", found.Select(k => k.DataKey))}.", LogLevel.Trace);
            return found;
        }

        private static bool TextureLoads(string key)
        {
            string asset = "Characters\\Monsters\\" + key;
            try
            {
                return Game1.content.DoesAssetExist<Texture2D>(asset) && Game1.content.Load<Texture2D>(asset) != null;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>The vanilla class to build an entry with, and a word describing it for search.</summary>
        private static (Func<Vector2, Monster> Create, string Family) PickClass(string key, bool glider)
        {
            bool Has(string word) => key.Contains(word, StringComparison.OrdinalIgnoreCase);

            if (Has("Ghost"))
                return (p => new Ghost(p, key), "ghost");
            if (Has("Crab"))
                return (p => new RockCrab(p, key), "crab");
            if (Has("Serpent"))
                return (p => new Serpent(p, key), "serpent");
            if (Has("Sniper"))
                return (p => new Shooter(p, key), "shooter");
            if (glider)
                return (p => new Ghost(p, key), "flying"); // plain monsters don't draw when they glide
            return (p => new Monster(key, p), "");
        }
    }
}
