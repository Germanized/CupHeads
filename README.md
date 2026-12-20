# CupHeads

Steam P2P multiplayer mod for Cuphead, built with BepInEx, Harmony and Steamworks P2P. A portable Windows installer checks the game and installs the mod.

This repository is intended to provide the source code, build scripts, documentation, and development notes for the CupHeads project.

## Repository contents

* `CupheadOnline/` - the BepInEx + Harmony mod source
* `CupheadInstaller/` - the Windows WebView2 installer, shared renderer and optional Electron build
* `build.ps1` - root build script for producing local build artifacts
* `tools/audit-hooks.ps1` - Harmony hook audit that verifies every patch target against the game code

## Version compatibility

Both players need CupHeads **1.7.0**, protocol **7**, and matching `Networking.LatencyFriendlyDamage` settings. The default is enabled. Update both PCs together, including earlier 1.7.0 previews using protocol 5 or 6.

### Install or update

1. Close Cuphead and run the portable `CupHeads.exe` on each Windows PC.
2. Check the detected Steam folder. Click its path or choose **Settings → Change game folder** to select a different library.
3. Select **Install CupHeads**, **Update to v1.7.0**, or **Repair installation**. Setup checks the game architecture, keeps a working loader, and verifies the new DLL before completing.
4. Select **Launch Cuphead** and open **Multiplayer** at the title screen.

The circular arrow rechecks files without changing them. **Settings → Reinstall CupHeads** refreshes a matching installation. The Windows build bundles both Windows architectures of BepInEx 5 and checks the selected archive's SHA-256 digest before extraction. A failed file update triggers rollback.

The palette button switches between four dark themes. Open [the renderer](CupheadInstaller/renderer/index.html) locally in a browser to try the simulated preview. See the [design notes](design/installer/PLAN.md).

## Features

### Multiplayer

