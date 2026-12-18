using System;
using System.Collections.Generic;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace ValleyTools.Framework
{
    /// <summary>
    /// Draws G-Core's extra buttons as part of the game's own menu instead of on top of it: the side buttons right after the game
    /// menu's frame, the backpack buttons right after the backpack slots. Tooltips, held items and other mods' overlays are drawn
    /// later, so they always end up above. Also notes where tooltips were drawn this frame, so the item card can stay clear of them.
    /// </summary>
    internal static class SideOverlay
    {
        /// <summary>Runs right after the game menu's background and frame, before its tabs, page and tooltips.</summary>
        public static Action<SpriteBatch, GameMenu>? AfterFrame;

        /// <summary>Runs right after a backpack grid's slots are drawn, before the menu's tooltips and the held item.</summary>
        public static event Action<SpriteBatch, InventoryMenu>? AfterGrid;

        /// <summary>Everywhere a tooltip was drawn this frame (UI pixels).</summary>
        public static readonly List<Rectangle> Tooltips = new();

        private static IMonitor monitor = null!;
        private static GameMenu? drawing;
        private static int inTooltip;

        public static void Init(IModHelper helper, IMonitor log, Harmony harmony)
        {
            monitor = log;
            helper.Events.Display.Rendering += (_, _) =>
            {
                Tooltips.Clear();
                inTooltip = 0;
                drawing = null;
            };
            Try("side buttons", () =>
            {
                harmony.Patch(AccessTools.DeclaredMethod(typeof(GameMenu), nameof(GameMenu.draw), new[] { typeof(SpriteBatch) }),
                    prefix: new HarmonyMethod(typeof(SideOverlay), nameof(GameMenu_Prefix)),
                    finalizer: new HarmonyMethod(typeof(SideOverlay), nameof(GameMenu_Finalizer)));
                // the first call inside GameMenu.draw is the menu's own frame
                foreach (var method in AccessTools.GetDeclaredMethods(typeof(Game1)))
                    if (method.Name == nameof(Game1.drawDialogueBox) && method.GetParameters().Length > 5)
                        harmony.Patch(method, postfix: new HarmonyMethod(typeof(SideOverlay), nameof(Frame_Postfix)));
            });
            Try("backpack buttons", () => harmony.Patch(
                AccessTools.DeclaredMethod(typeof(InventoryMenu), nameof(InventoryMenu.draw), new[] { typeof(SpriteBatch), typeof(int), typeof(int), typeof(int) }),
                postfix: new HarmonyMethod(typeof(SideOverlay), nameof(Grid_Postfix))));
            Try("tooltip spots", () =>
            {
                foreach (var method in AccessTools.GetDeclaredMethods(typeof(IClickableMenu)))
                {
                    var args = method.GetParameters();
                    if (method.Name == nameof(IClickableMenu.drawHoverText) && args.Length > 2 && args[1].ParameterType == typeof(System.Text.StringBuilder))
                        harmony.Patch(method, prefix: new HarmonyMethod(typeof(SideOverlay), nameof(Hover_Prefix)), finalizer: new HarmonyMethod(typeof(SideOverlay), nameof(Hover_Finalizer)));
                    else if (method.Name == nameof(IClickableMenu.drawTextureBox) && args.Length > 8)
                        harmony.Patch(method, prefix: new HarmonyMethod(typeof(SideOverlay), nameof(Box_Prefix)));
                }
            });
        }

        private static void Try(string what, Action patch)
        {
            try
            {
                patch();
            }
            catch (Exception ex)
            {
                monitor.Log($"G-Core's {what} couldn't hook into the game's menus, so they stay hidden.\n{ex}", LogLevel.Warn);
            }
        }

        private static void GameMenu_Prefix(GameMenu __instance) => drawing = __instance.invisible ? null : __instance;

        private static void GameMenu_Finalizer() => drawing = null;

        private static void Frame_Postfix()
        {
            var menu = drawing;
            if (menu == null)
                return;
            drawing = null;
            try
            {
                AfterFrame?.Invoke(Game1.spriteBatch, menu);
            }
            catch (Exception ex)
            {
                monitor.LogOnce($"The side buttons hit an error: {ex}", LogLevel.Warn);
            }
        }

        private static void Grid_Postfix(InventoryMenu __instance, SpriteBatch b)
        {
            try
            {
                AfterGrid?.Invoke(b, __instance);
            }
            catch (Exception ex)
            {
                monitor.LogOnce($"The backpack buttons hit an error: {ex}", LogLevel.Warn);
            }
        }

        private static void Hover_Prefix() => inTooltip++;

        private static void Hover_Finalizer() => inTooltip = Math.Max(0, inTooltip - 1);

        private static void Box_Prefix(int x, int y, int width, int height)
        {
            if (inTooltip > 0)
                Tooltips.Add(new Rectangle(x, y, width, height));
        }
    }
}
