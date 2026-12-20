using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using CupheadOnline.Net;
using CupheadOnline.UI;
using CupheadOnline.Patches;
using CupheadOnline.Sync;

namespace CupheadOnline
{
    [BepInPlugin(PluginInfo.GUID, PluginInfo.NAME, PluginInfo.VERSION)]
    [BepInProcess("Cuphead.exe")]
    public sealed class Plugin : BaseUnityPlugin
    {
        // ──────────────────────────────────────────────────────────────────────
        //  Singleton
        // ──────────────────────────────────────────────────────────────────────
        public static Plugin           Instance { get; private set; }
        public static ManualLogSource  Log      { get; private set; }
        public static SteamNetManager  Net      { get; private set; }

        static ConfigEntry<bool> _cfgShowConnectionHud;
        static ConfigEntry<bool> _cfgVerboseLogging;
        static ConfigEntry<bool> _cfgAutoOpenSteamFriends;
        static ConfigEntry<bool> _cfgShowCreditsMenu;
        static ConfigEntry<bool> _cfgShowPauseSessionPanel;
        static ConfigEntry<bool> _cfgShowBossHealthBars;
        static ConfigEntry<bool> _cfgShowBattleAssistHud;
        static ConfigEntry<bool> _cfgEnableQoLHotkeys;
        static ConfigEntry<bool> _cfgLatencyFriendlyDamage;
        static ConfigEntry<bool> _cfgEnableLocalDevSession;
        static ConfigEntry<bool> _cfgEnableStartupSplash;
        static ConfigEntry<bool> _cfgStartupSplashAllowSkip;
        static ConfigEntry<bool> _cfgStartupSplashStaticOverlay;
        static ConfigEntry<float> _cfgStartupSplashVolume;
        static ConfigEntry<float> _cfgStartupSplashStaticIntensity;
        static ConfigEntry<bool> _cfgBossHpScalingEnabled;
        static ConfigEntry<float> _cfgBossHpPerExtraPlayer;
        static ConfigEntry<int> _cfgPreferredPlayerColor;
        static ConfigEntry<bool> _cfgEnableAutoReconnect;
        static ConfigEntry<bool> _cfgEnableLevelReadyGate;
        static ConfigEntry<bool> _cfgEnableDesyncSentinel;
        static ConfigEntry<bool> _cfgEnableCommWheel;
        static ConfigEntry<bool> _cfgEnableWinStatsCard;
        static ConfigEntry<bool> _cfgEnableGhostDrift;
        static ConfigEntry<bool> _cfgEnableRemoteShotTracers;
        static ConfigEntry<bool> _cfgEnableSharedPause;
        static ConfigEntry<string> _cfgEnemySyncExcludeNames;
        static ConfigEntry<string> _cfgLastPartnerSteamId;
        static ConfigEntry<string> _cfgLastPartnerName;
        static ConfigEntry<bool> _cfgAlwaysShowConnectionTag;
        static ConfigEntry<bool> _cfgCheckForUpdates;
        static ConfigEntry<bool> _cfgBackupSaves;
        static ConfigEntry<int> _cfgSaveBackupsToKeep;
        static ConfigEntry<bool> _cfgSwitchInputAnytime;

