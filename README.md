# Ashen Crown

PC third-person co-op roguelike RPG (1–4 players). Unity 6000.0.84f1, built-in render pipeline.

Descend a procedurally generated cursed castle, floor by floor, to the Ashen King's throne.

- **Classes:** Knight (tank), Pyromancer (ranged fire), Rogue (melee burst, oil traps), Warden (support).
- **Combat:** dodge roll with i-frames and stamina, one basic attack per weapon (no combos), three abilities and an ultimate on cooldowns, lock-on.
- **Co-op:** Steam invites (Facepunch.Steamworks, test App ID 480) or LAN / direct IP (UDP 27789). The host runs enemies, rooms and damage; each player owns their own movement, dodges and health.
- **Rules:** fight rooms lock their gates until cleared; fallen players rise when the room is cleared; shrines heal, chests give party blessings; three floors, the last ends with the Ashen King.

## Controls
WASD move · mouse look · Space/Shift dodge · LMB attack · Q/RMB, E, C abilities · R ultimate · F interact · Tab/MMB lock on · Esc menu

## Builds
Every push to `main` builds Windows with GameCI and publishes `AshenCrown-Windows.zip` under Releases.
`Visual test` (manual) builds Linux, plays itself (`-autotest`) and uploads screenshots.

## Art (CC0)
Poly Haven textures and props (`Tools/Assets/fetch_art.py`), Quaternius Universal Animation Library (UAL1 standard).

## Local compile check
`dotnet build Tools/UnityCheck` with `UNITY_REFS` pointing to UnityEngine reference DLLs (nuget UnityEngine.Modules, lib/netstandard2.0).
