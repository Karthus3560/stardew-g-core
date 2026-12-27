using System;
using System.Collections.Generic;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Menus;
using StardewValley.Pathfinding;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools.Features
{
    /// <summary>World page: move villagers around, freeze them, upgrade the farmhouse and loosen building rules.</summary>
    internal sealed class WorldModule : FeatureModule
    {
        private const string Freeze = "world.freeze";
        private const string BuildAnywhere = "world.buildanywhere";
        private const string FreeBuild = "world.freebuild";

        private static readonly string[] HouseNames = { "Starter cabin", "Kitchen", "Nursery", "Cellar" };

        private static WorldModule instance = null!;

        public override string Id => "world";
        public override bool HasPage => false; // rows live on Farm (buildings) and Villagers (villager control)
        public override string Name => "World";
        public override string Icon => IconOr("world", "villagermap");
        public override bool TopTab => true;

        public WorldModule()
        {
            instance = this;
        }

        private static string IconOr(string wanted, string fallback)
            => Mod.Icons.ContainsKey(wanted) ? wanted : fallback;

        /************ patches ************/

        public override void Patch(Harmony harmony)
        {
            this.TryPatch(Freeze, () =>
            {
                harmony.Patch(AccessTools.Method(typeof(PathFindController), nameof(PathFindController.update), new[] { typeof(GameTime) }),
                    prefix: new HarmonyMethod(typeof(WorldModule), nameof(PathUpdate_Prefix)));
                harmony.Patch(AccessTools.Method(typeof(NPC), nameof(NPC.MovePosition)),
                    prefix: new HarmonyMethod(typeof(WorldModule), nameof(MovePosition_Prefix)));
            });
            this.TryPatch(BuildAnywhere, () => harmony.Patch(
                AccessTools.Method(typeof(GameLocation), nameof(GameLocation.isBuildable), new[] { typeof(Vector2), typeof(bool) }),
                postfix: new HarmonyMethod(typeof(WorldModule), nameof(IsBuildable_Postfix))));
            this.TryPatch(FreeBuild, () =>
            {
                harmony.Patch(AccessTools.Method(typeof(CarpenterMenu), nameof(CarpenterMenu.DoesFarmerHaveEnoughResourcesToBuild)),
                    postfix: new HarmonyMethod(typeof(WorldModule), nameof(HasResources_Postfix)));
                harmony.Patch(AccessTools.Method(typeof(CarpenterMenu), nameof(CarpenterMenu.ConsumeResources)),
                    prefix: new HarmonyMethod(typeof(WorldModule), nameof(ConsumeResources_Prefix)));
                harmony.Patch(AccessTools.Method(typeof(CarpenterMenu), nameof(CarpenterMenu.CanBuildCurrentBlueprint)),
                    postfix: new HarmonyMethod(typeof(WorldModule), nameof(CanBuild_Postfix)));
            });
        }

        /// <summary>Whether this character should stand still right now (villagers only, never during events or festivals).</summary>
        private static bool IsFrozen(Character? who)
        {
            if (!On(Freeze) || who is not NPC npc || !npc.IsVillager || !Context.IsMainPlayer)
                return false;
            if (Game1.eventUp || Game1.CurrentEvent != null || Game1.isFestival())
                return false;
            return instance.IsPatched(Freeze);
        }

        private static bool PathUpdate_Prefix(Character ___character, ref bool __result)
        {
            bool frozen = false;
            Guard(instance, Freeze, () => frozen = IsFrozen(___character));
            if (!frozen)
                return true;
            __result = false; // path not finished: it resumes when unfrozen
            return false;
        }

        private static bool MovePosition_Prefix(NPC __instance)
        {
            bool frozen = false;
            Guard(instance, Freeze, () => frozen = IsFrozen(__instance));
            return !frozen;
        }

        private static void IsBuildable_Postfix(GameLocation __instance, Vector2 tileLocation, bool onlyNeedsToBePassable, ref bool __result)
        {
            if (__result || onlyNeedsToBePassable || !On(BuildAnywhere) || !Context.IsMainPlayer || Game1.activeClickableMenu is not CarpenterMenu)
                return;
            var loc = __instance;
            bool ok = false;
            Guard(instance, BuildAnywhere, () =>
            {
                // same checks as the game, minus the "buildable ground" rule and the map's build rectangle
                var building = loc.getBuildingAt(tileLocation);
                if (building != null && !building.isMoving)
                    return;
                int x = (int)tileLocation.X, y = (int)tileLocation.Y;
                if (loc.isWaterTile(x, y) || loc.doesTileHavePropertyNoNull(x, y, "Buildable", "Back").Equals("f", StringComparison.OrdinalIgnoreCase))
                    return;
                ok = loc.CanItemBePlacedHere(tileLocation, false, CollisionMask.All, ~CollisionMask.Objects, true)
                    || loc.getObjectAtTile(x, y)?.QualifiedItemId == "(O)590";
            });
            if (ok)
                __result = true;
        }

        private static void HasResources_Postfix(CarpenterMenu __instance, ref bool __result)
        {
            if (__result || !On(FreeBuild) || !Context.IsMainPlayer)
                return;
            var menu = __instance;
            bool free = false;
            Guard(instance, FreeBuild, () => free = menu.Blueprint != null && menu.Blueprint.BuildCost >= 0);
            if (free)
                __result = true;
        }

        /// <summary>The build button checks the money once more by itself: with free buildings only "does it belong here" counts.</summary>
        private static void CanBuild_Postfix(CarpenterMenu __instance, ref bool __result)
        {
            if (__result || !On(FreeBuild) || !Context.IsMainPlayer)
                return;
            var menu = __instance;
            bool free = false;
            Guard(instance, FreeBuild, () => free = menu.Blueprint is { BuildCost: >= 0 } plan
                && menu.IsValidBuildingForLocation(plan.Id, plan.Data, menu.TargetLocation) && menu.DoesFarmerHaveEnoughResourcesToBuild());
            if (free)
                __result = true;
        }

        private static bool ConsumeResources_Prefix()
            => !(On(FreeBuild) && Context.IsMainPlayer && instance.IsPatched(FreeBuild));

        /************ hooks ************/

        public override void DayStarted()
        {
            // villagers can join or leave (modded NPCs, events); rebuild the list on the next open
            WorldVillagers.Forget();
        }

        /************ house ************/

        private static string HouseLabel()
        {
            int level = Math.Clamp(Game1.player.HouseUpgradeLevel, 0, 3);
            return Tr.F($"Farmhouse: {HouseNames[level]} (level {level})");
        }

        private static bool CanUpgradeHouse()
            => Context.IsWorldReady && Game1.player.HouseUpgradeLevel < 3 && Game1.player.daysUntilHouseUpgrade.Value <= 0;

        /// <summary>Raise the farmhouse one level with the same steps the game runs on the night Robin finishes.</summary>
        private static void UpgradeHouse()
        {
            var who = Game1.player;
            if (who.daysUntilHouseUpgrade.Value > 0)
            {
                Game1.showRedMessage(Tr.T("Robin is already upgrading your house."));
                return;
            }
            if (who.HouseUpgradeLevel >= 3)
            {
                Game1.showRedMessage(Tr.T("Your house is fully upgraded."));
                return;
            }
            var house = Utility.getHomeOfFarmer(who);
            if (house == null)
                return;
            if (ReferenceEquals(who.currentLocation, house) || who.currentLocation is Cellar)
            {
                Game1.showRedMessage(Tr.T("Step outside your house first."));
                return;
            }
            int next = who.HouseUpgradeLevel + 1;
            house.moveObjectsForHouseUpgrade(next);
            who.HouseUpgradeLevel = next;
            who.daysUntilHouseUpgrade.Value = -1;
            house.setMapForUpgradeLevel(next);
            house.ReadWallpaperAndFloorTileData();
            house.RefreshFloorObjectNeighbors();
            Game1.stats.checkForBuildingUpgradeAchievements();
            Game1.playSound("axchop");
            Game1.addHUDMessage(new HUDMessage(Tr.F($"Farmhouse upgraded: {HouseNames[next]}.")) { noIcon = true });
        }

        /************ rows ************/

        public override IEnumerable<MenuOption> Build()
        {
            yield return new HeaderOption("Villager control");
            if (!Context.IsWorldReady)
            {
                yield return new NoteOption("world.none", "Load a save to see villagers.");
            }
            else
            {
                WorldVillagers.Refresh(); // the villager list the find box searches
                yield return new TextInputOption("world.find", "Find villager", WorldVillagers.Query, WorldVillagers.Find, WorldVillagers.Submit, WorldVillagers.NextMatch)
                {
                    DynamicLabel = WorldVillagers.FindLabel,
                    Placeholder = "Type a name",
                    Description = "Type part of a name to pick that villager (modded ones too). Enter goes to them, Shift+Enter summons them (host only), Tab jumps to the next match.",
                    Keywords = "npc villager search find name type summon teleport",
                    Icon = "findvillager",
                };
                yield return new ActionsOption("world.npc", "Selected villager",
                    new Act(() => "Summon", WorldVillagers.Summon, () => Ui.IsHost, "wand"),
                    Do("Go to", WorldVillagers.GoTo, "wand"))
                {
                    DynamicLabel = () =>
                    {
                        var npc = WorldVillagers.Current();
                        return npc == null ? "No villager" : $"{npc.displayName}: {WorldVillagers.Where(npc)}";
                    },
                    CustomLabel = DrawSelected,
                    Description = "Summon brings them next to you; they skip the rest of today's schedule and go home tonight as usual (host only). Go to warps you next to them.",
                    Keywords = "npc summon bring teleport warp go to find villager",
                };
            }
            yield return Toggle(Freeze, "Freeze villagers", "Villagers stand still where they are. You can still talk to them and give gifts. Events and festivals aren't affected.",
                "freeze stop npc villagers schedule walk", hostOnly: true, icon: "freeze", available: () => this.IsPatched(Freeze));

            yield return new HeaderOption("Home");
            yield return new ActionsOption("world.house", "Farmhouse", new Act(() => "Upgrade", UpgradeHouse, CanUpgradeHouse, "smallSelect"))
            {
                DynamicLabel = () => Context.IsWorldReady ? HouseLabel() : "Farmhouse",
                Description = "Adds the next farmhouse upgrade right away, with Robin's usual furniture moves. Do it from outside the house. Can't be undone (the game has no downgrade).",
                Keywords = "house upgrade farmhouse kitchen nursery cellar robin",
                HostOnly = true,
                Icon = "logo_cottage",
            };

            yield return new HeaderOption("Building");
            yield return Toggle(BuildAnywhere, "Build anywhere", "In Robin's and the Wizard's build menus, buildings can go on any clear land tile of the farm (or other buildable area), not only on normal buildable ground. Water, cliffs, other buildings and blocked spots still can't be used.",
                "build place anywhere robin wizard carpenter building placement", hostOnly: true, icon: "hammer", available: () => this.IsPatched(BuildAnywhere));
            yield return Toggle(FreeBuild, "Free buildings", "Building and upgrading in Robin's and the Wizard's menus costs no money or materials. For instant building, use Instant construction in this section.",
                "free cost build robin wizard materials money", hostOnly: true, icon: "money", available: () => this.IsPatched(FreeBuild));
        }

        private static void DrawSelected(SpriteBatch b, Rectangle area, bool enabled)
        {
            var npc = WorldVillagers.Current();
            int x = area.X;
            if (npc != null)
            {
                Ui.IconAt(b, "portrait:" + npc.Name, x, area.Center.Y - 28, 56, enabled ? null : Color.Gray * 0.7f);
                x += 66;
            }
            string text = npc == null ? Tr.T("No villager") : $"{npc.displayName}: {WorldVillagers.Where(npc)}";
            Ui.TextMid(b, Ui.Fit(text, Math.Max(0, area.Right - x)), area, x - area.X, enabled ? Game1.textColor : Ui.Disabled);
        }
    }
}