        public static bool ShowConnectionHud => _cfgShowConnectionHud == null || _cfgShowConnectionHud.Value;
        public static bool VerboseLoggingEnabled => _cfgVerboseLogging != null && _cfgVerboseLogging.Value;
        public static bool AutoOpenSteamFriends => _cfgAutoOpenSteamFriends != null && _cfgAutoOpenSteamFriends.Value;
        public static bool ShowCreditsMenu => _cfgShowCreditsMenu == null || _cfgShowCreditsMenu.Value;
        public static bool ShowPauseSessionPanel => _cfgShowPauseSessionPanel == null || _cfgShowPauseSessionPanel.Value;
        public static bool ShowBossHealthBars => _cfgShowBossHealthBars == null || _cfgShowBossHealthBars.Value;
        public static bool ShowBattleAssistHud => _cfgShowBattleAssistHud == null || _cfgShowBattleAssistHud.Value;
        public static bool EnableQoLHotkeys => _cfgEnableQoLHotkeys == null || _cfgEnableQoLHotkeys.Value;
        public static bool LatencyFriendlyDamage => _cfgLatencyFriendlyDamage == null || _cfgLatencyFriendlyDamage.Value;
        public static bool EnableLocalDevSession => _cfgEnableLocalDevSession != null && _cfgEnableLocalDevSession.Value;
        public static bool EnableStartupSplash => (_cfgEnableStartupSplash == null || _cfgEnableStartupSplash.Value) && !Diagnostics.UiTour.AnyActive;
        public static bool StartupSplashAllowSkip => _cfgStartupSplashAllowSkip == null || _cfgStartupSplashAllowSkip.Value;
        public static bool StartupSplashStaticOverlay => _cfgStartupSplashStaticOverlay != null && _cfgStartupSplashStaticOverlay.Value;
        public static float StartupSplashVolume =>
            _cfgStartupSplashVolume == null ? 1f : Mathf.Clamp01(_cfgStartupSplashVolume.Value);
        public static float StartupSplashStaticIntensity =>
            _cfgStartupSplashStaticIntensity == null ? 0.28f : Mathf.Clamp01(_cfgStartupSplashStaticIntensity.Value);
        public static bool BossHpScalingEnabled => _cfgBossHpScalingEnabled != null && _cfgBossHpScalingEnabled.Value;
        public static float BossHpPerExtraPlayer =>
            _cfgBossHpPerExtraPlayer == null ? 0.35f : Mathf.Max(0f, _cfgBossHpPerExtraPlayer.Value);
        public static int PreferredPlayerColorSelection =>
            _cfgPreferredPlayerColor == null ? PlayerColorSync.AutoSelection : PlayerColorSync.NormalizeSelection(_cfgPreferredPlayerColor.Value);
        public static bool EnableAutoReconnect => _cfgEnableAutoReconnect == null || _cfgEnableAutoReconnect.Value;
        public static bool EnableLevelReadyGate => _cfgEnableLevelReadyGate == null || _cfgEnableLevelReadyGate.Value;
        public static bool EnableDesyncSentinel => _cfgEnableDesyncSentinel == null || _cfgEnableDesyncSentinel.Value;
        public static bool EnableCommWheel => _cfgEnableCommWheel == null || _cfgEnableCommWheel.Value;
        public static bool EnableWinStatsCard => _cfgEnableWinStatsCard == null || _cfgEnableWinStatsCard.Value;
        public static bool EnableGhostDrift => _cfgEnableGhostDrift == null || _cfgEnableGhostDrift.Value;
        public static bool EnableRemoteShotTracers => _cfgEnableRemoteShotTracers == null || _cfgEnableRemoteShotTracers.Value;
        public static bool EnableSharedPause => _cfgEnableSharedPause == null || _cfgEnableSharedPause.Value;
        public static string EnemySyncExcludeNames =>
            _cfgEnemySyncExcludeNames == null ? string.Empty : _cfgEnemySyncExcludeNames.Value;
        public static int FailedPatchCount => _failedPatchNames.Count;
        public static bool AlwaysShowConnectionTag => _cfgAlwaysShowConnectionTag != null && _cfgAlwaysShowConnectionTag.Value;
        public static bool SwitchInputAnytime => _cfgSwitchInputAnytime == null || _cfgSwitchInputAnytime.Value;
        public static bool CheckForUpdates => _cfgCheckForUpdates == null || _cfgCheckForUpdates.Value;
        public static bool BackupSavesBeforeSessions => _cfgBackupSaves == null || _cfgBackupSaves.Value;
        public static int SaveBackupsToKeep => _cfgSaveBackupsToKeep == null ? 10 : Mathf.Clamp(_cfgSaveBackupsToKeep.Value, 1, 100);

        /// <summary>Steam ID of the last person a session connected with, or 0.</summary>
        public static ulong LastPartnerSteamId
        {
            get
            {
                ulong id;
                return _cfgLastPartnerSteamId != null && ulong.TryParse(_cfgLastPartnerSteamId.Value, out id) ? id : 0UL;
            }
        }

        public static string LastPartnerName => _cfgLastPartnerName == null ? string.Empty : _cfgLastPartnerName.Value;

