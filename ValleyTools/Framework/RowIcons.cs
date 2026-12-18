using System.Collections.Generic;

namespace ValleyTools.Framework
{
    /// <summary>Which icon (assets/{name}.png) each option row shows. Exact ids win, then the longest matching prefix.</summary>
    internal static class RowIcons
    {
        /// <summary>Rows whose own icon is shared with another row: each gets its own picture (from the 2026-12 duplicate and icon audit).</summary>
        private static readonly Dictionary<string, string> Own = new()
        {
            ["settings.animations"] = "pageturn",
            ["settings.lastpage"] = "bookmark",
            ["settings.preset.new"] = "newpreset",
            ["player.mastery.0"] = "mastery_farming",
            ["player.mastery.1"] = "mastery_fishing",
            ["player.mastery.2"] = "mastery_foraging",
            ["player.mastery.3"] = "mastery_mining",
            ["player.mastery.4"] = "mastery_combat",
            ["player.special.forestmagic"] = "forestmagic",
            ["player.special.dwarvish"] = "dwarfbook",
            ["player.special.rustykey"] = "key_rusty",
            ["player.special.clubcard"] = "clubcard",
            ["player.special.specialcharm"] = "charm",
            ["player.special.skullkey"] = "key_skull",
            ["player.special.magnifyingglass"] = "magnifier",
            ["player.special.darktalisman"] = "talisman",
            ["player.special.magicink"] = "magicink",
            ["player.special.bear"] = "bearbook",
            ["player.special.springonion"] = "onionbadge",
            ["player.special.townkey"] = "key_town",
            ["items.spawner"] = "spawner",
            ["shops.festivals"] = "festival",
            ["shops.menu.geodes"] = "geode",
            ["animals.pets.max"] = "petmax",
            ["animals.pets.pet"] = "petpet",
            ["animals.shop.price"] = "animalprice",
            ["combat.blast"] = "blastnow",
            ["combat.enchstack"] = "enchantstack",
            ["combat.hpbars"] = "hpbar",
            ["combat.lifesteal"] = "lifesteal",
            ["combat.onehit"] = "onehitkill",
            ["combat.ws.fuse"] = "ringfuse",
            ["combat.ws.galaxysoul"] = "galaxysoul",
            ["combat.ws.pick"] = "enchantpick",
            ["combat.ws.ringa"] = "ring",
            ["combat.ws.ringb"] = "ringb",
            ["cooking.forgetlearned"] = "forgetrecipe",
            ["cooking.freecraft"] = "freecraft",
            ["cooking.known"] = "knownfilter",
            ["cooking.list"] = "recipefilter",
            ["farm.animals.autocollect.hourly"] = "hourly",
            ["farm.animals.happy"] = "happyanimal",
            ["farm.autoharvest"] = "autoharvest",
            ["farm.autowater"] = "morningwater",
            ["farm.build"] = "finishbuild",
            ["farm.chest"] = "harvestchest",
            ["farm.fences"] = "fence",
            ["farm.giantchance"] = "giantchance",
            ["farm.grow.everywhere"] = "growworld",
            ["farm.grow.radius"] = "growradius",
            ["farm.grow.trees"] = "growtree",
            ["farm.instantbuild"] = "instantbuild",
            ["farm.quality"] = "cropquality",
            ["farm.seasonproof"] = "seasonproof",
            ["fishing.auto"] = "autofish",
            ["fishing.autotreasure"] = "autoloot",
            ["fishing.drain"] = "meterdrain",
            ["fishing.finderrod"] = "rodhold",
            ["fishing.findersize"] = "findersize",
            ["fishing.gain"] = "meterfill",
            ["fishing.instantcatch"] = "instantcatch",
            ["fishing.minigame"] = "instantcatch",
            ["fishing.stopfull"] = "backpackfull",
            ["fishing.treasuremode"] = "treasurechest",
            ["friends.giftsanyday"] = "giftanyday",
            ["friends.max"] = "maxhearts",
            ["friends.nodecay"] = "heartshield",
            ["friends.romance"] = "pendant",
            ["friends.romancepick"] = "bouquet",
            ["friends.tastes"] = "gifttaste",
            ["info.animals.bowl"] = "bowlempty",
            ["info.animals.pet.maxed"] = "bestfriend",
            ["info.badge"] = "dailybadge",
            ["info.birthdaymsg"] = "birthdaymsg",
            ["info.crops"] = "cropinfo",
            ["info.machines"] = "machineinfo",
            ["info.prices"] = "valuetip",
            ["info.xp.always"] = "xpkeep",
            ["items.freeshop"] = "freeshop",
            ["items.geodespeed"] = "geodespeed",
            ["items.instantmachines"] = "instantmachines",
            ["items.sellmult"] = "sellmult",
            ["junimos.area"] = "crewarea",
            ["junimos.chest"] = "crewchest",
            ["junimos.fish"] = "junimofish",
            ["junimos.fishchest"] = "fishchest",
            ["junimos.fishers"] = "junimofishers",
            ["junimos.matchtools"] = "matchtools",
            ["junimos.plan.map"] = "placemap",
            ["junimos.plan.materials"] = "materials",
            ["junimos.plan.preview"] = "planpreview",
            ["junimos.plan.run"] = "startplan",
            ["junimos.plan.size"] = "plansize",
            ["junimos.radius"] = "crewradius",
            ["junimos.saplings"] = "sapling",
            ["junimos.speed"] = "junimospeed",
            ["junimos.water"] = "junimowater",
            ["machines.showall"] = "allmachines",
            ["mines.area"] = "dungeonpick",
            ["mines.automine"] = "automine",
            ["mines.elevator"] = "elevator",
            ["mines.go"] = "ladder",
            ["mines.hardmines"] = "dangermines",
            ["mines.hardskull"] = "dangerskull",
            ["mines.infbombs"] = "infbomb",
            ["mines.infested"] = "infested",
            ["mines.monsters"] = "monsterpull",
            ["mines.oremult"] = "oremult",
            ["mines.showladders"] = "showladders",
            ["mines.volcanofloor"] = "volcano",
            ["missing.season"] = "seasonplan",
            ["missing.showdone"] = "showdone",
            ["monsters.amount"] = "spawnamount",
            ["monsters.clear"] = "clearmonsters",
            ["monsters.loot"] = "monsterloot",
            ["monsters.strength"] = "strongspawn",
            ["move.doublejump"] = "doublejump",
            ["move.glide"] = "glide",
            ["move.horsespeed"] = "horsespeed",
            ["move.jumpheight"] = "jumpheight",
            ["move.minecartany"] = "minecartfix",
            ["player.autoeat"] = "autoeat",
            ["player.rename.farm"] = "farmsign",
            ["player.rest"] = "sitrest",
            ["player.restsanity"] = "sanity",
            ["progress.island.qiroom"] = "walnut",
            ["progress.museum.donate"] = "donate",
            ["progress.qigems"] = "qigem",
            ["progress.walnuts"] = "walnutcount",
            ["settings.boardbuttons"] = "boardbuttons",
            ["settings.theme"] = "menustyle",
            ["shops.festivals"] = "festival",
            ["shops.menu.geodes"] = "geode",
            ["specials.bulletstrength"] = "slowpower",
            ["time.year"] = "yearpick",
            ["tools.chests"] = "chestfind",
            ["tools.stash"] = "stash",
            ["tools.stashradius"] = "stashrange",
            ["tools.tier"] = "toollevel",
            ["tp.save"] = "savespot",
            ["world.buildanywhere"] = "buildanywhere",
            ["world.freebuild"] = "freebuild",
            ["world.freeze"] = "freezevillagers",
            ["world.npc"] = "summongo",
        };

