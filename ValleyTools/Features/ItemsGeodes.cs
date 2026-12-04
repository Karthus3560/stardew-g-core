using System;
using System.Collections.Generic;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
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

        private bool geodeWasDown;
        private int geodePressSlot = -1;
        private int geodeHeldTicks;
        private bool geodeChained;
        private bool geodeStopped;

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
                this.geodeHeldTicks = 0;
                this.geodeChained = false;
                this.geodeStopped = false;
            }
            else if (down && this.geodePressSlot >= 0 && !this.geodeStopped)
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
                if (this.geodeChained)
                    this.ReturnHeldGeodes(menu);
                this.geodePressSlot = -1;
                this.geodeChained = false;
            }

            this.geodeWasDown = down;
        }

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
            yield return new HeaderOption("Geodes");
            yield return Toggle(GeodeHold, "Hold to open",
                "At Clint's, hold the button on a geode stack in your bag to crack them one after another. "
                + "Each one costs the normal price. Stops when you let go, run out of geodes or money, or your bag is full.",
                "geode clint crack open hold auto blacksmith omni mystery box", icon: IconOr("geode", "hammer"));
            yield return Slider(GeodeSpeed, "Geode animation speed", 1, 5, 1, v => GeodeSpeedNames[Math.Clamp(v, 1, 5) - 1],
                "Speeds up Clint's hammer and the crack. You still see what came out.",
                "geode clint animation speed fast hammer", icon: "speed", available: () => this.IsPatched(PatchGeodeSpeed));
        }

        /// <summary>A proposed icon if its png exists, else an existing stand-in.</summary>
        private static string IconOr(string wanted, string fallback) => Mod.Icons.ContainsKey(wanted) ? wanted : fallback;
    }
}
