using System.Collections.Generic;
using System.Reflection;
using CupheadOnline.Net;
using HarmonyLib;
using UnityEngine;

namespace CupheadOnline.Sync
{
    public static class ParticipantReviveController
    {
        static readonly BindingFlags AnyInstance =
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        static readonly FieldInfo DeathEffectPlayerIdField =
            typeof(PlayerDeathEffect).GetField("playerId", AnyInstance);
        static readonly FieldInfo DeathEffectExitingField =
            typeof(PlayerDeathEffect).GetField("exiting", AnyInstance);
        static readonly MethodInfo PlayerOnPreReviveMethod =
            AccessTools.Method(typeof(AbstractPlayerController), "OnPreRevive");
        static readonly MethodInfo PlayerOnReviveMethod =
            AccessTools.Method(typeof(AbstractPlayerController), "OnRevive");

        static readonly List<PlayerDeathEffect> ScratchDeathEffects =
            new List<PlayerDeathEffect>(4);
        static readonly HashSet<long> AppliedGrantKeys =
            new HashSet<long>();

        static ParticipantReviveController()
        {
            MultiplayerSession.OnSessionEnded += Reset;
        }

        static readonly HashSet<byte> PendingRevives = new HashSet<byte>();
        static readonly Dictionary<byte, uint> LastRequests = new Dictionary<byte, uint>();
        struct Donation
        {
            public byte Donor;
            public uint Tick;
            public Vector2 Position;
        }
        // Only the donor's machine knows whether the last hit left a heart
        // to spend. Keep the ghost down until that owner has actually paid.
        static readonly Dictionary<byte, Donation> AwaitingPayment = new Dictionary<byte, Donation>();

        public static void Reset()
        {
            AppliedGrantKeys.Clear();
            PendingRevives.Clear();
            AwaitingPayment.Clear();
            LastRequests.Clear();
        }

        internal static void OnParticipantLeft(byte id)
        {
            LastRequests.Remove(id);
            Forget(id);
            if (AwaitingPayment.Count == 0) return;
            foreach (byte target in new List<byte>(AwaitingPayment.Keys))
                if (AwaitingPayment[target].Donor == id) Forget(target);
        }

        internal static void Forget(byte id)
        {
            PendingRevives.Remove(id);
            AwaitingPayment.Remove(id);
        }

        static bool Active => MultiplayerSession.IsActive && !LocalDevSession.IsActive
            && Plugin.Net != null && Plugin.Net.IsConnected && Level.Current != null
            && !Level.Current.Ending && !SceneLoader.CurrentlyLoading;

        public static bool TryOverrideReviveOutOfFrame(PlayerDeathEffect effect)
        {
            if (!Active || effect == null)
                return false;

            PlayerId id;
            if (Level.IsTowerOfPowerMain || !TryGetDeathEffectPlayerId(effect, out id)
                || id != MultiplayerSession.LocalId || IsExiting(effect))
                return true; // A proxy must never spend the partner's heart locally.

            Request(effect, id, false);
            return true;
        }

        internal static void ReportParry(PlayerDeathEffect effect)
        {
            PlayerId target;
            if (!Active || effect == null || IsExiting(effect)
                || !TryGetDeathEffectPlayerId(effect, out target) || target != MultiplayerSession.RemoteId)
                return;

            // The partner saw the parry. The ghost's owner may have simulated
            // a different position and missed it entirely.
            Request(effect, target, true);
        }

        static bool IsExiting(PlayerDeathEffect effect)
        {
            return DeathEffectExitingField != null && (bool)DeathEffectExitingField.GetValue(effect);
        }

        static void Request(PlayerDeathEffect effect, PlayerId target, bool parry)
        {
            var request = new ReviveRequestPacket
            {
                TargetParticipantId = (byte)target,
                IsParry = parry,
                PosX = effect.transform.position.x,
                PosY = effect.transform.position.y,
                Tick = MultiplayerSession.Tick,
            };
            if (MultiplayerSession.IsHost)
                ResolveHostReviveRequest((byte)MultiplayerSession.LocalId, request, Plugin.Net);
            else
                Plugin.Net.SendReviveRequest(ref request);
        }

