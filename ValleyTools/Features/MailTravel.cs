using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.BellsAndWhistles;
using StardewValley.Menus;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>
    /// The ticket board: minecart lists and Central Station's ticket machines (bus, train, boat) show as a board of
    /// cards, each stop with a picture of where it goes, instead of a plain list of names.
    /// </summary>
    internal sealed partial class MailModule
    {
        private const string KeyBoard = "mail.travelboard";

        /// <summary>Set while a minecart list is being opened, so the board knows it's a minecart.</summary>
        private static string? pendingKind;

        private void PatchTravel(Harmony harmony)
        {
            this.TryPatch(KeyBoard, () =>
            {
                harmony.Patch(AccessTools.Method(typeof(GameLocation), nameof(GameLocation.ShowPagedResponses)),
                    prefix: new HarmonyMethod(typeof(MailModule), nameof(ShowPagedResponses_Prefix)));
                harmony.Patch(AccessTools.Method(typeof(GameLocation), nameof(GameLocation.ShowMineCartMenu)),
                    prefix: new HarmonyMethod(typeof(MailModule), nameof(MarkMinecart_Prefix)) { priority = Priority.First },
                    finalizer: new HarmonyMethod(typeof(MailModule), nameof(MarkMinecart_Finalizer)));
            });
        }

        private static void MarkMinecart_Prefix() => pendingKind = "minecart";

        private static Exception? MarkMinecart_Finalizer(Exception? __exception)
        {
            pendingKind = null;
            return __exception;
        }

        private static bool ShowPagedResponses_Prefix(string prompt, List<KeyValuePair<string, string>> responses, Action<string> on_response)
        {
            try
            {
                if (Val(KeyBoard, 1) == 0 || self == null || !self.IsPatched(KeyBoard) || responses == null || responses.Count == 0 || on_response == null)
                    return true;
                string? kind = pendingKind;
                if (kind == null)
                {
                    // Central Station's ticket machines use the game's "choose destination" prompt
                    if (prompt != Game1.content.LoadString("Strings\\Locations:MineCart_ChooseDestination"))
                        return true;
                    kind = StationKind(responses.Select(r => r.Key));
                }
                pendingKind = null;
                var stops = responses.Select(r => TravelBoard.Stop.From(r.Key, r.Value, kind)).ToList();
                Game1.activeClickableMenu = new TravelBoard(kind, stops, on_response);
                return false;
            }
            catch (Exception ex)
            {
                Monitor.Log($"Ticket board: couldn't open, using the plain list.\n{ex}", LogLevel.Warn);
                return true;
            }
        }

        /// <summary>Bus, train, boat or a mix, from Central Station's stops.</summary>
        private static string StationKind(IEnumerable<string> keys)
        {
            if (Station is not { } api)
                return "tickets";
            var all = api.GetAllStops().Where(s => s != null).GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.First());
            // the network every stop on the list shares (the Central Station stop itself is on all of them)
            var common = CentralStationNetworks.Train | CentralStationNetworks.Bus | CentralStationNetworks.Boat;
            bool any = false;
            foreach (string key in keys)
            {
                if (all.TryGetValue(key, out var stop))
                {
                    common &= stop.Network;
                    any = true;
                }
            }
            return !any ? "tickets" : common switch
            {
                CentralStationNetworks.Train => "train",
                CentralStationNetworks.Bus => "bus",
                CentralStationNetworks.Boat => "boat",
                _ => "tickets",
            };
        }

        /// <summary>Where a list key goes: the location name, if it can be found.</summary>
        private static string? TargetOf(string key)
        {
            if (key.StartsWith("cart:"))
            {
                string[] parts = key.Split(':', 3);
                if (parts.Length == 3 && DataLoader.Minecarts(Game1.content).TryGetValue(parts[1], out var net))
                    return net.Destinations?.FirstOrDefault(d => d.Id == parts[2])?.TargetLocation;
                return null;
            }
            string stopId = key.StartsWith("stop:") ? key[5..] : key;
            if (Station is { } api)
            {
                var stop = api.GetAllStops().FirstOrDefault(s => s?.Id == stopId);
                if (stop != null)
                    return stop.ToLocation;
            }
            foreach (var net in DataLoader.Minecarts(Game1.content).Values)
            {
                var dest = net?.Destinations?.FirstOrDefault(d => d?.Id == key);
                if (dest != null)
                    return dest.TargetLocation;
            }
            return null;
        }

        /// <summary>The picture for a stop, from where it goes and what it's called.</summary>
        internal static string TravelIcon(string? location, string label)
        {
            // what the stop is called says the most (Pondwood is a village even if its cart is at the railroad)
            string byName = IconFrom(null, label);
            return byName != "travelsign" ? byName : IconFrom(location, "");
        }

        private static string IconFrom(string? location, string label)
        {
            string l = (location ?? "").ToLowerInvariant();
            string n = label.ToLowerInvariant();
            bool Has(params string[] words) => words.Any(w => l.Contains(w) || n.Contains(w));

            if (Has("centralstation", "central station"))
                return "travelstation";
            if (Has("aquarium"))
                return "travelaquarium";
            if (Has("quarry"))
                return "travelquarry";
            if (l is "mine" || Has("mines", "undermine", "cave", "underscarp"))
                return "travelmines";
            if (l is "busstop" || Has("bus stop", "bus"))
                return "travelbus";
            if (Has("railroad", "train"))
                return "traveltrain";
            if (Has("island", "volcano"))
                return "travelisland";
            if (Has("desert", "skull", "calico"))
                return "traveldesert";
            if (Has("beach", "boat", "dock", "harbor", "harbour", "coast", "crossing"))
                return "travelboat";
            if (l is "farm" || Has("farmhouse") || (Has("farm") && !Has("summit")))
                return "travelfarm";
            if (l is "town" || n is "town" || n == "pelican town")
                return "traveltown";
            if (l is "mountain" || Has("summit", "mountain", "peak"))
                return "travelmountain";
            if (l is "forest" || Has("woods", "forest", "grove", "orchard", "garden", "greenhouse"))
                return "travelforest";
            if (Has("ridgeside", "scarp", "village", "pondwood", "heaps"))
                return "travelvillage";
            if (Has("grampleton", "zuzu", "city", "suburb", "district", "shearwater"))
                return "travelcity";
            return "travelsign";
        }

        private IEnumerable<MenuOption> TravelRows()
        {
            yield return Yes(KeyBoard, "Ticket board", "Minecarts and Central Station's bus, train and boat ticket machines show their stops as a board, each with a picture of where it goes.", "ticket board minecart bus train boat stops icons", icon: "travelsign", available: () => this.IsPatched(KeyBoard));
        }

        /// <summary>The board itself.</summary>
        private sealed class TravelBoard : IClickableMenu
        {
            internal sealed class Stop
            {
                public string Key = "";
                public string Name = "";
                public string Note = "";
                public string Icon = "travelsign";

                public static Stop From(string key, string label, string kind)
                {
                    string name = label.Trim();
                    string note = "";
                    // "Pondwood (1,000g)" -> name and note
                    int open = name.LastIndexOf(" (", StringComparison.Ordinal);
                    if (open > 0 && name.EndsWith(")"))
                    {
                        note = name[(open + 2)..^1];
                        name = name[..open];
                    }
                    return new Stop { Key = key, Name = name, Note = note, Icon = TravelIcon(TargetOf(key), name) };
                }
            }

            private const int Cols = 3;
            private const int Rows = 4;
            private const int CardW = 340;
            private const int CardH = 96;
            private const int Gap = 12;

            private readonly string kind;
            private readonly List<Stop> stops;
            private readonly Action<string> pick;
            private readonly List<ClickableComponent> cards = new();
            private ClickableTextureComponent? prev;
            private ClickableTextureComponent? next;
            private int page;

            private static int HeightFor(int count)
            {
                int rows = Math.Clamp((count + Cols - 1) / Cols, 1, Rows);
                return rows * CardH + (rows - 1) * Gap + 112 + 40;
            }

            private int PageCount => Math.Max(1, (this.stops.Count + Cols * Rows - 1) / (Cols * Rows));

            public TravelBoard(string kind, List<Stop> stops, Action<string> pick)
                : base(0, 0, Cols * CardW + (Cols - 1) * Gap + 64, HeightFor(stops.Count), showUpperRightCloseButton: true)
            {
                this.kind = kind;
                this.stops = stops;
                this.pick = pick;
                this.Layout();
                Game1.playSound("bigSelect");
            }

            private string Title => this.kind switch
            {
                "minecart" => Tr.T("Minecart"),
                "bus" => Tr.T("Bus tickets"),
                "train" => Tr.T("Train tickets"),
                "boat" => Tr.T("Boat tickets"),
                _ => Tr.T("Tickets"),
            };

            private string TitleIcon => this.kind switch
            {
                "minecart" => "minecart",
                "bus" => "travelbus",
                "train" => "traveltrain",
                "boat" => "travelboat",
                _ => "travelstation",
            };

            private void Layout()
            {
                this.xPositionOnScreen = (Game1.uiViewport.Width - this.width) / 2;
                this.yPositionOnScreen = (Game1.uiViewport.Height - this.height) / 2;
                this.initializeUpperRightCloseButton();
                this.cards.Clear();
                int top = this.yPositionOnScreen + 112;
                for (int i = 0; i < Cols * Rows; i++)
                {
                    int index = this.page * Cols * Rows + i;
                    if (index >= this.stops.Count)
                        break;
                    var bounds = new Rectangle(this.xPositionOnScreen + 32 + i % Cols * (CardW + Gap), top + i / Cols * (CardH + Gap), CardW, CardH);
                    this.cards.Add(new ClickableComponent(bounds, this.stops[index].Key)
                    {
                        myID = 1000 + i,
                        leftNeighborID = i % Cols == 0 ? -1 : 1000 + i - 1,
                        rightNeighborID = i % Cols == Cols - 1 ? -1 : 1000 + i + 1,
                        upNeighborID = i < Cols ? -1 : 1000 + i - Cols,
                        downNeighborID = 1000 + i + Cols,
                    });
                }
                this.prev = this.page > 0
                    ? new ClickableTextureComponent(new Rectangle(this.xPositionOnScreen - 64 - 8, this.yPositionOnScreen + this.height / 2 - 22, 48, 44), Game1.mouseCursors, new Rectangle(352, 495, 12, 11), 4f) { myID = 900 }
                    : null;
                this.next = this.page < this.PageCount - 1
                    ? new ClickableTextureComponent(new Rectangle(this.xPositionOnScreen + this.width + 16, this.yPositionOnScreen + this.height / 2 - 22, 48, 44), Game1.mouseCursors, new Rectangle(365, 495, 12, 11), 4f) { myID = 901 }
                    : null;
                this.populateClickableComponentList();
                if (Game1.options.SnappyMenus)
                    this.snapToDefaultClickableComponent();
            }

            public override void snapToDefaultClickableComponent()
            {
                this.currentlySnappedComponent = this.cards.FirstOrDefault();
                this.snapCursorToCurrentSnappedComponent();
            }

            public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds) => this.Layout();

            private void Turn(int by)
            {
                int to = Math.Clamp(this.page + by, 0, this.PageCount - 1);
                if (to == this.page)
                    return;
                this.page = to;
                Game1.playSound("shwip");
                this.Layout();
            }

            public override void receiveLeftClick(int x, int y, bool playSound = true)
            {
                base.receiveLeftClick(x, y, playSound);
                if (this.prev?.containsPoint(x, y) == true)
                {
                    this.Turn(-1);
                    return;
                }
                if (this.next?.containsPoint(x, y) == true)
                {
                    this.Turn(1);
                    return;
                }
                var card = this.cards.FirstOrDefault(c => c.containsPoint(x, y));
                if (card == null)
                    return;
                Game1.playSound("smallSelect");
                string key = card.name;
                this.exitThisMenuNoSound();
                Game1.activeClickableMenu = null;
                this.pick(key);
            }

            public override void receiveScrollWheelAction(int direction) => this.Turn(direction > 0 ? -1 : 1);

            public override void receiveGamePadButton(Microsoft.Xna.Framework.Input.Buttons b)
            {
                if (b is Microsoft.Xna.Framework.Input.Buttons.LeftTrigger or Microsoft.Xna.Framework.Input.Buttons.LeftShoulder)
                    this.Turn(-1);
                else if (b is Microsoft.Xna.Framework.Input.Buttons.RightTrigger or Microsoft.Xna.Framework.Input.Buttons.RightShoulder)
                    this.Turn(1);
            }

            public override void draw(SpriteBatch b)
            {
                if (!Game1.options.showClearBackgrounds)
                    b.Draw(Game1.fadeToBlackRect, Game1.graphics.GraphicsDevice.Viewport.Bounds, Color.Black * 0.6f);
                IClickableMenu.drawTextureBox(b, this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height, Color.White);

                // title with the kind of ticket
                string title = this.Title;
                int titleW = SpriteText.getWidthOfString(title) + 64 + 16;
                int tx = this.xPositionOnScreen + (this.width - titleW) / 2;
                Ui.IconAt(b, this.TitleIcon, tx, this.yPositionOnScreen + 28, 64);
                SpriteText.drawString(b, title, tx + 64 + 16, this.yPositionOnScreen + 40);

                int mx = Game1.getMouseX(), my = Game1.getMouseY();
                string? tip = null;
                foreach (var card in this.cards)
                {
                    var stop = this.stops.First(s => s.Key == card.name);
                    bool hover = card.containsPoint(mx, my);
                    var r = card.bounds;
                    IClickableMenu.drawTextureBox(b, Game1.mouseCursors, new Rectangle(384, 396, 15, 15), r.X, r.Y, r.Width, r.Height, hover ? Color.Wheat : Color.White, 4f, false);
                    Ui.IconAt(b, stop.Icon, r.X + 16, r.Y + (r.Height - 64) / 2, 64);
                    int textX = r.X + 16 + 64 + 12;
                    int textW = r.Right - 16 - textX;
                    string name = Fit(stop.Name, textW, Game1.smallFont);
                    if (hover && name != stop.Name)
                        tip = stop.Name;
                    bool twoLines = stop.Note.Length > 0;
                    float nameY = r.Y + (twoLines ? 18 : (r.Height - Game1.smallFont.LineSpacing) / 2);
                    Utility.drawTextWithShadow(b, name, Game1.smallFont, new Vector2(textX, nameY), Game1.textColor);
                    if (twoLines)
                        Utility.drawTextWithShadow(b, Fit(stop.Note, textW, Game1.smallFont), Game1.smallFont, new Vector2(textX, nameY + Game1.smallFont.LineSpacing), stop.Note.Contains('g') ? new Color(150, 90, 10) : Game1.textShadowColor, 0.9f);
                }

                // page arrows and number
                this.prev?.draw(b);
                this.next?.draw(b);
                if (this.PageCount > 1)
                {
                    string pageText = $"{this.page + 1}/{this.PageCount}";
                    var size = Game1.smallFont.MeasureString(pageText);
                    Utility.drawTextWithShadow(b, pageText, Game1.smallFont, new Vector2(this.xPositionOnScreen + this.width - 48 - size.X, this.yPositionOnScreen + 40), Game1.textColor);
                }
                base.draw(b);
                if (tip != null)
                    IClickableMenu.drawHoverText(b, tip, Game1.smallFont);
                this.drawMouse(b);
            }

            private static string Fit(string text, int width, SpriteFont font)
            {
                if (font.MeasureString(text).X <= width)
                    return text;
                while (text.Length > 1 && font.MeasureString(text + "...").X > width)
                    text = text[..^1];
                return text.TrimEnd() + "...";
            }
        }
    }
}
