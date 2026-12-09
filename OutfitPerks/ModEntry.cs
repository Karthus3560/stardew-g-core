using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;

namespace OutfitPerks
{
    internal sealed class ModConfig
    {
        public bool Enabled { get; set; } = true;
        /// <summary>Get and Wear buttons on the Wardrobe cards in Stardew G-Core.</summary>
        public bool Buttons { get; set; } = true;
    }

    /// <summary>
    /// Pants, skirts and shorts give a perk while worn; a matching shirt and hat each add the set's bonus.
    /// Works alone (a buff by the clock and a tooltip on the items). With Stardew G-Core it adds a grid of every outfit
    /// to the F7 menu; with Fear and Hunger the perks also slow hunger, thirst and fear.
    /// </summary>
    internal sealed class ModEntry : Mod
    {
        private const string BuffId = "K4rthus.OutfitPerks/Outfit";
        private const string Source = "K4rthus.OutfitPerks";

        private ModConfig config = new();
        private IFearAndHungerApi? fear;
        private string applied = "";
        private List<string> pants = new();
        private readonly Dictionary<string, Texture2D?> icons = new();

        private bool Needs => this.fear != null;

        public override void Entry(IModHelper helper)
        {
            Tr.Init(helper);
            Tr.Changed += () =>
            {
                this.sewing = null;
                this.applied = ""; // rebuild the buff with the new language
            };
            this.config = helper.ReadConfig<ModConfig>();
            helper.Events.GameLoop.GameLaunched += this.OnGameLaunched;
            helper.Events.GameLoop.UpdateTicked += this.OnUpdateTicked;
            helper.Events.GameLoop.ReturnedToTitle += (_, _) => this.applied = "";
            helper.Events.Display.RenderedActiveMenu += (_, e) => this.Safe(() => this.DrawTooltip(e.SpriteBatch, HoveredInMenu()));
            helper.Events.Display.RenderedHud += (_, e) =>
            {
                if (Game1.activeClickableMenu == null)
                    this.Safe(() => this.DrawTooltip(e.SpriteBatch, Game1.onScreenMenus.OfType<Toolbar>().FirstOrDefault()?.hoverItem));
            };
        }

        private void Safe(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                this.Monitor.LogOnce($"Outfit Perks drawing failed: {ex}", LogLevel.Warn);
            }
        }

        /************ setup ************/

