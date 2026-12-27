using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>Rest while sitting (energy, health and, with Fear and Hunger, sanity) and the jump key. No page of its own:
    /// the rows sit on Player › Survival and Movement › Quick travel (see <see cref="MenuLayout"/>).</summary>
    internal sealed class RestJumpModule : FeatureModule
    {
        internal const string RestKey = "player.rest";
        internal const string RestSanityKey = "player.restsanity";
        internal const string JumpKey = "move.jump";
        internal const string JumpHeightKey = "move.jumpheight";
        internal const string DoubleJumpKey = "move.doublejump";
        internal const string GlideKey = "move.glide";

        private const string FearAndHungerId = "K4rthus.FearAndHunger";

        public override string Id => "restjump";
        public override string Name => "Rest & jump";
        public override string Icon => "movement";
        public override bool HasPage => false;

        /************ rest ************/

        private object? fearAndHunger;
        private bool lookedUpFearAndHunger;
        private System.Reflection.MethodInfo? addNeeds;

        /// <summary>Fear and Hunger's "AddNeeds(hunger, thirst, sanity)", if the installed version has it.</summary>
        private bool TryAddSanity(float amount)
        {
            if (!this.lookedUpFearAndHunger)
            {
                this.lookedUpFearAndHunger = true;
                if (Mod.Helper.ModRegistry.IsLoaded(FearAndHungerId))
                {
                    this.fearAndHunger = Mod.Helper.ModRegistry.GetApi(FearAndHungerId);
                    this.addNeeds = this.fearAndHunger?.GetType().GetMethod("AddNeeds", new[] { typeof(float), typeof(float), typeof(float) });
                    if (this.addNeeds == null)
                        Monitor.Log("Fear and Hunger is installed but has no AddNeeds API yet, so resting can't restore sanity. Update Fear and Hunger.", LogLevel.Debug);
                }
            }
            if (this.addNeeds == null)
                return false;
            this.addNeeds.Invoke(this.fearAndHunger, new object[] { 0f, 0f, amount });
            return true;
        }

        private static bool FearAndHungerInstalled => Mod.Helper.ModRegistry.IsLoaded(FearAndHungerId);

        /************ jump ************/
        // A real jump: the farmer leaves the ground and keeps full control in the air. Whatever direction you hold
        // moves you (with extra air speed from the Jump slider), and obstacles, fences and water are passed over
        // while airborne. Only on touch-down is the spot checked: a blocked or wet spot slides you to the nearest
        // free, dry tile (preferring the way you were going), else back to where you took off.

        private bool flying;
        private int flightTicks;
        private bool doubleJumped;
        private bool jumpCollisionsWereIgnored;
        private GameLocation? jumpLocation;
        private Vector2 takeOff;
        private Vector2 lastDir;
        /// <summary>After touching down on a blocked spot: slide here, then end the jump.</summary>
        private Vector2? slideTo;

        private bool SameLocation(Farmer player) => ReferenceEquals(player.currentLocation, this.jumpLocation);

        private static float JumpVelocity => 3f + 1.5f * Math.Clamp(Val(JumpHeightKey, 4), 1, 10);

        /// <summary>Extra speed in the air (pixels per tick) on top of walking: the Jump slider is "how far".</summary>
        private static float AirBoost => 0.7f * Math.Clamp(Val(JumpKey), 1, 8);

        public override void ButtonPressed(ButtonPressedEventArgs e)
        {
            if (Val(JumpKey) <= 0 || !Mod.Config.JumpKey.JustPressed() || !Context.IsPlayerFree)
                return;
            var player = Game1.player;
            if (player == null)
                return;
            if (this.flying)
            {
                if (On(DoubleJumpKey) && !this.doubleJumped && this.slideTo == null)
                {
                    Mod.Helper.Input.SuppressActiveKeybinds(Mod.Config.JumpKey);
                    this.doubleJumped = true;
                    player.yJumpVelocity = JumpVelocity * 0.85f;
                    if (player.yJumpOffset == 0)
                        player.yJumpOffset = -1;
                    player.currentLocation?.localSound("dwop");
                }
                return;
            }
            if (player.isRidingHorse() || player.IsSitting() || player.UsingTool || player.swimming.Value)
                return;
            Mod.Helper.Input.SuppressActiveKeybinds(Mod.Config.JumpKey);

            player.jump(JumpVelocity);
            this.flying = true;
            this.flightTicks = 0;
            this.doubleJumped = false;
            this.slideTo = null;
            this.jumpLocation = player.currentLocation;
            this.takeOff = player.Position;
            this.lastDir = InputDir(player);
            this.jumpCollisionsWereIgnored = player.ignoreCollisions;
            player.ignoreCollisions = true; // airborne: pass over fences, rocks, water
        }

        /// <summary>The direction the player is holding right now (zero when standing still).</summary>
        private static Vector2 InputDir(Farmer player)
        {
            var d = Vector2.Zero;
            foreach (int m in player.movementDirections)
            {
                switch (m)
                {
                    case 0: d.Y -= 1; break;
                    case 1: d.X += 1; break;
                    case 2: d.Y += 1; break;
                    case 3: d.X -= 1; break;
                }
            }
            return d == Vector2.Zero ? d : Vector2.Normalize(d);
        }

        private bool JumpKeyHeld()
        {
            foreach (var bind in Mod.Config.JumpKey.Keybinds)
                foreach (var button in bind.Buttons)
                    if (Mod.Helper.Input.IsDown(button) || Mod.Helper.Input.IsSuppressed(button))
                        return true;
            return false;
        }

        private void UpdateFlight(Farmer player)
        {
            this.flightTicks++;
            var location = player.currentLocation;

            // sliding to a safe spot after a blocked touch-down
            if (this.slideTo is Vector2 target)
            {
                var rest = target - player.Position;
                float dist = rest.Length();
                if (dist <= 10f || this.flightTicks > 900)
                {
                    player.Position = target;
                    this.EndJump(player);
                }
                else
                    player.Position += rest / dist * 10f;
                return;
            }

            // steer: whatever you hold now is where you go (no fixed landing spot)
            var dir = InputDir(player);
            if (dir != Vector2.Zero)
                this.lastDir = dir;
            bool gliding = On(GlideKey) && player.yJumpVelocity < 0 && player.yJumpOffset < 0 && this.JumpKeyHeld();
            if (gliding && player.yJumpVelocity < -1f)
                player.yJumpVelocity = -1f; // float down slowly
            if (dir != Vector2.Zero && player.CanMove)
            {
                var next = player.Position + dir * (AirBoost + (gliding ? 1.5f : 0f));
                var map = location.Map.Layers[0];
                next.X = MathHelper.Clamp(next.X, 0, map.LayerWidth * 64 - 64);
                next.Y = MathHelper.Clamp(next.Y, 0, map.LayerHeight * 64 - 64);
                player.Position = next;
            }

            bool touchedDown = player.yJumpOffset == 0 && this.flightTicks > 1;
            if (!touchedDown && this.flightTicks < 900)
                return;

            // touch-down: fine where we are? else slide to the nearest free, dry tile
            player.ignoreCollisions = false;
            if (CanStand(location, player, Vector2.Zero))
            {
                this.EndJump(player);
                return;
            }
            this.slideTo = NearestSafe(location, player) ?? this.takeOff;
            player.ignoreCollisions = true;
        }

        private void EndJump(Farmer player)
        {
            player.ignoreCollisions = this.jumpCollisionsWereIgnored || S.NoClip;
            this.flying = false;
            this.slideTo = null;
        }

        /// <summary>The closest spot (up to 5 tiles away) the farmer can stand on, nudged toward the way they were moving.</summary>
        private Vector2? NearestSafe(GameLocation location, Farmer player)
        {
            Vector2? best = null;
            float bestScore = float.MaxValue;
            for (int dy = -5; dy <= 5; dy++)
            {
                for (int dx = -5; dx <= 5; dx++)
                {
                    var offset = new Vector2(dx * 64, dy * 64);
                    float score = offset.Length() - Vector2.Dot(offset, this.lastDir) * 0.35f;
                    if (score >= bestScore || !CanStand(location, player, offset))
                        continue;
                    bestScore = score;
                    best = player.Position + offset;
                }
            }
            return best;
        }

        private static bool CanStand(GameLocation location, Farmer player, Vector2 offset)
        {
            var box = player.GetBoundingBox();
            box.Offset((int)offset.X, (int)offset.Y);
            var tile = new Vector2(box.Center.X / 64, box.Center.Y / 64);
            if (!location.isTileOnMap(tile))
                return false;
            if (location.isWaterTile((int)tile.X, (int)tile.Y))
                return false;
            return !location.isCollidingPosition(box, Game1.viewport, true, 0, false, player, false, false, false, true);
        }

        /************ ticks ************/

        public override void Update(uint ticks)
        {
            var player = Game1.player;
            if (!Context.IsWorldReady || player == null)
                return;

            // jump flight
            if (this.flying)
            {
                if (player.currentLocation == null || Game1.eventUp || !this.SameLocation(player))
                    this.EndJump(player);
                else
                    this.UpdateFlight(player);
            }

            // rest while sitting: once a second
            int rest = Val(RestKey);
            if (rest <= 0 || ticks % 60 != 0 || !player.IsSitting())
                return;
            float share = rest / 1000f; // the slider is "% per 10 seconds"
            if (player.Stamina < player.MaxStamina)
                player.Stamina = Math.Min(player.MaxStamina, player.Stamina + player.MaxStamina * share);
            if (player.health < player.maxHealth)
                player.health = Math.Min(player.maxHealth, player.health + Math.Max(1, (int)Math.Round(player.maxHealth * share)));
            if (On(RestSanityKey) && FearAndHungerInstalled)
                this.TryAddSanity(rest / 10f);
        }

        /************ rows ************/

        public override IEnumerable<MenuOption> Build()
        {
            yield return Slider(RestKey, "Rest while sitting", 0, 20, 0, v => v == 0 ? Tr.T("Off") : Tr.F($"{v}% per 10 s"),
                "Sitting on a chair, bench or log slowly brings back energy and health: this much of the maximum every 10 seconds.",
                "sit chair bench rest regen energy health stamina recover", icon: "energy");
            yield return new ToggleOption(RestSanityKey, "Resting restores sanity", () => On(RestSanityKey), v => Set(RestSanityKey, v))
            {
                Description = "With Fear and Hunger installed, sitting also brings sanity back at the same rate. Needs a Fear and Hunger version with the AddNeeds API.",
                Keywords = "fear hunger sanity sit rest calm",
                Icon = "health",
                Available = () => FearAndHungerInstalled && Val(RestKey) > 0,
            };

            yield return Slider(JumpKey, "Jump", 0, 8, 0, v => v == 0 ? Tr.T("Off") : Tr.F($"distance {v}"),
                "Press the jump key to leap. Hold a direction to steer in the air and clear fences, rivers, rocks and bushes: higher numbers carry you further. If you come down on something solid or in water, you slide to the nearest free spot. Change the key in Settings.",
                "jump hop leap fence river over obstacle", icon: "jump");
            yield return Slider(JumpHeightKey, "Jump height", 1, 10, 4, v => v == 4 ? "Normal" : v < 4 ? "Low" : v >= 8 ? "Very high" : "High",
                "How high (and so how long) each jump is.", "jump height air", icon: "jump",
                available: () => Val(JumpKey) > 0);
            yield return Toggle(DoubleJumpKey, "Double jump",
                "Press the jump key again in mid-air for a second boost upward, to go higher and further.",
                "double jump air hop twice", icon: "jump", available: () => Val(JumpKey) > 0);
            yield return Toggle(GlideKey, "Glide",
                "Hold the jump key while falling to float down slowly and drift further, steering as you go.",
                "glide float fall slow air", icon: "jump", available: () => Val(JumpKey) > 0);
        }
    }
}
