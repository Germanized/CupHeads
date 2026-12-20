# Changelog

## v1.7.0 - Local release candidate

Protocol 7 requires both players to update, including users of the protocol 5 and 6 previews. Keep the same damage setting on both PCs.

- Replay host-confirmed boss hits once per hit, including multiple projectiles in one frame. Accept the game's default non-petrifying player damage value.
- Share actual boss phases, scaled health, attack order, animation timing and death-card progress. Repeat completion data for separate targets that feed damage to the level timeline.
- Give seven scripted attack routines independent random streams. Keep pause, hit-stop and offline play under native control.
- Include boss diagnostics in the network report. Keep delayed health samples from overwriting newer damage.

- Preserve the completed handshake across lobby refreshes. Limit shared menu actions and slot changes to the primary guest.
- Wait for the donor to confirm that a heart was spent. A hit that leaves the donor at one HP cancels the donation.
- Queue a fast retry until the guest can load it. Keep late pause messages, results and recovery samples out of the next attempt.
- Restore host results after reconnecting on the defeat or victory screen. Preserve the guest's original slots and wait until the shop closes before applying mirrored dialogue.

- Send reliable health after the native hit, correct missed deaths and revives on ground and plane stages, and reject duplicate or stale owner updates.
- Route heart donations through the host. Parry requests identify the exact ghost and repeated requests wait for a live status before spending another heart.
- Use the scene seed to reject old input, combat and level signals after a retry. Clear movement corrections on revival and stale button counters after a stall.
- Confirm wins and losses on the host. A delayed knockout requests recovery, and the recovery bundle repeats the confirmed result.
- Check the sender, handshake stage, lobby and version before accepting session messages. Reuse the outgoing packet buffer and skip extra-player collision scans in normal co-op.
- Rebuild Battle Assist and boss health using the native timer, timeline and menu typefaces. One health bar shows the whole encounter, including phase marks when available. Individual enemy bars have been retired.
- Replace the installer wizard with a resizable dark window. Add four color themes, keyboard navigation, offline fonts, file checks, repair planning and rollback.
- Use Windows WebView2 for the compact installer. Keep Electron as an optional build. Add clear glass controls for rechecking files, opening Settings and running the primary action.
- Add a creator badge and printed Credits card. Enable mouse selection in the main menu and lobby, and restore keyboard access in controller-first solo sessions.
- Send result totals even when the local card is hidden. Stop rebuilding the same text every frame and show a missing report after five seconds.
- Pin installer dependencies and add automated multiplayer and installer checks.

## v1.6.2 - 2026-10-15

A small follow-up. Wire protocol is still 4, so 1.6.2 plays with 1.5.x and 1.6.x.

- The connection tag now grows to fit two- and three-line messages. "Controller ready! Your keyboard still works too." was clipped below the card's printed border.
- Switching from keyboard to controller is now confirmed with a real controller: starting on the keyboard and pressing A on a spare Xbox controller hands it to Player One, the keyboard keeps working, and every button prompt switches to the controller's buttons.
- Diagnostics reports list each connected controller (spare or assigned) and Player One's controller state.
- Developer tools (off unless a flag file exists): the UI tour now also checks the controller handoff, and a new press test (`cupheads-presstest.flag`) joins Player One on the keyboard by itself, asks for one controller press on screen, and logs whether it was handed over.

## v1.6.1 - 2026-10-15

Quality of life. Wire protocol is still 4, so 1.6.1 plays with 1.5.x and 1.6.0.

### Fixes

- A guest who accepted an invite before Cuphead had loaded the saves (on the title screen, or by launching the game from an invite) connected with empty save slots in memory. The save mirror recorded those empty slots as the guest's "originals" and put them back after the session, where the next save could write them over the guest's real progress. Joins now wait until the save slots are loaded, and the save mirror refuses to take a snapshot or apply a mirror before then.
- Cuphead stops running while its window is unfocused, so alt-tabbing during a session froze that player's game for both players and could time the session out. The game now keeps running while alt-tabbed during an online lobby or session, and the original setting comes back afterwards.

### New

