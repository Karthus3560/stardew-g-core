# Stardew G-Core: menu catalogue (draft)

Every tab of the F7 menu in menu order (top tabs, then side tabs, then Settings), with each section and option. Made from the code (`ModEntry.CreatePages`, `Features/*.cs`, `Framework/MenuLayout.cs`). Source for `docs/nexus/description.bbcode`.

# Top tabs

## Favourites
Star any option on any page and it shows up here, one click away.

## Player

### Survival
- **Infinite energy**: Your energy stays full.
- **Infinite health**: Your health stays full.
- **Restore now**: Refills energy and health once.
- **Rest while sitting**: Sitting on a chair, bench or log slowly brings back energy and health.
- **Resting restores sanity**: With Fear and Hunger installed, sitting also brings sanity back.
- **Auto-eat when tired**: Eats the cheapest snack in your backpack when energy or health gets low. Cooked dishes and artisan goods are never eaten.

### Skills
- **XP multiplier**: Multiplies all skill XP you earn.
- **Farming, Fishing, Foraging, Mining, Combat**: Raise or lower each skill. Raising grants the XP, so you still pick professions when you sleep.
- **All skills**: Every skill to level 10 at once.

### Money
- **Money**: Add or remove gold (the team wallet if money is shared).

### Appearance and names
- **Change appearance**: Opens the Wizard's makeover screen for free.
- **Your name / Farm name**: Rename your farmer or the farm.

### Professions
- **Level 5 and level 10 for each skill**: Pick, switch or reset professions for free, like the Statue of Uncertainty.

### Masteries
- **Mastery**: Adds the XP for the next mastery level (up to 5).
- **Mastery perk for each skill**: Claims that skill's mastery perk and its reward.

### Buff maker
- **Stat sliders**: Speed, the five skills, luck, attack, defense, immunity, magnetic radius and max energy.
- **Buff lasts**: How long the custom buff lasts, up to all day.
- **Custom buff**: Apply gives you one buff with the stats above. Clear removes it.

## Time & Weather

### Clock
- **Freeze time**: Stops the clock until you turn it off.
- **Time speed**: Makes in-game minutes pass slower or faster.
- **Set time**: Jump to 6 AM, noon or 6 PM, or one hour back or forward.

### Weather
- **Rain dance**: Rain, storm, snow or clear skies right now. Rain waters the crops.
- **Tomorrow's weather**: Pick tomorrow's weather.
- **Weather plan**: Set the weather up to a week ahead, one row per day.

### Luck
- **Lucky day**: Holds daily luck at the level you pick, every day.

### Date
- **Season**: Change the season now.
- **Day of month**: Change today's date.
- **Year**: Change the year.

## Tools & Reach

### Area tools
- **Hoe area**: Every hoe swing tills a square, up to 9x9.
- **Watering can area**: Every watering can swing waters a square.
- **Infinite water**: Your watering can never runs dry.
- **Seed burst**: Planting one seed also plants the empty tilled soil around it.

### Scythe
- **Scythe sweep**: Each swing cuts and harvests in a circle around you.
- **Scythe harvests everything**: Also picks hand-harvested crops, forage (modded too) and ripe bushes.
- **Scythe skips grass**: Leaves grass standing for hay but still clears weeds.
- **Dig spots without a hoe**: Artifact and seed spots are dug up by the scythe or the action button.

### Destruction
- **One-hit destroy**: Trees, stumps, boulders, rocks and giant crops break in one hit.
- **Ignore tool level**: Big stumps and boulders accept any axe or pickaxe.
- **Chain chop**: Felling a tree fells every tree connected to it.

### Reach & auras
- **Pickup radius**: Dropped items fly to you from further away, up to the whole map.
- **Long reach**: Pick forage, open chests, pet animals and talk from far away.
- **Watering aura**: Soil around you gets watered as you walk.
- **Growth aura**: Crops near you grow one day every 2 seconds.
- **Forage sense**: Highlights forage and dig spots, with arrows to ones off screen.

### Convenience
- **Auto tool**: Switches to the right tool in your hotbar for what you hit.

### Upgrades
- **Instant tool upgrades**: Clint upgrades your tool on the spot.

