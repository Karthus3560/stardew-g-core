using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.Characters;
using StardewValley.GameData.FarmAnimals;
using ValleyTools.Framework;

namespace ValleyTools.Features
{
    /// <summary>
    /// Info page: little markers over animals. A bobbing heart-hand over farm animals and pets you haven't
    /// petted today, a thought bubble with the item when milk, wool and the like are ready, and a drop
    /// over an empty pet bowl.
    /// </summary>
    internal sealed partial class InfoModule
    {
        private const string KeyPetMark = "info.animals.pet";
        private const string KeyProduceMark = "info.animals.produce";
        private const string KeyBowlMark = "info.animals.bowl";
        private const string KeyPetMarkMaxed = "info.animals.pet.maxed";

        private static bool AnyAnimalMarkOn => Val(KeyPetMark, 1) != 0 || Val(KeyProduceMark, 1) != 0 || Val(KeyBowlMark, 1) != 0;

        private void HookAnimalMarks()
        {
            Mod.Helper.Events.Display.RenderedWorld += (_, e) =>
            {
                if (Context.IsWorldReady && AnyAnimalMarkOn && !Game1.eventUp && Game1.currentLocation != null && !Game1.game1.takingMapScreenshot)
                    this.SafeDraw("animal markers", () => DrawAnimalMarks(e.SpriteBatch, Game1.currentLocation));
            };
        }

        private static void DrawAnimalMarks(SpriteBatch b, GameLocation location)
        {
            bool petOn = Val(KeyPetMark, 1) != 0, produceOn = Val(KeyProduceMark, 1) != 0;
            bool skipMaxed = Val(KeyPetMarkMaxed, 0) != 0;
            float t = (float)Game1.currentGameTime.TotalGameTime.TotalSeconds;

            if (petOn || produceOn)
            {
                foreach (var animal in location.animals.Values)
                {
                    float bob = (float)Math.Sin(t * 3 + animal.myID.Value % 7) * 4f;
                    var head = HeadOf(animal);
                    // a ready produce bubble wins over the hand: it's the more useful thing to see
                    if (produceOn && ReadyProduce(animal) is { } produceId)
                        DrawProduceBubble(b, head + new Vector2(0, bob), produceId);
                    else if (petOn && !animal.wasPet.Value && !(skipMaxed && animal.friendshipTowardFarmer.Value >= 1000))
                        DrawMark(b, "petmarker", head + new Vector2(0, bob), 50);
                }
            }

            if (petOn)
            {
                foreach (var pet in location.characters.OfType<Pet>())
                {
                    bool petted = pet.lastPetDay.TryGetValue(Game1.player.UniqueMultiplayerID, out int day) && day == Game1.Date.TotalDays;
                    if (petted || (skipMaxed && pet.friendshipTowardFarmer.Value >= 1000))
                        continue;
                    float bob = (float)Math.Sin(t * 3) * 4f;
                    var box = pet.GetBoundingBox();
                    DrawMark(b, "petmarker", new Vector2(box.Center.X, box.Top - 72 + bob), 50);
                }
            }

            if (Val(KeyBowlMark, 1) != 0)
            {
                foreach (var bowl in location.buildings.OfType<PetBowl>())
                {
                    if (bowl.watered.Value)
                        continue;
                    float bob = (float)Math.Sin(t * 2.5f) * 3f;
                    var at = new Vector2((bowl.tileX.Value + bowl.tilesWide.Value / 2f) * 64f, bowl.tileY.Value * 64f - 24 + bob);
                    DrawMark(b, IconOr("tile_water", "petbowl"), at, 40);
                }
            }
        }

        /// <summary>Just above the animal's head, in world pixels.</summary>
        private static Vector2 HeadOf(FarmAnimal animal)
        {
            var box = animal.GetBoundingBox();
            int height = (animal.Sprite?.SpriteHeight ?? 16) * 4;
            return new Vector2(box.Center.X, box.Bottom - height - 20);
        }

        /// <summary>The produce waiting to be collected with a tool (milk, wool...), or null. Eggs, truffles and the like are left out: they're dropped on the ground.</summary>
        private static string? ReadyProduce(FarmAnimal animal)
        {
            string? produce = animal.currentProduce.Value;
            if (string.IsNullOrEmpty(produce) || !animal.isAdult())
                return null;
            var data = animal.GetAnimalData();
            if (data == null || data.HarvestType != FarmAnimalHarvestType.HarvestWithTool)
                return null;
            return produce;
        }

        private static void DrawMark(SpriteBatch b, string icon, Vector2 world, int size)
        {
            if (!Mod.Icons.ContainsKey(icon))
                return;
            var screen = Game1.GlobalToLocal(Game1.viewport, world);
            Ui.IconAt(b, icon, (int)screen.X - size / 2, (int)screen.Y - size, size);
        }

        private static void DrawProduceBubble(SpriteBatch b, Vector2 world, string produceId)
        {
            var screen = Game1.GlobalToLocal(Game1.viewport, world);
            const int size = 72;
            int x = (int)screen.X - size / 2, y = (int)screen.Y - size;
            if (Mod.Icons.ContainsKey("producebubble"))
                Ui.IconAt(b, "producebubble", x, y, size);
            else
                b.Draw(Game1.emoteSpriteSheet, new Rectangle(x, y, size, size), new Rectangle(0, 64, 16, 16), Color.White);
            var item = ItemRegistry.GetDataOrErrorItem(ItemRegistry.QualifyItemId(produceId) ?? produceId);
            var tex = item.GetTexture();
            var src = item.GetSourceRect();
            b.Draw(tex, new Rectangle(x + 18, y + 13, 36, 36), src, Color.White);
        }

        private IEnumerable<MenuOption> AnimalMarkRows()
        {
            yield return new HeaderOption("Animal markers");
            yield return RowToggle(KeyPetMark, "Not petted yet", "A little heart-hand bobs over farm animals and pets you haven't petted today.",
                "pet petting animal cow chicken dog cat hand heart marker", IconOr("petmarker", "hand"));
            yield return new ToggleOption(KeyPetMarkMaxed, "Skip best friends", () => Val(KeyPetMarkMaxed, 0) != 0, v => Set(KeyPetMarkMaxed, v))
            {
                Description = "No hand over animals and pets whose friendship is already full.",
                Keywords = "pet max friendship hide hand",
                Icon = IconOr("heartfill", "heart"),
                Available = () => Val(KeyPetMark, 1) != 0,
            };
            yield return RowToggle(KeyProduceMark, "Produce ready", "A thought bubble with the item over animals whose milk, wool or the like is ready to collect with a tool.",
                "milk wool produce ready collect pail shears bubble cow goat sheep", IconOr("producebubble", "item:(T)MilkPail"));
            yield return RowToggle(KeyBowlMark, "Empty pet bowl", "A little drop bobs over the pet bowl while it's empty, so you remember to fill it.",
                "pet bowl water empty fill dog cat", IconOr("petbowl", "tile_water"));
        }
    }
}