        private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
        {
            var registry = this.Helper.ModRegistry;
            try
            {
                if (registry.IsLoaded("K4rthus.FearAndHunger"))
                    this.fear = registry.GetApi<IFearAndHungerApi>("K4rthus.FearAndHunger");
            }
            catch (Exception ex)
            {
                this.Monitor.Log($"Fear and Hunger is installed but too old for outfit perks (needs 1.0.2): {ex.Message}", LogLevel.Info);
            }

            try
            {
                this.pants = DataLoader.Pants(Game1.content).Keys
                    .Where(id => ItemRegistry.GetData("(P)" + id) != null)
                    .OrderBy(id => Outfits.For(id).HasSet ? 0 : 1)
                    .ThenBy(id => ItemRegistry.GetData("(P)" + id).DisplayName, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
            }
            catch (Exception ex)
            {
                this.Monitor.Log($"Couldn't read the game's pants list: {ex.Message}", LogLevel.Warn);
            }

            this.BuildLists();

            try
            {
                var gmcm = registry.GetApi<IGenericModConfigMenuApi>("spacechase0.GenericModConfigMenu");
                if (gmcm != null)
                {
                    gmcm.Register(this.ModManifest, () => this.config = new ModConfig(), () => this.Helper.WriteConfig(this.config));
                    gmcm.AddBoolOption(this.ModManifest, () => this.config.Enabled, v => this.config.Enabled = v, () => Tr.T("Outfit perks"),
                        () => Tr.T("Pants, skirts and shorts give a perk while you wear them; a matching shirt and hat add more."));
                }
            }
            catch (Exception ex)
            {
                this.Monitor.Log($"Couldn't add the Generic Mod Config Menu page: {ex.Message}", LogLevel.Trace);
            }

            try
            {
                var gcore = registry.GetApi<IStardewGCoreApi>("K4rthus.StardewGCore");
                if (gcore != null)
                    this.RegisterGCore(gcore);
            }
            catch (Exception ex)
            {
                this.Monitor.Log($"Stardew G-Core is installed but too old to show the outfit grid (needs 1.2.0): {ex.Message}", LogLevel.Info);
            }
        }

        /************ what you wear ************/

        private static (Outfit? Outfit, int Pieces, Clothing? Pants) Worn()
        {
            var player = Game1.player;
            var pants = player?.pantsItem.Value;
            if (pants == null)
                return (null, 0, null);
            var outfit = Outfits.For(pants.ItemId);
            int pieces = 0;
            if (outfit.HasSet)
            {
                if (player!.shirtItem.Value is { } shirt && outfit.Shirts.Contains(shirt.ItemId))
                    pieces++;
                if (player.hat.Value is { } hat && outfit.Hats.Contains(hat.ItemId))
                    pieces++;
            }
            return (outfit, pieces, pants);
        }

        private string Status()
        {
            if (!this.config.Enabled)
                return Tr.T("Outfit perks are turned off.");
            var (outfit, pieces, pants) = Worn();
            if (outfit == null || pants == null)
                return Tr.T("You aren't wearing any pants. Click an outfit below to get it.");
            string perks = outfit.Base.Plus(outfit.Piece, pieces).Text(this.Needs);
            return outfit.HasSet
                ? Tr.T("Wearing {{item}} ({{set}} set {{count}}/3): {{perks}}", new { item = pants.DisplayName, set = outfit.SetTitle, count = pieces + 1, perks })
                : Tr.T("Wearing {{item}}: {{perks}}", new { item = pants.DisplayName, perks });
        }

        private void OnUpdateTicked(object? sender, UpdateTickedEventArgs e)
        {
            if (!Context.IsWorldReady || !e.IsMultipleOf(30))
                return;
            var player = Game1.player;
            var (outfit, pieces, pants) = Worn();
            bool on = this.config.Enabled && outfit != null && pants != null;
            string key = on ? $"{pants!.ItemId}|{pieces}|{this.Needs}" : "";

            if (key == this.applied && (!on || player.hasBuff(BuffId)))
                return;
            this.applied = key;

            if (!on)
            {
                if (player.hasBuff(BuffId))
                    player.buffs.Remove(BuffId);
                this.fear?.SetDrainMultipliers(Source, 1, 1, 1);
                return;
            }

            var perk = outfit!.Base.Plus(outfit.Piece, pieces);
            string needs = this.Needs ? Perk.Of(perk.Parts(true).Where(p => Perk.IsNeed(p.Stat)).ToArray()).Text(true) : "";
            string title = outfit.HasSet && pieces > 0
                ? Tr.T("{{set}} set ({{count}}/3)", new { set = outfit.SetTitle, count = pieces + 1 })
                : pants!.DisplayName;
            var (texture, index) = BuffIcon(pants!);
            player.buffs.Remove(BuffId);
            player.applyBuff(new Buff(
                id: BuffId,
                source: "Outfit Perks",
                displaySource: pants!.DisplayName,
                duration: Buff.ENDLESS,
                iconTexture: texture,
                iconSheetIndex: index,
                effects: perk.Effects(),
                isDebuff: false,
                displayName: title,
                description: needs.Length > 0 ? needs : null));
            this.fear?.SetDrainMultipliers(Source, 1 - perk[Stat.Hunger] / 100f, 1 - perk[Stat.Thirst] / 100f, 1 - perk[Stat.Fear] / 100f);
        }

        /// <summary>The pants' own sprite as the buff icon (the buff bar reads 16x16 tiles from a sheet).</summary>
        private static (Texture2D?, int) BuffIcon(Item item)
        {
            try
            {
                var data = ItemRegistry.GetDataOrErrorItem(item.QualifiedItemId);
                var tex = data.GetTexture();
                var src = data.GetSourceRect();
                if (tex != null && src.Width == 16 && src.Height == 16 && src.X % 16 == 0 && src.Y % 16 == 0)
                    return (tex, src.Y / 16 * (tex.Width / 16) + src.X / 16);
            }
            catch
            {
                // the default icon will do
            }
            return (null, -1);
        }

        /************ drawing pieces ************/

        private Texture2D? Icon(string name)
        {
            if (!this.icons.TryGetValue(name, out var tex))
            {
                try
                {
                    tex = this.Helper.ModContent.Load<Texture2D>($"assets/{name}.png");
                }
                catch
                {
                    tex = null;
                }
                this.icons[name] = tex;
            }
            return tex;
        }

        /// <summary>The game's own buff icon for a stat, or ours for hunger, thirst and fear.</summary>
        private void DrawStatIcon(SpriteBatch b, Stat stat, int x, int y, int size)
        {
            string? own = stat switch { Stat.Hunger => "hunger", Stat.Thirst => "thirst", Stat.Fear => "sanity", _ => null };
            if (own != null)
            {
                if (this.Icon(own) is { } tex)
                    b.Draw(tex, new Rectangle(x, y, size, size), Color.White);
                return;
            }
            int index = stat switch
            {
                Stat.Farming => 0,
                Stat.Fishing => 1,
                Stat.Mining => 2,
                Stat.Luck => 4,
                Stat.Foraging => 5,
                Stat.Energy => 16,
                Stat.Magnet => 8,
                Stat.Speed => 9,
                Stat.Defense => 10,
                _ => 11,
            };
            b.Draw(Game1.buffsIcons, new Rectangle(x, y, size, size), Game1.getSourceRectForStandardTileSheet(Game1.buffsIcons, index, 16, 16), Color.White);
        }

        private const int ChipIcon = 24;

        private static int ChipWidth(Stat stat, float value)
            => ChipIcon + 4 + (int)Game1.smallFont.MeasureString(Perk.Format(stat, value)).X + 12;

        private int ChipsWidth(Perk perk) => perk.Parts(this.Needs).Sum(p => ChipWidth(p.Stat, p.Value));

        /// <summary>Icon + number for each stat, wrapping inside the width. Returns the y under the last line.</summary>
        private int DrawChips(SpriteBatch b, Perk perk, int x, int y, int width, int maxLines = 2)
        {
            int cx = x, line = 1;
            foreach (var (stat, value) in perk.Parts(this.Needs))
            {
                int w = ChipWidth(stat, value);
                if (cx + w > x + width && cx > x)
                {
                    if (++line > maxLines)
                        break;
                    cx = x;
                    y += 26;
                }
                this.DrawStatIcon(b, stat, cx, y, ChipIcon);
                var colour = Perk.IsNeed(stat) ? new Color(120, 60, 20) : new Color(30, 100, 40);
                Utility.drawTextWithShadow(b, Perk.Format(stat, value), Game1.smallFont, new Vector2(cx + ChipIcon + 4, y), colour);
                cx += w;
            }
            return y + 28;
        }


        private static readonly Dictionary<string, Item?> ItemCache = new();

        /// <summary>Draw an item the way the game draws it in menus (dye colours and layered sprites included), fitted in a box.</summary>
        private static void DrawItem(SpriteBatch b, string qualifiedId, Rectangle box, float alpha = 1f)
        {
            if (!ItemCache.TryGetValue(qualifiedId, out var item))
            {
                try
                {
                    item = ItemRegistry.GetData(qualifiedId) != null ? ItemRegistry.Create(qualifiedId) : null;
                }
                catch
                {
                    item = null;
                }
                ItemCache[qualifiedId] = item;
            }
            if (item == null)
                return;
            // the game's menu size: clothes come out 32px (8px sprites x4), hats 80px (20px x4), everything else 64px
            float drawn = item switch { Clothing => 40f, Hat => 54f, _ => 64f };
            float scale = Math.Min(box.Width, box.Height) / drawn;
            var location = new Vector2(box.Center.X - 32, box.Center.Y - 32);
            item.drawInMenu(b, location, scale, alpha, 0.9f, StackDrawType.Hide, Color.White, false);
        }

        private static string Fit(string text, int width)
        {
            var font = Game1.smallFont;
            if (font.MeasureString(text).X <= width)
                return text;
            if (width < font.MeasureString("M...").X)
                return "";
            while (text.Length > 1 && font.MeasureString(text + "...").X > width)
                text = text[..^1];
            return text.TrimEnd() + "...";
        }

        private static string NameOf(string qualifiedId) => ItemRegistry.GetData(qualifiedId)?.DisplayName ?? qualifiedId;

        /************ the Wardrobe page (inside Stardew G-Core) ************/

        private enum Tab { Pants, Shirts, Hats }

        private const int Columns = 2;
        private const int CardHeight = 156;
        private const int Gap = 10;

        private Tab tab = Tab.Pants;
        private IStardewGCoreApi? gcore;
        private List<string> shirts = new();
        private List<string> hats = new();
        private Dictionary<string, string>? sewing;
        /// <summary>Where each card row was last drawn, for clicks and hovers.</summary>
        private readonly Dictionary<int, Rectangle> rowAreas = new();

        /// <summary>Qualified ids on the open tab.</summary>
        private List<string> TabItems => this.tab switch
        {
            Tab.Shirts => this.shirts,
            Tab.Hats => this.hats,
            _ => this.pants.Select(id => "(P)" + id).ToList(),
        };

        private List<string>? tabCache;
        private Tab tabCacheFor;

        private List<string> Items()
        {
            if (this.tabCache == null || this.tabCacheFor != this.tab)
            {
                this.tabCache = this.TabItems;
                this.tabCacheFor = this.tab;
            }
            return this.tabCache;
        }

        private void RegisterGCore(IStardewGCoreApi api)
        {
            this.gcore = api;
            var m = this.ModManifest;
            // G-Core takes plain strings here, so these follow the language the game had at launch
            string hint = Tr.T("Pants, skirts and shorts give a perk while you wear them; a matching shirt and hat add more.");
            string buttonsHint = Tr.T("Show buttons on each card that give you the item or put it on. Turn off to only browse.");
            // the add-on name is the mod's name and stays as is
            api.RegisterAddon(m, "Outfit Perks", Tr.T("Clothes that do something: every pair of pants has a perk, and a set with the right shirt and hat."),
                () => this.Icon("wardrobe"), () => this.Helper.WriteConfig(this.config));
            api.AddTitleToggle(m, Tr.T("Outfit perks"), hint, () => this.config.Enabled, v => this.config.Enabled = v, () => this.Icon("wardrobe"));
            api.AddTitleToggle(m, Tr.T("Wardrobe: Get and Wear buttons"), buttonsHint,
                () => this.config.Buttons, v => this.config.Buttons = v, null);

            api.AddGamePage(m, Tr.T("Wardrobe"), "");
            api.AddGameToggle(m, Tr.T("Outfit perks"), hint, () => this.config.Enabled, v =>
            {
                this.config.Enabled = v;
                this.Helper.WriteConfig(this.config);
            }, () => this.Icon("wardrobe"));
            api.AddGameToggle(m, Tr.T("Get and Wear buttons"), buttonsHint,
                () => this.config.Buttons, v =>
                {
                    this.config.Buttons = v;
                    this.Helper.WriteConfig(this.config);
                }, null);
            api.AddGameText(m, this.Status);
            api.AddGameCustom(m, 72, this.DrawTabs, this.ClickTabs, this.HoverTabs);
            api.AddGameCustomList(m, () => (this.Items().Count + Columns - 1) / Columns, CardHeight + Gap,
                this.DrawCardRow, this.ClickCardRow, this.HoverCardRow);
        }

        private void BuildLists()
        {
            var shirtSet = new List<string>();
            var hatSet = new List<string>();
            foreach (string id in this.pants)
            {
                var outfit = Outfits.For(id);
                if (!outfit.HasSet)
                    continue;
                shirtSet.AddRange(outfit.Shirts.Select(s => "(S)" + s));
                hatSet.AddRange(outfit.Hats.Select(h => "(H)" + h));
            }
            List<string> Sorted(IEnumerable<string> ids) => ids.Distinct().Where(q => ItemRegistry.GetData(q) != null)
                .OrderBy(q => NameOf(q), StringComparer.CurrentCultureIgnoreCase).ToList();
            this.shirts = Sorted(shirtSet);
            this.hats = Sorted(hatSet);
        }

        /************ tabs ************/

        private static readonly (Tab Tab, string Icon)[] Tabs =
        {
            (Tab.Pants, "(P)0"),
            (Tab.Shirts, "(S)1000"),
            (Tab.Hats, "(H)4"),
        };

        private string TabLabel(Tab t) => t switch
        {
            Tab.Shirts => Tr.T("Shirts ({{count}})", new { count = this.shirts.Count }),
            Tab.Hats => Tr.T("Hats ({{count}})", new { count = this.hats.Count }),
            _ => Tr.T("Pants ({{count}})", new { count = this.pants.Count }),
        };

        private Rectangle TabRect(Rectangle area, int i)
        {
            int w = Math.Min(230, (area.Width - 2 * Gap) / 3);
            return new Rectangle(area.X + i * (w + Gap), area.Y + 6, w, area.Height - 12);
        }

        private void DrawTabs(SpriteBatch b, Rectangle area, Point mouse)
        {
            this.tabsArea = area;
            for (int i = 0; i < Tabs.Length; i++)
            {
                var r = this.TabRect(area, i);
                bool on = Tabs[i].Tab == this.tab;
                bool hover = r.Contains(mouse);
                var tint = on ? Color.White : hover ? new Color(255, 235, 200) : new Color(205, 185, 160);
                IClickableMenu.drawTextureBox(b, Game1.mouseCursors, new Rectangle(432, 439, 9, 9), r.X, r.Y, r.Width, r.Height, tint, 4f, false);
                DrawItem(b, Tabs[i].Icon, new Rectangle(r.X + 12, r.Y + (r.Height - 40) / 2, 40, 40), on ? 1f : 0.7f);
                string text = Fit(this.TabLabel(Tabs[i].Tab), r.Right - 12 - (r.X + 62));
                var size = Game1.smallFont.MeasureString(text);
                Utility.drawTextWithShadow(b, text, Game1.smallFont, new Vector2(r.X + 62, r.Y + (r.Height - size.Y) / 2 + 2), on ? Game1.textColor : Game1.textColor * 0.7f);
            }
        }

        private Rectangle tabsArea;

        private void ClickTabs(int x, int y)
        {
            for (int i = 0; i < Tabs.Length; i++)
            {
                if (!this.TabRect(this.tabsArea, i).Contains(x, y) || Tabs[i].Tab == this.tab)
                    continue;
                this.tab = Tabs[i].Tab;
                this.rowAreas.Clear();
                Game1.playSound("smallSelect");
                this.gcore?.RefreshGameMenu();
                return;
            }
        }

        private string? HoverTabs(int x, int y)
        {
            for (int i = 0; i < Tabs.Length; i++)
                if (this.TabRect(this.tabsArea, i).Contains(x, y))
                    return Tabs[i].Tab switch
                    {
                        Tab.Pants => Tr.T("Every pair of pants, skirt and shorts, and the perk it gives."),
                        Tab.Shirts => Tr.T("Shirts that belong to a set. Wear one with its pants for the set bonus."),
                        _ => Tr.T("Hats that belong to a set. Wear one with its pants for the set bonus."),
                    };
            return null;
        }

        /************ cards ************/

        private static Rectangle CardRect(Rectangle area, int column)
        {
            int width = (area.Width - Gap * (Columns - 1)) / Columns;
            return new Rectangle(area.X + column * (width + Gap), area.Y, width, CardHeight);
        }

        private Rectangle[] Buttons(Rectangle card)
        {
            if (!this.config.Buttons)
                return Array.Empty<Rectangle>();
            int h = 40, y = card.Y + 16;
            // sized to the (translated) label, but never wider than a fifth of the card each; longer labels are cut
            int max = Math.Max(60, card.Width / 5);
            int wearW = Math.Min(max, (int)Game1.smallFont.MeasureString(Tr.T("Wear")).X + 28);
            int getW = Math.Min(max, (int)Game1.smallFont.MeasureString(Tr.T("Get")).X + 28);
            var wear = new Rectangle(card.Right - 16 - wearW, y, wearW, h);
            var get = new Rectangle(wear.X - 8 - getW, y, getW, h);
            return new[] { get, wear };
        }

        private (string Id, Rectangle Card)? CardAt(int row, int x, int y)
        {
            if (!this.rowAreas.TryGetValue(row, out var area))
                return null;
            var items = this.Items();
            for (int c = 0; c < Columns; c++)
            {
                int index = row * Columns + c;
                if (index >= items.Count)
                    break;
                var card = CardRect(area, c);
                if (card.Contains(x, y))
                    return (items[index], card);
            }
            return null;
        }

        private void DrawCardRow(int row, SpriteBatch b, Rectangle area, Point mouse)
        {
            this.rowAreas[row] = area;
            var items = this.Items();
            for (int c = 0; c < Columns; c++)
            {
                int index = row * Columns + c;
                if (index < items.Count)
                    this.DrawCard(b, CardRect(area, c), items[index], mouse);
            }
        }

        private static bool IsWorn(string qualifiedId)
        {
            var p = Game1.player;
            Item? worn = qualifiedId[..3] switch { "(P)" => p.pantsItem.Value, "(S)" => p.shirtItem.Value, "(H)" => p.hat.Value, _ => null };
            return worn?.QualifiedItemId == qualifiedId;
        }

        private void DrawCard(SpriteBatch b, Rectangle card, string qid, Point mouse)
        {
            bool worn = IsWorn(qid);
            bool hover = card.Contains(mouse);
            var tint = worn ? new Color(205, 245, 175) : hover ? new Color(255, 245, 225) : Color.White;
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60), card.X, card.Y, card.Width, card.Height, tint, 1f, false);