### Chests
- **Stash to nearby chests**: A key that puts backpack items into nearby chests that already hold them.
- **Stash radius**: How far away a chest can be for the stash key.
- **Chests**: Find an item in every chest in the world, or sort the chests where you stand.

## Combat

### Damage
- **One-hit kill**: Every hit kills the monster.
- **Damage multiplier**: Multiplies weapon, slingshot and bomb damage.
- **Crit chance bonus**: Adds to your critical hit chance.
- **Crit power**: Multiplies critical hit damage.
- **Life steal**: Damage you deal heals you by a share you pick.
- **Attack aura**: Nearby monsters take a hit from your weapon twice a second.

### Defence & control
- **Untouchable**: Monsters can't hurt you or knock you back.
- **Bullet time**: Monsters near you move in slow motion, with a strength slider.
- **Monster pull**: Push nearby monsters away, or pull them all into a pack around you.
- **Monster health bars**: Health bars over hurt monsters, or all of them.
- **Bigger damage numbers**: Makes the floating damage numbers easier to read.

### Shockwave
- **Shockwave**: A key that blasts every monster within 16 tiles.
- **Blast now**: Fires a shockwave right away.

### Weapon workshop
- **Enchantments**: Add or remove any enchantment that fits the item in your hand. Replace or stack them.
- **Gem forges**: Set the gem forge levels on the held weapon.
- **Galaxy Soul forges**: Forge a galaxy weapon up to its Infinity version.

### Ring fusion
- **Fuse rings**: Join two rings from your bag into one, for free.

## Movement

### Walking
- **Move speed**: Walk and run faster.
- **No-clip**: Walk through walls, water, fences and furniture.

### Quick travel
- **Dash**: A key that blinks you forward a few tiles.
- **Teleport to cursor**: A key that jumps you to the tile under the mouse.
- **Horse whistle**: A key that calls your horse to you.
- **Jump**: A jump key. Steer in the air to clear fences, rivers, rocks and bushes.
- **Jump height**: How high and how long each jump is.
- **Horse speed**: Ride faster.
- **Minecart**: Opens the minecart list from anywhere (with its own key).
- **Minecarts before repair**: The minecart list works before the minecarts are fixed.
- **Double jump**: Press jump again in the air for a second boost.
- **Glide**: Hold jump while falling to float down slowly.

## Teleport
In the Book style, Teleport opens as a big map page with a grid of places.

### Waypoints
- **Save this spot**: Remember where you stand. Waypoints are saved per farm.
- **Your waypoints**: Go to or delete each saved spot.

### Locations
- **Every location**: Every place in the game, modded ones too, with a live map preview. Click to go.

## Progress

### Active quests
- **Each quest in your journal**: Complete it the normal way, with follow-ups and rewards.

### Special orders
- **Each running order**: Mark every goal done so the order finishes.

### Currencies
- **Qi Gems**: Add or remove Qi Gems.
- **Golden walnuts**: Add walnuts to spend.
- **Casino Qi coins**: Add casino coins.

### Unlocks
- **Special items**: Forest Magic, Dwarvish Translation Guide, Rusty Key, Club Card, Special Charm, Skull Key, Magnifying Glass, Dark Talisman, Magic Ink, Bear's Knowledge, Spring Onion Mastery and Key To The Town.
- **Places**: Open early: desert bus, Skull Cavern, sewers, Ginger Island boat, railroad, Secret Woods, Witch's Hut and quarry.

### Island parrots
- **Qi's Walnut Room door**: Opens the door without finding 100 walnuts.
- **Each parrot upgrade**: Finished for free, no walnuts spent.

### Museum donations
- **Donate everything you carry**: Gives Gunther every artifact and mineral he still needs, and lists what's missing.

### Your stardrops
- **Each stardrop**: Mark it found and raise your max energy.

## Info & View

### Look closer
- **Crop info on hover**: Crop name, days left, watered or not, and regrowth.
- **Machine info on hover**: What a machine is making and how long is left.
- **Bundle hints on items**: A note on items an unfinished bundle still needs.
- **Gift tastes on hover**: How a villager feels about the item you hold.

### Daily notes
- **Luck and weather badge**: Today's luck and tomorrow's weather under the clock.
- **Birthday reminder**: Each morning, today's birthdays and the loved gifts you carry.
- **Also tomorrow's birthdays**: The reminder also names tomorrow's birthdays.

