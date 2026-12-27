using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Characters;
using StardewValley.Menus;
using StardewValley.TokenizableStrings;
using ValleyTools.Framework;
using static ValleyTools.Framework.ActionsOption;

namespace ValleyTools.Features
{
    /// <summary>Player page extras: appearance, names, pet breed, professions and masteries.</summary>
    internal static partial class PlayerLife
    {
        private static string IconOr(string wanted, string fallback) => ModEntry.Instance.Icons.ContainsKey(wanted) ? wanted : fallback;

        private static void Say(string text) => Game1.addHUDMessage(new HUDMessage(text) { noIcon = true });

        public static IEnumerable<MenuOption> Build(ModEntry mod)
        {
            foreach (var o in BuildLooks())
                yield return o;
            foreach (var o in BuildNames())
                yield return o;
            foreach (var o in BuildPets())
                yield return o;
            foreach (var o in BuildProfessions())
                yield return o;
            foreach (var o in BuildPrestige())
                yield return o;
            foreach (var o in BuildMasteries())
                yield return o;
        }

        /************ appearance ************/

        private static IEnumerable<MenuOption> BuildLooks()
        {
            yield return new HeaderOption("Appearance");
            yield return new ActionsOption("player.appearance", "Change appearance", Do("Open", OpenAppearance, "bigSelect"))
            {
                Icon = IconOr("mirror", "player"),
                Available = () => Context.IsWorldReady && !Game1.eventUp,
                Description = "Opens the game's own makeover screen (the one at the Wizard's shrine), for free. Change hair, clothes, colours, skin, eyes and accessory, then press OK to go back to the game. Like the shrine, the game posts a makeover message in chat.",
                Keywords = "look hair skin shirt pants accessory wizard shrine makeover customize",
            };
        }

        private static void OpenAppearance()
        {
            Game1.activeClickableMenu?.exitThisMenu(false);
            Game1.activeClickableMenu = new CharacterCustomization(CharacterCustomization.Source.Wizard);
        }

        /************ names ************/

        private static IEnumerable<MenuOption> BuildNames()
        {
            yield return new HeaderOption("Names");
            yield return new ActionsOption("player.rename.self", "Your name", Do("Rename", RenameSelf, "bigSelect"))
            {
                Icon = IconOr("nametag", "scroll"),
                DynamicLabel = () => Tr.F($"Your name: {Game1.player.Name}"),
                Description = "Type a new name for your farmer. It can't be empty, too long, or the same as a villager or another farmer.",
                Keywords = "rename name farmer",
            };
            yield return new ActionsOption("player.rename.farm", "Farm name", Do("Rename", RenameFarm, "bigSelect"))
            {
                Icon = IconOr("nametag", "scroll"),
                HostOnly = true,
                DynamicLabel = () => Tr.F($"Farm name: {Game1.MasterPlayer.farmName.Value}"),
                Description = "Type a new name for the farm (without the word \"Farm\"). Shared by everyone on the farm.",
                Keywords = "rename name farm",
            };
        }

        private static void RenameSelf()
        {
            NameBox.Open("Your new name", Game1.player.Name, name =>
            {
                string? problem = CheckName(name);
                if (problem == null)
                {
                    foreach (var farmer in Game1.getAllFarmers())
                        if (farmer != Game1.player && string.Equals(farmer.Name, name, StringComparison.OrdinalIgnoreCase))
                            problem = "Another farmer already has that name.";
                    if (Game1.characterData.Keys.Any(k => string.Equals(k, name, StringComparison.OrdinalIgnoreCase)))
                        problem = "A villager already has that name.";
                }
                if (problem != null)
                {
                    Say(problem);
                    return false;
                }
                Game1.player.Name = name;
                Game1.player.displayName = name;
                Say(Tr.F($"You're now called {name}."));
                return true;
            });
        }

        private static void RenameFarm()
        {
            NameBox.Open("New farm name", Game1.MasterPlayer.farmName.Value, name =>
            {
                string? problem = CheckName(name);
                if (problem != null)
                {
                    Say(problem);
                    return false;
                }
                // farmhands keep their own copy of the farm name; offline ones are saved by the host
                foreach (var farmer in Game1.getAllFarmers())
                    farmer.farmName.Value = name;
                Say(Tr.F($"The farm is now {name} Farm."));
                return true;
            });
        }

        /// <summary>The same limits as the new-game name boxes: not empty, fits a 192 px box.</summary>
        private static string? CheckName(string name)
        {
            if (name.Length == 0)
                return "The name can't be empty.";
            if (Game1.smallFont.MeasureString(name).X > 171)
                return "That name is too long.";
            return null;
        }

        /// <summary>The game's naming box without the random-name button; Escape or OK goes back to Stardew G-Core.</summary>
        private sealed class NameBox : NamingMenu
        {
            private readonly ToolsMenu? back;

