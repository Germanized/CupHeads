using HarmonyLib;
using CupheadOnline.Sync;

namespace CupheadOnline.Patches
{
    [HarmonyPatch(typeof(AbstractPlayerController), "OnDeath")]
    public static class PlayerDeathStatePatch
    {
        static void Prefix(AbstractPlayerController __instance)
        {
            TrySendImmediateState(__instance);
        }

        internal static void TrySendImmediateState(AbstractPlayerController player)
        {
            if (!MultiplayerSession.IsActive || Plugin.Net == null || !Plugin.Net.IsConnected || player == null)
                return;
            if (!MultiplayerSession.IsAuthoritativePlayer(player.id))
                return;

            if (MultiplayerSession.IsBodyOwnedLocally(player.id))
                ParticipantStatusTracker.CaptureLocal(player);

            var levelPlayer = player as LevelPlayerController;
            if (levelPlayer == null || levelPlayer.motor == null)
                return;

            var pkt = PlayerMotorPatch.BuildStatePacket(levelPlayer, levelPlayer.motor);
            Plugin.Net.SendPlayerState(ref pkt);
        }
    }

    [HarmonyPatch(typeof(AbstractPlayerController), "OnRevive")]
    public static class PlayerReviveStatePatch
    {
        static void Postfix(AbstractPlayerController __instance)
        {
            if (MultiplayerSession.IsActive && __instance != null)
            {
                RemotePlayer.Reset(__instance.id);
                if (MultiplayerSession.IsLocalPlayer(__instance.id))
                    OwnPlayerReconciler.Reset();
            }
            PlayerDeathStatePatch.TrySendImmediateState(__instance);
        }
    }
}
