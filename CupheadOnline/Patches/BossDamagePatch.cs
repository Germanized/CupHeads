using System;
using CupheadOnline.Sync;
using HarmonyLib;

namespace CupheadOnline.Patches
{
    [HarmonyPatch(typeof(DamageReceiver), nameof(DamageReceiver.TakeDamage))]
    public static class BossDamagePatch
    {
        static bool Prefix(DamageReceiver __instance, DamageDealer.DamageInfo info)
        {
            if (__instance.type != DamageReceiver.Type.Enemy || !__instance.enabled
                || !MultiplayerSession.IsActive || LocalDevSession.IsActive)
                return true;

            try { return BossCombat.AllowHit(__instance, info); }
            catch (Exception e)
            {
                Plugin.LogVerbose("[Boss] Could not synchronize hit: " + e.Message);
                return true;
            }
        }
    }
}
