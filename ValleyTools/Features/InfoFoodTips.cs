using System;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>
    /// Info page, item notes: a show/hide switch for Fear and Hunger's food tooltip, and room for it beside the item notes
    /// card. The setting lives in Fear and Hunger's own config, so both mods' menus always agree. With an older Fear and
    /// Hunger that can't be asked, the switch isn't there.
    /// </summary>
    internal sealed partial class InfoModule
    {
        private const string FoodTipKey = "info.foodtip";
        private const string FearAndHungerId = "K4rthus.FearAndHunger";

        private sealed record FoodTips(Func<bool> Get, Action<bool> Set, Func<Rectangle?> Bounds);

        private static FoodTips? foodTips;
        private static bool foodTipsLookedUp;

        /// <summary>Fear and Hunger's food tooltip calls, or null without that mod or with a version from before them.</summary>
        private static FoodTips? FoodTipsApi()
        {
            if (foodTipsLookedUp)
                return foodTips;
            foodTipsLookedUp = true;
            if (!Mod.Helper.ModRegistry.IsLoaded(FearAndHungerId))
                return null;
            try
            {
                // asked for by name: an interface with methods an older version lacks would fail as a whole
                object? api = Mod.Helper.ModRegistry.GetApi(FearAndHungerId);
                T? Find<T>(string name, params Type[] args) where T : Delegate
                    => api?.GetType().GetMethod(name, args) is { } method ? Delegate.CreateDelegate(typeof(T), api, method, false) as T : null;
                if (Find<Func<bool>>("GetFoodTips") is { } get && Find<Action<bool>>("SetFoodTips", typeof(bool)) is { } set && Find<Func<Rectangle?>>("GetFoodTipBounds") is { } bounds)
                    foodTips = new FoodTips(get, set, bounds);
                else
                    Monitor.Log("This version of Fear and Hunger can't show or hide its food tooltip from G-Core. Update it to get the switch.", LogLevel.Debug);
            }
            catch (Exception ex)
            {
                Monitor.Log($"Couldn't reach Fear and Hunger's food tooltip, so its switch stays hidden.\n{ex}", LogLevel.Debug);
            }
            return foodTips;
        }

        /// <summary>Where Fear and Hunger's food tooltip is for the hovered item, if it's showing.</summary>
        private static Rectangle? FoodTipBounds()
        {
            try
            {
                return FoodTipsApi()?.Bounds();
            }
            catch (Exception ex)
            {
                Mod.LogOnce("foodtip", $"Fear and Hunger couldn't say where its food tooltip is, so the item notes card may cover it.\n{ex}");
                return null;
            }
        }

        private static ToggleOption FoodTipRow() => new(FoodTipKey, "Fear and Hunger food tooltip", () => FoodTipsApi()?.Get() ?? false, v => FoodTipsApi()?.Set(v))
        {
            Description = "Fear and Hunger's own box over food and drinks, with what they do for hunger, thirst and sanity. This is the same switch as in Fear and Hunger's settings, for all your saves. While it shows, the item notes card moves out of its way.",
            Keywords = "fear and hunger food tooltip thirst sanity hunger eat drink hover box hide show overlap",
            Icon = IconOr("foodtip", "cardspot"),
        };
    }
}
