# Dragon Ridge Legend · Star Lantern 0.13.0

Extract the entire Windows archive and open `DragonRidge.exe`. Keep the executable, resource pack, .NET folder and licenses together.

**Press F2 on the title screen for English.** You can also use the language button in the top right. During play, open the menu with **Esc** and press **F2** there. The game remembers your language separately from your progress. You can switch at a dialogue choice without advancing the story.

## Optional Star Lantern window

With the game closed, copy `CinderMod` and `LanternMod` from the Electron archive to `Mods/`. Review the full SHA-256 for `Lens.node` and `lantern.html`. Approve each trusted file with **Y** on each launch. Native code has your file and network permissions. With only those two packs enabled, start a Journey with **38 gold**, then choose the bellows for **22 energy**. Click **EN** on the separate window. Change the lantern color with the arrow keys. See [Star Lantern](Lantern.md#english-guide).

## Optional Star Anvil addon

For the Windows x64 Electron package, copy `AnvilPlugin` to `Mods/AnvilPlugin` beside the game. Verify the full SHA-256 and the source of the addon and its dependencies before pressing **Y** at each launch. **Esc** exits. Native modules run with your file and network permissions. Use `DragonRidge.exe -- --safe-mode` to disable mods and soundtracks.

Start a new Journey for 7 extra gold. With **CinderMod** active, choose the bellows to start with 23 energy. The optional runtime powers `.node` addons and `electronPages`. The standard game, standalone JavaScript, Lua and DLL support work independently. See [Electron addons](Anvil.md#english-guide).

## First journey

Choose **Start Journey** and the first difficulty. Press **Space** or **Enter** to advance a page, or **S** to skip a scene. At a choice, click an answer or press its number. A locked option opens when you meet its requirements.

In Ashford Village, visit the World Map and enter the Whispering Woods. Watch the enemy's intent before you act. Basic attacks build energy for skills. Guard reduces incoming damage. Return to town after the fight. Rest at the inn if you need health, or work at the forge for gold. The Travel Journal lists your next objective.

| Where | Keys |
| --- | --- |
| Title | **L** opens saves, **C** opens chapter select, **O** opens settings |
| Town | **J** opens the journal, **J → Q** shows quests, **D** opens the schedule, **B** opens the shop |
| Battle | **1** attacks, **2** guards, **3** uses a potion, **4** opens skills, **5** attempts to flee |
| Battle details | **T** opens the battle log, **Q** issues orders to companions when available |
| Menus | **Esc** goes back. **F11** switches fullscreen. |

For a late-game preview use **C → 8** from the title. This starts the dragon fight with two allies. Your main campaign uses a separate save. Hit flying enemies with ranged attacks or use an area attack to reach both rows.

## Play The Ember Forge

With the game closed, copy **CinderMod** to `Mods/CinderMod` beside the executable. Start a new Journey. Choose the drake, sentry or furnace and press **B** in combat. Three victories and a shared defeat lead to four endings. Only one campaign pack can be active. Move it out of `Mods` and restart to restore the built-in story.

This sample runs JavaScript. Only install trusted packs. The separate **ForgePlugin** DLL is optional and has the same system permissions as your user account. Verify its path and SHA-256 before pressing **Y** each launch. **Esc** quits. Run `DragonRidge.exe -- --safe-mode` to disable external content. See the [mod guide](CinderMod.md#english-quick-tour).

## Play The Tidebell Oath

Close the game and copy the complete **TideMod** folder to `Mods/TideMod` beside the executable. Restart. Use **C** for ending clues and start a new Journey. Make your promise, open **J → Q → Enter** in town and head for the forest. Press **B** in combat to see the keeper’s next move and phase thresholds. Guard twice in phase two to see a reinforcement. Your promise and the battle outcome determine which of three endings you reach.

This pack replaces the main campaign and uses separate saves. Remove it from `Mods` and restart to restore the regular story, original save import and chapter trials. Only install trusted packs. Lua files listed in the manifest now run. See the [Lua, story and boss guide](TideMod.md#english-quick-tour).

## Play The Last Ferryman

1. Close the game. Create a folder named `Mods` next to the executable. Copy the entire **BeaconMod** folder into it. The manifest must be at `Mods/BeaconMod/mod.manifest.json`. For the editor, copy `Docs/BeaconMod` to `godot/Mods/BeaconMod`.
2. Restart, start a new journey, skip the opening, and press **J → M → 1** in town. The sample starts at level 3.
3. Light the bow lantern to add burn to Lantern Blades. To try the other path, choose to wait, visit the woods and return to town. Go back to the ferry and tap the oar to drain health instead.
4. Use **4 → X** in battle for **Mod Skills**. Use Lantern Blades to break armor, Safe Harbor to heal and gain a barrier, or Turning Tide to hit all enemies. Press Space to skip a skill movie.
5. Win and leave the battle report to play the linked ending. Both branches teach River Mist. Finish the story and reach level 5 to upgrade Lantern Blades.

The sample is disabled until copied. To return to your regular journey, close the game, move the sample out of `Mods` and restart. Campaigns with different gameplay data have separate save files. The 16-character label on the title screen identifies the current set. Use **Settings → Mods & Music** to check what loaded. Mod authors can supply both languages. Text provided in one language only stays in its original language.

## Import an original save

Enable the matching mods first. At the title press **L**, select **Campaign**, then **I** to import. Select the original `save.json`, a backup or a web export. Review the conversion notes, choose a manual slot and confirm. Open that slot from Save Files. The source file stays unchanged.

The original game does not store the whole battle or the random generator state. Most imports continue in town. Learned mod skills and passives need matching IDs. If loading a pack fails, check the file and row in the error message. Launch `DragonRidge.exe -- --safe-mode` to play with built-in data without removing any packs.

[Mod and save guide in Chinese](Extensions.md) · [Copyable story and skill example](StorySkills.md) · [Sample files](BeaconMod/mod.manifest.json)