            // the item in an inventory slot
            var slot = new Rectangle(card.X + 18, card.Y + 18, 76, 76);
            b.Draw(Game1.menuTexture, slot, Game1.getSourceRectForStandardTileSheet(Game1.menuTexture, 10), Color.White);
            DrawItem(b, qid, new Rectangle(slot.X + 8, slot.Y + 8, 60, 60));

            var buttons = this.Buttons(card);
            int tx = slot.Right + 16;
            int textRight = (buttons.Length > 0 ? buttons[0].X - 10 : card.Right - 18);
            string name = Fit(NameOf(qid), textRight - tx);
            Utility.drawTextWithShadow(b, name, Game1.smallFont, new Vector2(tx, card.Y + 20), Game1.textColor);
            if (worn)
            {
                // a small green "Wearing" after the name, when it fits
                float nameW = Game1.smallFont.MeasureString(name).X;
                const float small = 0.75f;
                string wearing = Tr.T("Wearing");
                float tagW = Game1.smallFont.MeasureString(wearing).X * small;
                if (tx + nameW + 10 + tagW <= textRight)
                    Utility.drawTextWithShadow(b, wearing, Game1.smallFont, new Vector2(tx + nameW + 10, card.Y + 25), new Color(30, 110, 30), small);
            }

            // what it gives
            string kind = qid[..3];
            Outfit? outfit = null;
            string? pantsId = null;
            if (kind == "(P)")
            {
                pantsId = qid[3..];
                outfit = Outfits.For(pantsId);
            }
            else
            {
                var set = Outfits.SetsWith(qid[3..], hat: kind == "(H)").FirstOrDefault();
                if (set.Outfit != null)
                {
                    outfit = set.Outfit;
                    pantsId = set.PantsId;
                }
            }
            int chipsY = card.Y + 52;
            int chipsRight = card.Right - 18;
            if (outfit != null)
                this.DrawChips(b, kind == "(P)" ? outfit.Base : outfit.Piece!, tx, chipsY, chipsRight - tx, maxLines: 2);

