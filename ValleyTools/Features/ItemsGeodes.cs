using System;
using System.Collections.Generic;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Menus;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Items page, Geodes section: hold the button on a geode stack at Clint's to crack them one after another,
    /// and a faster hammer animation. Both go through GeodeMenu's own code, so price, treasure and stats stay vanilla.</summary>
    internal sealed partial class ItemsModule
    {
        private const string GeodeHold = "items.geodehold";
        private const string GeodeSpeed = "items.geodespeed";
        private const string PatchGeodeSpeed = "items.patch.geodespeed";

        /// <summary>Ticks the button must stay down before cracking starts, so a normal click still just picks the stack up.</summary>
        private const int HoldDelay = 15;

        private static readonly string[] GeodeSpeedNames = { "Normal", "x2", "x3", "x5", "Instant-ish" };

        /// <summary>Set while we run GeodeMenu.update again from its own postfix.</summary>
        private static bool geodeExtraRun;

        private readonly PerScreen<bool> screenGeodeWasDown = new();
        private bool geodeWasDown { get => this.screenGeodeWasDown.Value; set => this.screenGeodeWasDown.Value = value; }
        private readonly PerScreen<bool> screenGeodePress = new();
        private bool geodePress { get => this.screenGeodePress.Value; set => this.screenGeodePress.Value = value; }
        private readonly PerScreen<int> screenGeodePressSlot = new(() => -1);
        private int geodePressSlot { get => this.screenGeodePressSlot.Value; set => this.screenGeodePressSlot.Value = value; }
        private readonly PerScreen<int> screenGeodeHeldTicks = new();
        private int geodeHeldTicks { get => this.screenGeodeHeldTicks.Value; set => this.screenGeodeHeldTicks.Value = value; }
        private readonly PerScreen<bool> screenGeodeChained = new();
        private bool geodeChained { get => this.screenGeodeChained.Value; set => this.screenGeodeChained.Value = value; }
        private readonly PerScreen<bool> screenGeodeStopped = new();
        private bool geodeStopped { get => this.screenGeodeStopped.Value; set => this.screenGeodeStopped.Value = value; }

        /************ animation speed ************/

        private void PatchGeodes(Harmony harmony)
        {
            this.TryPatch(PatchGeodeSpeed, () => harmony.Patch(
                Require(AccessTools.Method(typeof(GeodeMenu), nameof(GeodeMenu.update))),
                postfix: new HarmonyMethod(typeof(ItemsModule), nameof(GeodeUpdate_Postfix))));
        }

        /// <summary>Extra GeodeMenu.update calls per frame. Running the whole update keeps Clint's frames, the crack, the gem
        /// rising and the sparkle in step; "Instant-ish" races to the crack, then slows down so the find still shows.</summary>
        private static int ExtraGeodeRuns(int setting, bool cracked) => setting switch
        {
            2 => 1,
            3 => 2,
            4 => 4,
            >= 5 => cracked ? 3 : 14,
            _ => 0,
        };

        private static void GeodeUpdate_Postfix(GeodeMenu __instance, GameTime time)
        {
            if (geodeExtraRun || __instance.geodeAnimationTimer <= 0)
                return;
            Guard(instance, PatchGeodeSpeed, () =>
            {
                int runs = ExtraGeodeRuns(Val(GeodeSpeed, 1), __instance.geodeTreasure != null);
                if (runs <= 0)
                    return;
                geodeExtraRun = true;
                try
                {
                    for (int i = 0; i < runs && __instance.geodeAnimationTimer > 0; i++)
                    {
                        int before = __instance.geodeTreasure != null ? 1 : 0;
                        __instance.update(time);
                        if (before == 0 && __instance.geodeTreasure != null && Val(GeodeSpeed, 1) >= 5)
                            break; // just cracked: let the reveal play at its slower pace from the next frame
                    }
                }
                finally
                {
                    geodeExtraRun = false;
                }
            });
        }

        /************ hold to open ************/

        private void UpdateGeodeHold()
        {
            if (Game1.activeClickableMenu is not GeodeMenu menu)
            {
                this.geodeWasDown = false;
                this.geodePress = false;
                this.geodePressSlot = -1;
                this.geodeChained = false;
                return;
            }

            var input = Mod.Helper.Input;
            bool down = input.IsDown(SButton.MouseLeft) || input.IsDown(SButton.ControllerA);

            if (down && !this.geodeWasDown)
            {
                // a new press: the game has already picked the stack up if it was on a geode slot
                this.geodePressSlot = On(GeodeHold) ? GeodeSlotUnderCursor(menu) : -1;
                this.geodePress = this.geodePressSlot >= 0 || On(GeodeHold) && OnAnvil(menu);
                this.geodeHeldTicks = 0;
                this.geodeChained = false;
                this.geodeStopped = false;
            }
            else if (down && this.geodePress && !this.geodeStopped)
            {
                if (++this.geodeHeldTicks >= HoldDelay
                    && menu.heldItem != null && Utility.IsGeode(menu.heldItem)
                    && menu.geodeAnimationTimer <= 0 && !menu.waitingForServerResponse)
                {
                    // the anvil click: the menu checks money and bag space, takes the fee and rolls the treasure
                    var spot = menu.geodeSpot.bounds.Center;
                    menu.receiveLeftClick(spot.X, spot.Y);
                    if (menu.geodeAnimationTimer > 0 || menu.waitingForServerResponse)
                        this.geodeChained = true;
                    else
                        this.geodeStopped = true; // out of money or bag full: the menu already said so
                }
            }
            else if (!down && this.geodeWasDown)
            {
                if (this.geodeChained && this.geodePressSlot >= 0)
                    this.ReturnHeldGeodes(menu); // picked up by hand first: the rest stays in hand
                this.geodePress = false;
                this.geodePressSlot = -1;
                this.geodeChained = false;
            }

            this.geodeWasDown = down;
        }

        /// <summary>Pressed on the anvil with geodes in hand. The game's own click may already have started on the first one.</summary>
        private static bool OnAnvil(GeodeMenu menu)
            => menu.geodeSpot.containsPoint(Game1.getMouseX(true), Game1.getMouseY(true))
                && (menu.heldItem != null && Utility.IsGeode(menu.heldItem) || menu.geodeAnimationTimer > 0);

        /// <summary>The bag slot under the cursor if it holds geodes (or did, and the stack is now on the cursor), else -1.</summary>
        private static int GeodeSlotUnderCursor(GeodeMenu menu)
        {
            int slot = menu.inventory.getInventoryPositionOfClick(Game1.getMouseX(true), Game1.getMouseY(true));
            var items = Game1.player.Items;
            if (slot < 0 || slot >= items.Count)
                return -1;
            bool geodeThere = items[slot] != null && Utility.IsGeode(items[slot]);
            bool geodeHeld = menu.heldItem != null && Utility.IsGeode(menu.heldItem);
            return geodeThere || geodeHeld ? slot : -1;
        }

        /// <summary>After letting go, put the rest of the stack back where it came from instead of leaving it on the cursor.</summary>
        private void ReturnHeldGeodes(GeodeMenu menu)
        {
            var held = menu.heldItem;
            if (held == null)
                return;
            var items = Game1.player.Items;
            int slot = this.geodePressSlot;
            if (slot >= 0 && slot < items.Count && items[slot] == null)
            {
                items[slot] = held;
                menu.heldItem = null;
            }
            else if (Game1.player.addItemToInventoryBool(held))
                menu.heldItem = null;
        }

        /************ rows ************/

        private IEnumerable<MenuOption> GeodeRows()
        {
            yield return Toggle(GeodeHold, "Hold to open",
                "At Clint's, hold the button down on a geode stack in your bag, or pick the stack up and hold the button down on the anvil: they crack one after another. "
                + "Each one costs the normal price. Stops when you let go, run out of geodes or money, or your bag is full.",
                "geode clint crack open hold auto blacksmith omni mystery box", icon: IconOr("geode", "hammer"));
            yield return Slider(GeodePrice, "Geode price", 0, 20, GeodeCost / GeodePriceStep, v => v == 0 ? "Free" : $"{v * GeodePriceStep}g",
                "What Clint charges to crack one geode, at his counter and by mail. The game's price is 25g. Free shopping makes it free.",
                "geode clint price cost money mail crack", hostOnly: true, icon: IconOr("geodeprice", "pricetag"), available: () => this.IsPatched(PatchGeodeCost));
            yield return Slider(GeodeSpeed, "Geode animation speed", 1, 5, 1, v => GeodeSpeedNames[Math.Clamp(v, 1, 5) - 1],
                "Speeds up Clint's hammer and the crack. You still see what came out.",
                "geode clint animation speed fast hammer", icon: "speed", available: () => this.IsPatched(PatchGeodeSpeed));
        }

        /// <summary>A proposed icon if its png exists, else an existing stand-in.</summary>
        private static string IconOr(string wanted, string fallback) => Mod.Icons.ContainsKey(wanted) ? wanted : fallback;
    }
}
