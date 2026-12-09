# Translating Stardew G-Core, Fear and Hunger and Outfit Perks

All three mods use SMAPI's standard translation files. You don't need to code anything.

## Where the text is

| Mod | File |
|---|---|
| Stardew G-Core | `Mods/StardewGCore/i18n/default.json` |
| Fear and Hunger | `Mods/FearAndHunger/i18n/default.json` |
| Outfit Perks | `Mods/OutfitPerks/i18n/default.json` |

`default.json` is the English. Each line looks like this:

```json
"You're getting hungry.": "You're getting hungry.",
```

The left side is the key: never change it. The right side is the text the player sees: translate that.

## How to translate

1. Copy `default.json` in the same `i18n` folder and name the copy after your language:
   `de.json`, `es.json`, `fr.json`, `hu.json`, `it.json`, `ja.json`, `ko.json`, `pt.json`, `ru.json`, `tr.json`, `zh.json`.
2. Translate only the right side of each line.
3. Keep everything in `{{double braces}}` exactly as it is. These are filled in by the game, for example `{{name}}` becomes a villager's name and `{{value}}` a number. You can move them around in the sentence.
4. Keep `@` as it is. It is replaced with the player's name.
5. Lines you skip stay in English. You don't have to finish everything at once.
6. Start the game in your language and check the text. SMAPI shows a warning in its window if the file has a typo.

## Sharing your translation

Two ways, both welcome:

- **Publish it yourself, on top of the mod.** Upload a Nexus page with just your `i18n/xx.json` file (tick "This is a translation of another mod" and pick the original mod). Players install the original mod, then drop your file into its `i18n` folder. You keep full credit and can update it whenever you like.
- **Send it to me.** Post it in the mod's Posts tab or on GitHub (https://github.com/Karthus3560/stardew-g-core/issues), and it ships inside the next update, with your name in the credits.

When an update adds new text, new lines appear in English in `default.json`. Copy just those lines into your file and translate them.