            for (int i = 0; i < buttons.Length; i++)
            {
                var r = buttons[i];
                bool over = r.Contains(mouse);
                IClickableMenu.drawTextureBox(b, Game1.mouseCursors, new Rectangle(432, 439, 9, 9), r.X, r.Y, r.Width, r.Height, over ? Color.Wheat : Color.White, 4f, false);
                string label = Fit(i == 0 ? Tr.T("Get") : Tr.T("Wear"), r.Width - 12);
                var size = Game1.smallFont.MeasureString(label);
                Utility.drawTextWithShadow(b, label, Game1.smallFont, new Vector2(r.X + (r.Width - size.X) / 2, r.Y + (r.Height - size.Y) / 2 + 3), Game1.textColor);
            }

            // the bottom strip: the set
            int lineY = card.Bottom - 54;
            b.Draw(Game1.staminaRect, new Rectangle(card.X + 18, lineY, card.Width - 36, 2), new Color(150, 90, 40) * 0.35f);
            int sy = lineY + 10;
            int sx = card.X + 20;
            if (outfit == null || !outfit.HasSet || pantsId == null)
            {
                Utility.drawTextWithShadow(b, Fit(Tr.T("No set"), card.Right - 18 - sx), Game1.smallFont, new Vector2(sx, sy + 4), Game1.textColor * 0.5f);
                return;
            }
            var player = Game1.player;
            int right = card.Right - 18;
            if (kind == "(P)")
            {
                bool wearing = worn;
                bool shirtOn = wearing && player.shirtItem.Value is { } s && outfit.Shirts.Contains(s.ItemId);
                bool hatOn = wearing && player.hat.Value is { } h && outfit.Hats.Contains(h.ItemId);
                // the set name may be cut, but always leaves room for the shirt and hat pictures
                string label = Fit(Tr.T("{{set}} set", new { set = outfit.SetTitle }), right - sx - 10 - 86);
                Utility.drawTextWithShadow(b, label, Game1.smallFont, new Vector2(sx, sy + 4), new Color(110, 70, 30));
                sx += (int)Game1.smallFont.MeasureString(label).X + 10;
                DrawItem(b, "(S)" + (shirtOn ? player.shirtItem.Value.ItemId : outfit.Shirts[0]), new Rectangle(sx, sy, 36, 36), shirtOn ? 1f : 0.85f);
                sx += 40;
                DrawItem(b, "(H)" + (hatOn ? player.hat.Value.ItemId : outfit.Hats[0]), new Rectangle(sx, sy, 36, 36), hatOn ? 1f : 0.85f);
                sx += 46;
                // "each" and the chips only when at least the first chip fits after them
                string each = Tr.T("each");
                int eachW = (int)Game1.smallFont.MeasureString(each).X + 8;
                var first = outfit.Piece!.Parts(this.Needs).FirstOrDefault();
                int firstW = first.Value != 0 ? ChipWidth(first.Stat, first.Value) - 12 : 0;
                if (sx + eachW + firstW <= right)
                {
                    Utility.drawTextWithShadow(b, each, Game1.smallFont, new Vector2(sx, sy + 4), Game1.textColor * 0.7f);
                    sx += eachW;
                    this.DrawChips(b, outfit.Piece!, sx, sy + 4, right - sx, maxLines: 1);
                }
                else if (sx + firstW <= right)
                    this.DrawChips(b, outfit.Piece!, sx, sy + 4, right - sx, maxLines: 1);
            }
            else
            {
                // the label may be cut, but always leaves room for the pants picture
                string label = Fit(Tr.T("{{set}} set, with", new { set = outfit.SetTitle }), right - sx - 10 - 44);
                Utility.drawTextWithShadow(b, label, Game1.smallFont, new Vector2(sx, sy + 4), new Color(110, 70, 30));
                sx += (int)Game1.smallFont.MeasureString(label).X + 10;
                DrawItem(b, "(P)" + pantsId, new Rectangle(sx, sy, 36, 36));
                sx += 44;
                Utility.drawTextWithShadow(b, Fit(NameOf("(P)" + pantsId), card.Right - 18 - sx), Game1.smallFont, new Vector2(sx, sy + 4), Game1.textColor);
            }
        }

        private void ClickCardRow(int row, int x, int y)
        {
            if (this.CardAt(row, x, y) is not { } hit)
                return;
            var buttons = this.Buttons(hit.Card);
            if (buttons.Length == 2 && buttons[0].Contains(x, y))
                Give(hit.Id);
            else if (buttons.Length == 2 && buttons[1].Contains(x, y))
                Wear(hit.Id);
        }

        private static void Give(string qid)
        {
            var item = ItemRegistry.Create(qid);
            if (Game1.player.addItemToInventoryBool(item))
                Game1.playSound("coin");
            else
                Game1.addHUDMessage(new HUDMessage(Tr.T("Your bag is full."), HUDMessage.error_type));
        }

        /// <summary>Put it on; what you wore goes to your bag (or the ground when the bag is full).</summary>
        private void Wear(string qid)
        {
            if (IsWorn(qid))
                return;
            var player = Game1.player;
            Item? old = null;
            var item = ItemRegistry.Create(qid);
            switch (qid[..3])
            {
                case "(P)" when item is Clothing pants:
                    old = player.Equip(pants, player.pantsItem);
                    break;
                case "(S)" when item is Clothing shirt:
                    old = player.Equip(shirt, player.shirtItem);
                    break;
                case "(H)" when item is Hat hat:
                    old = player.Equip(hat, player.hat);
                    break;
                default:
                    return;
            }
            if (old != null && !player.addItemToInventoryBool(old))
                Game1.createItemDebris(old, player.getStandingPosition(), player.FacingDirection);
            Game1.playSound("dwop");
            this.applied = "";
        }

        private string? HoverCardRow(int row, int x, int y)
        {
            if (this.CardAt(row, x, y) is not { } hit)
                return null;
            var buttons = this.Buttons(hit.Card);
            if (buttons.Length == 2 && buttons[0].Contains(x, y))
                return Tr.T("Put one in your bag.");
            if (buttons.Length == 2 && buttons[1].Contains(x, y))
                return Tr.T("Put it on now. What you're wearing goes to your bag.");

            string qid = hit.Id;
            string kind = qid[..3];
            var lines = new List<string> { NameOf(qid) };
            if (kind == "(P)")
            {
                var outfit = Outfits.For(qid[3..]);
                lines.Add(Tr.T("While worn: {{perks}}", new { perks = outfit.Base.Text(this.Needs) }));
                if (outfit.HasSet)
                {
                    lines.Add("");
                    lines.Add(Tr.T("{{set}} set: each matching piece adds {{perks}}.", new { set = outfit.SetTitle, perks = outfit.Piece!.Text(this.Needs) }));
                    lines.Add(Tr.T("Shirts: {{list}}", new { list = string.Join(", ", outfit.Shirts.Select(s => NameOf("(S)" + s)).Distinct()) }));
                    lines.Add(Tr.T("Hats: {{list}}", new { list = string.Join(", ", outfit.Hats.Select(h => NameOf("(H)" + h)).Distinct()) }));
                }
            }
            else
            {
                foreach (var (pantsId, outfit) in Outfits.SetsWith(qid[3..], hat: kind == "(H)"))
                    lines.Add(Tr.T("{{set}} set with {{pants}}: {{perks}}", new { set = outfit.SetTitle, pants = NameOf("(P)" + pantsId), perks = outfit.Piece!.Text(this.Needs) }));
            }
            if (this.SewingFor(qid) is { } recipe)
            {
                lines.Add("");
                lines.Add(Tr.T("Sew it at Emily's sewing machine: {{recipe}}", new { recipe }));
            }
            return string.Join("\n", lines);
        }

        /// <summary>"Cloth + Ginger" for an item made at the sewing machine, else null.</summary>
        private string? SewingFor(string qid)
        {
            if (this.sewing == null)
            {
                this.sewing = new Dictionary<string, string>();
                try
                {
                    // "item_ginger" or "id_(o)248" tags name an object: show its name as the game has it in the player's language
                    var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (string objectId in Game1.objectData.Keys)
                    {
                        try
                        {
                            string? display = ItemRegistry.GetData("(O)" + objectId)?.DisplayName;
                            if (string.IsNullOrWhiteSpace(display))
                                continue;
                            foreach (string tag in ItemContextTagManager.GetBaseContextTags("(O)" + objectId))
                                if (tag.StartsWith("item_", StringComparison.Ordinal) || tag.StartsWith("id_", StringComparison.Ordinal))
                                    names.TryAdd(tag, display);
                        }
                        catch
                        {
                            // skip a broken item
                        }
                    }
                    var info = System.Globalization.CultureInfo.InvariantCulture.TextInfo;
                    string Tag(List<string>? tags)
                    {
                        string t = tags?.FirstOrDefault() ?? "?";
                        if (names.TryGetValue(t, out string? display))
                            return display;
                        foreach (string prefix in new[] { "item_", "category_", "id_" })
                            if (t.StartsWith(prefix, StringComparison.Ordinal))
                                t = t[prefix.Length..];
                        // anything else (a category or another tag): the English words, which a translation file may cover
                        return Tr.T(info.ToTitleCase(t.Replace('_', ' ')));
                    }
                    foreach (var recipe in DataLoader.TailoringRecipes(Game1.content))
                    {
                        string text = $"{Tag(recipe.FirstItemTags)} + {Tag(recipe.SecondItemTags)}";
                        var made = new List<string>();
                        if (recipe.CraftedItemIds != null)
                            made.AddRange(recipe.CraftedItemIds);
                        if (recipe.CraftedItemId != null)
                            made.Add(recipe.CraftedItemId);
                        if (recipe.CraftedItemIdFeminine != null)
                            made.Add(recipe.CraftedItemIdFeminine);
                        foreach (string id in made)
                        {
                            string q = ItemRegistry.QualifyItemId(id) ?? id;
                            this.sewing.TryAdd(q, text);
                        }
                    }
                }
                catch (Exception ex)
                {
                    this.Monitor.Log($"Couldn't read the sewing recipes: {ex.Message}", LogLevel.Trace);
                }
            }
            return this.sewing.TryGetValue(qid, out var r) ? r : null;
        }

        /************ tooltip on the items ************/

        private static Item? HoveredInMenu()
        {
            var menu = Game1.activeClickableMenu;
            if (menu is GameMenu gm)
                menu = gm.GetCurrentPage();
            return menu switch
            {
                InventoryPage ip => ip.hoveredItem,
                ShopMenu shop => shop.hoveredItem as Item,
                MenuWithInventory mwi => mwi.hoveredItem,
                _ => null,
            };
        }

        /// <summary>A small box above the cursor: what the pants give, or which set a shirt or hat belongs to.</summary>
        private void DrawTooltip(SpriteBatch b, Item? item)
        {
            if (!this.config.Enabled || item == null || !Context.IsWorldReady)
                return;
            var lines = new List<(string Label, Perk Perk)>();
            string id = item.QualifiedItemId;
            if (id.StartsWith("(P)", StringComparison.Ordinal))
            {
                var outfit = Outfits.For(item.ItemId);
                lines.Add((Tr.T("While worn:"), outfit.Base));
                if (outfit.HasSet)
                    lines.Add((Tr.T("{{set}} set, each matching shirt or hat:", new { set = outfit.SetTitle }), outfit.Piece!));
            }
            else if (id.StartsWith("(S)", StringComparison.Ordinal) || id.StartsWith("(H)", StringComparison.Ordinal))
            {
                foreach (var (pantsId, outfit) in Outfits.SetsWith(item.ItemId, hat: id.StartsWith("(H)", StringComparison.Ordinal)).Take(2))
                    lines.Add((Tr.T("{{set}} set, with {{pants}}:", new { set = outfit.SetTitle, pants = NameOf("(P)" + pantsId) }), outfit.Piece!));
            }
            if (lines.Count == 0)
                return;

            var font = Game1.smallFont;
            int w = 0, h = 20;
            foreach (var (label, perk) in lines)
            {
                w = Math.Max(w, Math.Max((int)font.MeasureString(label).X, this.ChipsWidth(perk)));
                h += (int)font.MeasureString(label).Y + 32;
            }
            w += 36;
            int x = Math.Clamp(Game1.getMouseX() + 32, 8, Math.Max(8, Game1.uiViewport.Width - w - 8));
            int y = Math.Max(8, Game1.getMouseY() - h - 16);
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60), x, y, w, h, Color.White, 1f, false);
            int cy = y + 12;
            foreach (var (label, perk) in lines)
            {
                b.DrawString(font, label, new Vector2(x + 18, cy), Game1.textColor);
                cy += (int)font.MeasureString(label).Y + 2;
                this.DrawChips(b, perk, x + 18, cy, w, maxLines: 1);
                cy += 30;
            }
        }
    }
}