        static bool HostOwns(byte id)
        {
            return id <= (byte)PlayerId.PlayerTwo && MultiplayerSession.IsBodyOwnedLocally((PlayerId)id);
        }

        public static void ResolveHostReviveRequest(byte requester, ReviveRequestPacket request, SteamNetManager net)
        {
            if (!Active || !MultiplayerSession.IsHost || net == null || requester == byte.MaxValue
                || !NetProtocol.Finite(request.PosX) || !NetProtocol.Finite(request.PosY))
                return;

            uint previous;
            if (LastRequests.TryGetValue(requester, out previous) && !NetTick.IsNewer(request.Tick, previous))
                return;
            LastRequests[requester] = request.Tick;

            // Extra players use the second built-in slot on their own PC.
            byte target = request.IsParry ? request.TargetParticipantId : requester;
            ParticipantStatusTracker.ParticipantStatus down;
            if (!ParticipantStatusTracker.TryGet(target, out down) || !down.IsDead
                || PendingRevives.Contains(target))
                return;

            var position = new Vector2(request.PosX, request.PosY);
            byte donor = requester;
            if (request.IsParry)
            {
                ParticipantStatusTracker.ParticipantStatus partner;
                if (target == requester || !ParticipantStatusTracker.TryGet(requester, out partner) || partner.IsDead)
                    return;
                // A native parry is already playing on the host for this ghost.
                if (requester == (byte)PlayerId.PlayerOne && HostOwns(target))
                    return;
            }
            else
            {
                if (Level.IsTowerOfPowerMain
                    || !ParticipantStatusTracker.TryGetBestDonor(target, position, out donor, out position))
                    return;

                if (!HostOwns(donor))
                {
                    PendingRevives.Add(target);
                    AwaitingPayment[target] = new Donation { Donor = donor, Tick = request.Tick, Position = position };
                    if (!SendGrantToRemoteOwner(net, donor, target, donor, position, request.Tick, true, false))
                        Forget(target);
                    return;
                }
                var player = GetPlayerSafe((PlayerId)donor);
                if (player == null || player.stats == null || player.IsDead || !player.stats.PartnerCanSteal)
                    return;
            }

            if (CompleteRevive(net, target, donor, position, request.Tick) && !request.IsParry)
                ApplyLocalDonorCost((PlayerId)donor);
        }

        public static void OnDonationResult(byte sender, DonationResultPacket result, SteamNetManager net)
        {
            Donation payment;
            if (!Active || !MultiplayerSession.IsHost || net == null
                || !AwaitingPayment.TryGetValue(result.Target, out payment)
                || payment.Donor != sender || payment.Tick != result.RequestTick)
                return;

            Forget(result.Target);
            ParticipantStatusTracker.ParticipantStatus down;
            if (result.Paid && ParticipantStatusTracker.TryGet(result.Target, out down) && down.IsDead)
                CompleteRevive(net, result.Target, sender, payment.Position, payment.Tick);
        }

        static bool CompleteRevive(SteamNetManager net, byte target, byte donor, Vector2 position, uint tick)
        {
            PendingRevives.Add(target);
            if (HostOwns(target))
            {
                try { return ReviveBody((PlayerId)target, position); }
                finally { Forget(target); }
            }
            if (SendGrantToRemoteOwner(net, target, target, donor, position, tick, false, true))
                return true;
            Forget(target);
            return false;
        }

        public static void ApplyGrant(ReviveGrantPacket pkt)
        {
            if (!Active || !MultiplayerSession.IsClient || !Plugin.LatencyFriendlyDamage
                || (pkt.Flags != 1 && pkt.Flags != 2) || !NetProtocol.Finite(pkt.RevivePosX)
                || !NetProtocol.Finite(pkt.RevivePosY) || !MarkGrantApplied(pkt))
                return;

            if (pkt.ApplyDonorCost)
            {
                var result = new DonationResultPacket
                {
                    Target = pkt.TargetParticipantId,
                    RequestTick = pkt.Tick,
                    Paid = ApplyLocalDonorCost(MultiplayerSession.LocalId)
                };
                Plugin.Net.SendDonationResult(ref result);
            }
            else
                ReviveBody(MultiplayerSession.LocalId, new Vector2(pkt.RevivePosX, pkt.RevivePosY));
        }