### Camera & view
- **Photo mode**: Hide the HUD and fly the camera around.
- **Night vision**: No darkness anywhere, only on your screen.
- **Zoom out**: See far more of the map than the game's 75% limit.

## Junimos

### Crew
- **Junimo crew**: Little Junimos follow you and do the jobs you pick.
- **Crew size**: 1 to 10 Junimos.
- **Crew colour**: One colour, mixed, random, or rainbow.
- **Work speed**: How fast the crew walks and works.
- **Match my tools**: The crew is only as strong and fast as your own axe and pickaxe.
- **Own pace each**: Each Junimo works at its own pace.

### Jobs
- **Pick up items**: Fetch forage and items on the ground.
- **Clear debris**: Weeds, twigs and small stones.
- **Chop stumps & logs**: Large stumps and hollow logs into hardwood.
- **Chop trees**: Fell grown trees. Tapped and fruit trees are left alone.
- **Clear saplings too**: Also pull up tree seeds and young saplings.
- **Mining**: Rocks, ore and gem nodes, in the mines too.
- **Big boulders**: Also big boulders and meteorites.
- **Water crops**: Water dry crops in the work area.
- **Harvest crops**: Harvest ripe crops. Flowers stay for your bees.
- **Crab pots**: Empty and re-bait crab pots.

### Work area & delivery
- **Work area**: Around you, the whole location, or an area you mark.
- **Radius**: How far from you the crew works.
- **Mark area**: Mark two corners of the work area.
- **Deliver to harvest chest**: Put what the crew collects in the harvest chest instead of your bag.

### Fishing crew
- **Junimos fish for you**: Some of the crew cast little rods and catch what really bites there, modded fish too.
- **Fishers**: How many of the crew fish.
- **Catch goes to**: A chest by the water, or your bag.
- **Trash catches**: Keep trash, or throw it back and try again.

### Starter farm (experimental)
- **Layout**: Auto (best sprinkler you have) or a fixed design. Add your own as text files.
- **Place on map**: Pick the spot on a map with a live preview.
- **Farm area**: The size of the area for the Auto layout.
- **Materials**: Use my items, or Free.
- **Paths between blocks**: Walkways from the path you have most of, or none.
- **Junimo Hut in the middle**: Builds a hut so its Junimos harvest the beds.
- **Show plan**: Draws the planned layout in the world.
- **Starter farm**: Start or stop. The crew clears, tills, places sprinklers and builds.