        private static readonly (string Prefix, string Icon)[] OwnPrefix =
        {
            ("bundles.room.", "roomdone"),
            ("combat.ws.has", "enchant"),
            ("progress.order.", "specialorder"),
            ("progress.stardrop.", "stardrop"),
            ("time.weather.plan", "weatherplan"),
        };

        /// <summary>The icon a row should show instead of the one it set itself, or null to keep its own.</summary>
        public static string? Override(string id)
        {
            if (Own.TryGetValue(id, out var icon) && ModEntry.Instance.Icons.ContainsKey(icon))
                return icon;
            foreach (var (prefix, name) in OwnPrefix)
                if (id.StartsWith(prefix, System.StringComparison.Ordinal) && ModEntry.Instance.Icons.ContainsKey(name))
                    return name;
            return null;
        }

        private static readonly Dictionary<string, string> Exact = new()
        {
            ["player.energy"] = "energy",
            ["player.health"] = "health",
            ["player.restore"] = "potion",
            ["player.xp"] = "xp",
            ["player.skill.0"] = "parsnip",
            ["player.skill.1"] = "fish",
            ["player.skill.2"] = "leaf",
            ["player.skill.3"] = "pickaxe",
            ["player.skill.4"] = "combat",
            ["player.skills.max"] = "trophy",
            ["player.money"] = "money",

            ["time.freeze"] = "freeze",
            ["time.speed"] = "timespeed",
            ["time.set"] = "sundial",
            ["time.weather"] = "weather",
            ["time.season"] = "season",
            ["time.day"] = "calendar",
            ["time.year"] = "calendar",

            ["tools.hoe"] = "hoe",
            ["tools.water"] = "wateringcan",
            ["tools.infwater"] = "infwater",
            ["tools.scythe"] = "scythe",
            ["tools.scytheall"] = "wheat",
            ["tools.skipgrass"] = "scytheskipgrass",
            ["tools.dignohoe"] = "dignohoe",
            ["tools.onehit"] = "boulder",
            ["tools.tier"] = "iridium",
            ["tools.chain"] = "falltree",
            ["tools.auto"] = "toolbox",

            ["reach.reach"] = "hand",
            ["reach.wateraura"] = "rainring",
            ["reach.growaura"] = "sprout",
            ["reach.forage"] = "eye",
            ["reach.magnet"] = "magnet",

            ["combat.onehit"] = "skull",
            ["combat.mult"] = "swordplus",
            ["combat.crit"] = "clover",
            ["combat.critpow"] = "critburst",
            ["combat.untouchable"] = "shield",
            ["combat.shockwave"] = "blast",
            ["combat.blast"] = "bomb",

            ["move.noclip"] = "ghost",
            ["move.dash"] = "dash",
            ["move.cursor"] = "cursor",
            ["move.horse"] = "horseshoe",
            ["move.speed"] = "speed",

            ["settings.key"] = "key",
            ["settings.gamebutton"] = "logo",
            ["settings.lastpage"] = "pin",
            ["settings.theme"] = "recipebook",
            ["settings.animations"] = "scroll",
            ["settings.defaults"] = "startover",
            ["settings.reset"] = "recycle",
            ["settings.preset.new"] = "chest",

            ["tp.save"] = "waypoint",
        };

        private static readonly (string Prefix, string Icon)[] Prefixes =
        {
            ("settings.key.", "key"),
            ("settings.preset.", "scroll"),
            ("tp.wp.", "waypoint"),
            ("tp.loc.", "pin"),
        };

        public static string? For(string id)
        {
            if (Exact.TryGetValue(id, out string? icon))
                return icon;
            foreach (var (prefix, name) in Prefixes)
            {
                if (id.StartsWith(prefix, System.StringComparison.Ordinal))
                    return name;
            }
            return null;
        }
    }
}
