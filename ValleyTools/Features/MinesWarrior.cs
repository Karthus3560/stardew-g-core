using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.BellsAndWhistles;
using StardewValley.Extensions;
using StardewValley.GameData;
using StardewValley.Locations;
using StardewValley.Menus;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>The Onionling warrior: stands by the Skull Cavern's door and sends you down to any tenth floor you've earned (every tenth one
    /// you've reached). Teases you if you haven't. Gone while an event plays. Art and sounds: assets/warrior.</summary>
    internal sealed partial class MinesCombatExtras
    {
        internal const string KeyWarrior = "mines.skullwarrior";

        private const int SkullOffset = 120, FirstGoal = 10;
        private const string WarriorDir = "assets/warrior/", WarriorCue = "K4rthus.StardewGCore_warrior_", WarriorLight = "K4rthus.StardewGCore_warrior";
        /// <summary>Where its feet are: under the lamp, right of the door.</summary>
        private static readonly Vector2 WarriorFeet = new(5.05f * 64, 4.8f * 64);
        private static readonly Rectangle WarriorBox = new((int)WarriorFeet.X - 22, (int)WarriorFeet.Y - 26, 44, 28);
        private static readonly Rectangle WarriorBody = new((int)WarriorFeet.X - 44, (int)WarriorFeet.Y - 96, 88, 100);

        private enum Travel { None, Casting, Spinning, Leaving }

        /// <summary>The sprite sheet's map (warrior.json): which frames make up each pose, and for how long.</summary>
        private sealed class WarriorSheet
        {
            public Texture2D Texture = null!;
            public int CellW, CellH, Columns, FeetX, FeetY, CastHit;
            public float Scale;
            public MagicData? Magic;
            public Texture2D? MagicTexture;
            public readonly Dictionary<string, (int Frame, int Ms)[]> Poses = new();
            public int Length(string pose) => this.Poses.TryGetValue(pose, out var p) ? p.Sum(f => f.Ms) : 0;
        }

        /// <summary>warrior.json as written by docs/warrior/warrior.py.</summary>
        private sealed class WarriorData
        {
            public int[] Cell { get; set; } = { 48, 40 };
            public int[] Feet { get; set; } = { 24, 38 };
            public int Columns { get; set; } = 20;
            public float Scale { get; set; } = 2;
            /// <summary>The frame of the cast where the spell goes off.</summary>
            public int CastHit { get; set; }
            public Dictionary<string, Dictionary<string, List<WarriorFrame>>> Poses { get; set; } = new();
            public MagicData? Magic { get; set; }
        }

        /// <summary>The rune circle on the ground during the spell.</summary>
        private sealed class MagicData
        {
            public int[] Cell { get; set; } = { 64, 32 };
            public int[] Centre { get; set; } = { 32, 16 };
            public float Scale { get; set; } = 2;
            public int Ms { get; set; } = 90;
            public int[] Appear { get; set; } = Array.Empty<int>();
            public int[] Loop { get; set; } = Array.Empty<int>();
            public int[] Fade { get; set; } = Array.Empty<int>();
        }

        private sealed class WarriorFrame
        {
            public int Frame { get; set; }
            public int Ms { get; set; } = 100;
        }

        private WarriorSheet? warrior;
        private bool warriorFailed, warriorHere, warriorMet, warriorNear;
        private string pose = "idle", lastLine = "";
        private bool poseLoops = true, shing;
        private double poseStart, nextFidget, bubbleUntil, voiceAfter;
        private string bubble = "";
        private int talkedDay = -1;
        private IClickableMenu? talkBox;
        private Travel travel;
        private int travelFloor;
        private Vector2 stepFrom, stepTo;
        private double castStart, spinStart, leaveStart = -1;
        private readonly HashSet<string> warriorSounds = new();

        private static double WarriorNow => Game1.currentGameTime?.TotalGameTime.TotalMilliseconds ?? 0;
        private static bool InSkullEntrance => Game1.currentLocation?.NameOrUniqueName == "SkullCave";

        /************ what it says ************/

        private static readonly string[] LinesLocked =
        {
            "No key, no cavern. Get your ass together, get the Skull Key, and then we'll talk.",
            "The door's locked, big one. The Skull Key is at the bottom of the mines, floor 120. Off you go.",
            "You want down there? You can't even get in the front door. Floor 120 of the mines. Bring back the Skull Key.",
            "I guard the way down. You haven't even found the way in. Mines, floor 120, Skull Key. Hop to it.",
            "Come back when that door is open. I don't escort tourists.",
            "Lost? The mines are back in the valley. Reach the bottom, grab the Skull Key, then come see me.",
            "I've seen slimes with more of a plan than you. Step one: the Skull Key. It's on floor 120 of the mines.",
            "Still locked? I'm three apples tall and I got in. Go get the Skull Key.",
            "Nice boots. Shame they've never touched floor 120. That's where the Skull Key is.",
        };
        private static readonly string[] LinesWeak =
        {
            "You want a lift? You haven't even reached floor 10. Fight your way down first, hero.",
            "Floor 10. That's all I ask. My grandmother's a turnip and she could do it.",
            "I don't carry anyone who hasn't bled a little. Reach floor 10 on your own legs.",
            "Ha! Look at that clean sword. Go get it dirty. Ten floors, then we talk.",
            "No shortcuts for beginners. Get down to floor 10 the hard way and I'll take it from there.",
            "You've barely scratched the place. Go on. The serpents won't bite. Much.",
            "Earn it. Ten floors down, in one piece, and I'm all yours.",
            "I've had naps longer than your deepest run. Floor 10, big one. Go.",
            "The cavern hasn't even learned your name yet. Go introduce yourself. Floor 10.",
        };
        private static readonly string[] LinesReady =
        {
            "There's my fighter. How deep today?",
            "Back for more? Good. Pick your floor.",
            "Blade's sharp, lamp's lit. Where to?",
            "Ha! Still alive. I had a bet going. Pick a floor.",
            "The cavern's been asking about you. How far down?",
            "Name the floor. I'll get you there, you do the rest.",
            "Ready when you are, big one. Open the book.",
            "You fought for every one of those floors. Choose.",
            "Skip the stairs, keep the glory. Where are we going?",
        };
        private static readonly string[] LinesDeep100 =
        {
            "A hundred floors down and still walking. I'd salute, but my arm's busy.",
            "Floor 100 and beyond. The mummies know you by name now.",
            "You've gone deeper than most ever will. Don't let it go to your head. Where to?",
        };
        private static readonly string[] LinesDeep300 =
        {
            "Three hundred floors. I take back every joke. Most of them.",
            "At this depth the cavern should be afraid of you. Pick a floor, legend.",
            "Past 300? Yoba's beard. One day you'll have to carry me down.",
        };
        private static readonly string[] LinesDepart =
        {
            "Down you go. Give them hell!",
            "Hold on to your hat! And your lunch!",
            "Make it count. And bring me back something shiny.",
            "Go on, then. Try not to die, it's a long walk back.",
            "For the valley! ...and the iridium.",
            "Swing first, ask later!",
            "See you at the bottom. Kidding. There isn't one.",
            "Watch for the serpents. Off you go!",
            "Eat something before you faint. Now go!",
            "Keep your arms and legs inside the magic!",
            "I've only lost two people doing this. Three, tops.",
            "Shallot Airlines. Please don't tip the pilot. Actually, do.",
            "If you meet a mummy, tell her she still owes me money.",
            "I believe in you, big one! Mostly!",
            "Don't scream. It tickles the spell.",
            "You've got this. And if you don't, I get your hat.",
            "Wheee! ...I mean, go forth, brave warrior.",
            "Go be a legend. I'll be here, being cute.",
            "Say hi to the slimes. They never write.",
            "This part itches. Totally normal.",
            "You're my favourite customer. You're also my only one.",
            "I'd come too, but somebody has to guard this lamp.",
            "Look at you, all grown up and off to fight monsters.",
            "Proud of you, big one. Now get out of my cave!",
            "Bend your knees when you land. I always forget to say that.",
            "Come back with a story. A good one. With explosions.",
            "One brave fool, coming right down!",
            "Last one down is a rotten onion!",
            "Was it left then right, or right then left? Oh well!",
            "If you see my other sword down there, it's mine.",
        };

        // now and then the moment gets its own line
        private static readonly string[] LinesDepartHurt =
        {
            "You're bleeding on my floor. Eat something, hero!",
            "Half dead already? That's the spirit! Drink something!",
            "You look terrible. Beautifully terrible. Go!",
        };
        private static readonly string[] LinesDepartLate =
        {
            "It's past your bedtime, big one. Mine too. Go!",
            "A night raid! I like your style.",
            "Watch the clock down there. You pass out, you pay.",
        };
        private static readonly string[] LinesDepartLucky =
        {
            "I smell luck on you today. Or onions. Go!",
            "The spirits are smiling. Go rob the place!",
        };
        private static readonly string[] LinesDepartDeep =
        {
            "That deep? Take my blessing. And a sandwich.",
            "Even I don't nap down there. Go get them, legend!",
            "They tell scary stories about YOU down there.",
        };

        private readonly List<string> departBag = new();

        /// <summary>Something new on every trip: nothing repeats until it has said them all.</summary>
        private string PickDeparture(int floor)
        {
            var who = Game1.player;
            string[]? special = who.health < who.maxHealth / 2 ? LinesDepartHurt
                : Game1.timeOfDay >= 2200 ? LinesDepartLate
                : floor >= 200 ? LinesDepartDeep
                : who.DailyLuck > 0.07 ? LinesDepartLucky : null;
            if (special != null && Game1.random.NextBool(0.4))
                return this.PickLine(special);
            if (this.departBag.Count == 0)
                this.departBag.AddRange(LinesDepart);
            string line = this.departBag[Game1.random.Next(this.departBag.Count)];
            this.departBag.Remove(line);
            return Tr.T(line);
        }

        private string PickLine(string[] lines)
        {
            string line = lines[Game1.random.Next(lines.Length)];
            if (line == this.lastLine && lines.Length > 1)
                line = lines[(Array.IndexOf(lines, line) + 1) % lines.Length];
            this.lastLine = line;
            return Tr.T(line);
        }

        /************ setup ************/

        private void PatchWarrior(Harmony harmony)
        {
            this.TryPatch(KeyWarrior, () =>
            {
                harmony.Patch(
                    AccessTools.Method(typeof(GameLocation), nameof(GameLocation.isCollidingPosition), new[] { typeof(Rectangle), typeof(xTile.Dimensions.Rectangle), typeof(bool), typeof(int), typeof(bool), typeof(Character), typeof(bool), typeof(bool), typeof(bool), typeof(bool) }),
                    postfix: new HarmonyMethod(typeof(MinesCombatExtras), nameof(WarriorCollision_Postfix)));
                string dir = Path.Combine(Mod.Helper.DirectoryPath, "assets", "warrior", "sounds");
                if (Directory.Exists(dir))
                    foreach (string file in Directory.GetFiles(dir, "*.ogg"))
                        this.warriorSounds.Add(Path.GetFileNameWithoutExtension(file));
                Mod.Helper.Events.Content.AssetRequested += (_, e) =>
                {
                    if (!e.NameWithoutLocale.IsEquivalentTo("Data/AudioChanges"))
                        return;
                    e.Edit(asset =>
                    {
                        var data = asset.AsDictionary<string, AudioCueData>().Data;
                        foreach (string name in this.warriorSounds)
                            data[WarriorCue + name] = new AudioCueData { Id = WarriorCue + name, Category = "Sound", FilePaths = new List<string> { Path.Combine(dir, name + ".ogg") }, StreamedVorbis = false, Looped = false };
                    });
                };
                Mod.Helper.Events.GameLoop.ReturnedToTitle += (_, _) => this.ResetWarrior();
                Mod.Helper.Events.GameLoop.UpdateTicked += (_, _) =>
                {
                    if (Context.IsWorldReady)
                        Guard(this, KeyWarrior, this.UpdateWarrior);
                };
            });
        }

        private void ResetWarrior()
        {
            this.travel = Travel.None;
            this.warriorHere = this.warriorMet = this.warriorNear = false;
            this.talkBox = null;
            this.talkedDay = -1;
            this.bubbleUntil = 0;
        }

        private bool LoadWarrior()
        {
            if (this.warriorFailed)
                return false;
            if (this.warrior is { Texture.IsDisposed: false })
                return true;
            try
            {
                var data = Mod.Helper.Data.ReadJsonFile<WarriorData>(WarriorDir + "warrior.json") ?? throw new InvalidDataException("no frame map");
                var sheet = new WarriorSheet
                {
                    Texture = Mod.Helper.ModContent.Load<Texture2D>(WarriorDir + "warrior.png"),
                    CellW = data.Cell[0], CellH = data.Cell[1], Columns = data.Columns, Scale = data.Scale,
                    FeetX = data.Feet[0], FeetY = data.Feet[1], CastHit = data.CastHit,
                    Magic = data.Magic, MagicTexture = data.Magic == null ? null : Mod.Helper.ModContent.Load<Texture2D>(WarriorDir + "magic.png"),
                };
                foreach (var (name, sides) in data.Poses)
                    if (sides.TryGetValue("down", out var frames) && frames.Count > 0)
                        sheet.Poses[name] = frames.Select(f => (f.Frame, Math.Max(20, f.Ms))).ToArray();
                if (!sheet.Poses.ContainsKey("idle"))
                    throw new InvalidDataException("no idle pose");
                this.warrior = sheet;
                return true;
            }
            catch (Exception ex)
            {
                this.warriorFailed = true;
                Monitor.Log("Couldn't load the Skull Cavern warrior's pictures, so it stays away: " + ex.Message, LogLevel.Error);
                return false;
            }
        }

        private void PlayWarrior(string name, bool always = false)
        {
            if (!this.warriorSounds.Contains(name) || (!always && WarriorNow < this.voiceAfter))
                return;
            this.voiceAfter = WarriorNow + 6500; // like the game's Junimos: one sound, then quiet for a while
            try
            {
                Game1.soundBank.GetCue(WarriorCue + name).Play();
            }
            catch (Exception ex)
            {
                Mod.LogOnce("warrior-" + name, $"Couldn't play the warrior's sound {name}: {ex.Message}");
            }
        }

        /************ standing there ************/

        private void SetPose(string name, bool loop = false)
        {
            if (this.warrior?.Poses.ContainsKey(name) != true)
                (name, loop) = ("idle", true);
            if (loop && this.poseLoops && this.pose == name)
                return;
            this.pose = name;
            this.poseLoops = loop;
            this.poseStart = WarriorNow;
        }

        private bool PoseDone => !this.poseLoops && WarriorNow - this.poseStart >= this.warrior!.Length(this.pose);

        private void UpdateWarrior()
        {
            // the trip ends when the map changes, however that came about
            if (this.travel != Travel.None && !InSkullEntrance)
                this.EndTravel();
            bool here = On(KeyWarrior) && InSkullEntrance && Game1.currentLocation.currentEvent == null && !Game1.eventUp && this.LoadWarrior();
            if (here != this.warriorHere)
            {
                // it slips away when a scene starts (or the row is switched off), and comes back after it
                if (InSkullEntrance && this.warriorMet)
                    this.Poof();
                this.warriorHere = here;
                this.warriorNear = false;
                this.bubbleUntil = 0;
                if (!here && this.travel == Travel.Casting)
                    this.EndTravel(); // called off before the spell went off: let the player go (after that, the trip finishes on its own)
                this.SetPose("idle", true);
                this.nextFidget = WarriorNow + 5000;
            }
            this.warriorMet = InSkullEntrance;
            if (!here)
                return;

            double now = WarriorNow;
            if (this.travel != Travel.None)
            {
                this.UpdateTravel();
                return;
            }
            if (this.talkBox != null)
            {
                if (Game1.activeClickableMenu == this.talkBox && this.talkBox is DialogueBox box)
                {
                    // laughs or huffs first, then talks for as long as the text is still appearing
                    if (this.PoseDone || (this.poseLoops && this.pose is "talk" or "idle"))
                        this.SetPose(box.characterIndexInDialogue < box.getCurrentString().Length - 1 ? "talk" : "idle", true);
                    return;
                }
                this.talkBox = null;
                this.SetPose("idle", true);
                this.nextFidget = now + 4000;
            }
            if (Game1.activeClickableMenu != null)
                return;

            bool near = Vector2.Distance(Game1.player.getStandingPosition(), WarriorFeet) < 64 * 2.6f;
            if (near && !this.warriorNear && this.pose == "idle")
            {
                this.SetPose("notice");
                this.PlayWarrior("voice");
            }
            this.warriorNear = near || (this.warriorNear && Vector2.Distance(Game1.player.getStandingPosition(), WarriorFeet) < 64 * 4);

            if (this.shing && this.pose == "fidget1" && now - this.poseStart >= this.ShingAt)
            {
                this.shing = false;
                this.PlayWarrior("shing");
            }
            if (this.pose != "idle" && this.PoseDone)
            {
                this.SetPose("idle", true);
                this.nextFidget = now + Game1.random.Next(6000, 13000);
            }
            else if (this.pose == "idle" && now >= this.nextFidget)
            {
                var fidgets = this.warrior!.Poses.Keys.Where(k => k.StartsWith("fidget")).ToArray();
                if (fidgets.Length > 0)
                {
                    this.SetPose(fidgets[Game1.random.Next(fidgets.Length)]);
                    this.shing = this.pose == "fidget1";
                }
                this.nextFidget = now + 9000;
            }
            if (Context.IsPlayerFree && this.PointingAtWarrior(Mod.Helper.Input.GetCursorPosition()))
                Game1.mouseCursor = Game1.cursor_talk;
        }

        /// <summary>The blade rings on the polish's long frame.</summary>
        private int ShingAt
        {
            get
            {
                var frames = this.warrior!.Poses["fidget1"];
                return frames.TakeWhile(f => f.Ms < 300).Sum(f => f.Ms);
            }
        }

        private void Poof()
        {
            Game1.currentLocation.temporarySprites.Add(new TemporaryAnimatedSprite(5, WarriorFeet - new Vector2(32, 64), Color.White) { layerDepth = 1f });
            Game1.currentLocation.localSound("dwop");
        }

        private bool PointingAtWarrior(ICursorPosition cursor)
            => WarriorBody.Contains((int)cursor.AbsolutePixels.X, (int)cursor.AbsolutePixels.Y) && this.InTalkRange;

        private bool InTalkRange => Vector2.Distance(Game1.player.getStandingPosition(), WarriorFeet) < 64 * 2.3f;

        private static void WarriorCollision_Postfix(GameLocation __instance, Rectangle position, bool isFarmer, Character? character, ref bool __result)
        {
            if (__result || !isFarmer || !instance.warriorHere || __instance != Game1.currentLocation || character != Game1.player || !position.Intersects(WarriorBox))
                return;
            // already inside it (it just came back): let them walk out
            __result = !Game1.player.GetBoundingBox().Intersects(WarriorBox);
        }

        public override void ButtonPressed(ButtonPressedEventArgs e)
        {
            Guard(this, KeyWarrior, () =>
            {
                if (!this.warriorHere || this.travel != Travel.None || !e.Button.IsActionButton() || Mod.Helper.Input.IsSuppressed(e.Button))
                    return;
                var facing = Game1.player.GetGrabTile() * 64;
                bool ahead = this.InTalkRange && new Rectangle((int)facing.X, (int)facing.Y, 64, 64).Intersects(WarriorBox);
                if (!ahead && !this.PointingAtWarrior(e.Cursor))
                    return;
                Mod.Helper.Input.Suppress(e.Button);
                this.TalkToWarrior();
            });
        }

        /************ talking ************/

        /// <summary>The deepest Skull Cavern floor reached, by you or (like the mines' elevator) anyone on the farm.</summary>
        private static int DeepestSkullFloor()
        {
            int Clean(int level) => level >= MineShaft.quarryMineShaft ? 0 : Math.Max(0, level - SkullOffset);
            return Math.Max(Clean(Game1.player.deepestMineLevel), Clean(Game1.netWorldState.Value.LowestMineLevel));
        }

        /// <summary>Every tenth floor you've reached.</summary>
        internal static int LastWarriorStop(int deepest) => deepest < FirstGoal ? 0 : deepest / FloorBookMenu.Step * FloorBookMenu.Step;

        private void TalkToWarrior()
        {
            var who = Game1.player;
            who.Halt();
            who.faceGeneralDirection(WarriorFeet);
            int deepest = DeepestSkullFloor();
            if (!who.hasUnlockedSkullDoor)
            {
                string line = who.hasSkullKey ? Tr.T("You have the key. The door is RIGHT THERE. Do I have to turn it for you?") : this.PickLine(LinesLocked);
                this.Say(line, "unimpressed", "voice", 2);
            }
            else if (deepest < FirstGoal)
                this.Say(this.PickLine(LinesWeak), "laugh", "laugh", 1);
            else if (this.talkedDay == Game1.Date.TotalDays)
                this.OpenFloorBook(); // it has already said hello today
            else
            {
                this.talkedDay = Game1.Date.TotalDays;
                string[] lines = deepest >= 300 ? LinesDeep300 : deepest >= 100 ? LinesDeep100 : LinesReady;
                this.Say(this.PickLine(Game1.random.NextBool(0.35) ? LinesReady : lines), "talk", "voice", deepest >= 100 ? 3 : 0);
                Game1.afterDialogues = this.OpenFloorBook;
            }
        }

        /// <param name="face">Which portrait: 0 neutral, 1 laughing, 2 unimpressed, 3 proud.</param>
        private void Say(string line, string pose, string sound, int face)
        {
            var portraits = Mod.Helper.ModContent.Load<Texture2D>(WarriorDir + "portraits.png");
            var speaker = new NPC(new AnimatedSprite("Characters\\Junimo", 0, 16, 16), Vector2.Zero, "SkullCave", 2, "K4rthus.StardewGCore_Warrior", portraits, true) { displayName = Tr.T(WarriorName) };
            this.SetPose(pose, pose == "talk");
            this.PlayWarrior(sound, always: true);
            Game1.DrawDialogue(new Dialogue(speaker, null, line + (face > 0 ? "$" + face : "")));
            this.talkBox = Game1.activeClickableMenu;
            if (sound != "laugh" && this.warriorSounds.Contains("blip"))
                for (int i = 0, n = Game1.random.Next(4, 8); i < n; i++)
                    DelayedAction.playSoundAfterDelay(WarriorCue + "blip", 330 + i * 95, null, null, 1200 + Game1.random.Next(-200, 201));
        }

        private const string WarriorName = "Sir Shallot";

        private void OpenFloorBook()
        {
            int deepest = DeepestSkullFloor(), last = LastWarriorStop(deepest);
            if (last > 0 && this.warriorHere)
                Game1.activeClickableMenu = new FloorBookMenu(deepest, last, this.StartTravel);
        }

        /************ the spell ************/

        internal void StartTravel(int floor)
        {
            if (!this.warriorHere || this.travel != Travel.None)
                return;
            this.travel = Travel.Casting;
            this.travelFloor = floor;
            this.castStart = WarriorNow;
            this.leaveStart = -1;
            Game1.player.Halt();
            Game1.player.CanMove = false;
            this.SetPose("cast");
            // it shoos you aside, so you don't stand in front of the spell
            this.stepFrom = this.stepTo = Game1.player.Position;
            float side = Game1.player.Position.X + 32 - WarriorFeet.X;
            if (Math.Abs(side) < 80)
            {
                this.stepTo.X = WarriorFeet.X - 32 + (side < -24 ? -84 : 84);
                this.stepTo.Y = Math.Max(this.stepTo.Y, 5 * 64 + 4);
                Game1.player.jump(4f);
            }
            DelayedAction.functionAfterDelay(() =>
            {
                if (this.travel != Travel.None)
                    this.PlayWarrior("cast", always: true);
            }, 500); // its loudest moment then lands on the burst
            this.bubble = this.PickDeparture(floor);
            this.bubbleUntil = WarriorNow + 3700;
            Game1.currentLightSources[WarriorLight] = new LightSource(WarriorLight, 4, WarriorFeet - new Vector2(0, 48), 1.4f, new Color(0, 60, 140), LightSource.LightContext.None, 0L);
        }

        private void UpdateTravel()
        {
            Game1.player.CanMove = false;
            double t = WarriorNow - this.poseStart;
            if (this.travel == Travel.Casting)
            {
                Game1.player.Position = Vector2.Lerp(this.stepFrom, this.stepTo, (float)Math.Clamp(t / 320, 0, 1));
                // the frame where the spell goes off
                int hit = this.pose == "cast" ? this.warrior!.Poses["cast"].Take(this.warrior.CastHit).Sum(f => f.Ms) : 600;
                if (t < hit)
                    return;
                this.travel = Travel.Spinning;
                this.spinStart = WarriorNow;
                this.TotemSpin();
            }
            else if (this.pose == "cast" && this.PoseDone)
                this.SetPose("castHold", true);
        }

        /// <summary>What the game does when you use a warp totem, with the warrior's skull floating up instead of the totem.</summary>
        private void TotemSpin()
        {
            var who = Game1.player;
            var location = Game1.currentLocation;
            who.jitterStrength = 1f;
            location.playSound("warrior");
            who.faceDirection(2);
            who.temporarilyInvincible = true;
            who.temporaryInvincibilityTimer = -4000;
            Game1.changeMusicTrack("silence");
            who.FarmerSprite.animateOnce(new[]
            {
                new FarmerSprite.AnimationFrame(57, 2000, false, false),
                new FarmerSprite.AnimationFrame((short)who.FarmerSprite.CurrentFrame, 0, false, false, this.TotemLeave, true),
            });
            var bits = Mod.Helper.ModContent.Load<Texture2D>(WarriorDir + "bits.png");
            for (int i = 0; i < 3; i++)
            {
                var at = who.Position + new Vector2(i == 0 ? 0 : i == 1 ? -64 : 64, -96);
                location.temporarySprites.Add(new TemporaryAnimatedSprite
                {
                    texture = bits, sourceRect = FloorBookMenu.Skull, sourceRectStartingPos = new Vector2(FloorBookMenu.Skull.X, FloorBookMenu.Skull.Y),
                    interval = 9999f, animationLength = 1, totalNumberOfLoops = 999, position = at, initialPosition = at, delayBeforeAnimationStart = i * 10,
                    motion = new Vector2(0f, i == 0 ? -1f : -0.5f), scale = i == 0 ? 3f : 2f, scaleChange = i == 0 ? 0.01f : 0.005f, alpha = 1f, alphaFade = 0.0075f,
                    shakeIntensity = 1f, xPeriodic = true, xPeriodicLoopTime = 1000f, xPeriodicRange = 4f, layerDepth = 0.98f - i * 0.0001f,
                });
            }
            Game1.screenGlowOnce(new Color(190, 60, 40), false);
            Utility.addSprinklesToLocation(location, who.TilePoint.X, who.TilePoint.Y, 16, 16, 1300, 20, Color.White, null, true);
        }

        private void TotemLeave(Farmer who)
        {
            if (this.travel != Travel.Spinning || !InSkullEntrance)
                return;
            this.travel = Travel.Leaving;
            this.leaveStart = WarriorNow;
            var location = Game1.currentLocation;
            for (int i = 0; i < 12; i++)
                Game1.Multiplayer.broadcastSprites(location, new TemporaryAnimatedSprite(354, Game1.random.Next(25, 75), 6, 1, new Vector2(Game1.random.Next((int)who.Position.X - 256, (int)who.Position.X + 192), Game1.random.Next((int)who.Position.Y - 256, (int)who.Position.Y + 192)), false, Game1.random.NextBool()));
            who.playNearbySoundAll("wand");
            Game1.displayFarmer = false;
            who.temporaryInvincibilityTimer = -2000;
            who.freezePause = 1000;
            Game1.flashAlpha = 1f;
            int n = 0;
            for (int x = who.TilePoint.X + 8; x >= who.TilePoint.X - 8; x--, n++)
                Game1.Multiplayer.broadcastSprites(location, new TemporaryAnimatedSprite(6, new Vector2(x, who.TilePoint.Y) * 64f, Color.White, 8, false, 50f) { layerDepth = 1f, delayBeforeAnimationStart = n * 25, motion = new Vector2(-0.25f, 0f) });
            DelayedAction.fadeAfterDelay(() =>
            {
                if (this.travel == Travel.Leaving && InSkullEntrance)
                {
                    Game1.enterMine(SkullOffset + this.travelFloor);
                    MineShaft.numberOfCraftedStairsUsedThisRun = 0;
                }
                Game1.fadeToBlackAlpha = 0.99f;
                this.RestoreFarmer();
            }, 1000);
        }

        private void RestoreFarmer()
        {
            Game1.screenGlow = false;
            Game1.player.jitterStrength = 0f;
            Game1.displayFarmer = true;
        }

        private void EndTravel()
        {
            this.travel = Travel.None;
            this.bubbleUntil = 0;
            this.SetPose("idle", true);
            Game1.currentLightSources.Remove(WarriorLight);
            this.RestoreFarmer();
            Game1.player.CanMove = true;
            if (Game1.getMusicTrackName() == "silence")
                Game1.changeMusicTrack("none"); // or the cavern's own sounds would never start
        }

        /************ drawing ************/

        public override void RenderedSorted(SpriteBatch b)
        {
            if (!this.warriorHere || this.warrior is not { } sheet || !InSkullEntrance)
                return;
            var frames = sheet.Poses[this.pose];
            double t = Math.Max(0, WarriorNow - this.poseStart);
            int total = sheet.Length(this.pose), frame = frames[^1].Frame;
            if (this.poseLoops)
                t %= total;
            foreach (var f in frames)
            {
                if (t < f.Ms)
                {
                    frame = f.Frame;
                    break;
                }
                t -= f.Ms;
            }
            var feet = Game1.GlobalToLocal(Game1.viewport, WarriorFeet);
            float depth = WarriorFeet.Y / 10000f;
            b.Draw(Game1.shadowTexture, feet, Game1.shadowTexture.Bounds, Color.White * 0.8f, 0f, new Vector2(Game1.shadowTexture.Bounds.Center.X, Game1.shadowTexture.Bounds.Center.Y), 4f, SpriteEffects.None, depth - 0.0001f);
            if (this.travel != Travel.None)
            {
                DrawMagic(b, sheet, feet, depth - 0.0002f, this.castStart, this.leaveStart);
                if (this.travel != Travel.Casting)
                    DrawMagic(b, sheet, Game1.GlobalToLocal(Game1.viewport, Game1.player.getStandingPosition() + new Vector2(0, 8)), Game1.player.getStandingPosition().Y / 10000f - 0.005f, this.spinStart, this.leaveStart);
            }
            var source = new Rectangle(frame % sheet.Columns * sheet.CellW, frame / sheet.Columns * sheet.CellH, sheet.CellW, sheet.CellH);
            b.Draw(sheet.Texture, feet, source, Color.White, 0f, new Vector2(sheet.FeetX, sheet.FeetY), sheet.Scale, SpriteEffects.None, depth);
            if (WarriorNow < this.bubbleUntil)
            {
                string text = Game1.parseText(this.bubble, Game1.smallFont, 420 - 16).Trim();
                var size = Game1.smallFont.MeasureString(text);
                if (feet.Y - 104 - size.Y > 8)
                    SpriteText.drawSmallTextBubble(b, this.bubble, feet - new Vector2(0, 104), 420, 0.99f);
                else
                {
                    // zoomed in, there's no room above its head: the same bubble, upside down, under its feet
                    var at = new Vector2((int)(feet.X - size.X / 2f), (int)feet.Y + 52);
                    IClickableMenu.drawTextureBox(b, Game1.mouseCursors_1_6, new Rectangle(241, 503, 9, 9), (int)at.X - 4, (int)at.Y, (int)size.X + 16, (int)size.Y + 12, Color.White, 4f, false, 0.99f);
                    b.Draw(Game1.mouseCursors_1_6, new Vector2(feet.X - 10, at.Y - 12), new Rectangle(251, 506, 5, 5), Color.White, 0f, Vector2.Zero, 4f, SpriteEffects.FlipVertically, 0.99001f);
                    Utility.drawTextWithShadow(b, text, Game1.smallFont, at + new Vector2(4, 8), Game1.textColor, 1f, 0.99002f, -1, -1, 0.5f);
                }
            }
        }

        private static void DrawMagic(SpriteBatch b, WarriorSheet sheet, Vector2 at, float depth, double start, double fadeStart)
        {
            if (sheet.Magic is not { } m || sheet.MagicTexture == null || m.Loop.Length == 0)
                return;
            int n = (int)((WarriorNow - start) / m.Ms), frame;
            if (fadeStart >= 0)
            {
                n = (int)((WarriorNow - fadeStart) / m.Ms);
                if (n >= m.Fade.Length)
                    return;
                frame = m.Fade[n];
            }
            else
                frame = n < m.Appear.Length ? m.Appear[n] : m.Loop[(n - m.Appear.Length) % m.Loop.Length];
            b.Draw(sheet.MagicTexture, at, new Rectangle(frame * m.Cell[0], 0, m.Cell[0], m.Cell[1]), Color.White, 0f, new Vector2(m.Centre[0], m.Centre[1]), m.Scale, SpriteEffects.None, Math.Max(0, depth));
        }

        private static MenuOption WarriorRow()
            => Toggle(KeyWarrior, "Skull Cavern warrior",
                "Sir Shallot, an Onionling warrior, stands beside the Skull Cavern's door. Once you've opened the door and reached floor 10, talk to it to travel: every tenth floor you reach (10, 20, 30...) becomes a stop. Before that, expect to be teased.",
                "skull cavern elevator onionling floor travel warp levels desert deep book", icon: "skullwarrior", available: () => instance.IsPatched(KeyWarrior));
    }
}
