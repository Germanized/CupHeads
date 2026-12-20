using System;
using System.Collections.Generic;
using System.Reflection;
using CupheadOnline.Sync;
using HarmonyLib;
using Random = UnityEngine.Random;

namespace CupheadOnline.Patches
{
    // These attacks draw their own pattern strings outside AbstractLevelState.
    // Random calls happen inside MoveNext, not when creating the enumerator.
    [HarmonyPatch]
    internal static class BossRollPatch
    {
        static readonly string[] Routines = {
            "BaronessLevel.pickminibosses_cr",
            "FrogsLevelTall.fireflies_cr",
            "FrogsLevelShort.clap_cr",
            "FrogsLevelShort.rage_cr",
            "PirateLevel.peashot_cr",
            "BeeLevelQueen.blackHole_cr",
            "MouseLevelCanMouse.cherryBomb_cr"
        };
        static readonly Dictionary<MethodBase, int> Slots = new Dictionary<MethodBase, int>();
        static readonly Random.State?[] Streams = new Random.State?[Routines.Length];
        static uint _seed;

        internal static void Reset()
        {
            Array.Clear(Streams, 0, Streams.Length);
            _seed = RngSync.CurrentSeed;
        }

        static IEnumerable<MethodBase> TargetMethods()
        {
            for (int i = 0; i < Routines.Length; i++)
            {
                var parts = Routines[i].Split('.');
                var owner = typeof(Level).Assembly.GetType(parts[0]);
                MethodInfo step = null;
                if (owner != null)
                {
                    foreach (var nested in owner.GetNestedTypes(BindingFlags.NonPublic | BindingFlags.Public))
                    {
                        if (!nested.Name.StartsWith("<" + parts[1] + ">", StringComparison.Ordinal)) continue;
                        step = AccessTools.Method(nested, "MoveNext");
                        if (step != null) break;
                    }
                }
                if (step == null)
                {
                    Plugin.Log.LogWarning("[Boss] Missing iterator for " + Routines[i]);
                    continue;
                }
                Slots[step] = i;
                yield return step;
            }
        }

        internal struct Roll
        {
            internal Random.State Ambient;
            internal int Slot;
            internal bool Active;
        }

        static void Prefix(MethodBase __originalMethod, out Roll __state)
        {
            __state = default(Roll);
            int slot;
            if (!MultiplayerSession.IsActive || LocalDevSession.IsActive || !RngSync.IsSeeded
                || !Slots.TryGetValue(__originalMethod, out slot)) return;
            __state = Enter(slot);
        }

        internal static Roll Enter(int slot)
        {
            if (_seed != RngSync.CurrentSeed) Reset();
            var roll = new Roll { Ambient = Random.state, Slot = slot, Active = true };
            var stream = Streams[slot];
            if (stream.HasValue) Random.state = stream.Value;
            else Random.InitState(unchecked((int)(_seed ^ ((uint)slot + 1) * 0x9E3779B1u)));
            return roll;
        }

        // Restore the global generator on every yield, return and exception.
        internal static void Finalizer(Roll __state)
        {
            if (!__state.Active) return;
            Streams[__state.Slot] = Random.state;
            Random.state = __state.Ambient;
        }
    }
}