        static bool SendGrantToRemoteOwner(
            SteamNetManager net,
            byte ownerParticipantId,
            byte targetParticipantId,
            byte donorParticipantId,
            Vector2 revivePosition,
            uint tick,
            bool applyDonorCost,
            bool applyRevive)
        {
            var pkt = new ReviveGrantPacket
            {
                TargetParticipantId = targetParticipantId,
                DonorParticipantId = donorParticipantId,
                Flags = (byte)((applyDonorCost ? 1 : 0) | (applyRevive ? 2 : 0)),
                RevivePosX = revivePosition.x,
                RevivePosY = revivePosition.y,
                Tick = tick,
            };

            return net.SendReviveGrantToParticipant(ownerParticipantId, ref pkt);
        }

        static bool ApplyLocalDonorCost(PlayerId id)
        {
            var player = GetPlayerSafe(id);
            if (player == null || player.stats == null || player.IsDead || !player.stats.PartnerCanSteal)
                return false;
            int before = player.stats.Health;
            player.stats.OnPartnerStealHealth();
            return player.stats.Health == before - 1;
        }

        internal static bool ReviveBody(PlayerId localPlayerId, Vector2 revivePosition)
        {
            var player = GetPlayerSafe(localPlayerId);
            if (player == null || player.stats == null || !player.IsDead
                || PlayerOnPreReviveMethod == null || PlayerOnReviveMethod == null)
                return false;

            var deathEffect = FindLocalDeathEffect(localPlayerId);
            if (deathEffect != null && DeathEffectExitingField != null)
                DeathEffectExitingField.SetValue(deathEffect, true);

            var args = new object[] { (Vector3)revivePosition };
            PlayerOnPreReviveMethod.Invoke(player, args);
            PlayerOnReviveMethod.Invoke(player, args);

            var levelPlayer = player as LevelPlayerController;
            if (levelPlayer != null && player.stats != null && player.stats.isChalice)
                levelPlayer.motor.OnChaliceRevive();

            if (deathEffect != null)
                Object.Destroy(deathEffect.gameObject);
            return !player.IsDead;
        }

        static bool MarkGrantApplied(ReviveGrantPacket pkt)
        {
            long key = ((long)pkt.Tick << 24)
                     ^ ((long)pkt.TargetParticipantId << 16)
                     ^ ((long)pkt.DonorParticipantId << 8)
                     ^ pkt.Flags;
            return AppliedGrantKeys.Add(key);
        }

        static AbstractPlayerController GetPlayerSafe(PlayerId playerId)
        {
            try
            {
                return PlayerManager.GetPlayer(playerId);
            }
            catch
            {
                return null;
            }
        }

        static PlayerDeathEffect FindLocalDeathEffect(PlayerId localPlayerId)
        {
            ScratchDeathEffects.Clear();
            ScratchDeathEffects.AddRange(Object.FindObjectsOfType<PlayerDeathEffect>());
            for (int i = 0; i < ScratchDeathEffects.Count; i++)
            {
                var effect = ScratchDeathEffects[i];
                if (effect == null)
                    continue;

                PlayerId effectPlayerId;
                if (!TryGetDeathEffectPlayerId(effect, out effectPlayerId))
                    continue;
                if (effectPlayerId == localPlayerId)
                    return effect;
            }

            return null;
        }

        static bool TryGetDeathEffectPlayerId(PlayerDeathEffect effect, out PlayerId playerId)
        {
            playerId = PlayerId.PlayerOne;
            if (effect == null || DeathEffectPlayerIdField == null
                || effect.GetComponent<ExtraParticipantDeathBubbleTag>() != null)
                return false;

            object raw = DeathEffectPlayerIdField.GetValue(effect);
            if (!(raw is PlayerId))
                return false;

            playerId = (PlayerId)raw;
            return true;
        }
    }
}