* Steam P2P transport for Cuphead through BepInEx + Harmony
* Host, join, invite friend, retry last action, and export bug reports
* Host-led lobby flow with integrated save slot, lead character, and start-game actions
* Host-authoritative scene syncing for level and menu transitions
* Client-side prediction for your own character with time-aligned reconciliation: the host acknowledges which input it applied, so only real divergence is corrected (no rubber-banding while moving)
* Loss-tolerant input: per-button press counters so jumps, dashes and parries survive packet loss and bursty delivery
* Automatic host scene-follow so guests are pulled into the selected save or map
* Networked overworld handoff that spawns both native players and routes guest controls through Player Two
* Universal input routing for keyboard and controller during active sessions
* Safer remote button-edge handling for jump, dash, confirm, cancel, and menu actions
* Hybrid co-op authority where the host owns world state while each player can own damage to their own body
* Deterministic cross-machine enemy addressing so boss and enemy state sync matches between both PCs
* Host-confirmed battle hits replay through the game's damage handler. Checkpoints carry HP, phase, current and upcoming attack orders, and progress on the death card. Separate targets that report damage to the timeline can catch up after a reconnect.
* Enemy snapshots include animation playback position. Small timing corrections adjust playback speed and release it on hit pause, disconnect or timeout.
* Host-authoritative knockout: the guest never wins (or saves) a fight the host is still playing
* Symmetric level-start gate: whichever player loads first waits for the other, so both fights start on the same beat (fail-open timeout)
* Shared RNG seed applied as each level loads, so bosses roll the same opening patterns on both machines
* Shared pause: opening the pause menu in a level freezes both games, like local co-op
* Automatic reconnect after an unexpected mid-run disconnect, with session state restored from the host's recovery bundle
* The desync monitor requests a fresh checkpoint after repeated HP or position mismatches. The diagnostic report includes phase and attack indices, timeline damage and guest replay counts.
* Plane (shmup) levels use the same host-simulated proxy sync model as run-and-gun levels
* Ping-adaptive jitter buffering for smooth remote movement on slower connections
* Visual-only tracer streaks for extra (3rd+) participants' shots
* Remote menu input routing for overworld prompts, equip cards, and shop-style menus
* Shared save: the guest plays on a live in-memory mirror of the host's save (coins, inventory, unlocks, NPC progress all match), and the guest's own save file is never written during a session
* Guest-initiated scene changes (level prompts, shop doors, Retry / Exit to Map, results screen) are forwarded to the host instead of being dropped
* Owner-authoritative super meter, so EX and supers fire on both machines; host-authoritative King Dice rolls and level difficulty
* Defensive stale-packet guards for save selection, host snapshots, weapon events, revive grants, damage events, scene loads, and status updates
* DLC compatibility check before the host starts a run
* Stable loadout packet encoding for Cuphead weapon, super, and charm IDs
* Defensive weapon-prefab fallback guards for stale or invalid remote weapon IDs
* Connection tag that stays out of the way: it shows your partner and ping as each level starts, carries short messages (partner paused, chose Retry, joined), and only stays up while the connection is laggy, a sync problem is being fixed, or your partner disconnects
* Session card beside the pause menu (who you're playing with, connection, and any problem); `F8` keeps it up while unpaused
* A fight-wide boss health bar with phase markers drawn from the game’s own timeline
* Battle Assist HUD with fight timer, deaths, retries, parries, and optional boss HP multiplier readout
* QoL hotkeys:

  * `F1` shortcuts card (lists all of these in game)
  * `F6` quick resync
  * `F7` boss health bars
  * `F8` session panel
  * `F9` copy diagnostics
  * `F10` Battle Assist HUD
  * `F11` Dev Lab
  * Hold `C` then `1`-`4` for the comm wheel (WAIT / GO / REVIVE ME / SWELL WORK)
* Local Dev Lab for same-PC simulation of the remote-input path
* Optional startup splash video with audio, skip support, and configurable film-static overlay
* Optional boss HP scaling per extra active player, disabled by default
* Recovery and resync tools for active sessions, including exported diagnostics bundles

### Menu and UX

* Built from the game's own UI: multiplayer screens are printed on Cuphead's paper option cards (with "MDHR, INC., Multiplayer" small print), in its Vogue and Memphis typefaces and exact menu ink / red, using the save-slot boxes, character heads and the game's own CONFIRM / BACK prompts
* Multiplayer lobby laid out like the Options card: two player seats styled as selected saves (Cuphead red / Mugman green) with names and ping, a status line, a hint for the selected item, and a menu that only lists what you can do right now
* Host's choices as native pickers: `SAVE FILE` (shown like the save screen, e.g. "MUGMAN A - 2%, Inkwell Isle Two"), `YOU PLAY`, and `COLOR`, then `START!`
* Back is never destructive in a session: it moves to LEAVE / CLOSE LOBBY first, and leaving keeps you in the lobby screen
* `PLAY WITH <name>`: the lobby remembers the last person you played with and shows whether they're online or already in Cuphead; one press opens a lobby and sends them an invite directly (no Steam overlay). While hosting, `INVITE <name>` does the same
* Steam invites work from anywhere: accept one in Steam chat or use "Join Game" on the friends list, even with Cuphead closed (Steam launches it with the invite). The join waits until your save slots are loaded, then the lobby opens by itself
* Update notice: the main menu and lobby say when a newer CupHeads release is out, with a `GET vX.Y.Z` button that opens the download page (`[Updates] CheckForUpdates`)
* Save backups: your Cuphead saves are copied to `BepInEx/CupHeads/SaveBackups/` when an online session starts (the newest 10 are kept, `[Saves]` settings)
* The game keeps running while alt-tabbed during an online session, so your partner doesn't freeze or time out
* Switch input any time: online, press a button on any controller and it's yours; offline, a spare controller goes to Player One while they're on the keyboard and nobody has joined as Player Two. The keyboard keeps working alongside (`[Controls] SwitchInputAnytime`)
* `[UI] AlwaysShowConnectionTag` keeps the partner / ping tag visible all session
* Comm wheel strip and message slips printed on the same paper cards
* Team results card on the knockout screen with both players' deaths, parries, and retries
* Lets a knocked-out player steer their revive ghost sideways while waiting for a parry-revive
* In-game mod health warning on menu scenes if any Harmony hook failed to apply
* Runtime player color swatches with in-game tinting
* The Germanized badge in the upper right of the main menu opens the creator credits. The Credits menu item works with a keyboard or pad. Set `UI.ShowCreditsMenu` to false to hide both.
* Move the mouse to use the glove cursor on the main menu, in Credits and in the multiplayer lobby. Click a row to select it. Right-click to go back. The keyboard and controller still work while the pointer is parked.
* Clipboard helpers for lobby codes and bug reports
* Retry and reconnect guidance when Steam sessions fail
* Toggleable gameplay HUD features through the BepInEx config
* Toggleable networking and dev-test settings through the BepInEx config
* Toggleable startup splash settings through the BepInEx config

### Experimental expanded sessions

CupHeads includes experimental support for larger Steam lobbies and tracked extra participants beyond the vanilla two-player setup.

This area is still experimental. Cuphead has many scene-specific scripts, so not every fight, cutscene, platforming section, or scripted event is guaranteed to behave perfectly with more than two active participants.

### Characters and DLC

* Cuphead and Mugman are supported in the main co-op flow
* Ms. Chalice is supported when The Delicious Last Course DLC is installed and her charm/loadout is available
* Save compatibility checks look at DLC world access and DLC progression before the host starts a run

## Current gameplay limitations

Cuphead is deeply built around `PlayerOne` and `PlayerTwo`.

CupHeads adds online co-op support and experimental extra-participant support, but it does not automatically make every scene in the game fully unlimited-player compatible. Custom bosses, cutscenes, scripted events, and special scenes may still need scene-specific work.

## Requirements

* 64-bit Windows 10 or later with .NET Framework 4.8 and the [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/#download) for the default installer
* Cuphead installed through Steam. Setup includes BepInEx 5.
* .NET SDK for building the mod and Windows installer
* Node.js 22.16 or later and npm for the optional Electron build

## Building from source

### Build the mod only

```powershell
dotnet build .\CupheadOnline\CupheadOnline.csproj -c Release
```

### Audit the Harmony hooks

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\audit-hooks.ps1
```

The audit checks Harmony targets against the local game source and reports reflected member names for review. The build runs it automatically. Matching names alone cannot confirm runtime behavior.

### Build the full local package

```powershell
.\build.ps1 -Release
```

By default the build also installs the plugin locally. Add `-NoDeploy` to produce `dist/CupHeads.exe` and `dist/CupheadOnline.dll` without changing the game directory.

### Check multiplayer behavior

Run `dotnet run --project tools/SyncTests` with the .NET 10 SDK. The harness compiles production networking and gameplay code with small substitutes for Unity, game data and Steam. It exercises loss, reordering, retries, both damage modes, the ready gate, pause handling and guest save restoration. See [the multiplayer test plan](tools/PLAYTEST.md) for checks that need two running games.

### Check the Windows installer

After staging the assets with `./build.ps1 -Release -NoDeploy`, run `dotnet run --project tools/InstallerTests -c Release`. The tests use temporary game directories for both architectures and cover install, repair, legacy cleanup and rollback.

### Build the optional Electron installer

Use `./build.ps1 -Release -NoDeploy -Electron` to bundle a separate browser runtime for machines without WebView2. Both builds use the same renderer. To run the Electron tests and repackage already staged assets, use the following commands.

```powershell
cd .\CupheadInstaller
npm ci
npm test
npm run dist
```

## Development setup

CupHeads patches the game's menu and gameplay flow through Harmony and uses Steamworks P2P for multiplayer.

The main mod project is located in:

```text
CupheadOnline/
```

The installer project is located in:

```text
CupheadInstaller/
```

The installer source is responsible for detecting the Cuphead installation, preparing the BepInEx setup, refreshing the mod plugin, copying optional assets, cleaning obsolete files from older builds, and verifying the final local setup.

## Custom startup splash

To replace the intro splash video during development, place an MP4 file in the installer source at:

```text
CupheadInstaller/assets/StartupSplash/CupHeadsIntro.mp4
```

The installer copies it into the mod asset folder during setup.

Recommended export settings:

* MP4/H.264 video
* AAC audio
* 30 FPS
* 16:9 aspect ratio
* 3-8 seconds long

Avoid HEVC/H.265 exports because Cuphead's Unity 2017 video player may not decode them correctly.

If you need to disable the startup splash during development, set:

```text
EnableStartupSplash = false
```

under `[StartupSplash]` in:

```text
BepInEx/config/com.cupheadonline.mod.cfg
```

## Multiplayer start flow

1. Host opens `MULTIPLAYER`, picks `HOST A GAME`, then `INVITE A FRIEND` (or `COPY LOBBY CODE`). After you've played together once, `PLAY WITH <name>` does all of this in one press.
2. The friend accepts the Steam invite (from the overlay, Steam chat, or the friends list, even before starting Cuphead), or opens `MULTIPLAYER` and picks `JOIN A GAME`. The lobby opens by itself once their saves are loaded.
3. Once connected, the host picks `SAVE FILE` and `YOU PLAY` with left / right.
4. The guest stays in the lobby and follows the host automatically.
5. The host presses `START!` to launch the run.

Character choice follows Cuphead's native co-op model. The host chooses the lead character, and the guest becomes the opposite character. The base game does not expose a separate fully independent guest character picker.

If the guest sees `ASK HOST AGAIN`, press it once to ask the host for a fresh save sync. The host also rebroadcasts the selected save while the lobby is open.

When the host starts, CupHeads sends an explicit launch scene and keeps watching host snapshots. If the guest falls behind or misses the first launch packet, the mod attempts to auto-follow the host scene instead of requiring manual resync.

During a Steam session, guests are mapped onto Cuphead's native Player Two slot. CupHeads remaps the guest's normal keyboard/controller input to that slot automatically.

Keyboard and controller are both treated as live local inputs while a session is active. If a controller wakes up mid-run or Rewired assigns it to the other vanilla slot, CupHeads routes it back to the local Steam player and keeps remote Player Two actions driven by the guest's Steam input frames.

Internal scenes such as Porkrind's shop use the same routing path. The host remains the authority for scene transitions, while guest menu buttons are forwarded so Player Two can back out or interact.

Equip cards behave like couch co-op: each player edits their own card and the menu closes once both have backed out. If the menu ever ends up open on only one machine, the guest follows the host's menu state.

## Local dev testing

Press `F11` to open the CupHeads Dev Lab.

This mode does not create a Steam lobby. It can mark Player One as the local host player and Player Two as the network-controlled participant, then feed Player Two through CupHeads' `RemoteInputDriver`.

Recommended solo test flow:

1. Launch Cuphead and press `F11`.
2. Choose `START + OPEN SAVE SELECT`.
3. Pick a normal save file.
4. Use Player One controls for Cuphead.
5. Use Player Two/controller bindings for Mugman.
6. Press `F11` again and choose `STOP SIMULATOR` when finished.

The Dev Lab also has `START SIMULATOR`, `COPY DIAGNOSTICS`, and `CLOSE` actions.

This mode is meant for auditing movement, map interactions, equip/shop menus, death/revive behavior, and boss fights without waiting for a second tester. It is not a replacement for a real Steam P2P test because it does not simulate network jitter, packet loss, Steam lobby joining, or two separate machines.

## Two-window testing note

Two Cuphead windows on one Steam account are not a reliable proof of Steam P2P because both processes share one Steam identity.

Use two Windows users, two Steam accounts, or a second PC for real P2P testing.

If Dev Lab fails to spawn or control Player Two, the bug is likely in local spawn/input routing. If Dev Lab works but Steam multiplayer fails, the bug is more likely related to lobby handling, packets, or scene sync.

## UI developer tools

These stay off unless a flag file exists in `BepInEx/config/`:

* `cupheads-uitour.flag`: the game drives itself through every CupHeads screen (main menu, shortcuts card, the lobby in each phase with sample data, the in-game overlays), saves a screenshot of each from its own renderer to `BepInEx/CupHeadsUiTour/`, and quits. It uses no keyboard or mouse input, runs muted in a 1280x720 window, keeps rendering in the background, and skips the intro video, so the PC stays usable. Unity remembers the window mode on exit, so restore your display settings afterwards (or run the tour from a script that saves and restores the `Screenmanager` values under `HKCU\Software\Studio MDHR\Cuphead`).
* `cupheads-presstest.flag`: on screen, Player One joins on the keyboard by itself, then the game asks for one press on a spare controller (top-right tag) and logs `[PressTest] PASSED` once the controller is handed over, saves `BepInEx/CupHeadsUiTour/press-test.png`, and quits.
* `cupheads-uipreview.flag`: in the lobby, `Insert` steps through every lobby phase with sample data; `Home` shows the in-game overlays and then the results card.
* `cupheads-uidump.flag`: dumps the save-select scene's UI hierarchy and exports its sprites to `BepInEx/CupHeadsUiDump/`.

## Authority model

CupHeads uses a hybrid co-op model.

The host remains authoritative for:

* World state
* Save selection
* Scene transitions
* Level starts
* Boss and enemy state
* RNG seeds
* Progression
* Retries
* Menu flow

For player feel, `Networking.LatencyFriendlyDamage` is enabled by default so each peer owns damage to their own player body.

If you need to compare behavior against the older strict host-authoritative damage model, set:

```text
LatencyFriendlyDamage = false
```

under `[Networking]` in:

```text
BepInEx/config/com.cupheadonline.mod.cfg
```

## Tech stack

* BepInEx 5
* Harmony 2
* Steamworks P2P
* Windows Forms and Microsoft Edge WebView2
* Electron and Node.js for the optional installer
* PowerShell build scripts

## Credits

* Germanized and Sh0kr for the mod
* Made for Daniel. 'Cause me and him wanna play.
* Internallinked (former developer)
* BepInEx for the mod framework
* Harmony for patching
* Microsoft Edge WebView2 and Electron for the installer shells

## Disclaimer

CupHeads is an independent fan project and is not affiliated with Studio MDHR, Cuphead, Microsoft, Valve, or Steam.

This repository is provided for source code, development, and documentation purposes.
