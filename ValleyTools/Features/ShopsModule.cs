using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValley.GameData.Shops;
using StardewValley.Locations;
using StardewValley.Menus;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools.Features
{
    /// <summary>Shops page: open any shop or shop-like menu from anywhere, built from the game's Data/Shops (modded shops included).</summary>
    internal sealed class ShopsModule : FeatureModule
    {
        private const string KeyFestivals = "shops.festivals";
        /// <summary>Come back to Stardew G-Core when a shop opened from here closes (missing key = on).</summary>
        private const string KeyReturn = "shops.return";

        // return-to-menu watcher: armed when a shop opens from this tab
        private static bool returnArmed;
        private static bool returnSeenShop;
        private static int returnTicks;

        /// <summary>Call right after a shop/menu was opened from this tab.</summary>
        private static void ArmReturn()
        {
            returnArmed = Val(KeyReturn, 1) != 0;
            returnSeenShop = false;
            returnTicks = 0;
        }

        public override void Update(uint ticks)
        {
            if (!returnArmed)
                return;
            returnTicks++;
            var menu = Game1.activeClickableMenu;
            if (menu is ToolsMenu)
            {
                returnArmed = false; // already back
                return;
            }
            if (menu != null)
            {
                returnSeenShop = true; // still shopping (or in a sub-menu like naming an animal)
                return;
            }
            if (!returnSeenShop)
            {
                if (returnTicks > 900)
                    returnArmed = false; // the shop never showed up (e.g. warp cancelled)
                return;
            }
            // wait out warps and fades (building menus and Marnie's shop move you around)
            if (Game1.isWarping || Game1.locationRequest != null || Game1.fadeToBlack || Game1.globalFade || Game1.eventUp || !Context.IsPlayerFree)
                return;
            returnArmed = false;
            Mod.OpenMenuAt("shops");
        }

        /// <summary>Shop ids that get their own row with extra checks (instead of the plain Data/Shops row).</summary>
        private const string ClintUpgradeId = "ClintUpgrade";

        public override string Id => "shops";
        public override string Name => "Shops";
        public override string Icon => "shops";
        public override bool TopTab => true;

        /// <summary>Portrait lookups for this build (NPC name to "portrait:Name", or null if the NPC has none).</summary>
        private readonly Dictionary<string, string?> portraitCache = new(StringComparer.OrdinalIgnoreCase);

        /************ profit margin ************/

        private static readonly float[] Margins = { 1f, 0.75f, 0.5f, 0.25f };

        /// <summary>The save's own profit margin, the one picked for a new farm. The game reads it from the host each time it prices something.</summary>
        private static MenuOption MarginRow()
        {
            float now = Game1.MasterPlayer.difficultyModifier;
            var values = Margins.ToList();
            if (!values.Any(m => Math.Abs(m - now) < 0.001f))
                values.Insert(0, now); // a margin another mod set stays on the list
            return new ChoiceOption("shops.margin", "Profit margin", values.Select(m => $"{Math.Round(m * 100)}%").ToArray(),
                () => Math.Max(0, values.FindIndex(m => Math.Abs(m - Game1.MasterPlayer.difficultyModifier) < 0.001f)),
                v =>
                {
                    if (Context.IsMainPlayer)
                        Game1.player.difficultyModifier = values[v];
                })
            {
                Description = "The profit margin you pick for a new farm, changed on this one: how much of the normal price your goods sell for. Seeds and some other goods in shops get cheaper with it too, as in a new game. It works right away, is saved with your farm, and you can change it back any time.",
                Keywords = "profit margin difficulty sell price 75 50 25 percent harder challenge",
                Icon = Mod.Icons.ContainsKey("profitmargin") ? "profitmargin" : "sellmult",
                HostOnly = true,
            };
        }

        public override IEnumerable<MenuOption> Build()
        {
            this.portraitCache.Clear();
            bool showFestivals = On(KeyFestivals);

            yield return new ToggleOption(KeyFestivals, "Show festival and event shops", () => On(KeyFestivals), v => { Set(KeyFestivals, v); Mod.RebuildMenu(); })
            {
                Description = "Also lists the shops that normally only appear during festivals. Their stock may look odd on other days.",
                Keywords = "festival event fair night market desert egg",
                Icon = "calendar",
            };

            yield return new ToggleOption(KeyReturn, "Back to G-Core after shopping", () => Val(KeyReturn, 1) != 0, v => Set(KeyReturn, v))
            {
                Description = "When you close a shop you opened from here (Esc or the X), this menu opens again on the Shops tab.",
                Keywords = "escape back return close shop menu",
                Icon = "rewind",
            };

            if (Context.IsWorldReady)
                yield return MarginRow();

            // collect rows per section
            var rows = ShopsCatalog.Sections.ToDictionary(s => s, _ => new List<MenuOption>());
            this.AddMenuRows(rows);

            Dictionary<string, ShopData>? shops = null;
            try
            {
                shops = DataLoader.Shops(Game1.content);
            }
            catch (Exception ex)
            {
                Monitor.Log($"Couldn't read the shop list.\n{ex}", LogLevel.Warn);
            }

            if (shops != null)
            {
                foreach (var (id, data) in shops)
                {
                    if (string.IsNullOrWhiteSpace(id) || (!showFestivals && ShopsCatalog.IsFestival(id)))
                        continue;
                    string? owner = data?.Owners?.FirstOrDefault(o => o != null && o.Type == ShopOwnerType.NamedNpc && !string.IsNullOrWhiteSpace(o.Name))?.Name;
                    var info = ShopsCatalog.Describe(id, owner);
                    string shopId = id;
                    Action open = shopId == ClintUpgradeId
                        ? () => OpenClintUpgrade(info.Name)
                        : () => OpenShop(shopId, info.Name, info.Owner);
                    rows[info.Section].Add(new ActionsOption("shops.open." + id, info.Name, Do("Open", open, "bigSelect"))
                    {
                        Description = info.Section == ShopsCatalog.Other ? Tr.F($"Opens the shop \"{id}\".") : Tr.F($"Opens {info.Name} wherever you are."),
                        Keywords = $"shop store buy {id} {info.Owner}",
                        Icon = this.PortraitIcon(info.Owner) ?? (data != null && PickOwner(shopId, data, out NPC? pickedNpc) is { } picked ? "portrait:" + (PortraitKey(picked) ?? pickedNpc?.Name) : null) ?? info.Icon,
                    });
                }
            }

            foreach (string section in ShopsCatalog.Sections)
            {
                var list = rows[section];
                if (list.Count == 0)
                    continue;
                yield return new HeaderOption(section);
                foreach (var row in list.OrderBy(r => r is ActionsOption a && a.Id.StartsWith("shops.menu.", StringComparison.Ordinal) ? 1 : 0).ThenBy(r => r.Label, StringComparer.OrdinalIgnoreCase))
                    yield return row;
            }

            if (shops == null)
                yield return new NoteOption("shops.nodata", "The shop list couldn't be loaded; see the SMAPI log.");
        }

        /// <summary>The shop-like menus that aren't in Data/Shops.</summary>
        private void AddMenuRows(Dictionary<string, List<MenuOption>> rows)
        {
            rows[ShopsCatalog.Farm].Add(new ActionsOption("shops.menu.animals", "Marnie's animals", Do("Open", OpenAnimalMenu, "bigSelect"))
            {
                Description = "Buy farm animals. Takes you to Marnie's ranch first, since the game returns you there after a purchase.",
                Keywords = "marnie animal buy cow chicken purchase",
                Icon = this.PortraitIcon("Marnie") ?? "cow",
            });
            rows[ShopsCatalog.Farm].Add(new ActionsOption("shops.menu.robin", "Robin's buildings", Do("Open", () => OpenBuildMenu("Robin"), "bigSelect"))
            {
                Description = "Build, move or upgrade farm buildings. You come back here when you leave the menu.",
                Keywords = "robin carpenter build construct barn coop",
                Icon = this.PortraitIcon("Robin") ?? "hammer",
            });
            rows[ShopsCatalog.Farm].Add(new ActionsOption("shops.menu.wizard", "Wizard's buildings", Do("Open", () => OpenBuildMenu("Wizard"), "bigSelect"))
            {
                Description = "The Wizard's magic buildings (obelisks, gold clock...). You come back here when you leave the menu.",
                Keywords = "wizard magic build obelisk clock junimo hut",
                Icon = this.PortraitIcon("Wizard") ?? "potion",
            });
            rows[ShopsCatalog.Adventure].Add(new ActionsOption("shops.menu.geodes", "Clint's geode cracking", Do("Open", OpenGeodeMenu, "bigSelect"))
            {
                Description = "Have Clint open geodes for you.",
                Keywords = "clint geode crack break artifact",
                Icon = "item:(O)535",
            });
        }

        private string? PortraitIcon(string? npc)
        {
            if (string.IsNullOrWhiteSpace(npc))
                return null;
            if (this.portraitCache.TryGetValue(npc, out string? cached))
                return cached;
            string? icon = null;
            try
            {
                if (Context.IsWorldReady && Game1.getCharacterFromName(npc)?.Portrait != null)
                    icon = "portrait:" + npc;
            }
            catch
            {
                // NPC without a portrait
            }
            this.portraitCache[npc] = icon;
            return icon;
        }

        /************ opening ************/

        /// <summary>Common checks; closes our menu. False (with a message) if nothing should open now.</summary>
        private static bool Prepare(bool needsNormalPlace = false)
        {
            if (!Context.IsWorldReady || Game1.player == null || Game1.currentLocation == null)
                return false;
            if (needsNormalPlace)
            {
                var location = Game1.currentLocation;
                if (Game1.eventUp || Game1.isFestival() || location.IsTemporary || location is MineShaft || location is VolcanoDungeon)
                {
                    Game1.showRedMessage(Tr.T("Can't open that here. Try again from the farm or town."));
                    return false;
                }
            }
            Game1.activeClickableMenu?.exitThisMenu(false);
            return true;
        }

        private static void Fail(string name, Exception? ex = null)
        {
            if (ex != null)
                Monitor.Log($"Couldn't open {name}.\n{ex}", LogLevel.Warn);
            Game1.showRedMessage(Tr.F($"{name} can't open right now."));
        }

        /// <summary>
        /// What ShopMenu would show as this owner's portrait: a portrait image's asset name or a villager's name, or null
        /// for none (the same rules as ShopMenu.TryLoadPortrait, minus the NPC who happens to be standing there).
        /// </summary>
        internal static string? PortraitKey(ShopOwnerData owner)
        {
            if (owner.Type == ShopOwnerType.None)
                return null;
            if (owner.Portrait != null)
            {
                if (string.IsNullOrWhiteSpace(owner.Portrait))
                    return null; // the shop asks for no portrait
                if (Game1.content.DoesAssetExist<Microsoft.Xna.Framework.Graphics.Texture2D>(owner.Portrait))
                    return owner.Portrait;
                if (Game1.getCharacterFromName(owner.Portrait)?.Portrait != null)
                    return owner.Portrait;
            }
            if (owner.Type == ShopOwnerType.NamedNpc && !string.IsNullOrWhiteSpace(owner.Name) && Game1.getCharacterFromName(owner.Name)?.Portrait != null)
                return owner.Name;
            return null;
        }

        /// <summary>
        /// The owner to show when the shop is opened from far away. The game looks for the owner in the location you're
        /// standing in, finds nobody, and falls back to a "no owner" entry, so the portrait is lost; instead take the
        /// first owner that has one (those that apply right now first, then any), skipping "closed" entries.
        /// </summary>
        internal static ShopOwnerData? PickOwner(string shopId, ShopData data, out NPC? npc)
        {
            npc = null;
            var candidates = StardewValley.Internal.ShopBuilder.GetCurrentOwners(data).Concat(data.Owners ?? Enumerable.Empty<ShopOwnerData>());
            foreach (var owner in candidates)
            {
                if (owner == null || owner.ClosedMessage != null || PortraitKey(owner) == null)
                    continue;
                if (owner.Type == ShopOwnerType.NamedNpc && !string.IsNullOrWhiteSpace(owner.Name))
                    npc = Game1.getCharacterFromName(owner.Name);
                return owner;
            }

            // "whoever is at the counter" shops (like RSVJericShop): the villager the shop is named after
            var anyone = candidates.FirstOrDefault(o => o != null && o.ClosedMessage == null && o.Type is ShopOwnerType.Any or ShopOwnerType.AnyOrNone);
            if (anyone != null && !shopId.Contains("Catalogue", StringComparison.OrdinalIgnoreCase)) // catalogues are furniture, not a shopkeeper
            {
                NPC? named = null;
                Utility.ForEachVillager(v =>
                {
                    if (v.Name.Length >= 3 && v.Portrait != null && shopId.Contains(v.Name, StringComparison.OrdinalIgnoreCase) && (named == null || v.Name.Length > named.Name.Length))
                        named = v;
                    return true;
                });
                if (named != null)
                {
                    npc = named;
                    return anyone;
                }
            }
            return null;
        }

        /// <summary>Open a Data/Shops shop without needing its owner nearby.</summary>
        private static void OpenShop(string shopId, string name, string? owner)
        {
            if (!Prepare())
                return;
            try
            {
                // with its owner's portrait and lines, as if you'd walked up to the counter
                if (DataLoader.Shops(Game1.content).TryGetValue(shopId, out var data) && PickOwner(shopId, data, out NPC? npc) is { } ownerData)
                {
                    Game1.activeClickableMenu = new ShopMenu(shopId, data, ownerData, npc);
                    ArmReturn();
                    return;
                }
                // forceOpen skips owners that would show a "closed" message and opens even with no owner around
                bool opened = Utility.TryOpenShopMenu(shopId, Game1.currentLocation, null, null, forceOpen: true, playOpenSound: true, showClosedMessage: _ => { });
                if (!opened)
                    opened = Utility.TryOpenShopMenu(shopId, owner ?? "AnyOrNone");
                if (!opened)
                    Fail(name);
                else
                    ArmReturn();
            }
            catch (Exception ex)
            {
                Fail(name, ex);
            }
        }

        private static void OpenClintUpgrade(string name)
        {
            if (Context.IsWorldReady && Game1.player?.daysLeftForToolUpgrade.Value > 0)
            {
                string tool = Game1.player.toolBeingUpgraded.Value?.DisplayName ?? "your tool";
                Game1.showRedMessage(Tr.F($"Clint is still working on {tool}."));
                return;
            }
            OpenShop(ClintUpgradeId, name, "Clint");
        }

        private static void OpenGeodeMenu()
        {
            if (!Prepare())
                return;
            try
            {
                Game1.activeClickableMenu = new GeodeMenu();
                ArmReturn();
            }
            catch (Exception ex)
            {
                Fail("The geode menu", ex);
            }
        }

        /// <summary>The game's construction menu; it warps back to the current location when closed.</summary>
        private static void OpenBuildMenu(string builder)
        {
            if (builder == "Robin" && Context.IsWorldReady && Game1.IsThereABuildingUnderConstruction("Robin"))
            {
                Game1.showRedMessage(Tr.T("Robin is busy with a building already."));
                return;
            }
            if (!Prepare(needsNormalPlace: true))
                return;
            try
            {
                Game1.player.forceCanMove();
                Game1.currentLocation.ShowConstructOptions(builder);
                ArmReturn();
            }
            catch (Exception ex)
            {
                Fail(Tr.F($"{builder}'s building menu"), ex);
            }
        }

        /// <summary>Marnie's animal menu always returns the player to her shop, so go there first and open it on arrival.</summary>
        private static void OpenAnimalMenu()
        {
            if (!Prepare(needsNormalPlace: true))
                return;
            try
            {
                Game1.player.forceCanMove();
                if (Game1.currentLocation.NameOrUniqueName == "AnimalShop")
                {
                    Game1.currentLocation.ShowAnimalShopMenu();
                    ArmReturn();
                    return;
                }

                var shop = Game1.getLocationFromName("AnimalShop");
                if (shop == null)
                {
                    Fail("Marnie's animal shop");
                    return;
                }
                var tile = ArrivalTile(shop);
                var request = Game1.getLocationRequest("AnimalShop");
                request.OnWarp += () =>
                {
                    try
                    {
                        Game1.player.forceCanMove();
                        Game1.currentLocation?.ShowAnimalShopMenu();
                    }
                    catch (Exception ex)
                    {
                        Fail("Marnie's animal shop", ex);
                    }
                };
                Game1.warpFarmer(request, tile.X, tile.Y, 0);
                ArmReturn();
            }
            catch (Exception ex)
            {
                Fail("Marnie's animal shop", ex);
            }
        }

        /// <summary>Just inside the shop's exit warp (where you appear when walking in).</summary>
        private static Microsoft.Xna.Framework.Point ArrivalTile(GameLocation shop)
        {
            var exit = shop.warps.FirstOrDefault(w => w != null && w.TargetName == "Forest");
            return exit != null ? new(exit.X, exit.Y - 1) : new(12, 16);
        }
    }
}
