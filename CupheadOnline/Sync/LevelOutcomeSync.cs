using System;
using System.Reflection;
using CupheadOnline.Net;
using CupheadOnline.UI;
using HarmonyLib;
using UnityEngine;

namespace CupheadOnline.Sync
{
    /// <summary>
    /// Host-authoritative knockout.
    ///
    /// Every level win in Cuphead funnels through Level.zHack_OnWin (bosses wire
    /// it to properties.OnBossDeath, platforming levels call it from the exit).
    /// The host announces its win; the guest's copy may only win once the host
    /// has, so the guest can never reach KNOCKOUT, save progress, and run the
    /// results flow while the host is still fighting. The guest waits for
    /// the host's decision and requests recovery if the result is delayed.
    /// </summary>
    public static class LevelOutcomeSync
    {
        const float RecoveryInterval = 12f;
        const float HostWinBackstopSeconds = 4f;

        static readonly MethodInfo ZHackOnWinMethod = AccessTools.Method(typeof(Level), "zHack_OnWin");

        static readonly MethodInfo OnLoseMethod = AccessTools.Method(typeof(Level), "_OnLose");
        static bool _hostLost;
        static int _pendingLoss = int.MinValue;
        static int _pendingWin = int.MinValue;
        static LevelSyncKind _announcedOutcome;
        static int _hostWonLevel = int.MinValue;
        static float _hostWonAt;
        static int _announcedLevel = int.MinValue;
        static bool _localWinParked;
        static float _localWinParkedAt;
        static bool _forcingLocalWin;

        static LevelOutcomeSync()
        {
            MultiplayerSession.OnSessionEnded += Reset;
        }

        public static bool IsLocalWinParked => _localWinParked;

        static bool GuestGateActive =>
            MultiplayerSession.IsClient
            && !LocalDevSession.IsActive
            && Plugin.Net != null
            && Plugin.Net.IsConnected;

        // Both native copies can see a different last heart while a parry or
        // hit is in flight. Only the host commits to the game-over screen.
        public static bool AllowLoss(Level level)
        {
            if (level == null || LocalDevSession.IsActive || Plugin.Net == null || !Plugin.Net.IsConnected)
                return true;
            if (level.Ending || Level.Won) return false;
            if (!MultiplayerSession.IsHost)
                return _hostLost;

            ParticipantStatusTracker.TickOwnedStatus();
            Announce(LevelSyncKind.Lost, GetLevelEnum(level));
            return true;
        }

        public static void OnHostLevelLost(int levelEnum)
        {
            var level = Level.Current;
            if (!GuestGateActive) return;
            // Reconnect can deliver the result immediately after the scene
            // request. The scene seed has already been checked by the transport.
            if (SceneLoader.CurrentlyLoading || level == null)
            {
                _pendingLoss = levelEnum;
                return;
            }
            if (_hostLost || _hostWonLevel == levelEnum || level.Ending || Level.Won || GetLevelEnum(level) != levelEnum)
                return;
            _localWinParked = false;
            _hostLost = true;
            if (OnLoseMethod != null)
                OnLoseMethod.Invoke(level, null);
        }

        /// <summary>Prefix of Level.zHack_OnWin. False parks the guest's win.</summary>
        public static bool AllowWin(Level level)
        {
            if (level == null)
                return true;

            int levelEnum = GetLevelEnum(level);

            if (MultiplayerSession.IsHost)
            {
                if (_announcedOutcome == LevelSyncKind.Lost) return false;
                Announce(LevelSyncKind.Won, levelEnum);
                return true;
            }

            if (_hostLost && GuestGateActive) return false;
            if (!GuestGateActive || _forcingLocalWin || _hostWonLevel == levelEnum)
            {
                _localWinParked = false;
                return true;
            }

            if (!_localWinParked)
            {
                _localWinParked = true;
                _localWinParkedAt = Time.unscaledTime;
                Plugin.Log.LogInfo("[Outcome] Local knockout parked until the host confirms level " + levelEnum + ".");
            }

            return false;
        }

        /// <summary>Guest: the host's copy of this level was won.</summary>
        public static void OnHostLevelWon(int levelEnum)
        {
            if (!GuestGateActive || _hostLost || _hostWonLevel == levelEnum)
                return;

            var level = Level.Current;
            if (SceneLoader.CurrentlyLoading || level == null)
            {
                _pendingWin = levelEnum;
                return;
            }
            if (GetLevelEnum(level) != levelEnum || Level.Won || level.Ending) return;
            _hostWonLevel = levelEnum;
            _hostWonAt = Time.unscaledTime;
            _backstopUsed = false;

            if (_localWinParked)
            {
                Plugin.Log.LogInfo("[Outcome] Host confirmed the knockout - releasing the parked win.");
                ForceLocalWin(level);
                return;
            }

            // Our boss is still standing: finish it through the game's own damage
            // path so the boss death animation and the win both play normally.
            if (level.LevelType == Level.Type.Battle && EnemySyncManager.TryForceBossDefeat())
            {
                Plugin.Log.LogInfo("[Outcome] Host won first - finished the local boss to match.");
                return;
            }

            // Platforming and scripted levels: the host's upcoming scene change
            // pulls this peer along; nothing to force here.
        }

