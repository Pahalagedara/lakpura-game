# Lakpura

Real-time strategy game for Android and iOS in Unity, in the style of classic base-building RTS games. Set in ancient Sri Lanka.

- **Display name:** Lakpura
- **Sinhala wordmark:** ලක්පුර
- **Company name (Player Settings) and Unity organization:** shaggymangs
- **Package id:** `com.shaggymangs.lakpura` (can't be changed after the first store release)
- **Orientation:** landscape only

Keep names, art, music and story original. Don't copy those of Age of Empires or other games.

## Engine

- **Unity 6000.7.1f1** (Unity 6.7). Check API names against this version, not older tutorials.
- **Universal Render Pipeline (URP).** Don't use the Built-In pipeline or surface shaders. They are deprecated, and Unity 7 removes them.
- **Input System package**, with `EnhancedTouch` for tap, drag and pinch. Don't use `UnityEngine.Input`; it is deprecated.
- **UI:** uGUI with TextMeshPro. Make a TMP font asset from `Fonts/AbhayaLibre-*.ttf` that includes the Sinhala range (U+0D80 to U+0DFF), and check that joined letters and vowel signs display correctly.
- **Languages:** English and Sinhala. Story texts are in `Resources/Text/story.json` by key (`Texts.Get`). Buttons, names and messages are in `Resources/Text/ui.json`, looked up by their English words (`Texts.Ui`), with `{0}` for the parts that change. Every new English text needs its Sinhala there; `SinhalaTests` fails without it.
- **Sinhala letters** only join correctly with TextMeshPro's `enableAdvancedText`, which `UiKit.Label` switches on. Write ක්‍ර, ක්‍ය and the like with the zero-width joiner (U+200D).
- **Android:** IL2CPP, ARM64.
- Use the `NamedBuildTarget` versions of `PlayerSettings` methods.
- If you copy code from the starter game, port its input code (`TouchControls.cs`, and the Escape key in `GameRoot.cs`) to the Input System. Its `Sim` folder is plain C# and needs no changes.

## First steps

1. Wait for Unity to import `Assets/Lakpura`, then check the console for errors.
2. Run the menu item **Lakpura > Create Prefabs From Models**. It makes one shared material and a prefab per model in `Assets/Lakpura/Prefabs`.
3. Open one prefab of each kind and check its colours, size and that it stands on the ground.

If the project switches render pipeline later, delete `Assets/Lakpura/Materials/LakpuraPalette.mat` and fix the prefabs' material.

## Game

- **Goal:** destroy the enemy palace.
- **Resources:** food (berry bush, paddy field, hunting deer and boar), wood (trees), gold (gold mine), stone (stone pile).
- **Ages:** Village, then Kingdom (elephant stable, watchtower, walls, blacksmith), then Golden (dagoba).
- **Counters:** spearman beats horseman and war elephant; war elephant and horseman beat archer; archer beats spearman; swordsman beats spearman.
- **Wewa:** a reservoir that raises the output of nearby paddy fields. This is the game's signature mechanic.
- **Monk:** heals nearby units.

## Story

The campaign starts with Prince Vijaya's landing and follows the island's chronicles. Read `CAMPAIGN.md` before writing any mission, dialogue or hero. Its ground rules apply to the whole game.

## Four Kingdoms

The long game on a big map with up to three computer kings. Read `KINGDOMS.md` before working on it.

## Build order

Finish and play-test each step before the next.

1. Map, camera (drag to pan, pinch to zoom) and unit selection (tap, double tap, box)
2. Pathfinding and movement for groups
3. Gathering, drop-off and building placement
4. Training, population and ages
5. Combat, health bars and win or lose
6. Enemy AI with Easy, Normal and Hard
7. HUD, minimap, menus and sound
8. Fog of war and saving
9. Android build, tested on a real phone
10. Story campaign, chapters 1 to 3, from `CAMPAIGN.md`

Keep game rules in plain C# classes, separate from MonoBehaviours, and all balance numbers in ScriptableObjects or one definitions file.

## Phone limits

- 60 fps target, 30 minimum on a mid-range phone; at most 60 units per side
- One shared palette material on all models; no real-time shadows from units
- Touch targets at least 9 mm wide; respect `Screen.safeArea`

## Asset rules

- **Blender files:** save all Blender work for this project (`.blend` files and the Python scripts that make models) in `D:\Project\Graphics\Assets\lakpura`, not in the Unity project. Only the exported models go into `Assets/Lakpura`.
- 1 Unity unit = 1 map tile. Models stand on y = 0 and are centred on x and z. Units face +Z.
- `_Blue` is the player, `_Red` the enemy. Models without a suffix are neutral.
- Models are single static meshes with no skeleton. Animate them by moving the transform (bob, lean, tilt), or replace them with rigged characters.
- All model colours come from `Textures/LakpuraPalette.png` (16 x 16 cells). To add a colour, use a free magenta cell.
- `Panel`, `Button_*`, `Slot*`, `Bar*` and `ResourceBar` are 9-slice sprites. Use Image Type **Sliced**. Keep `BarFill_*` Sliced and change its width.
- `Icons/Symbols` are near-white, so they can be tinted. `Icons/Models` are pictures of each model for build and train buttons.
- `SelectionRing` and `MoveMarker` are white. Tint them per team.
- Sounds ending in `_1`, `_2`, `_3` are variations. Pick one at random.
- `Audio/Music` files are made to loop.
- `Assets/Resources/Island/map.png` is the story map. Don't edit it by hand: change `IslandPainter.cs` or `island.json`, then run **Lakpura > Paint Story Map**. The coast is from Natural Earth (public domain).

## Models

Every `_Blue` model also exists as `_Red`. Size is width x height x depth in tiles.

| Folder | Name | Triangles | Size |
|---|---|---|---|
| Units | Villager_Blue | 235 | 0.49 x 0.97 x 0.58 |
| Units | Spearman_Blue | 166 | 0.65 x 1.48 x 0.48 |
| Units | Archer_Blue | 207 | 0.45 x 0.99 x 0.55 |
| Units | WarElephant_Blue | 484 | 1.00 x 2.11 x 1.82 |
| Units | Swordsman_Blue | 258 | 0.71 x 1.02 x 0.61 |
| Units | Horseman_Blue | 378 | 0.59 x 1.56 x 1.80 |
| Buildings | Palace_Blue | 336 | 3.08 x 3.25 x 3.00 |
| Buildings | House_Blue | 624 | 1.92 x 1.54 x 1.79 |
| Buildings | Storehouse_Blue | 922 | 1.79 x 2.17 x 1.74 |
| Buildings | Wewa_Blue | 172 | 2.95 x 0.53 x 2.95 |
| Buildings | Barracks_Blue | 236 | 2.85 x 1.78 x 2.85 |
| Buildings | ElephantStable_Blue | 208 | 3.06 x 2.24 x 2.88 |
| Buildings | Watchtower_Blue | 90 | 1.15 x 2.62 x 1.15 |
| Buildings | Market_Blue | 928 | 2.85 x 1.23 x 2.85 |
| Buildings | Gate_Blue | 100 | 3.25 x 2.30 x 1.30 |
| Buildings | Blacksmith_Blue | 100 | 1.93 x 1.65 x 1.98 |
| Buildings | Hospital_Blue | 440 | 2.86 x 2.03 x 2.86 |
| Props | Banner_Blue | 87 | 0.55 x 1.81 x 0.27 |
| Units | Monk | 174 | 0.46 x 0.94 x 0.49 |
| Buildings | PaddyField | 432 | 1.94 x 0.37 x 1.94 |
| Buildings | Dagoba | 570 | 4.10 x 4.00 x 4.10 |
| Buildings | Wall | 50 | 1.00 x 1.02 x 0.64 |
| Buildings | WallCorner | 70 | 0.94 x 1.37 x 0.94 |
| Nature | CoconutPalm | 252 | 1.45 x 1.85 x 1.49 |
| Nature | TreeLarge | 102 | 0.87 x 1.47 x 0.86 |
| Nature | TreeSmall | 102 | 0.72 x 1.21 x 0.70 |
| Nature | BerryBush | 294 | 0.75 x 0.64 x 0.77 |
| Nature | GoldMine | 50 | 0.91 x 0.52 x 0.79 |
| Nature | StonePile | 30 | 0.92 x 0.55 x 0.80 |
| Nature | Boulder | 20 | 0.95 x 0.55 x 0.80 |
| Nature | Lotus | 204 | 0.82 x 0.16 x 0.93 |
| Props | Cart | 540 | 0.80 x 0.65 x 1.70 |
| Props | Campfire | 257 | 0.64 x 0.46 x 0.66 |
| Props | Arrow | 44 | 0.06 x 0.06 x 0.52 |
| Units | Hero_Vijaya | 206 | 0.64 x 1.18 x 0.63 |
| Units | Hero_Kuveni | 275 | 0.53 x 1.33 x 0.50 |
| Units | Hero_Pandukabhaya | 258 | 0.64 x 1.15 x 0.63 |
| Units | Hero_Tissa | 280 | 0.64 x 1.20 x 0.63 |
| Units | Hero_Dutugemunu | 506 | 0.60 x 1.60 x 0.46 |
| Units | Hero_Elara | 538 | 0.64 x 1.33 x 0.67 |
| Units | Hero_Kandula | 840 | 1.12 x 1.51 x 2.33 |
| Units | Hero_DutugemunuMounted | 1378 | 1.12 x 2.93 x 2.33 |
| Units | Hero_ElaraMounted | 1434 | 1.12 x 2.63 x 2.33 |
| Units | Hero_Kavantissa | 504 | 0.68 x 1.25 x 0.57 |
| Units | Hero_Gemunu | 326 | 0.51 x 1.33 x 0.38 |
| Units | Hero_Nandhimitta | 338 | 0.91 x 1.04 x 0.74 |
| Units | Hero_Suranimila | 336 | 0.52 x 1.19 x 0.54 |
| Units | Hero_Mahasona | 330 | 1.12 x 1.60 x 1.08 |
| Units | Hero_Gothaimbara | 290 | 0.83 x 0.78 x 0.68 |
| Units | Hero_Theraputtabhaya | 344 | 0.81 x 1.39 x 0.80 |
| Units | Hero_Bharana | 344 | 0.65 x 1.36 x 0.40 |
| Units | Hero_Velusumana | 457 | 0.55 x 1.47 x 1.80 |
| Units | Hero_Khanjadeva | 302 | 1.00 x 1.11 x 0.53 |
| Units | Hero_Phussadeva | 336 | 0.45 x 1.05 x 0.55 |
| Units | Hero_Labhiyavasabha | 370 | 0.78 x 1.18 x 0.63 |
| Units | Hero_Valagamba | 354 | 0.67 x 1.19 x 0.67 |
| Units | Hero_Tanasiva | 362 | 0.46 x 1.00 x 0.58 |
| Units | Hero_Dathika | 454 | 0.72 x 1.28 x 0.70 |
| Units | Hero_Mahaculika | 234 | 0.44 x 0.79 x 0.34 |
| Units | Hero_Anula | 331 | 0.59 x 0.99 x 0.56 |
| Units | Hero_Somadevi | 347 | 0.53 x 1.10 x 0.49 |
| Props | RoyalChariot | 816 | 1.26 x 2.20 x 2.66 |
| Buildings | Cave | 472 | 2.93 x 2.10 x 2.86 |
| Buildings | BellOfJustice | 236 | 1.12 x 1.60 x 0.62 |
| Buildings | ElaraTomb | 554 | 3.33 x 1.80 x 3.68 |
| Units | SaplingBearers | 725 | 0.72 x 1.70 x 2.00 |
| Props | BoSapling | 207 | 0.62 x 1.16 x 0.54 |
| Units | YakkhaWarrior | 366 | 0.68 x 1.14 x 0.64 |
| Buildings | YakkhaHut | 206 | 1.96 x 1.56 x 1.90 |
| Props | VijayaShip | 284 | 2.34 x 3.20 x 4.03 |
| Nature | Cow_White, Cow_Brown | 240 | 0.40 x 1.12 x 1.43 |
| Nature | Deer | 432 | 0.30 x 1.44 x 1.02 |
| Nature | Boar | 228 | 0.36 x 0.76 x 1.12 |
| Nature | Leopard | 456 | 0.25 x 0.71 x 1.61 |
| Nature | Crocodile | 360 | 0.58 x 0.32 x 2.32 |
| Nature | WildElephant | 324 | 0.77 x 1.52 x 2.06 |
| Props | Flag_Pihiti, Flag_Ruhunu, Flag_Maya, Flag_Mathota | 1628 to 1802 | 1.20 x 3.01 x 0.18 |
| Props | Seat | 108 | 0.84 x 1.23 x 0.73 |
| Nature | Deer_Doe | 360 | 0.30 x 1.12 x 1.02 |
| Units | Elder | 270 | 0.52 x 1.04 x 0.41 |
| Nature | Sapling | 102 | 0.42 x 0.52 x 0.39 |
| Nature | RoadTile, LawnTile | 52 to 60 | 0.98 x 0.19 x 0.98 |
| Buildings | GemPit | 236 | 1.86 x 1.46 x 1.86 |
| Buildings | Statue_King | 306 | 0.86 x 2.15 x 0.78 |
| Buildings | Statue_Lion | 308 | 0.87 x 1.14 x 1.47 |
| Buildings | Statue_Elephant | 360 | 0.92 x 1.28 x 1.09 |
| Buildings | Moonstone | 336 | 0.94 x 0.09 x 0.46 |
| Buildings | GuardStone | 164 | 0.72 x 1.02 x 0.40 |
| Buildings | Pond | 412 | 1.99 x 0.49 x 1.99 |
| Units | Ghost | 190 | 0.38 x 1.04 x 0.61 |
| Units | Yakadura | 354 | 0.60 x 1.16 x 0.46 |
| Buildings | YakaduraHouse | 528 | 1.80 x 1.59 x 1.98 |
| Buildings | Wedagedara | 404 | 1.96 x 1.46 x 1.92 |