- PLAY WITH <name>: the lobby remembers the last person you played with and shows whether they are online or already in Cuphead. One press opens a lobby and invites them directly, with no Steam overlay. While hosting, INVITE <name> sends them an invite.
- Steam invites from anywhere: accepting an invite in Steam chat or using "Join Game" on the friends list works from any screen, and launching Cuphead from an invite while it is closed (Steam's `+connect_lobby`) now joins too. The lobby opens by itself on the main menu.
- Update notice: once per launch the mod checks GitHub for a newer release. The main menu footer and the lobby say when one is out, and GET vX.Y.Z opens the download page. Turn off with `[Updates] CheckForUpdates = false`.
- Save backups: when an online session starts, your save files are copied to `BepInEx/CupHeads/SaveBackups/<date-time>/` (unchanged saves are not copied again; the newest 10 are kept).
- Switch between keyboard and controller at any time. Cuphead gives Player One only the device that pressed a button on the title screen and keeps every other controller for a Player Two join, so someone who started on the keyboard could never pick up a controller later (and online the spare controller did nothing). Now, online, pressing a button on any controller hands it to you; offline, a spare controller goes to Player One while Player One is on the keyboard and nobody has joined as Player Two (a second controller still lets a couch Player Two join). The keyboard keeps working alongside, and the button prompts follow the device used last. Runs just before the game's own join check, so the same press never also starts a join. `[Controls] SwitchInputAnytime`.
- F1 shows a card listing every CupHeads shortcut. The main menu footer mentions it.
- `[UI] AlwaysShowConnectionTag` keeps the partner / ping tag up for the whole session.

## v1.6.0 - 2026-10-15

The multiplayer screens, rebuilt out of Cuphead's own UI. Wire protocol is still 4, so 1.6.0 plays with 1.5.x.

### Lobby

- The lobby is now a printed paper card like the game's Options card — the game's own card art (its small print reprinted as "MDHR, INC., Multiplayer"), Vogue / Memphis type, menu ink with the selection in red, and the game's own CONFIRM / BACK prompts — instead of dark panels drawn over the menu.
- Two player seats styled as selected save slots: Cuphead red or Mugman green with the character's head, the player's Steam name and their ping; an empty seat is the plain ruled box with a "?".
- The menu only lists what can be done right now. It used to be a fixed list of eight items whose labels changed meaning with the state (HOST GAME became SAVE SLOT, RETRY became START GAME) with the rest greyed out. Now: HOST A GAME / JOIN A GAME when idle; INVITE A FRIEND / COPY LOBBY CODE / CLOSE LOBBY while hosting; SAVE FILE / YOU PLAY / COLOR pickers then START! once a partner is in; a waiting screen for the guest.
- Pickers work like the Visual options (`LABEL: VALUE`, left / right). SAVE FILE describes the save exactly as the save screen does ("MUGMAN A - 2%, Inkwell Isle Two").
- One status line and one hint for the selected item, in plain words, replace the badge, roster dump and two hint lines.
- Back never ends a session by accident: in a lobby it first moves to LEAVE / CLOSE LOBBY, and leaving keeps you on the lobby screen.

### In game

- The connection HUD was a dark card always covering the top-right corner. It is now a small paper tag that shows your partner and ping as each level starts, carries short messages, and otherwise only stays up while the connection is laggy, a sync problem is being fixed, or your partner disconnects.
- The pause-time session panel (a technical readout) is now a card beside the pause menu: who you are playing with, as which character, the connection with a signal meter, and a problem line only when there is one.
- The comm wheel strip, its message slips, the team results card and the mod health warning are printed on the same paper cards.

## v1.5.2 - 2026-10-15

Verification fixes. Wire protocol is still 4, so 1.5.2 and 1.5.1 can play together.

- While the host is inside a level, it ignores the guest's forwarded level/scene changes. Every such change in a level (knockout to the results screen, the next dice board, a platforming exit) is one the host's own game makes too, so honouring the guest's copy could only cut the host's knockout sequence short. Retry and Exit to Map are unchanged.
- The save mirror runs a self-test once per launch: the current save goes through the whole pipeline (JSON, gzip, chunk packets, reassembly) without touching any save data, and the result is logged as `[SaveMirror] Self-test OK` or `FAILED`.

## v1.5.1 - 2026-10-15

Two-player menus and shared mechanics. Wire protocol 4: both players must update.

### One save for both players

- The guest now plays on a live mirror of the host's save, like couch co-op where both players share the chosen save file. Previously each machine ran on its own save, so the two screens disagreed about coins, owned weapons and charms, unlocked map paths, completed levels and NPC dialogue progress — the shop, equip cards, map and dialogue all diverged. The host streams the active slot (gzip, chunked) on connect, save selection, every save and every scene change.
- The guest's own save is never touched: all of its slots are snapshotted when the session starts, its disk writes are suppressed for the session, and its original data is restored in memory when the session ends. A guest's own fresh equip change is kept if a mirror arrives before the host has heard about it.
- Save-compatibility warnings about different progress, coins or map position are gone (they no longer matter); only DLC ownership is checked.

### Menus

- Equip cards work like couch co-op again: each player edits their own card and the menu closes once both have backed out. The old "safety" patch forced both cards ready on any close, so the first player to press Back yanked the menu away from a partner who was still choosing. The host's open/closed state now acts as a safety net if the menu opened on only one machine.
- Scene changes the guest's game wants to make are forwarded to the host instead of silently dropped: entering a level from the guest's level prompt, walking into the shop, Retry / Exit to Map from the pause or game-over menu, continuing from the results screen. Before, if the two screens had drifted, the guest's menu waited forever. Retry and Exit to Map are honoured even mid-fight (either player can pick them in couch co-op, and the pause menu waits on the load); other loads are refused while the host is still fighting.
- A guest choosing Exit to Title leaves the session cleanly instead of being stuck.
- The co-op pause menu's "Player 2 leave" is blocked online (it removed the remote partner and broke both games).
- The difficulty picked on the map now travels with the level load. Each machine used to keep its own pick, so the two players could fight the same boss on different difficulties.

### Shared mechanics

- Super meter is owner-authoritative: the player who owns a character streams its meter, so an EX or super fires on both machines (each used to fill the meter only from the hits it simulated). Heals and revives are mirrored too; damage still arrives only as replicated hits, so nothing is applied twice.
- Status reports for a character now come only from its owner (both machines used to write the same entry and overwrite each other).
- The guest's own world-map walker is reconciled against the host like it is in levels, so level nodes, NPCs and shop doors trigger on both machines.
- King Dice's board: the host's roll is the only roll. Each machine used to roll from whichever die face was showing when it got parried, walking the markers to different spaces and handing out different free hearts.

## v1.5.0 - 2026-10-15

Full audit and netcode overhaul. Wire protocol 3: both players must update (older builds are refused with a version message).

### Gameplay sync fixes

- Fixed the guest's own character rubber-banding whenever it moved: it was snapped to the host's round-trip-delayed copy of it whenever they differed by more than 8 units (players run at 490 units/s). The host now acknowledges which input it applied, and the guest compares against its own position at that same moment, blending out only genuine divergence. Applies to run-and-gun and plane levels.
- Fixed everything freezing when the host's character died: the session tick only advanced while the local player's motor ran, so every stale-packet filter rejected all later state — the guest was dragged back to a frozen position and enemy/boss sync stopped. The tick now advances every physics step for the whole session.
- Fixed a resync (F6, REQUEST RESYNC, or the desync sentinel's automatic one) restarting the guest's level mid-fight. Recovery now only loads the host's level if the guest is not already in it.
- Fixed lost jumps, dashes and parries: button-down edges were recomputed from the last two packets, so a press was dropped whenever two input packets arrived in one frame or one was lost. Input packets now carry per-button press counters and edges are served once per Update and once per FixedUpdate, Rewired-style, with expiry.
- Fixed analog-stick movement differing between machines: the remote player's `GetAxisInt` was overridden with a cruder threshold than the game's 8-way quantiser (dead zone, duck threshold, camera rotation). The redundant `PlayerInput` overrides are gone; the game's own code reads the routed input.
- Fixed phantom damage: every `TakeDamage` call was replicated, including those during invulnerability frames and super-invincibility, flooding the reliable channel and letting the partner's proxy take hits its owner never took. Only hits that actually land are sent now.
- Host-authoritative knockout: the guest can no longer reach KNOCKOUT, save progress and run the results flow while the host is still fighting. A guest whose local boss dies first waits for the host (12 s fail-open); a host win finishes the guest's boss through the game's own damage path.
- Boss HP is now mirrored host-authoritatively on the guest in both directions; upward corrections never cross back over a phase threshold and are taken off the death-card timeline so progress is not double-counted.
- Both machines seed Unity's RNG with the shared scene seed as each level loads, so bosses roll the same opening patterns.
- Symmetric level-start gate: whichever peer loads first now waits for the other (previously only the host waited), so both fights start on the same beat.
- Shared pause: opening the pause menu inside a level freezes both games, like local co-op, instead of letting one side's boss timeline run on. `Networking.EnableSharedPause`.
- Input is muted while the local game is paused, so pause-menu navigation no longer makes the partner's copy of you jump and shoot.
- Enemy corrections are gentler: a 24-unit dead zone instead of snapping at 6 units, far corrections treated as an identity mismatch instead of teleporting the wrong enemy, and animation states only forced after a mismatch persists (forcing normal transitions replayed animation events and spawned extra projectiles).
- Removed fake tracer streaks and duplicate animator triggers on the partner's built-in character — its real shots already render. Tracers remain for 3+ player avatars.
- Fixed false "Simulation drift detected" warnings (cumulative tick comparison) and false "Desync detected" auto-resyncs (5-unit position tolerance against a latency-delayed proxy).
- Scene changes now replicate the transition, icon, `SceneLoader.CurrentLevel` and chess gauntlet context, and the host no longer broadcasts (or wipes sync state for) load requests the game is about to ignore.
- With only two players, the PlayerManager targeting/aggregate overrides stay out of the way so vanilla boss targeting runs unchanged; with 3+ players `GetAllPlayers` no longer reuses one shared dictionary across nested calls.

### Stability

- One failing subsystem can no longer break the frame: every per-frame tick runs in its own guard with rate-limited logging.
- Packet handlers are isolated per packet. Previously an `InvalidOperationException` from any game-side handler was mistaken for a Steam failure and permanently disabled networking until restart.
- A P2P failure from a queued or extra lobby member no longer disconnects the active partner, and guests ignore P2P session requests from anyone but the lobby owner.
- Ping is measured with a high-resolution clock and smoothed.
- Field accessors created in patch classes fail soft if a game update renames a field.

### Performance

- Enemy sync scans the scene twice a second instead of every frame and sends at 15/30 Hz instead of once per rendered frame.
- Input is sent on change plus a 30 Hz heartbeat instead of every rendered frame; map state once per tick instead of every frame.
- Shot / EX / super / parry events are only sent when 3+ players are present.
- Overlay font refresh no longer rescans every label every frame; boss health bars rescan the scene every 2 s once a boss is tracked; the lobby reads the clipboard at most twice a second; Rewired input is read through direct calls instead of reflection.

### Build, installer, tooling

- `build.ps1` never actually ran the hook audit: the path contained a literal BEL character. Fixed.
- `build.ps1` now finds Cuphead in any Steam library listed in `libraryfolders.vdf` (it only checked the default library and a few fixed drives), and fails with a clear message instead of hanging on a prompt when run non-interactively.
- Added a repo `NuGet.config` so an unreachable machine-wide feed cannot break restore.
- The installer's predist step copies the exact DLL `build.ps1` just built (or the newest one), instead of whichever configuration it found first — a Debug build could ship a stale Release DLL.
- The installer verifies the installed DLL by SHA-256 against its bundled copy, pins the BepInEx fallback download to the bundled 5.x release, offers Back / Try Again after a failed install, and can launch Cuphead directly.
- The hook audit also checks `AccessTools.Field/Method` and `FieldRefAccess` member names.
- Removed dead code: the legacy UDP `NetManager`, the unused title-screen injector, the `LobbyScreen` shim, and a redundant `PlayerInput.Init` patch.

## v1.4.0 - 2026-07-18

Feature release. The version jumps past the retired "1.3.x" lineage so stale installs can never be confused with current builds again.

### Safety

- Version handshake: Hello/Welcome now carry the mod version and a wire-protocol number. Peers on incompatible builds are refused with a clear "you have vX, they have vY" message instead of silently desyncing. Old pre-1.4.0 builds are detected and rejected too.
- Level-entry ready gate: the host holds the level start (up to 10 s) until the guest reports its scene loaded, so nobody fights while their partner is still behind the loading iris. Fails open on timeout. `Networking.EnableLevelReadyGate`.
- Auto-reconnect: after an unexpected mid-run disconnect, the guest automatically retries the last lobby (3 attempts); the host's recovery bundle restores session state on rejoin. `Networking.EnableAutoReconnect`.
- Desync sentinel: the host samples boss HP and player positions every 2 s; the guest compares against its own simulation and, after two consecutive mismatches, force-corrects boss HP and requests a resync burst. `Networking.EnableDesyncSentinel`.
- In-game mod health warning: menu scenes now show a card when any Harmony hook failed to apply, with an F9 shortcut to copy the report.

### Sync quality

- Plane (shmup) levels get the same proxy sync model as run-and-gun levels: host-simulated motors, snapshot-driven proxies, and drift correction.
- The remote-player jitter buffer now scales with measured ping (1 snapshot on LAN-class connections up to 4 at 150 ms+).
- Visual-only tracer streaks for the other player's shots on the side that does not simulate their projectiles, so remote fire is readable. `UI.EnableRemoteShotTracers`.
- `Networking.EnemySyncExcludeNames`: comma-separated name substrings excluded from enemy state sync — an escape hatch for fights with nondeterministic spawn order.

### Features

- Comm wheel: hold C and press 1–4 to send WAIT! / GO! / REVIVE ME! / SWELL WORK! as a themed toast on both screens. `UI.EnableCommWheel`.
- Team results card on the knockout screen: both players' deaths, parries, and retries side by side. `UI.EnableWinStatsCard`.
- Ghost drift: a knocked-out player can steer their revive ghost sideways with their movement axis. `Gameplay.EnableGhostDrift`.
- Lobby quality-of-life: live ping and a "save synced" line in the lobby roster, plus a toast when someone joins the lobby.

### Future-proofing

- `tools/audit-hooks.ps1`: audits every Harmony patch target and reflected member name against the decompiled game source; wired into `build.ps1` so a broken hook fails the build instead of shipping.
- Weapon events now use a named `WeaponEventType` enum instead of magic bytes.

## v1.2.25 - 2026-07-18

### Multiplayer correctness

- Fixed enemy/boss state sync never matching between peers: enemies are now addressed by a deterministic hierarchy hash instead of Unity `GetInstanceID()`, which is process-local and could never line up across two machines. This also removes a full-scene rescan that used to run for every unmatched packet.
- Added real boss HP synchronisation: the host now broadcasts the level's `AbstractLevelProperties` health, and the client applies the difference through the game's own `DealDamage` path so boss phase changes and the win trigger fire in sync on both machines.
- Fixed the parry broadcast patch targeting a method that does not exist (`LevelPlayerParryController.Parry`); it now hooks the real `StartParry`, so remote players see parries again.
- Fixed deterministic RNG never engaging: the patches targeted `Rand.GetValue`, which does not exist in Cuphead. They now cover the real `Rand.Bool` / `Rand.PosOrNeg`, and the host seeds its own PRNG when generating a seed for the guest (previously only the guest was seeded, guaranteeing divergence).
- Removed dead patches on `PlayerInput.GetButtonDown` / `GetButtonUp` (Cuphead's PlayerInput has no such methods; the Rewired-level patches already cover edge queries).
- Remote players can now drive axis-based menu navigation: `MenuHorizontal`/`MenuVertical` reads are mapped to the replicated stick axes, and the DLC `Swap` button is included in the input frame.
- Removed silent no-op writes to getter-only motor properties (`Dashing`, `Ducking`, `IsHit`, `IsUsingSuperOrEx`) on remote player proxies; their visuals are driven by the flag-transition events.
- The plugin now logs a loud error summary when any Harmony patch fails to apply (a half-patched install previously froze both players on boss entry with no clear signal), and the failed-patch list is included in exported diagnostics.

### Menu and UX

- Added a shared CupHeads UI theme: every overlay (connection HUD, session panel, Battle Assist, boss health bars, Dev Lab, lobby cards) now uses Cuphead's own menu fonts, resolved from the game at runtime, instead of Arial.
- Replaced flat dark rectangles with 9-sliced vintage card panels — aged sepia fill inside a rounded double ink rule with a gold accent — so mod menus read as part of the game's 1930s print style.
- Connection quality now tints the HUD card (warm gold for okay, red for poor/disconnected) rather than swapping flat background colours.

## v1.2.24 - 2026-06-19

- Fixed corrupted online loadout sync by replacing raw byte casts of Cuphead's large weapon/super/charm enum IDs with stable packet wire codes.
- Added a weapon-prefab fallback guard so invalid or stale remote weapon IDs no longer crash Cuphead's weapon manager during shooting, death cleanup, or remote weapon switches.
- Hardened online equip-card closing so either peer can back out of two-player equipment/internal menu states instead of waiting forever on mismatched local ready cards.
- Updated the installer build configuration to avoid the unsigned portable build failing on Windows symlink extraction for electron-builder's code-sign helper.

## v1.2.23 - 2026-04-25

- Replaced the hidden F11 local-dev toggle with an in-game CupHeads Dev Lab overlay.
- Added Dev Lab buttons for starting the same-PC multiplayer simulator, starting and opening save select, stopping the simulator, copying diagnostics, and closing the panel.
- Added clearer in-game notes that true two-window Steam P2P testing still needs two Steam identities or a second PC.
- Updated local dev messaging so testers can distinguish same-PC spawn/input bugs from real Steam lobby/scene-sync bugs.

## v1.2.22 - 2026-04-25

- Added latency-friendly co-op damage: each peer now owns damage to their own player body while the host still owns scenes, saves, boss state, RNG, and progression.
- Added a fallback config switch, `Networking.LatencyFriendlyDamage`, so the older host-authoritative damage model can be restored if needed for testing.
- Softened client position correction while latency-friendly damage is enabled, reducing small rubber-band pulls during tight boss movement.
- Added F11 local dev simulation mode so one PC can test the CupHeads remote-input path with Player One local and Player Two driven through the mod's network-controlled slot.
- Added `Debug.EnableLocalDevSessionHotkey` and diagnostics output for local dev testing.
- Reworked startup splash normalization to force frame-zero/keyframe-friendly H.264 output and add a short first-frame hold so Unity 2017 is less likely to appear to skip the opening second.

## v1.2.21 - 2026-04-24

- Added installer verification for the embedded `CupheadOnline.dll` version, so stale installs such as `1.2.18` fail verification instead of appearing healthy.
- The installer now blocks installation while `Cuphead.exe` is running, preventing Windows from keeping the old loaded DLL in place.
- Improved final installer success text so it reports the exact CupHeads version that should appear in the BepInEx log.

## v1.2.20 - 2026-04-24

- Hardened startup splash playback against Unity 2017 `VideoPlayer` callback loops by detaching the prepare callback as soon as it fires.
- Added splash playback watchdogs so a stuck, stopped, or missing `loopPointReached` event closes the overlay instead of leaving Cuphead on a black screen.
- Kept the existing frame-zero/focus wait behavior from v1.2.19 while making the splash fail open if Unity's media backend acts up.

## v1.2.19 - 2026-04-24

- Fixed a Unity 2017 `VideoPlayer` prepare loop caused by calling `Stop()` inside `prepareCompleted`.
- Added a one-shot playback guard so the startup splash can only start once per boot.
- The splash now waits for the Cuphead window to be focused before preparing and playing, so the intro does not burn its opening seconds while the game is in the background.
- Keeps the black boot gate visible while waiting for focus, then starts the intro from frame zero.

## v1.2.18 - 2026-04-24

- Fixed the startup splash appearing to begin partway through by hiding the video surface until playback starts.
- Rewinds the prepared `VideoPlayer` back to `time = 0` / `frame = 0`, waits one frame, then starts playback from the beginning.
- Keeps the black boot gate visible while the video is preparing so the first visible splash frame is no longer lost behind Unity startup timing.

## v1.2.17 - 2026-04-24

- Changed startup splash playback into a true boot gate: Cuphead is paused and background game audio is muted while the intro video plays.
- Added StartScreen and StartScreenAudio input gates so pressing a key during the splash can no longer trigger the title screen underneath.
- Turned the procedural film-static overlay off by default and moved it to the new `StartupSplash.FilmStaticOverlay` config key.
- Preserved splash audio while game audio is muted by using `AudioSource.ignoreListenerPause`.
- Restored the previous game time scale and audio pause state after the splash ends, skips, errors, or gets destroyed.

## v1.2.16 - 2026-04-24

- Re-encoded the bundled startup splash from HEVC/H.265 1440p60 to Unity-friendly H.264 1080p30 with AAC audio.
- Moved startup splash playback out of plugin `Awake()` so Unity video decoding no longer starts while BepInEx is still patching the game.
- Hardened startup splash errors so unsupported videos stop and destroy immediately instead of fading through a failed media state.
- Documented that replacement splash videos should avoid HEVC/H.265 for Cuphead's Unity 2017 runtime.

## v1.2.15 - 2026-04-24

- Added an optional CupHeads startup splash video player that looks for `BepInEx/plugins/CupheadOnline/Assets/CupHeadsIntro.mp4`.
- Added audio playback for the startup splash through Unity's `VideoPlayer` + `AudioSource` path.
- Added skip support for `Escape`, `Z`, `Enter`, `Space`, controller confirm, controller back, and controller start.
- Added a live film-static overlay with configurable intensity so clean intro videos can still get a Cuphead-style projector/static pass.
- Updated the installer to bundle and repair-copy `StartupSplash/CupHeadsIntro.mp4` into the plugin `Assets` folder.
- Added fail-open guards so missing, unsupported, or slow-to-prepare videos skip safely instead of blocking the game boot.

## v1.2.14 - 2026-04-24

- Added a Battle Assist HUD for battle levels with a live timer, local deaths, retries, parries, and optional boss HP multiplier readout.
- Added QoL hotkeys: `F6` requests a multiplayer resync, `F7` toggles boss health bars, `F9` copies diagnostics to the clipboard, and `F10` toggles Battle Assist.
- Added BepInEx config toggles for the Battle Assist HUD and QoL hotkeys, plus diagnostics output for both settings.
- Expanded the existing death/retry/parry hooks so the Battle Assist HUD also works during solo play without requiring an active Steam session.

## v1.2.13 - 2026-04-24

- Added optional in-battle boss health bars that read Cuphead's live boss health property objects where available, with a DamageReceiver fallback for boss-like enemies.
- Added animated front/lag health fills, short defeated hold timing, and multi-boss stacking for fights with several major targets.
- Added a `ShowBossHealthBars` BepInEx UI config toggle and included the setting in diagnostics.
- Reset boss-bar tracking on scene transitions so stale defeated or fallback max-health values do not bleed between fights.

## v1.2.12 - 2026-04-24

- Fixed remote button-edge handling so `GetButtonDown` and `GetButtonUp` behave like real per-frame inputs instead of repeating until another network packet arrives.
- Added gentle host-authoritative correction for the client's own gameplay slot, reducing drift where host and guest appear to split into separate solo realities.
- Synced `DamageInfo.stoneTime` through host damage events so stun/status-style hits are authorized the same way as normal damage.
- Added stale/invalid guards for host snapshots, save revisions, scene loads, weapon events, damage events, and revive grants to prevent older packets from rewinding newer gameplay.
- Hardened status, loadout, revive, and enemy sync paths against missing player objects during scene transitions.

## v1.2.11 - 2026-04-23

- Registered the deterministic `Rand.GetValue` Harmony patches in the live patch pass so seeded scene RNG now actually drives boss patterns, enemy spawns, and other random gameplay the same way on both peers.
- Added a startup Harmony coverage audit that warns if a new patch class exists in the codebase but was never wired into `Plugin.Awake()`, reducing the chance of silent future desync regressions.
- Rejected stale remote input, player-state, enemy-state, extra-participant, and status packets so older combat snapshots cannot rewind newer gameplay during boss fights or after jitter.
- Fixed the remote input stall-resume path so held buttons do not come back as phantom fresh presses after a brief packet drought.
- Expanded proxy motor state application for remote gameplay slots so dash, duck, hit, grounded, and super-state flags stay closer to the host during active combat.
- Switched enemy HP reflection from a single global cache to a per-enemy-type cache, which prevents one boss or enemy class from poisoning HP sync for every other class loaded later in the run.

## v1.2.10 - 2026-04-19

- Moved remote loadout application back into the remote player init path so boss-fight weapon managers build from the synced loadout instead of being hot-swapped mid-run.
- Stopped replaying lobby loadout packets into active gameplay every few frames, which removes the repeated loadout spam and the weapon-prefab `KeyNotFoundException` death crash path.
- Let the host run the guest through Cuphead's real map and level motor/controller path using remote inputs, while keeping the client-side host slot as a proxy, for more reliable movement, jump, collision, and interaction behavior.
- Removed built-in remote death toggling from raw snapshot packets so damage/status authority stops fighting the real death and revive systems.
- Added PlayerInput button-down and button-up interception for network-controlled slots so jump, confirm, cancel, and other edge-triggered actions stay responsive for the hosted guest.
- Reset transient participant, revive, color, avatar, and damage-authorization state on scene transitions so stale session data does not bleed across maps, menus, or level loads.
- Re-broadcast the selected save slot as part of host recovery bundles, so reconnect and repair flows refresh both the save profile and the actual tracked slot selection.
- Tightened client damage authorization to the intended player receiver, reducing the chance of cross-player damage tokens leaking into the wrong slot.
- Pushed authoritative player status immediately on death and revive so health/death state reaches peers without waiting for slower follow-up updates.

## v1.2.9 - 2026-04-19

- Reworked live input replication so both host and guest continuously mirror gameplay and menu inputs through a single packet stream instead of conflicting map, level, and UI send paths.
- Fixed internal two-player menu drift by accepting remote input frames on both peers, which keeps equip cards, prompts, and shop-style menus in sync and lets both sides back out cleanly.
- Applied remote loadouts directly to the active save/loadout state while connected, so map-side character cards and menu selections start from the same data on both machines.

## v1.2.8 - 2026-04-19

- Added universal local input routing so the active player can switch between keyboard and controller at any time during maps, levels, equip cards, and menus.
- Routed host-side remote menu input through Steam input frames, allowing guest button presses to drive Player Two interactions in overworld bubbles and shop-style internal menus.
- Added fallback glyph text for Player Two prompts so interaction bubbles no longer render with an empty key when Rewired has no direct binding for that slot.

## v1.2.7 - 2026-04-19

- Narrowed guest input remapping so only spawned PlayerInput components swap to the guest's local controls, avoiding global menu/input side effects.
- Added host-authoritative scene-load gating so connected guests cannot accidentally launch their own local map or level transition while waiting for host sync.
- Added stale allowance and disconnect guards around scene, movement, weapon, damage, death/revive, and loadout sync sends for cleaner teardown and recovery behavior.

## v1.2.6 - 2026-04-19

- Fixed Steam multiplayer launches landing both players in separate solo overworld sessions by forcing Cuphead's native two-player flag before map and level player spawning.
- Added client input-slot remapping so Steam guests control the Player Two/Mugman slot with their normal keyboard or controller instead of being stuck on an unassigned local Player Two input.
- Added overworld map player state sync so host and guest map avatars can see each other moving before entering a boss or level.

## v1.2.5 - 2026-04-19

- Added an explicit host launch scene packet when `START GAME` is pressed so guests are pulled into the selected save/map immediately.
- Added automatic client scene-follow from host snapshots, so scene mismatch recovery now tries to move the guest to the host scene instead of requiring manual resync.
- Improved the installer DLL-refresh failure message so blocked writes explain to close Cuphead/Steam and run the installer as Administrator instead of showing a raw `copyfile` error.

## v1.2.4 - 2026-04-19

- Removed the guest ready-up gate from multiplayer starts. The host can now press `START GAME` once a save slot is selected, and the guest follows automatically.
- Simplified the guest lobby flow so guests wait for the host instead of needing to ready up.
- Kept `REQUEST HOST SAVE` as a manual fallback when the guest has not received the host's selected save yet.

## v1.2.3 - 2026-04-19

- Fixed a multiplayer lobby soft-block where the guest could stay stuck on `WAIT FOR SAVE` and never get a `READY UP` action after the host picked a save.
- Added host-side save-selection rebroadcasts while waiting for guest ready, so missed or early save-sync packets are repaired automatically.
- Changed the guest lobby action from a dead `WAIT FOR SAVE` row into `REQUEST HOST SAVE`, giving guests a manual resync button if the host selection has not arrived yet.

## v1.2.2 - 2026-04-19

- Reworked the integrated multiplayer start flow so the host now chooses `SAVE SLOT`, `LEAD`, and `START GAME` directly from the lobby instead of bouncing through Cuphead's solo save menu.
- Fixed the host save-selection sync so choosing the same save again no longer clears the guest's ready state right before launch.
- Improved the guest-ready gate so connected sessions can actually start once the host selection is locked in and the guest has readied up.
- Updated the README to document the new host-led lobby flow and the current character-selection behavior.

## v1.2.1 - 2026-04-19

- Fixed the Electron installer's BepInEx repair flow so it resolves the current Windows asset names instead of falling back to an outdated 404 URL.
- Bundled the BepInEx x64 and x86 repair archives directly into the installer so normal installs no longer depend on a live GitHub download.
- Added stronger installer timeout and progress handling around the BepInEx fallback download path so stalled downloads fail clearly instead of looking frozen.
- Updated the installer copy and README to reflect the new bundled BepInEx repair behavior.

## v1.2.0 - 2026-04-17

- Added optional boss HP scaling by active player count for battle levels, with a configurable per-extra-player modifier in the BepInEx config and the feature disabled by default.
- Added character-aware session diagnostics and HUD details so sessions can report Cuphead, Mugman, and Ms. Chalice more clearly, including DLC-aware save summaries.
- Added boss-scaling status to exported diagnostics and session panels so balancing issues are easier to verify and report.
- Updated the README to document DLC character support, optional boss scaling, and the current hard limit that live gameplay still follows Cuphead's native two-player runtime.

## v1.1.1 - 2026-04-17

- Upgraded the Electron installer so every install acts like a repair pass: it refreshes the bundled `CupheadOnline.dll`, repairs BepInEx only when needed, and verifies the final setup before finishing.
- Added automatic cleanup for legacy `LiteNetLib.dll` leftovers from the older UDP transport so stale files do not stick around in the plugin folder or packaged `dist` output.
- Polished the installer UI with clearer repair/update messaging, install-plan summaries, final verification feedback, and better wording around what the installer actually refreshes.
- Updated the README feature list and install notes to match the current save-sync, session, and self-repair installer workflow.

## v1.1.0 - 2026-04-17

- Added host/guest save compatibility checks so the mod now compares the chosen slot, map progress, DLC usage, coins, and completion before a run starts.
- Added periodic host session snapshots for reconnect recovery and lightweight desync warnings, plus stronger host-side enemy state broadcasting during live play.
- Added a new in-game session panel that can be viewed while paused or toggled with `F8`, including session stage, save/sync status, and local deaths, retries, and parries.
- Upgraded the connection HUD and multiplayer menu with live stage summaries, compatibility warnings, and richer session diagnostics.
- Added run-stat tracking patches for retries, parries, and player deaths to make playtesting and debugging easier.

## v1.0.3 - 2026-04-17

- Added a host-led `OPEN SAVE SLOT` flow so the multiplayer connection can stay alive while the host returns to Cuphead's normal save selection screen.
- Added save-slot and non-level scene sync so the guest follows the host into the chosen map or intro flow more reliably.
- Added a `COPY LOBBY ID` action in the multiplayer menu and automatically copy the lobby ID to the clipboard when a host lobby is created.
- Added a live title-screen footer that shows the mod version and whether the session is connected, waiting in lobby, or ready for the host to press `Start`.
- Upgraded the in-game connection HUD to show host/client role, peer context, lobby shorthand, and session elapsed time alongside ping quality.

## v1.0.2 - 2026-04-17

- Fixed the multiplayer submenu back behavior so `BACK`, `Escape`, and controller `B` cleanly return to the main menu instead of appearing to refresh the submenu.
- Added a permanent multiplayer hint that explicitly says to press `Escape` or controller `B` to go back.

## v1.0.1 - 2026-04-17

- Fixed Steam startup guards so Steam P2P polling only runs after Steamworks is initialized and stops spamming errors when the game is not launched through Steam.
- Fixed the Slot Select reflection crash by resolving the live `SlotSelectScreen` instance before reading non-static fields.
- Reworked the multiplayer and credits menus so they render reliably, respect back/cancel input, and no longer soft-lock or hide the screen.
- Fixed the credits screen formatting by switching it to explicit line placement instead of fragile multiline layout behavior in Unity 2017 UI.
- Fixed the multiplayer submenu layout so the actions stack correctly instead of overlapping on top of each other.
- Added clearer Steam status, richer connection HUD feedback, retry/invite/diagnostics actions, and safer host/join state transitions.
- Removed the obsolete legacy installer artifact and standardized the repo on the Electron web installer workflow.
- Added installer utility actions for opening the Cuphead folder, launching Steam, and verifying the install.