        public static void Update()
        {
            if (_pendingWin != int.MinValue && !SceneLoader.CurrentlyLoading && Level.Current != null)
            {
                int pending = _pendingWin;
                _pendingWin = int.MinValue;
                OnHostLevelWon(pending);
            }
            if (_pendingLoss != int.MinValue && !SceneLoader.CurrentlyLoading && Level.Current != null)
            {
                int pending = _pendingLoss;
                _pendingLoss = int.MinValue;
                OnHostLevelLost(pending);
            }
            if (!_localWinParked)
            {
                CheckHostWinBackstop();
                return;
            }

            var level = Level.Current;
            if (level == null || Level.Won)
            {
                _localWinParked = false;
                return;
            }

            if (GuestGateActive)
            {
                if (Time.unscaledTime - _localWinParkedAt >= RecoveryInterval)
                {
                    _localWinParkedAt = Time.unscaledTime;
                    SessionSync.RequestRecovery();
                }
                return;
            }
            ForceLocalWin(level);
        }

        /// <summary>
        /// The host won but nothing on this side completed the level (a
        /// scripted or platforming finish that never triggered locally, or a
        /// boss whose properties could not be reached). Record the win anyway
        /// so the guest's save keeps pace with the host's.
        /// </summary>
        static void CheckHostWinBackstop()
        {
            if (_backstopUsed || _hostWonLevel == int.MinValue || !MultiplayerSession.IsClient)
                return;
            if (Time.unscaledTime - _hostWonAt < HostWinBackstopSeconds)
                return;

            var level = Level.Current;
            if (SceneLoader.CurrentlyLoading || level == null || Level.Won || level.Ending
                || GetLevelEnum(level) != _hostWonLevel)
                return;

            _backstopUsed = true;
            Plugin.Log.LogInfo("[Outcome] Host won " + _hostWonLevel + " but the local level never finished - completing it.");
            ForceLocalWin(level);
        }

        static bool _backstopUsed;

        public static void OnSceneChanged()
        {
            _backstopUsed = false;
            _hostWonLevel = int.MinValue;
            _announcedLevel = int.MinValue;
            _announcedOutcome = LevelSyncKind.None;
            _hostLost = false;
            _pendingLoss = int.MinValue;
            _pendingWin = int.MinValue;
            _localWinParked = false;
        }

        static void Reset()
        {
            OnSceneChanged();
        }

        static void Announce(LevelSyncKind outcome, int levelEnum)
        {
            if (Plugin.Net == null || !Plugin.Net.IsConnected || _announcedLevel == levelEnum)
                return;
            _announcedLevel = levelEnum;
            _announcedOutcome = outcome;
            ResendOutcome();
        }

        internal static void ResendOutcome()
        {
            if (!MultiplayerSession.IsHost || Level.Current == null || SceneLoader.CurrentlyLoading)
                return;
            // Disconnect clears session state, but the host can still be on
            // the same native victory/defeat screen when the guest returns.
            if (_announcedOutcome == LevelSyncKind.None && Level.Current.Ending)
            {
                _announcedLevel = GetLevelEnum(Level.Current);
                _announcedOutcome = Level.Won ? LevelSyncKind.Won : LevelSyncKind.Lost;
            }
            if (_announcedOutcome == LevelSyncKind.None || GetLevelEnum(Level.Current) != _announcedLevel)
                return;
            var pkt = new LevelSyncPacket
            {
                Kind = (byte)_announcedOutcome,
                LevelEnum = _announcedLevel,
                Tick = MultiplayerSession.Tick,
            };
            Plugin.Net.SendLevelSync(ref pkt);
        }

        static void ForceLocalWin(Level level)
        {
            _localWinParked = false;
            if (ZHackOnWinMethod == null)
                return;

            _forcingLocalWin = true;
            try
            {
                ZHackOnWinMethod.Invoke(level, null);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("[Outcome] Could not complete the local win: " + (ex.InnerException ?? ex).Message);
                ConnectionHUD.Show("Knockout sync failed - follow the host when it continues.");
            }
            finally
            {
                _forcingLocalWin = false;
            }
        }

        static int GetLevelEnum(Level level)
        {
            try { return (int)level.CurrentLevel; }
            catch { return int.MinValue; }
        }
    }
}