        public static void RememberPartner(ulong steamId, string name)
        {
            if (_cfgLastPartnerSteamId == null || steamId == 0UL)
                return;
            _cfgLastPartnerSteamId.Value = steamId.ToString();
            if (!string.IsNullOrEmpty(name) && name != "Unknown Player")
                _cfgLastPartnerName.Value = name;
        }

        // ──────────────────────────────────────────────────────────────────────
        //  Unity lifecycle
        // ──────────────────────────────────────────────────────────────────────
        void Awake()
        {
            Instance = this;
            Log      = Logger;
            Log.LogInfo("CupHeads " + PluginInfo.VERSION + " loading\u2026");
            SceneManager.sceneLoaded += OnSceneLoaded;

            _cfgShowConnectionHud = Config.Bind("UI", "ShowConnectionHud", true,
                "Show the in-game connection HUD with status and ping quality.");
            _cfgVerboseLogging = Config.Bind("Debug", "VerboseLogging", false,
                "Enable extra diagnostic logging for menu and network helpers.");
            _cfgAutoOpenSteamFriends = Config.Bind("UI", "AutoOpenSteamFriendsOnJoin", false,
                "Open the Steam Friends overlay immediately when Join Game is selected.");
            _cfgShowCreditsMenu = Config.Bind("UI", "ShowCreditsMenu", true,
                "Show the Credits entry and Germanized creator badge on the main menu.");
            _cfgShowPauseSessionPanel = Config.Bind("UI", "ShowPauseSessionPanel", true,
                "Show the in-game session panel while paused, or when F8 is toggled.");
            _cfgShowBossHealthBars = Config.Bind("UI", "ShowBossHealthBars", true,
                "Show CupHeads boss health bars during battle levels.");
            _cfgShowBattleAssistHud = Config.Bind("UI", "ShowBattleAssistHud", true,
                "Show a compact battle timer/stats HUD during battle levels.");
            _cfgEnableQoLHotkeys = Config.Bind("Controls", "EnableQoLHotkeys", true,
                "Enable CupHeads hotkeys: F6 resync, F7 boss bars, F9 copy diagnostics, F10 battle HUD, F11 dev lab.");
            _cfgLatencyFriendlyDamage = Config.Bind("Networking", "LatencyFriendlyDamage", true,
                "Trust each peer for damage to their own player body. The host still owns scenes, saves, boss state, RNG, and progression.");
            _cfgEnableLocalDevSession = Config.Bind("Debug", "EnableLocalDevSessionHotkey", true,
                "Enable the F11 dev lab and local simulation: Player One is local, Player Two is driven through CupHeads' remote-input path on the same PC.");
            _cfgEnableStartupSplash = Config.Bind("StartupSplash", "EnableStartupSplash", true,
                "Play BepInEx/plugins/CupheadOnline/Assets/CupHeadsIntro.mp4 over the game's startup/title intro.");
            _cfgStartupSplashAllowSkip = Config.Bind("StartupSplash", "AllowSkip", true,
                "Allow Escape, Z, Enter, Space, or controller confirm/back/start to skip the startup splash.");
            _cfgStartupSplashStaticOverlay = Config.Bind("StartupSplash", "FilmStaticOverlay", false,
                "Draw an extra live film-static overlay on top of the startup splash video. Off by default because baked-in video static looks cleaner.");
            _cfgStartupSplashVolume = Config.Bind("StartupSplash", "Volume", 1f,
                "Startup splash audio volume from 0.0 to 1.0.");
            _cfgStartupSplashStaticIntensity = Config.Bind("StartupSplash", "StaticIntensity", 0.28f,
                "Startup splash static overlay intensity from 0.0 to 1.0.");
            _cfgBossHpScalingEnabled = Config.Bind("Balance", "EnableBossHpScalingByPlayerCount", false,
                "Scale battle-level boss HP by connected player count. Disabled by default.");
            _cfgBossHpPerExtraPlayer = Config.Bind("Balance", "BossHpPerExtraPlayer", 0.35f,
                "Extra boss HP added per extra active player. Example: 0.35 means 2 players = 1.35x HP.");
            _cfgPreferredPlayerColor = Config.Bind("Cosmetics", "PreferredPlayerColor", PlayerColorSync.AutoSelection,
                "Lobby and in-game player color. 0 = Auto, 1 = Classic, 2+ = fixed tint.");
            _cfgEnableAutoReconnect = Config.Bind("Networking", "EnableAutoReconnect", true,
                "Automatically try to rejoin the last lobby (3 attempts) after an unexpected mid-run disconnect.");
            _cfgEnableLevelReadyGate = Config.Bind("Networking", "EnableLevelReadyGate", true,
                "Host briefly holds the level start until the guest's scene finishes loading (10s timeout).");
            _cfgEnableDesyncSentinel = Config.Bind("Networking", "EnableDesyncSentinel", true,
                "Exchange periodic state samples and auto-resync after repeated boss-HP/position mismatches.");
            _cfgEnemySyncExcludeNames = Config.Bind("Networking", "EnemySyncExcludeNames", string.Empty,
                "Comma-separated object-name substrings excluded from enemy state sync, for fights with nondeterministic spawn order.");
            _cfgEnableCommWheel = Config.Bind("UI", "EnableCommWheel", true,
                "Hold C then press 1-4 to send a canned message (WAIT / GO / REVIVE ME / SWELL WORK) to your partner.");
            _cfgEnableWinStatsCard = Config.Bind("UI", "EnableWinStatsCard", true,
                "Show session totals for both players on the results screen.");
            _cfgEnableGhostDrift = Config.Bind("Gameplay", "EnableGhostDrift", true,
                "Let a knocked-out player steer their revive ghost sideways with their movement axis.");
            _cfgEnableRemoteShotTracers = Config.Bind("UI", "EnableRemoteShotTracers", true,
                "Draw visual-only tracer streaks for extra (3rd+) participants' shots. The other built-in player's real shots are always visible.");
            _cfgEnableSharedPause = Config.Bind("Networking", "EnableSharedPause", true,
                "When either player opens the pause menu inside a level, freeze both games (like local co-op) so the fight stays in sync.");
            _cfgLastPartnerSteamId = Config.Bind("Multiplayer", "LastPartnerSteamId", string.Empty,
                "Steam ID of the last person you played with, for the lobby's PLAY WITH shortcut. Clear it to forget them.");
            _cfgLastPartnerName = Config.Bind("Multiplayer", "LastPartnerName", string.Empty,
                "Name of the last person you played with (display only).");
            _cfgAlwaysShowConnectionTag = Config.Bind("UI", "AlwaysShowConnectionTag", false,
                "Keep the partner / ping tag in the top-right corner visible during a session, instead of only when there is news or the connection is laggy.");
            _cfgCheckForUpdates = Config.Bind("Updates", "CheckForUpdates", true,
                "Once per launch, check GitHub for a newer CupHeads release and mention it on the main menu and in the lobby.");
            _cfgBackupSaves = Config.Bind("Saves", "BackupBeforeOnlineSessions", true,
                "Copy your Cuphead save files to BepInEx/CupHeads/SaveBackups when an online session starts.");
            _cfgSaveBackupsToKeep = Config.Bind("Saves", "BackupsToKeep", 10,
                "How many save backups to keep (oldest are removed first).");
            _cfgSwitchInputAnytime = Config.Bind("Controls", "SwitchInputAnytime", true,
                "Use the keyboard or any controller at any time. Online: pressing a button on any controller hands it to you. "
                + "Offline: a spare controller goes to Player One while Player One is on the keyboard and nobody has joined as Player Two "
                + "(a second controller still lets a couch Player Two join). Turn off for vanilla behaviour.");

            // Networking manager — Steam P2P transport (lobby + invite flow)
            Net = new SteamNetManager();
            Net.OnStatusChanged += msg =>
            {
                // Animate dots on "waiting" messages; plain display otherwise
                bool animate = msg.IndexOf("Waiting", StringComparison.OrdinalIgnoreCase) >= 0
                            || msg.IndexOf("Connecting", StringComparison.OrdinalIgnoreCase) >= 0
                            || msg.IndexOf("Creating", StringComparison.OrdinalIgnoreCase) >= 0;
                MpMenuState.SetStatus(msg, animate);
                Log.LogInfo("[Net] " + msg);
            };
            Net.TryInitializeSteam();
            InviteRouter.CheckCommandLine();
            SaveBackups.Initialize();
            UpdateChecker.Begin(this);
            Diagnostics.UiTour.MaybeBegin(this);
            Log.LogInfo("[Plugin] Run in background: " + Application.runInBackground + ".");

            // ── Diagnostic: scan our own assembly types and expose any failures ──
            try
            {
                var types = Assembly.GetExecutingAssembly().GetTypes();
                Log.LogInfo("[Plugin] Assembly type scan OK — " + types.Length + " types.");
            }
            catch (ReflectionTypeLoadException rtle)
            {
                Log.LogError("[Plugin] === ASSEMBLY TYPE SCAN FAILURES ===");
                foreach (var le in rtle.LoaderExceptions)
                    if (le != null)
                        Log.LogError("[Plugin]   " + le.GetType().Name + ": " + le.Message);
                Log.LogError("[Plugin] === END TYPE SCAN FAILURES ===");
            }
            catch (Exception ex)
            {
                Log.LogError("[Plugin] GetTypes() threw: " + ex);
            }

            // ── Apply patches one-by-one so a single failure does not block all ─
            var harmony = new Harmony(PluginInfo.GUID);
            var registeredPatchTypes = new HashSet<Type>();

            // Core UI — SlotSelect patches inject the native MULTIPLAYER menu item
            PatchTracked(harmony, registeredPatchTypes, typeof(StartScreenSplashGatePatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(StartScreenAudioSplashGatePatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(SlotSelectAwakePatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(MenuPointerAcceptPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(SlotSelectUpdatePatch));

            // Player lifecycle
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerManagerAwakePatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(MapAwakePatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(MapCreatePlayersPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerLevelInitPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(StatsLevelInitPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(LevelStartPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerDeathStatePatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerReviveStatePatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerStatsInitialStatusPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerStatsHealthChangedPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerDeathEffectReviveOutOfFramePatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerDeathEffectExtraVisualStartPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerDeathEffectExtraVisualParryPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerDeathEffectExtraVisualParryAnimPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(ExtraRemoteAvatarAwakePatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerManagerCenterPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerManagerCameraCenterPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerManagerTopPlayerPositionPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerManagerGetNextPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerManagerGetRandomPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerManagerGetFirstPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerManagerCurrentPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerManagerCountPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerManagerGetAllPlayersPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerManagerBothPlayersActivePatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(CupheadLevelCameraPathPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlatformingLevelEnemySpawnerPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlatformingLevelPitMoveTriggerPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(ForestPlatformingLevelChomperSpawnerPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(AbstractPlatformingLevelEnemyTriggerPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(LevelPitExtraParticipantPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlatformingLevelShootingEnemyRangePatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlatformingLevelShootingEnemyVolumesPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlatformingLevelShootingEnemyShootPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(MountainPlatformingLevelElevatorHandlerStartPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(CircusPlatformingLevelTrampolineSleepPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(MountainPlatformingLevelScaleStartPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(SnowCultLevelPlatformExtraBouncePatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlatformingLevelExitExtraParticipantPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(LevelCoinExtraCollectorPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PirateLevelBarrelExtraTriggerPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(AbstractLevelInteractiveEntityExtraPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(HouseLevelExitExtraPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(RobotLevelRobotHeadPrimaryPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(ChessKnightLevelInitPatch3P));
            PatchTracked(harmony, registeredPatchTypes, typeof(ChessKnightCheckTauntPatch3P));
            PatchTracked(harmony, registeredPatchTypes, typeof(ChessKnightShouldBackDashPatch3P));
            PatchTracked(harmony, registeredPatchTypes, typeof(ChessBishopFixedUpdatePatch3P));
            PatchTracked(harmony, registeredPatchTypes, typeof(ChessBishopFindVerticalAnglePatch3P));
            PatchTracked(harmony, registeredPatchTypes, typeof(ChessBishopFindHorizontalPositionPatch3P));
            PatchTracked(harmony, registeredPatchTypes, typeof(SallyMeteorParryPatch3P));

            // Movement / input sync
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerMotorPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlanePlayerMotorPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(MapPlayerMotorPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(MapPlayerAnimationPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(RewiredPlayerGetAxisPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(RewiredPlayerGetButtonPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(RewiredPlayerGetButtonDownPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(RewiredPlayerGetButtonUpPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(CupheadInputDisplayForButtonPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(ParryPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(WeaponPrefabGetWeaponFallbackPatch));

            // Damage authority
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerDamagePatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(BossDamagePatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(BossRollPatch));

            // Scene transitions
            PatchTracked(harmony, registeredPatchTypes, typeof(SceneLoaderLevelsPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(SceneLoaderScenesPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(SlotSelectEnterGamePatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(LevelPlayerDeathStatsPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(SceneLoaderRetryStatsPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(LevelPlayerParryStatsPatch));

            // Level lifecycle: shared knockout and shared pause
            PatchTracked(harmony, registeredPatchTypes, typeof(LevelWinGatePatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(LevelLossGatePatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PauseGuiPauseGameplayPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PauseGuiUnpauseGameplayPatch));

            // Shared save, guest scene requests, menus and board mechanics
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerDataSavePatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerDataSaveAllPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(SceneLoaderReloadForwardPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(SceneLoaderLoadLastMapForwardPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerManagerPlayerLeaveBlockPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(DiceRollOnePatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(DiceRollTwoPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(DiceRollThreePatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(PlayerManagerInputSwitchPatch));

            // Deterministic RNG
            PatchTracked(harmony, registeredPatchTypes, typeof(RandPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(RandIntPatch));
            PatchTracked(harmony, registeredPatchTypes, typeof(LevelAwakeSeedPatch));

            AuditPatchCoverage(registeredPatchTypes);

            if (_failedPatchNames.Count > 0)
            {
                Log.LogError(
                    "[Plugin] " + _failedPatchNames.Count + " patch(es) FAILED to apply: "
                    + string.Join(", ", _failedPatchNames.ToArray())
                    + " — multiplayer may misbehave. Check for a game update or a stale mod build.");
            }

            Log.LogInfo("[Plugin] Patch pass complete.");
            BuildTickTable();
            SessionPausePanel.Ensure();
            LocalDevMenu.Ensure();
        }

        IEnumerator Start()
        {
            // Keep VideoPlayer startup out of Awake; Unity 2017 can behave badly
            // if media decoding starts while the chainloader is still patching.
            yield return null;
            yield return null;
            StartupSplashPlayer.TryShow();
        }

        static void PatchTracked(Harmony harmony, HashSet<Type> registeredPatchTypes, Type patchType)
        {
            if (registeredPatchTypes != null && patchType != null)
                registeredPatchTypes.Add(patchType);

            PatchSafe(harmony, patchType);
        }

        static readonly List<string> _failedPatchNames = new List<string>();

        public static string FailedPatchSummary =>
            _failedPatchNames.Count == 0 ? "none" : string.Join(", ", _failedPatchNames.ToArray());

        static void PatchSafe(Harmony harmony, Type patchType)
        {
            try
            {
                harmony.CreateClassProcessor(patchType).Patch();
                Log.LogInfo("[Plugin] OK: " + patchType.Name);
            }
            catch (Exception ex)
            {
                _failedPatchNames.Add(patchType.Name);
                Log.LogWarning("[Plugin] SKIP " + patchType.Name + ": " + ex.Message);
            }
        }

        static void AuditPatchCoverage(HashSet<Type> registeredPatchTypes)
        {
            try
            {
                var ignoredTypes = new HashSet<string>();

                var types = Assembly.GetExecutingAssembly().GetTypes();
                foreach (var type in types)
                {
                    if (type == null || !type.IsClass || type.Namespace != "CupheadOnline.Patches")
                        continue;
                    if (ignoredTypes.Contains(type.Name))
                        continue;
                    if (!Attribute.IsDefined(type, typeof(HarmonyPatch)))
                        continue;
                    if (registeredPatchTypes != null && registeredPatchTypes.Contains(type))
                        continue;

                    Log.LogWarning("[Plugin] Unregistered Harmony patch class detected: " + type.Name);
                }
            }
            catch (Exception ex)
            {
                Log.LogWarning("[Plugin] Patch coverage audit failed: " + ex.Message);
            }
        }

        sealed class TickEntry
        {
            public string Name;
            public Action Run;
            public int Failures;
            public float LastLoggedAt = -100f;
        }

        static TickEntry[] _ticks = new TickEntry[0];

        /// <summary>
        /// Every per-frame subsystem runs in its own guard: one subsystem
        /// throwing (a game update, an odd scene) is logged with a rate limit
        /// and the rest of the frame — networking above all — keeps running.
        /// </summary>
        static void BuildTickTable()
        {
            var ticks = new List<TickEntry>();
            Action<string, Action> add = (name, run) => ticks.Add(new TickEntry { Name = name, Run = run });

            add("MainThreadQueue", MainThreadQueue.Drain);
            add("SceneInbox", SceneInbox.Update);
            add("SteamNet", () => { if (Net != null) Net.Poll(); });
            add("SessionState", MultiplayerSession.EnsureCupheadMultiplayerState);
            add("LocalDevSession", LocalDevSession.Update);
            add("InputPump", ClientInputFramePump.Update);
            add("LoadoutReplicator", LoadoutReplicator.Update);
            add("BossHpScaler", BossHealthScaler.Update);
            add("EnemySync", EnemySyncManager.Tick);
            add("ExtraAvatars", ExtraRemoteAvatarManager.Update);
            add("ExtraDamageBridge", ExtraParticipantDamageBridge.Update);
            add("ExtraTracker", ExtraParticipantTracker.Update);
            add("ExtraReviveVisuals", ExtraParticipantReviveVisuals.Update);
            add("PlayerColors", PlayerColorSync.Update);
            add("Hotkeys", QoLHotkeys.Tick);
            add("BossHealthBars", BossHealthBarOverlay.Tick);
            add("BattleAssistHud", BattleAssistHud.Tick);
            add("SessionSync", SessionSync.Update);
            add("LevelReadyGate", LevelReadyGate.Update);
            add("LevelOutcome", LevelOutcomeSync.Update);
            add("PauseSync", PauseSync.Update);
            add("SaveMirror", SaveMirror.Update);
            add("EquipMenuSync", EquipMenuSync.Update);
            add("DicePalaceSync", DicePalaceSync.Update);
            add("OwnedStatus", ParticipantStatusTracker.TickOwnedStatus);
            add("DesyncSentinel", DesyncSentinel.Update);
            add("ShotTracers", RemoteShotTracer.Update);
            add("GhostDrift", GhostDriftController.Update);
            add("CommWheel", CommWheel.Tick);
            add("WinStatsCard", WinStatsCard.Tick);
            add("PatchHealthNotice", PatchHealthNotice.Tick);
            add("SessionPausePanel", SessionPausePanel.Ensure);
            add("UiPreview", UiPreview.Tick);
            add("InviteRouter", InviteRouter.Tick);
            add("BackgroundRun", BackgroundRunGuard.Tick);
            add("ShortcutsCard", ShortcutsCard.Tick);
            add("NativeUiFonts", NativeUiKit.Tick);

            _ticks = ticks.ToArray();
        }

        void Update()
        {
            var ticks = _ticks;
            for (int i = 0; i < ticks.Length; i++)
            {
                var tick = ticks[i];
                try
                {
                    tick.Run();
                }
                catch (Exception ex)
                {
                    tick.Failures++;
                    float now = Time.realtimeSinceStartup;
                    if (now - tick.LastLoggedAt > 5f)
                    {
                        tick.LastLoggedAt = now;
                        Log.LogError("[Plugin] " + tick.Name + " failed (" + tick.Failures + " total): " + ex);
                    }
                }
            }
        }

        /// <summary>
        /// The session tick advances once per physics step for as long as a
        /// session runs, independent of which players are alive. (It used to be
        /// driven by the local player's motor, so it froze whenever the local
        /// player died — and every stale-packet filter keyed on it then rejected
        /// all further state, rubber-banding the partner and freezing enemies.)
        /// </summary>
        void FixedUpdate()
        {
            if (MultiplayerSession.IsActive)
                MultiplayerSession.IncrementTick();
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            LevelReadyGate.OnSceneChanged();
            // PauseSync was cleared at load start. Keep this scene's PauseOn
            // if it arrived while the native loader was still running.
            WinStatsCard.OnSceneLoaded(scene.name);
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Net?.Dispose();
            MultiplayerSession.End();
            PlayerColorSync.Reset();
            BossHealthScaler.Reset();
            BossHealthBarOverlay.Hide();
            BattleAssistHud.Hide();
            LocalDevMenu.Hide();
            StartupSplashPlayer.Hide();
        }

        public static bool ToggleBossHealthBars()
        {
            if (_cfgShowBossHealthBars == null)
                return true;

            _cfgShowBossHealthBars.Value = !_cfgShowBossHealthBars.Value;
            if (!_cfgShowBossHealthBars.Value)
                BossHealthBarOverlay.Hide();
            return _cfgShowBossHealthBars.Value;
        }

        public static bool ToggleBattleAssistHud()
        {
            if (_cfgShowBattleAssistHud == null)
                return true;

            _cfgShowBattleAssistHud.Value = !_cfgShowBattleAssistHud.Value;
            if (!_cfgShowBattleAssistHud.Value)
                BattleAssistHud.Hide();
            return _cfgShowBattleAssistHud.Value;
        }

        public static void SetPreferredPlayerColorSelection(int selection)
        {
            if (_cfgPreferredPlayerColor == null)
                return;

            _cfgPreferredPlayerColor.Value = PlayerColorSync.NormalizeSelection(selection);
        }

        public static void LogVerbose(string msg)
        {
            if (VerboseLoggingEnabled && Log != null)
                Log.LogInfo("[Verbose] " + msg);
        }

        public static string BuildDiagnosticsReport()
        {
            string nl = Environment.NewLine;
            string report = "CupHeads Diagnostics" + nl
                          + "Version: " + PluginInfo.VERSION + nl
                          + "Failed Patches: " + FailedPatchSummary + nl
                          + "HUD Enabled: " + ShowConnectionHud + nl
                          + "Verbose Logging: " + VerboseLoggingEnabled + nl
                          + "Auto Open Steam Friends: " + AutoOpenSteamFriends + nl
                          + "Show Credits Menu: " + ShowCreditsMenu + nl
                          + "Show Pause Session Panel: " + ShowPauseSessionPanel + nl
                          + "Show Boss Health Bars: " + ShowBossHealthBars + nl
                          + "Show Battle Assist HUD: " + ShowBattleAssistHud + nl
                          + "QoL Hotkeys Enabled: " + EnableQoLHotkeys + nl
                          + "Latency Friendly Damage: " + LatencyFriendlyDamage + nl
                          + "Local Dev Session Enabled: " + EnableLocalDevSession + nl
                          + "Local Dev Session Active: " + LocalDevSession.IsActive + nl
                          + "Startup Splash Enabled: " + EnableStartupSplash + nl
                          + "Startup Splash Video: " + (StartupSplashPlayer.ResolveVideoPath() ?? "missing") + nl
                          + "Startup Splash Static: " + StartupSplashStaticOverlay + nl
                          + "Startup Splash Volume: " + StartupSplashVolume.ToString("0.00") + nl
                          + "Boss HP Scaling Enabled: " + BossHpScalingEnabled + nl
                          + "Boss HP Per Extra Player: " + BossHpPerExtraPlayer.ToString("0.00") + nl
                          + BossHealthScaler.GetStatusSummary() + nl
                          + "Switch Input Anytime: " + SwitchInputAnytime + nl
                          + "Input Devices: " + InputDeviceSwitcher.Describe() + nl
                          + "Update Check: " + (UpdateChecker.LatestVersion == null ? "not done" : "latest v" + UpdateChecker.LatestVersion) + nl
                          + "Last Partner: " + (LastPartnerSteamId == 0UL ? "none" : LastPartnerName) + nl;

            if (Net != null)
                report += nl + Net.BuildDiagnosticsReport();
            else
                report += nl + "Network: not initialized";

            return report.TrimEnd();
        }
    }

    internal static class PluginInfo
    {
        public const string GUID    = "com.cupheadonline.mod";
        public const string NAME    = "CupHeads";
        public const string VERSION = "1.7.0";
    }
}