## G Squad (separate mod)
Only shows when [G Squad](https://www.nexusmods.com/stardewvalley/mods/56913) is installed: hire helpers at the Adventurer's Guild. Hire Help is no longer part of G-Core.

## Shops

### Shop options
- **Show festival and event shops**: Also lists shops that only open during festivals.
- **Back to Stardew G-Core after shopping**: Closing a shop brings you back to this tab.
- **Free shopping**: Everything in shops costs nothing.
- **Sell price**: Multiplies what items sell for.

### Every shop
- **Open any shop**: Town, farm, adventure, desert, Ginger Island, secret shops, catalogues, festivals and modded shops, from anywhere.
- **Marnie's animals**: Buy farm animals.
- **Robin's buildings**: Build, move or upgrade farm buildings.
- **Wizard's buildings**: Obelisks, the gold clock and other magic buildings.
- **Clint's geode cracking**: Have Clint open geodes for you.

## What Am I Missing?
Read from the game data, so modded fish, crops and villagers show up.

### Options
- **Plan for**: This season, or get ready for next season.
- **Show done items**: Also list what you already did, with a green check.

### Checklists
- **Fish**: Fish not caught yet, with where, when and weather.
- **Crops**: Crops not shipped yet, with grow time and where to buy seeds.
- **Forage**: Seasonal forage not shipped yet.
- **Birthdays**: This season's birthdays.
- **Festivals**: Festivals still to come.
- **Bundle items**: Seasonal items your bundles still need.
- **Recipes**: Recipes with this season's ingredients you haven't made.
- **Collections**: How far each collection is.

# Side tabs

## Farm

### Crops
- **Grow everything**: Every crop and fruit tree is ready to harvest.
- **Grow: wild trees too**: Also grows wild trees from seed or sapling to full size.
- **Grow: every location**: Also reaches crops and trees outside the farm.
- **Grow around me**: Grows only what is near you, with a radius slider.
- **Crops survive seasons**: Crops stay alive when the season changes.
- **Plant in any season**: Plant any seed outdoors in any season, modded crops too.
- **Giant crop chance**: Extra chance each night for a giant crop.

### Harvest & water
- **Auto-harvest each morning**: Ripe crops and fruit go into your harvest chest.
- **Harvest chest**: Mark the chest to use, or harvest now.
- **Scarecrow aura**: Crows never eat crops on the farm.
- **Bigger sprinklers**: Every sprinkler waters extra tiles.
- **Better quality**: Crops and forage are more likely to be silver, gold or iridium.
- **Golden touch**: A chance that what you pick up comes out doubled.
- **Auto-replant**: Harvested crops are replanted with the same seed, for free.
- **Auto-water every morning**: All crops are watered each morning, garden pots too.
- **Show sprinkler and scarecrow ranges**: Highlights the tiles a sprinkler or scarecrow covers.

### Buildings
- **Finish construction**: Buildings under construction are done right away.
- **Instant construction**: Anything Robin builds is finished as soon as you order it.
- **Farmhouse**: Adds the next farmhouse upgrade now.
- **Build anywhere**: Place buildings on any clear tile of the farm.
- **Free buildings**: Building and upgrading cost no money or materials.
- **Fences never decay**: Fences and gates never break down.

## Villagers

### Friendship
- **Every villager**: Max hearts with everyone.
- **Gift any day**: No daily or weekly gift limit.
- **Hearts never go down**: Friendship never drops.

### Find & control
- **Villagers on the map**: See where every villager is on the map.
- **Villager**: Pick a villager for Summon and Go to.
- **Summon / Go to**: Bring a villager to you, or warp next to them.
- **Freeze villagers**: Villagers stand still. You can still talk and give gifts.

### Romance
- **Sweetheart**: Pick who Date and Marry tomorrow work on.
- **Romance**: Start dating, or get engaged and marry tomorrow.
- **Your children**: Babies become toddlers right away.

### Villagers
- **Hearts for every villager**: Add or remove hearts, with portraits and their loved gifts.

## Animals

### Herd
- **Every farm animal**: Pet all, collect all, or max all hearts and happiness.
- **Pet & feed animals**: Pets and feeds every animal.
- **Animals always happy**: Always full, happy and at max friendship.
- **Produce every day**: Adults make produce every day.
- **Auto-pet & collect**: Each morning, pets every animal and puts produce in the harvest chest.
- **Collect every hour**: Also collects every in-game hour.
- **Collect into harvest chest**: Do it right now.
- **Babies grow up instantly**: Baby animals become adults right away.
- **Barn animal births**: Normal, every night, or never.

### Marnie's shop
- **Any animal**: Marnie sells every animal type and colour, modded ones too.
- **Animal price**: Normal or free.

### Your animals
- **Every animal**: Pet, collect, max or rename each one, with markers for petted, fed and produce.

### Pets
- **Fill pet bowl every morning**: Pet bowls are filled each morning.
- **Pet your pet every morning**: Daily friendship for your pets.
- **Pet friendship**: Max friendship with every pet.
- **Each pet**: Pet or max one pet.
- **Pet breed**: Turn a pet into another kind or breed, modded too. Name and friendship stay.

## Fishing

### Auto fishing
- **Auto fishing**: Cast once yourself, then it hooks, reels and casts again while you stand still.
- **Take treasure for me**: Treasure goes straight into your backpack.
- **Stop when backpack is full**: Auto fishing stops once your backpack has no free slot.

### Biting
- **Instant bite**: A fish bites right after the bobber lands.
- **Any fish, any time**: Season, weather and time are ignored, legendaries included.

### Fish finder
- **Fish finder**: Fish you can catch here: green if caught before, red if not.
- **Fish finder size**: Small to huge.
- **Only with a fishing rod**: Show it only while you hold a rod.

### Catching
- **Auto-reel**: The bar follows the fish, so every catch is perfect.
- **Instant catch**: The fish is caught as soon as the minigame opens.
- **Catch bar size**: A taller green bar.
- **Fish speed**: Slower fish.

### Catches & treasure
- **Junk catches**: Normal, never, or always.
- **Treasure chests**: Normal, every catch, or never.
- **Treasure loot**: Normal, bonus, rich or random loot.

## Mines

### Floor jump
- **Area**: The Mines, Skull Cavern or the Volcano.
- **Floor / Volcano floor**: The floor to jump to.
- **Jump to floor**: Warps you to the chosen floor.
- **Infested floor**: Warps you to a monster-infested floor.
- **Unlock every elevator floor**: The elevator stops at every floor down to 120.

### Danger mode
- **Dangerous Mines**: Qi's harder Mines, on or off.
- **Dangerous Skull Cavern**: Qi's harder Skull Cavern, on or off.

### Digging & loot
- **Infinite bombs**: Bombs are never used up.
- **Ladder in every rock**: Every rock you break opens a ladder.
- **Show ladders and shafts**: Marks ladders and shafts, with edge arrows.
- **Ore and geodes**: Multiplies ore, coal, gems and geodes from rocks.
- **X-ray rocks**: Shows what each ore, gem and geode node drops.
- **Auto-mine**: Rocks near you break as if you hit them.

### Monsters
- **Peaceful mines**: No monsters in the Mines, Skull Cavern and Volcano.

## Monsters

### Spawning
- **Amount per spawn**: How many monsters each Spawn button makes.
- **Stronger spawns**: Multiplies their health and damage.
- **Spawned monsters drop loot**: Off: spawned monsters drop nothing.
- **Clear monsters here**: Remove spawned monsters, or all of them.

### Monster list
- **Every monster**: Over 50 monsters in groups (slimes, flyers, cave critters, crabs and golems, undead, volcano and desert) plus monsters from other mods, each with a Spawn button.

## Items

### Spawn
- **Item spawner**: Browse every item, every flavored variant and modded machine outputs, and click to get it.

### Backpack & supplies
- **Bigger backpack**: All 36 slots right away.
- **Seeds, bait and tackle never run out**: Seeds, bait and tackle are never used up.

### Geodes
- **Hold to open**: Hold the button at Clint's to crack a whole stack.
- **Geode animation speed**: Speeds up Clint's hammer.

## Machines

### All machines
- **Every machine finishes instantly**: Every machine, modded too, is ready as soon as you load it.
- **Machine aura**: Machines near you finish as you walk past.
- **Finish everything now**: Every working machine everywhere is ready at once.
- **Show every machine type**: Also list machines you haven't placed yet.

### Each machine type
- **One switch per machine**: Pick which machines finish instantly. Grouped into artisan goods, refining, farm and nature, other and modded.

## Cooking & Crafting

### Kitchen
- **Cook anywhere**: Opens the cooking menu wherever you are.
- **Dish quality**: Normal, lucky, or a fixed star quality.
- **Free cooking**: Cook any known recipe without ingredients.
- **Free crafting**: Craft any known recipe without materials.
- **Craft from farm chests**: Crafting and cooking use materials from every chest on the farm.

### Recipes
- **Learn all recipes**: Every cooking or crafting recipe, mod recipes too.
- **Undo learned here**: Forget only the recipes this menu taught you.
- **Show / Which recipes**: Filter by cooking or crafting, known or unknown.
- **Every recipe**: Learn or forget each one.

## Bundles

### Community Center rooms
- **Complete room**: Finish every bundle left in a room.
- **Each bundle**: See what's missing and complete it, remixed bundles too.

# Settings

## Settings

### Menu
- **Open menu key**: The key or controller button that opens the menu.
- **Button in game menu**: A G-Core tab in the game's Esc menu.
- **Remember last page**: Reopen on the page you used last.
- **Menu style**: Classic or Book.
- **Page-turn animation**: A page turn when you switch pages (Book style).

### Power keys
- **Keys**: Shockwave, dash, jump, teleport to cursor, horse whistle, stash and minecart.

### Presets
- **New preset**: Save the current settings.
- **Each preset**: Load, overwrite or delete it.

### Reset
- **All cheats**: Turn everything off. Favourites, presets and waypoints are kept.
