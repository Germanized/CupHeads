using UnityEngine;
using CupheadOnline.Net;
using System.Collections.Generic;
using System.Reflection;

namespace CupheadOnline.Sync
{
    /// <summary>
    /// Replay an owner-confirmed hit through the native player damage receiver.
    /// The prefix only permits this synthetic hit for its intended body. The
    /// subsequent health status repairs hits blocked by a drifting local timer.
    /// </summary>
    public static class DamageAuthority
    {
        // Tag written onto DamageDealer.DamageInfo to mark authorised damage
        // We compare damage amount + source to avoid spoofing.
        private static float  _pendingDamage;
        private static float  _pendingStoneTime;
        private static byte   _pendingSource;
        private static PlayerId _pendingTarget = PlayerId.None;
        private static bool   _pendingReady;
        private static bool   _applyingAuthorizedDamage;
        private static readonly Dictionary<byte, uint> _lastAppliedTicks =
            new Dictionary<byte, uint>(2);
        private static readonly FieldInfo _damageInfoStoneTimeField =
            typeof(DamageDealer.DamageInfo).GetField(
                "<stoneTime>k__BackingField",
                BindingFlags.Instance | BindingFlags.NonPublic);

        static DamageAuthority()
        {
            MultiplayerSession.OnSessionEnded += ResetAll;
        }

        public static bool IsApplyingAuthorizedDamage => _applyingAuthorizedDamage;

        // ──────────────────────────────────────────────────────────────────────
        //  Called by PacketDispatcher on DamageEventPacket received
        // ──────────────────────────────────────────────────────────────────────

        public static void ApplyAuthorized(DamageEventPacket pkt)
        {
            if (Level.Current == null || Level.Current.Ending || SceneLoader.CurrentlyLoading
                || pkt.TargetPlayerId > (byte)PlayerId.PlayerTwo
                || !NetProtocol.Finite(pkt.Damage) || !NetProtocol.Finite(pkt.StoneTime)
                || pkt.Damage < 0f || pkt.StoneTime < 0f)
                return;

            uint previousTick;
            if (_lastAppliedTicks.TryGetValue(pkt.TargetPlayerId, out previousTick)
             && NetTick.IsOlder(pkt.Tick, previousTick))
            {
                return;
            }

            // Find the target player controller and force-apply the damage
            AbstractPlayerController player;
            try
            {
                player = PlayerManager.GetPlayer((PlayerId)pkt.TargetPlayerId);
            }
            catch
            {
                return;
            }

            if (player == null || player.stats == null || player.IsDead) return;
            if (!(player is LevelPlayerController) && !(player is PlanePlayerController)) return;
            var dr = player.damageReceiver as PlayerDamageReceiver;
            if (dr == null) return;

            if (!_lastAppliedTicks.ContainsKey(pkt.TargetPlayerId)
             || NetTick.IsNewer(pkt.Tick, _lastAppliedTicks[pkt.TargetPlayerId]))
            {
                _lastAppliedTicks[pkt.TargetPlayerId] = pkt.Tick;
            }

            // Mark as authorised so the prefix patch lets it through
            _pendingDamage = pkt.Damage;
            _pendingStoneTime = pkt.StoneTime;
            _pendingSource = pkt.Source;
            _pendingTarget = (PlayerId)pkt.TargetPlayerId;
            _pendingReady  = true;

            // Build a synthetic DamageInfo and call TakeDamage
            var info = new DamageDealer.DamageInfo(
                pkt.Damage,
                DamageDealer.Direction.Neutral,
                Vector2.zero,
                (DamageDealer.DamageSource)pkt.Source);
            SetStoneTime(info, pkt.StoneTime);

            try
            {
                _applyingAuthorizedDamage = true;
                dr.TakeDamage(info);
            }
            finally
            {
                _applyingAuthorizedDamage = false;
                Reset();
            }
        }

        /// <summary>
        /// Prefix guard called by DamageReceiverPatch.
        /// Returns true (allow) only for damage we triggered ourselves via ApplyAuthorized.
        /// </summary>
        public static bool IsAuthorised(PlayerDamageReceiver receiver, DamageDealer.DamageInfo info)
        {
            if (!_pendingReady) return false;

            var player = receiver != null ? receiver.GetComponent<AbstractPlayerController>() : null;
            if (player == null || player.id != _pendingTarget)
                return false;

            return System.Math.Abs(info.damage - _pendingDamage) < 0.001f
                && System.Math.Abs(info.stoneTime - _pendingStoneTime) < 0.001f
                && info.damageSource == (DamageDealer.DamageSource)_pendingSource;
        }

        public static void Reset()
        {
            _pendingDamage = 0f;
            _pendingStoneTime = 0f;
            _pendingSource = 0;
            _pendingTarget = PlayerId.None;
            _pendingReady = false;
            _applyingAuthorizedDamage = false;
        }

        public static void ResetAll()
        {
            Reset();
            _lastAppliedTicks.Clear();
        }

        private static void SetStoneTime(DamageDealer.DamageInfo info, float stoneTime)
        {
            if (_damageInfoStoneTimeField == null)
                return;

            try
            {
                _damageInfoStoneTimeField.SetValue(info, stoneTime);
            }
            catch
            {
            }
        }
    }
}
