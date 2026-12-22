# Ashen Crown

A PC third-person co-op roguelike RPG for 1–4 players, in realistic dark fantasy.
Built with Unity 6000.0.84f1 (built-in render pipeline).

Fight through five floors of a burning kingdom (the castle courtyard, a drowned wood, a marsh, a mountain pass, the catacombs and a forge) to the Ashen King's throne. Each run is about 40–60 minutes.

## Download
Get `AshenCrown-Setup-x.y.z.exe` (installer: own folder, Start menu entry, uninstall from Windows Settings, no administrator needed) or `AshenCrown-Windows.zip` (unzip it into a folder of its own and run `AshenCrown.exe`) from [Releases](../../releases/latest).
The game updates itself from GitHub releases when it starts.

## The game
- **Four heroes:**
  - **Knight:** sword and shield tank. Shield bash, taunt, guard and parry.
  - **Pyromancer:** fire caster. Firebolt, fireball, burning ground, blink and a falling meteor.
  - **Rogue:** twin daggers. Shadow step, oil flasks and vanish.
  - **Warden:** axe and support. Healing light, ward, chain hook and sanctuary.

  Each hero has a skill tree (three branches, ending in an ability swap) and three armours. The second and third are unlocked by feats.
- **Combat:**
  - Combo swings, plus charged heavy blows.
  - Dodge roll with stamina; a perfect dodge slows time.
  - Parries, lock-on, and three abilities plus an ultimate.
  - Damage depends on the weapon (blunt, slash, pierce, fire) and what it hits (flesh, armour, bone, stone).
  - Combos between players: oil explosions, melting, backstabs, chain fire, holy fire.
- **Runs:**
  - Floors are made from a seed.
  - After each area's boss you choose between two routes.
  - Rooms include ambushes, arenas, merchants, cursed altars, smithies and secret rooms.
  - Hazards include lava, bog, icicles, spikes and siege boulders.
  - Random events: a treasure thief, a wandering champion, mimic chests.
  - Weather changes during a run.
- **Enemies:**
  - 14 enemy types.
  - Seven bosses, each with a signature move and a second-phase move (leaps, a whirlwind, a drowning scream, grave lines, a hammer march).
- **Progression:**
  - Relics and gear (elemental weapons, armour finishes, rarities).
  - An inventory (I): gear you find goes into your bag, you swap your weapon and armour with anything in it, and everything is sold for souls when the run ends.
  - Souls spent at the walkable camp.
  - Class XP and skill points.
  - Difficulty from Easy to Torment X.
  - Feats, a bestiary, lore pages, and save and continue for solo runs.
- **Co-op:** Steam invites (test App ID 480) or LAN / direct IP (UDP 27789). The host runs enemies, rooms and damage; each player owns their own movement, dodges and health.

## Look and motion
- **Interface:** dark-fantasy menus and HUD drawn in code (framed panels, bronze buttons, gradient bars), Cinzel and Alegreya Sans fonts, painted ability icons.
- **Characters:** Mixamo scans for the heroes and enemies, with motion-captured animation for movement, attacks, casts, hits, deaths, knockdowns and get-ups, starts, stops and turns. Captured moves keep their own footwork and travel, so swings step in and leaps follow their arc.
- **Animation on top of the clips:**
  - Each walk and run is measured on the body that plays it, so feet don't slide.
  - Feet stand on uneven ground, and planted feet stay put.
  - Weapons sit in closed fists, and the shield is held clear of the body.
  - Blows spring through the part of the body they hit, and heads and eyes turn toward threats and companions.
  - Robes and long hair move as cloth in the wind.
- **World:**
  - Poly Haven HDRI skies, terrain, trees, rocks and props.
  - Rain, snow, mist, lightning and wet surfaces.
  - Ambient occlusion, bloom, height fog, sun shafts, depth of field and motion blur.
  - Footprints, blood and scorch decals.
  - Breakable props.

## Controls
| | Keyboard and mouse | Gamepad |
|---|---|---|
| Move / look | WASD / mouse | Left / right stick |
| Attack (hold to charge) | Left mouse | RT / RB |
| Abilities | 1 / right mouse / Q, 2 / E, 3 / C | X, Y, B |
| Ultimate | R / 4 | LT |
| Dodge | Space | A |
| Sprint | Shift | Left stick click |
| Lock on | Tab / middle mouse | LB / right stick click |
| Interact / take gear | F / G | D-pad up / down |
| Inventory | I | D-pad down (nothing on offer) |
| Map | M | D-pad left / right |
| Photo mode | P | Back |
| Animation debug log: start / stop (2 min max) | F9 | – |
| Save a debug zip: last 6 s of video + data + screenshot | F11 | – |
| Open the debug log folder | F10 | – |
| Menu | Esc | Start |

## Builds and tests
- **Release builds:** every push to `main` builds Windows with GameCI (`.github/workflows/build.yml`) and publishes a release `v<version.txt>.<run>` with `AshenCrown-Windows.zip`; a second job on Windows then adds `AshenCrown-Setup-<version>.exe` (Inno Setup, `installer/AshenCrown.iss`).
- **Visual tests:** `Visual test` (`.github/workflows/visual.yml`, run by hand) builds Linux, lets the game play itself (`-autotest <scenario>`) under a virtual display and uploads screenshots and logs.
  - **Scenarios:** `all`, `gui`, `coop` (a host and a client over UDP), `events`, `anim`, `moves`, `pose`, `fights`, `lineup`, `skills`, `boss`, `balance`, `world1`–`world3`.
  - **What fails a run:** missing clips, motion that isn't motion capture on a scanned body, skating feet and bad weapon grips are all reported as errors.
- **Local compile check:** `dotnet build Tools/UnityCheck`, with `UNITY_REFS` pointing to UnityEngine reference DLLs (NuGet UnityEngine.Modules, lib/netstandard2.0).

## Asset tools (`Tools/Assets`)
`fetch_art.py` (Poly Haven), `fetch_sounds.py` (Freesound CC0), `optimize_models.py`, `make_icons.py`, and the Mixamo pipeline:
- `analyze_anims.py`: measures every clip.
- `mx_map.py`: picks the clips each style uses and writes `MixamoStyles.cs`.
- `rootcurves.py`: writes `MixamoRoot.cs`.
- `extract_chars.py` and `mx_tex.py`: bodies and textures.
- `fbx_strip.py`: removes embedded textures from FBX files.

## Credits
- Poly Haven textures, HDRIs and models (CC0).
- Quaternius Universal Animation Library and Universal Base Characters (CC0).
- Mixamo characters and animations (Adobe).
- Freesound CC0 sounds and music (see `Resources/Audio/CREDITS.txt`).
- Icons from game-icons.net (CC BY 3.0; see `Resources/Art/Icons/CREDITS.txt`).
- Fonts: Cinzel and Alegreya Sans (SIL Open Font License; see `Resources/Fonts`).
