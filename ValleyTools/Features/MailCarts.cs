using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.GameData.Minecarts;
using StardewValley.TokenizableStrings;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Central Station's API, the parts G-Core uses (SMAPI matches it to the real one by name).</summary>
    public interface ICentralStationApi
    {
        IEnumerable<ICentralStationStop> GetAllStops(CentralStationNetworks? network = null);
        IEnumerable<ICentralStationStop> GetAvailableStops(CentralStationNetworks? network = null);
        void RegisterStop(string id, Func<string> displayName, string toLocation, Point? toTile, int toFacingDirection, int cost, CentralStationNetworks network, string? condition);
        bool RemoveStop(string id);
    }

    public interface ICentralStationStop
    {
        string Id { get; }
        Func<string> DisplayName { get; }
        string ToLocation { get; }
        Point? ToTile { get; }
        int ToFacingDirection { get; }
        int Cost { get; }
        CentralStationNetworks Network { get; }
    }

    [Flags]
    public enum CentralStationNetworks
    {
        Train = 1,
        Bus = 2,
        Boat = 4,
    }

    /// <summary>
    /// One minecart network: every minecart lists every destination of every network (vanilla and each expansion's),
    /// plus Central Station's train, bus and boat stops; and Central Station's ticket machines list the minecarts.
    /// </summary>
    internal sealed partial class MailModule
    {
        private const string KeyCarts = "mail.carts";
        private const string KeyCartsAll = "mail.cartsall";
        private const string KeyCartsStation = "mail.cartsstation";
        private const string StationId = "Pathoschild.CentralStation";
        private const string StopPrefix = "K4rthus.StardewGCore.Cart.";

        private static ICentralStationApi? station;
        private static bool stationLooked;
        private static readonly HashSet<string> registeredStops = new();

        private static ICentralStationApi? Station
        {
            get
            {
                if (!stationLooked && Mod.Helper.ModRegistry.IsLoaded(StationId))
                {
                    stationLooked = true;
                    try
                    {
                        station = Mod.Helper.ModRegistry.GetApi<ICentralStationApi>(StationId);
                    }
                    catch (Exception ex)
                    {
                        Monitor.Log($"Minecarts: couldn't connect to Central Station.\n{ex}", LogLevel.Warn);
                    }
                }
                return station;
            }
        }

        private void PatchCarts(Harmony harmony)
        {
            this.TryPatch(KeyCarts, () =>
            {
                harmony.Patch(AccessTools.Method(typeof(GameLocation), nameof(GameLocation.ShowMineCartMenu)),
                    prefix: new HarmonyMethod(typeof(MailModule), nameof(ShowMineCartMenu_Prefix)));
            });
            Mod.Helper.Events.GameLoop.SaveLoaded += (_, _) => this.RegisterCartStops();
        }

        private static string Combine(params string?[] conditions)
            => string.Join(", ", conditions.Where(c => !string.IsNullOrWhiteSpace(c) && !c.Trim().Equals("TRUE", StringComparison.OrdinalIgnoreCase)));

        /// <summary>Every reachable minecart destination: (network, destination).</summary>
        private static IEnumerable<(string Network, MinecartDestinationData Dest)> AllCarts(GameLocation here, bool checkConditions)
        {
            foreach (var (netId, net) in DataLoader.Minecarts(Game1.content))
            {
                if (net?.Destinations == null || (checkConditions && !GameStateQuery.CheckConditions(net.UnlockCondition, here)))
                    continue;
                foreach (var dest in net.Destinations)
                {
                    if (string.IsNullOrWhiteSpace(dest?.Id) || string.IsNullOrWhiteSpace(dest.TargetLocation) || Game1.getLocationFromName(dest.TargetLocation) == null)
                        continue;
                    if (checkConditions && !GameStateQuery.CheckConditions(dest.Condition, here))
                        continue;
                    yield return (netId, dest);
                }
            }
        }

        private static bool ShowMineCartMenu_Prefix(GameLocation __instance, string networkId, string excludeDestinationId)
        {
            if (Val(KeyCarts, 1) == 0 || self == null || !self.IsPatched(KeyCarts) || Game1.player.mount != null)
                return true;
            try
            {
                bool all = On(KeyCartsAll);
                var nets = DataLoader.Minecarts(Game1.content);
                // this cart's own network still has to be working (unless everything is unlocked)
                if (!all && (networkId == null || !nets.TryGetValue(networkId, out var mine) || !GameStateQuery.CheckConditions(mine.UnlockCondition, __instance)))
                    return true;

                var me = Game1.player.Tile;
                var choices = new List<KeyValuePair<string, string>>();
                var actions = new Dictionary<string, (int Price, Action Go)>();
                var seen = new HashSet<string>();
                foreach (var (netId, dest) in AllCarts(__instance, !all))
                {
                    if (netId == networkId && dest.Id.Equals(excludeDestinationId, StringComparison.OrdinalIgnoreCase))
                        continue;
                    // the cart you're standing at
                    if (dest.TargetLocation.Equals(__instance.Name, StringComparison.OrdinalIgnoreCase) && Vector2.Distance(me, dest.TargetTile.ToVector2()) < 8)
                        continue;
                    if (!seen.Add($"{dest.TargetLocation}:{dest.TargetTile.X / 4},{dest.TargetTile.Y / 4}"))
                        continue;
                    string key = $"cart:{netId}:{dest.Id}";
                    string label = TokenParser.ParseText(dest.DisplayName) ?? dest.TargetLocation;
                    if (dest.Price > 0)
                        label = $"{label} ({dest.Price:N0}g)";
                    choices.Add(new(key, label));
                    var d = dest;
                    actions[key] = (dest.Price, () => __instance.MinecartWarp(d));
                }

                // Central Station's trains, buses and boats
                if (Val(KeyCartsStation, 0) != 0 && Station is { } api)
                {
                    foreach (var stop in api.GetAvailableStops())
                    {
                        if (stop == null || stop.Id.Contains(StopPrefix) || stop.ToTile == null || Game1.getLocationFromName(stop.ToLocation) == null)
                            continue;
                        if (stop.ToLocation.Equals(__instance.Name, StringComparison.OrdinalIgnoreCase) && Vector2.Distance(me, stop.ToTile.Value.ToVector2()) < 8)
                            continue;
                        if (!seen.Add($"{stop.ToLocation}:{stop.ToTile.Value.X / 4},{stop.ToTile.Value.Y / 4}"))
                            continue;
                        string kind = stop.Network.HasFlag(CentralStationNetworks.Boat) ? "boat" : stop.Network.HasFlag(CentralStationNetworks.Bus) ? "bus" : "train";
                        string key = "stop:" + stop.Id;
                        string label = $"{stop.DisplayName()} ({Tr.T(kind)}{(stop.Cost > 0 ? $", {stop.Cost:N0}g" : "")})";
                        choices.Add(new(key, label));
                        var s = stop;
                        actions[key] = (stop.Cost, () =>
                        {
                            Game1.player.Halt();
                            Game1.player.freezePause = 700;
                            Game1.warpFarmer(s.ToLocation, s.ToTile!.Value.X, s.ToTile.Value.Y, s.ToFacingDirection);
                        });
                    }
                }

                if (choices.Count == 0)
                    return true;
                __instance.ShowPagedResponses(Tr.T("Where to?"), choices, chosen =>
                {
                    if (!actions.TryGetValue(chosen, out var trip))
                        return;
                    if (trip.Price <= 0)
                    {
                        trip.Go();
                        return;
                    }
                    __instance.createQuestionDialogue(Game1.content.LoadString("Strings\\Locations:BuyTicket", Utility.getNumberWithCommas(trip.Price)), __instance.createYesNoResponses(), (who, answer) =>
                    {
                        if (answer != "Yes")
                            return;
                        if (who.Money < trip.Price)
                        {
                            Game1.drawObjectDialogue(Game1.content.LoadString("Strings\\UI:NotEnoughMoney1"));
                            return;
                        }
                        who.Money -= trip.Price;
                        trip.Go();
                    });
                }, auto_select_single_choice: false, addCancel: true, itemsPerPage: 6);
                return false;
            }
            catch (Exception ex)
            {
                Monitor.Log($"Minecarts: couldn't build the joined list, using the game's.\n{ex}", LogLevel.Warn);
                return true;
            }
        }

        /// <summary>Every minecart destination becomes a train stop in Central Station's ticket machines (and the other way round above).</summary>
        private void RegisterCartStops()
        {
            if (!Context.IsWorldReady || Station is not { } api)
                return;
            try
            {
                foreach (string id in registeredStops)
                    api.RemoveStop(id);
                registeredStops.Clear();
                if (Val(KeyCarts, 1) == 0 || Val(KeyCartsStation, 0) == 0)
                    return;
                var nets = DataLoader.Minecarts(Game1.content);
                foreach (var (netId, dest) in AllCarts(Game1.currentLocation ?? Game1.getFarm(), checkConditions: false))
                {
                    string id = StopPrefix + netId + "." + dest.Id;
                    if (!registeredStops.Add(id))
                        continue;
                    string name = TokenParser.ParseText(dest.DisplayName) ?? dest.TargetLocation;
                    if (!Utility.TryParseDirection(dest.TargetDirection, out int facing))
                        facing = 2;
                    string condition = On(KeyCartsAll) ? "" : Combine(nets[netId].UnlockCondition, dest.Condition);
                    api.RegisterStop(id, () => $"{Tr.T("Minecart")}: {name}", dest.TargetLocation, dest.TargetTile, facing, dest.Price, CentralStationNetworks.Train, string.IsNullOrEmpty(condition) ? null : condition);
                }
                Monitor.Log($"Minecarts: {registeredStops.Count} minecart stops added to Central Station.", LogLevel.Trace);
            }
            catch (Exception ex)
            {
                Monitor.Log($"Minecarts: couldn't add the minecart stops to Central Station.\n{ex}", LogLevel.Warn);
            }
        }

        private IEnumerable<MenuOption> CartRows()
        {
            yield return new HeaderOption("Minecarts");
            yield return Yes(KeyCarts, "One minecart network", "Every minecart goes to every minecart stop: the game's and each expansion's own lines (SVE, Ridgeside, East Scarp...).", "minecart cart network travel expansion train bus boat", icon: "minecart", available: () => this.IsPatched(KeyCarts));
            foreach (var row in this.TravelRows())
                yield return row;
            yield return new ToggleOption(KeyCartsAll, "Every stop open", () => On(KeyCartsAll), v => { Set(KeyCartsAll, v); this.RegisterCartStops(); })
            {
                Description = "Ignore what each line needs to be unlocked (like the Community Center's minecarts or an expansion's quest). Off: each stop opens as its own mod says.",
                Keywords = "minecart unlock all open stops",
                Icon = "minecartopen",
                Available = () => Val(KeyCarts, 1) != 0,
            };
            yield return new ToggleOption(KeyCartsStation, "Mix in trains, buses and boats", () => Val(KeyCartsStation, 0) != 0, v => { Set(KeyCartsStation, v ? 1 : 0); this.RegisterCartStops(); })
            {
                Description = "Off: each line keeps its own station (minecarts at the minecart, buses at the bus stop, trains at the station). On: the minecart also lists Central Station's train, bus and boat stops, and its ticket machines list the minecart stops.",
                Keywords = "central station train bus boat ticket minecart",
                Icon = "minecartstation",
                Available = () => Val(KeyCarts, 1) != 0 && Mod.Helper.ModRegistry.IsLoaded(StationId),
            };
        }
    }
}
