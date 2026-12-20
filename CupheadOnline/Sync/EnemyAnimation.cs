using System;
using System.Collections.Generic;
using CupheadOnline.Net;
using UnityEngine;

namespace CupheadOnline.Sync
{
    internal static class EnemyAnimation
    {
        struct Adjustment
        {
            public Animator Animator;
            public int State;
            public float Original, Applied, Until;
        }

        struct Mismatch
        {
            public int Hash;
            public float Since, LastSeen;
        }

        static readonly Dictionary<int, Mismatch> Mismatches = new Dictionary<int, Mismatch>();
        static readonly Dictionary<int, Adjustment> Speeds = new Dictionary<int, Adjustment>();
        static readonly List<int> Expired = new List<int>();

        internal static float Progress(float value, bool loop)
        {
            if (!NetProtocol.Finite(value)) return 0;
            return loop ? value - (float)Math.Floor(value) : Mathf.Clamp01(value);
        }

        // Shortest route across a loop boundary. Positive means the guest trails.
        internal static float Drift(float target, float local, bool loop)
        {
            float d = target - local;
            if (loop && d > 0.5f) d -= 1f;
            if (loop && d < -0.5f) d += 1f;
            return d;
        }

        internal static void Apply(EnemyStatePacket packet, Animator animator, bool hitPaused)
        {
            if (animator == null) return;
            int id = animator.GetInstanceID();
            Restore(id);
            if (packet.AnimHash == 0 || !animator.isActiveAndEnabled || animator.layerCount == 0
                || hitPaused || animator.speed <= 0 || PauseManager.state == PauseManager.State.Paused
                || animator.IsInTransition(0))
            {
                Mismatches.Remove(id);
                return;
            }

            float now = Time.unscaledTime;
            var local = animator.GetCurrentAnimatorStateInfo(0);
            if (local.fullPathHash != packet.AnimHash)
            {
                Mismatch mismatch;
                if (!Mismatches.TryGetValue(id, out mismatch) || mismatch.Hash != packet.AnimHash
                    || now - mismatch.LastSeen > 0.25f)
                    mismatch = new Mismatch { Hash = packet.AnimHash, Since = now };
                mismatch.LastSeen = now;
                Mismatches[id] = mismatch;
                if (now - mismatch.Since < 0.2f) return;
                Mismatches.Remove(id);
                if (animator.HasState(0, packet.AnimHash))
                    animator.Play(packet.AnimHash, 0, packet.AnimTime);
                return;
            }

            Mismatches.Remove(id);
            if (!NetProtocol.Finite(local.length) || local.length <= 0) return;
            float speed = animator.speed;
            float transit = Mathf.Clamp(Plugin.Net.Latency * 0.0005f, 0, 0.15f);
            float target = Progress(packet.AnimTime + transit * speed / local.length, local.loop);
            float seconds = Drift(target, Progress(local.normalizedTime, local.loop), local.loop)
                * local.length / speed;
            // Seek only on a persistent state change. Rewinding a live clip can
            // fire a projectile event twice; skipping ahead can miss one entirely.
            if (Math.Abs(seconds) < 0.055f) return;
            float adjusted = speed * (1 + Mathf.Clamp(seconds * 0.8f, -0.16f, 0.16f));
            Speeds[id] = new Adjustment
            {
                Animator = animator, State = local.fullPathHash, Original = speed,
                Applied = adjusted, Until = now + 0.2f
            };
            animator.speed = adjusted;
        }

        static void Restore(int id)
        {
            Adjustment old;
            if (!Speeds.TryGetValue(id, out old)) return;
            Speeds.Remove(id);
            // AnimationHelper owns hit-stop, scripted speed and pause.
            if (old.Animator != null && old.Animator.speed == old.Applied)
                old.Animator.speed = old.Original;
        }

        internal static void Tick(bool reset = false)
        {
            if (reset) Mismatches.Clear();
            if (Speeds.Count == 0) return;
            Expired.Clear();
            foreach (var pair in Speeds)
            {
                var item = pair.Value;
                var a = item.Animator;
                if (reset || a == null || !a.isActiveAndEnabled || a.speed != item.Applied
                    || Time.unscaledTime >= item.Until || PauseManager.state == PauseManager.State.Paused
                    || a.layerCount == 0 || a.IsInTransition(0)
                    || a.GetCurrentAnimatorStateInfo(0).fullPathHash != item.State)
                    Expired.Add(pair.Key);
            }
            foreach (int id in Expired) Restore(id);
        }
    }
}