            private NameBox(string title, string current, Func<string, bool> apply, ToolsMenu? back)
                : base(null, title, current)
            {
                this.back = back;
                this.randomButton.visible = false;
                this.doneNaming = text =>
                {
                    if (apply((text ?? "").Trim()))
                        this.Return();
                };
            }

            public static void Open(string title, string current, Func<string, bool> apply)
            {
                var back = Game1.activeClickableMenu as ToolsMenu;
                Game1.activeClickableMenu = new NameBox(title, current, apply, back);
            }

            private void Return()
            {
                Game1.keyboardDispatcher.Subscriber = null;
                if (this.back != null)
                {
                    Game1.activeClickableMenu = this.back;
                    this.back.Rebuild();
                }
                else
                    Game1.exitActiveMenu();
            }

            public override void update(GameTime time)
            {
                KeyboardState keys = Game1.GetKeyboardState();
                if (Game1.IsPressEvent(ref keys, Keys.Escape))
                {
                    this.Return();
                    return;
                }
                base.update(time);
            }
        }

        /************ pets ************/

        private sealed record Breed(string Type, string Id, string Label);

        /// <summary>Every pet type and breed in Data/Pets, modded ones included.</summary>
        private static List<Breed> AllBreeds()
        {
            var list = new List<Breed>();
            foreach (var (type, data) in Game1.petData)
            {
                if (data?.Breeds == null)
                    continue;
                string typeName = type;
                try
                {
                    typeName = TokenParser.ParseText(data.DisplayName) ?? type;
                }
                catch
                {
                    // keep the id
                }
                for (int i = 0; i < data.Breeds.Count; i++)
                {
                    var breed = data.Breeds[i];
                    if (breed?.Id != null)
                        list.Add(new Breed(type, breed.Id, data.Breeds.Count > 1 ? $"{typeName} {i + 1}" : typeName));
                }
            }
            return list;
        }

        private static IEnumerable<MenuOption> BuildPets()
        {
            yield return new HeaderOption("Pet breed");
            List<Pet> pets;
            List<Breed> breeds;
            try
            {
                pets = Utility.getAllPets();
                breeds = AllBreeds();
            }
            catch
            {
                pets = new();
                breeds = new();
            }
            if (pets.Count == 0 || breeds.Count == 0)
            {
                yield return new NoteOption("player.pet.none", "You don't have a pet yet.");
                yield break;
            }

            string[] labels = breeds.Select(b => b.Label).ToArray();
            foreach (var p in pets)
            {
                var pet = p;
                yield return new ChoiceOption("player.pet." + pet.petId.Value, string.Format(Tr.T("{0}'s breed"), pet.Name), labels,
                    () => breeds.FindIndex(b => b.Type == pet.petType.Value && b.Id == pet.whichBreed.Value),
                    i => SetBreed(pet, breeds[i]))
                {
                    HostOnly = true,
                    CustomLabel = (b, area, enabled) => DrawPetLabel(b, area, pet, enabled),
                    Description = "Turn this pet into another kind or breed, including pets added by mods. Its name and friendship stay the same.",
                    Keywords = "pet dog cat turtle breed type " + pet.Name,
                };
            }
        }

        private static void SetBreed(Pet pet, Breed breed)
        {
            bool main = Game1.MasterPlayer.getPetName() == pet.Name;
            pet.petType.Value = breed.Type;
            pet.whichBreed.Value = breed.Id;
            pet.reloadBreedSprite();
            var data = pet.GetPetData();
            if (pet.GetCurrentPetBehavior() == null && data?.Behaviors?.Count > 0)
                pet.CurrentBehavior = data.Behaviors.Any(b => b.Id == "Walk") ? "Walk" : data.Behaviors[0].Id;
            if (main)
            {
                // the farm's chosen pet type (used by Marnie and some dialogue) follows the first pet, like the shrine does
                Game1.MasterPlayer.whichPetType = breed.Type;
                Game1.MasterPlayer.whichPetBreed = breed.Id;
            }
        }

        private static void DrawPetLabel(SpriteBatch b, Rectangle area, Pet pet, bool enabled)
        {
            var tint = enabled ? Color.White : Color.Gray * 0.7f;
            var box = new Rectangle(area.X - 64, area.Center.Y - 24, 48, 48);
            try
            {
                pet.GetPetIcon(out string asset, out Rectangle src);
                var tex = Game1.content.Load<Texture2D>(asset);
                float scale = Math.Min(box.Width / (float)src.Width, box.Height / (float)src.Height);
                var size = new Vector2(src.Width, src.Height) * scale;
                b.Draw(tex, new Vector2(box.Center.X - size.X / 2, box.Center.Y - size.Y / 2), src, tint, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
            }
            catch
            {
                Ui.IconAt(b, "petbowl", box.X, box.Y, 48, tint);
            }
            Ui.Label(b, pet.displayName ?? pet.Name, area, 0, area.Width, enabled ? Game1.textColor : Ui.Disabled);
        }
    }
}
