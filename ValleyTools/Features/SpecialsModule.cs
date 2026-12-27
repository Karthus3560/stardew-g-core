using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.TerrainFeatures;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools.Features
{
    /// <summary>Specials page: the mod's signature powers. The Harmony side (golden touch, bullet time,
    /// seed burst) lives in SpecialsPatches.cs.</summary>
    internal sealed partial class SpecialsModule : FeatureModule
    {
        public override string Id => "specials";
        public override bool HasPage => false; // rows live on Time & Weather, Tools & Reach, Combat, Farm and Info & View
        public override string Name => "Specials";
        public override string Icon => "crown";

        private const string GoldenKey = "specials.golden";
        private const string BulletKey = "specials.bullettime";
        private const string BulletStrengthKey = "specials.bulletstrength";
        private const string BurstKey = "specials.seedburst";
        private const string BurstShapeKey = "specials.seedburstshape";
        private static readonly string[] BurstShapes = { "Auto", "Square", "Line" };
        private const string PhotoKey = "specials.photo";
        private const string LuckKey = "specials.luckyday";
        private const string NightKey = "specials.nightvision";

        private static SpecialsModule self = null!;

        public SpecialsModule()
        {
            self = this;
        }

        /************ hooks ************/

        public override void Update(uint ticks)
        {
            this.FlushGoldenBonuses();
            this.UpdatePhotoMode();
            this.UpdateQol(ticks);
            SpecialsZoom.Update();
            if (ticks % 15 == 0)
                this.UpdateLuck();
        }

        public override void DayStarted()
        {
            golden.Clear();
            this.luckBefore = null; // a fresh roll
            this.QolDayStarted();
            this.UpdateLuck();
            if (On(PhotoKey) || this.photoActive)
            {
                Set(PhotoKey, false);
                this.StopPhoto(restoreFreeze: true);
            }
        }

        /************ rain dance ************/

        private enum Sky { Clear, Rain, Storm }

        private static bool IsWinterHere() => Game1.currentLocation?.GetSeason() == Season.Winter;

        private static void RainDance(Sky sky)
        {
            var location = Game1.currentLocation;
            if (location == null || Game1.netWorldState?.Value == null)
                return;

            string context = location.GetLocationContextId();
            var weather = Game1.netWorldState.Value.GetWeatherForLocation(context);
            bool snow = sky == Sky.Rain && IsWinterHere();
            bool rain = sky != Sky.Clear && !snow;
            bool storm = sky == Sky.Storm;

            // the net weather is what the game draws and what farmhands receive
            weather.IsGreenRain = false;
            weather.IsDebrisWeather = false;
            weather.IsRaining = rain;
            weather.IsLightning = storm;
            weather.IsSnowing = snow;
            weather.Weather = storm ? Game1.weather_lightning : rain ? Game1.weather_rain : snow ? Game1.weather_snow : Game1.weather_sunny;

            // the valley's own statics are copied back into the net state every ten minutes, so keep them in step
            if (context == "Default")
            {
                Game1.isRaining = rain;
                Game1.isLightning = storm;
                Game1.isSnowing = snow;
                Game1.isDebrisWeather = false;
                Game1.isGreenRain = false;
            }

            if (rain)
                WaterContext(context);

            Game1.updateWeatherIcon();
            if (location.IsOutdoors)
                Game1.changeMusicTrack(rain ? "rain" : "none", track_interruptable: true);

            Game1.showGlobalMessage(sky switch
            {
                Sky.Clear => "The sky clears up.",
                Sky.Storm => "Thunder rolls in!",
                _ => snow ? "Snow starts to fall." : "Rain starts to fall.",
            });
        }

        private static string? CurrentWeatherId()
        {
            var location = Game1.currentLocation;
            if (location == null || Game1.netWorldState?.Value == null)
                return null;
            return Game1.netWorldState.Value.GetWeatherForLocation(location.GetLocationContextId())?.Weather;
        }

        private static void SetModWeather(string? id)
        {
            var location = Game1.currentLocation;
            if (location == null || !Context.IsMainPlayer)
                return;
            if (id == null)
            {
                RainDance(Sky.Clear);
                return;
            }
            string context = location.GetLocationContextId();
            bool? rain = CustomWeather.SetNow(context, id);
            if (rain == null)
                return;
            if (rain == true)
                WaterContext(context);
            Game1.showGlobalMessage(string.Format(Tr.T("The weather turns: {0}."), CustomWeather.NameOf(id) ?? id));
        }

        /// <summary>Water what rain waters at day start: tilled soil and pet bowls outdoors in this weather context.</summary>
        private static void WaterContext(string context)
        {
            Utility.ForEachLocation(location =>
            {
                if (!location.IsOutdoors || location.GetLocationContextId() != context)
                    return true;
                foreach (var building in location.buildings)
                {
                    if (building is PetBowl bowl)
                        bowl.watered.Value = true;
                }
                foreach (var feature in location.terrainFeatures.Values)
                {
                    if (feature is HoeDirt dirt && dirt.state.Value != HoeDirt.invisible)
                        dirt.state.Value = HoeDirt.watered;
                }
                return true;
            });
        }

        /************ lucky day ************/

        /// <summary>The spirit altar's "very happy spirits" value: above any natural roll (max 0.1), shown as the best TV fortune.</summary>
        private const double LuckyValue = 0.12;
        /// <summary>Slider positions (0 = off) and the daily luck each one holds. Saved values: 0 off, 1 max (the old toggle's "on"), 2.. the other steps.</summary>
        private static readonly string[] LuckNames = { "Off", "Very unlucky", "Unlucky", "Neutral", "Lucky", "Very lucky", "Max" };
        private static readonly double[] LuckValues = { 0, -0.1, -0.05, 0, 0.05, 0.1, LuckyValue };
        /// <summary>Today's natural roll while lucky day holds the luck, so switching off gives it back.</summary>
        private double? luckBefore;
        /// <summary>The luck value this module last wrote (only restored if nobody else changed it since).</summary>
        private double? luckApplied;

        /// <summary>Slider position (0..6) from the saved value; saved 1 is "max" so old saves keep max luck.</summary>
        private static int LuckPosition()
        {
            int saved = Val(LuckKey);
            if (saved <= 0)
                return 0;
            if (saved == 1)
                return LuckNames.Length - 1;
            return Math.Clamp(saved - 1, 1, LuckNames.Length - 2);
        }

        private static void SetLuckPosition(int position)
        {
            if (position <= 0)
                Set(LuckKey, 0);
            else if (position >= LuckNames.Length - 1)
                Set(LuckKey, 1);
            else
                Set(LuckKey, position + 1);
        }

        private void UpdateLuck()
        {
            if (!Game1.IsMasterGame || Game1.player?.team == null)
                return;
            var shared = Game1.player.team.sharedDailyLuck; // what Farmer.DailyLuck, the TV and luck rolls read
            int position = LuckPosition();
            if (position > 0)
            {
                double target = LuckValues[position];
                if (shared.Value != target)
                {
                    this.luckBefore ??= shared.Value;
                    shared.Value = target;
                }
                this.luckApplied = target;
            }
            else if (this.luckBefore.HasValue)
            {
                if (this.luckApplied.HasValue && shared.Value == this.luckApplied.Value)
                    shared.Value = this.luckBefore.Value;
                this.luckBefore = null;
                this.luckApplied = null;
            }
        }

        /************ back to morning ************/

        private static void BackToMorning()
        {
            Game1.timeOfDay = 600;
            Game1.gameTimeInterval = 0;
            if (Game1.IsMasterGame)
                Game1.netWorldState.Value.UpdateFromGame1(); // send the new time to farmhands now
            Game1.showGlobalMessage(Tr.T("The clock rolls back to 6:00 AM."));
        }

        /************ photo mode ************/

        private bool photoActive;
        private bool photoSavedHud = true;
        private GameLocation? photoLocation;

        private void UpdatePhotoMode()
        {
            if (!this.photoActive)
            {
                // the toggle is usually flipped inside the menu: start once the player is back in the world
                if (On(PhotoKey) && Context.IsPlayerFree && !Game1.eventUp)
                    this.StartPhoto();
                return;
            }

            if (!On(PhotoKey))
            {
                this.StopPhoto(restoreFreeze: true);
                return;
            }

            if (Game1.activeClickableMenu != null || !Context.IsPlayerFree || Game1.eventUp || Game1.newDay
                || Game1.currentLocation != this.photoLocation || Game1.timeOfDay >= 2600)
            {
                Set(PhotoKey, false);
                // an event or warp may have frozen the camera itself; leave it to them
                this.StopPhoto(restoreFreeze: !Game1.eventUp && Game1.currentLocation == this.photoLocation);
                return;
            }

            Game1.viewportFreeze = true;
            Game1.displayHUD = false;
            if (Game1.player.isMoving())
                Game1.player.Halt();

            var (dx, dy) = this.ReadCameraInput();
            if (dx != 0 || dy != 0)
                Game1.panScreen(dx, dy);
        }

        private void StartPhoto()
        {
            this.photoActive = true;
            this.photoLocation = Game1.currentLocation;
            this.photoSavedHud = Game1.displayHUD;
            Game1.viewportFreeze = true;
            Game1.displayHUD = false;
            Game1.player.Halt();
        }

        private void StopPhoto(bool restoreFreeze)
        {
            if (!this.photoActive)
                return;
            this.photoActive = false;
            this.photoLocation = null;
            Game1.displayHUD = this.photoSavedHud;
            if (restoreFreeze)
            {
                Game1.viewportFreeze = false;
                Game1.forceSnapOnNextViewportUpdate = true;
            }
        }

        /// <summary>Camera movement this tick. Reads the raw devices (the game only sees suppressed buttons) and keeps the player still.</summary>
        private (int dx, int dy) ReadCameraInput()
        {
            const float speed = 14f;
            float x = 0, y = 0;

            var keyboard = Keyboard.GetState();
            var opt = Game1.options;
            bool Held(InputButton[] buttons, Keys arrow)
            {
                bool down = keyboard.IsKeyDown(arrow);
                this.SuppressKey(arrow, down);
                foreach (var b in buttons)
                {
                    if (b.key == Keys.None)
                        continue;
                    bool d = keyboard.IsKeyDown(b.key);
                    this.SuppressKey(b.key, d);
                    down |= d;
                }
                return down;
            }

            if (Held(opt.moveUpButton, Keys.Up)) y -= 1;
            if (Held(opt.moveDownButton, Keys.Down)) y += 1;
            if (Held(opt.moveLeftButton, Keys.Left)) x -= 1;
            if (Held(opt.moveRightButton, Keys.Right)) x += 1;
            if (x != 0 && y != 0)
            {
                x *= 0.7071f;
                y *= 0.7071f;
            }
            x *= speed;
            y *= speed;

            var pad = GamePad.GetState(PlayerIndex.One);
            if (pad.IsConnected)
            {
                Vector2 stick = pad.ThumbSticks.Left;
                if (stick.LengthSquared() > 0.04f)
                {
                    x += stick.X * speed * 1.3f;
                    y -= stick.Y * speed * 1.3f;
                }
                if (pad.DPad.Up == ButtonState.Pressed) y -= speed;
                if (pad.DPad.Down == ButtonState.Pressed) y += speed;
                if (pad.DPad.Left == ButtonState.Pressed) x -= speed;
                if (pad.DPad.Right == ButtonState.Pressed) x += speed;
                foreach (var b in PadMoveButtons)
                {
                    if (Mod.Helper.Input.IsDown(b))
                        Mod.Helper.Input.Suppress(b);
                }
            }

            // no tool swings or interactions while framing a shot
            foreach (var b in opt.useToolButton)
                this.SuppressKey(b.key, keyboard.IsKeyDown(b.key));
            foreach (var b in opt.actionButton)
                this.SuppressKey(b.key, keyboard.IsKeyDown(b.key));
            if (Mod.Helper.Input.IsDown(SButton.MouseLeft))
                Mod.Helper.Input.Suppress(SButton.MouseLeft);
            if (Mod.Helper.Input.IsDown(SButton.MouseRight))
                Mod.Helper.Input.Suppress(SButton.MouseRight);

            return ((int)Math.Round(x), (int)Math.Round(y));
        }

        private static readonly SButton[] PadMoveButtons =
        {
            SButton.LeftThumbstickUp, SButton.LeftThumbstickDown, SButton.LeftThumbstickLeft, SButton.LeftThumbstickRight,
            SButton.DPadUp, SButton.DPadDown, SButton.DPadLeft, SButton.DPadRight,
        };

        private void SuppressKey(Keys key, bool down)
        {
            if (down && key != Keys.None)
                Mod.Helper.Input.Suppress(key.ToSButton());
        }

        /************ menu ************/

        public override IEnumerable<MenuOption> Build()
        {
            yield return new HeaderOption("Sky & clock");
            yield return new ActionsOption("specials.raindance", "Rain dance",
                new Act(() => IsWinterHere() ? "Snow" : "Rain", () => RainDance(Sky.Rain)),
                Do("Storm", () => RainDance(Sky.Storm)),
                Do("Clear", () => RainDance(Sky.Clear)))
            {
                HostOnly = true,
                Icon = "raindance",
                Description = "Change the weather right now where you are. Rain waters every outdoor crop in this area, like a real rainy day. Winter gets snow.",
                Keywords = "weather rain storm snow water crops sky",
            };
            var custom = CustomWeather.All();
            if (custom.Count > 0)
            {
                // weather mods built on Cloudy Skies (Weather Wonders and others): their weathers, started right now
                var ids = custom.Select(c => c.Id).ToArray();
                var names = new[] { "Game weather" }.Concat(custom.Select(c => c.Name)).ToArray();
                yield return new ChoiceOption("specials.raindance.modded", "Modded weather now", names,
                    () => Array.IndexOf(ids, CurrentWeatherId()) + 1,
                    v => SetModWeather(v == 0 ? null : ids[v - 1]))
                {
                    HostOnly = true,
                    Icon = "raindance",
                    Description = "Start a weather from your weather mods right now where you are (heat wave, mist, blizzard, blood moon and so on). Game weather clears the sky. Moon weathers show from the evening on; anything the mod spawns at the start of a day (like blood moon monsters) only comes when you pick it in Tomorrow's weather instead.",
                    Keywords = "weather wonders cloudy skies modded custom heatwave heat wave blood moon blue moon harvest moon mist blizzard hail deluge acid rain now",
                };
            }
            yield return new SliderOption(LuckKey, "Lucky day", 0, LuckNames.Length - 1, LuckPosition, SetLuckPosition, v => LuckNames[Math.Clamp(v, 0, LuckNames.Length - 1)])
            {
                Description = "Holds today's daily luck at the chosen level every day, for everyone on the farm (Max is above any natural roll). The fortune teller on TV agrees.",
                Keywords = "luck fortune tv spirits lucky unlucky daily",
                HostOnly = true,
                Icon = "luckyday",
            };

            yield return new HeaderOption("Powers");
            yield return Slider(GoldenKey, "Golden touch", 0, 20, 0, v => v == 0 ? "Off" : $"{v * 5}%",
                "Chance that something new comes out doubled: a crop you pick, forage, wood, stone and ore, dug-up finds, monster loot. Items you dropped, and machines or chests you pick back up, never double.",
                "double duplicate luck harvest forage", icon: "goldtouch", available: () => self.IsPatched(GoldenKey));
            yield return Toggle(BulletKey, "Bullet time",
                Tr.F($"Monsters within {BulletRadius} tiles of you move and attack in slow motion. You stay at full speed."),
                "slow monsters combat matrix", hostOnly: true, icon: "bullettime", available: () => self.IsPatched(BulletKey));
            yield return Slider(BulletStrengthKey, "Bullet time strength", 1, 9, 5, v => Tr.F($"{v * 10}% slower"),
                "How much the monsters near you are slowed down.",
                "slow monsters", hostOnly: true, icon: "bullettime", available: () => self.IsPatched(BulletKey));
            yield return Slider(BurstKey, "Seed burst", 0, 4, 0, v => v == 0 ? "Off" : $"{v * 2 + 1}x{v * 2 + 1}",
                "Planting one seed also plants it in the empty tilled soil around it. Uses a seed per tile and stops when you run out.",
                "plant sow area seeds farm", icon: "seedburst", available: () => self.IsPatched(BurstKey));
            yield return new ChoiceOption(BurstShapeKey, "Seed burst shape", BurstShapes, () => Math.Clamp(Val(BurstShapeKey), 0, BurstShapes.Length - 1), v => Set(BurstShapeKey, v))
            {
                Description = "Auto: trellis crops (beans, hops, grapes...) go in a line, everything else in a square. Line: seeds follow the row away from you, as many tiles as the square would cover, and stop at the first gap in the tilled soil.",
                Keywords = "seed burst shape line row trellis square plant",
                Icon = "seedline",
                Available = () => self.IsPatched(BurstKey) && Val(BurstKey) > 0,
            };
            yield return Toggle(PhotoKey, "Photo mode",
                "Hide the HUD and fly the camera with WASD, arrows or the left stick while you stay put. Turns off when a menu opens or the day ends.",
                "camera screenshot hud hide free cam", icon: "camera");
            yield return Toggle(NightKey, "Night vision",
                "No darkness anywhere: mines, caves, nights and dark rooms are drawn fully lit. Only on your screen.",
                "light dark mines cave night bright see", icon: "nightvision", available: () => self.IsPatched(NightKey));
            foreach (var row in self.RadianceRows())
                yield return row;
            foreach (var row in self.ReflectionRows())
                yield return row;
            foreach (var row in self.AmbienceRows())
                yield return row;
            foreach (var row in self.ArcadeRows())
                yield return row;
            foreach (var row in self.QolRows())
                yield return row;
            foreach (var row in self.ResetRows())
                yield return row;

            foreach (var option in SpecialsZoom.Build())
                yield return option;
        }
    }
}
