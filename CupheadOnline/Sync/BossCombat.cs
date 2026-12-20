using System;
using System.Collections.Generic;
using System.Reflection;
using CupheadOnline.Net;
using UnityEngine;

namespace CupheadOnline.Sync
{
    // A single Steam reliable stream carries both native hits and health
    // checkpoints. Never apply a checkpoint ahead of a hit still awaiting spawn.
    internal static class BossCombat
    {
        struct Pending
        {
            public BossHitPacket Hit;
            public BossStatePacket State;
            public bool IsHit;
            public float Received;
        }

        const int Capacity = 256;
        static readonly Queue<Pending> Inbox = new Queue<Pending>();
        static readonly FieldInfo Handlers = typeof(DamageReceiver).GetField("OnDamageTaken",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        // A native timeline target can disappear between two scene scans.
        // Keep its managed health field through the last hit, then release the
        // actor and retain just the completion checkpoint for late joiners.
        sealed class Target
        {
            internal FieldInfo Health;
            internal object Owner;
            internal BossHitPacket Checkpoint;
            internal float Hp => Mathf.Max(0f, (float)Health.GetValue(Owner));
        }
        static readonly Dictionary<int, Target> Stages = new Dictionary<int, Target>();
        static readonly HashSet<int> Inspected = new HashSet<int>();
        static readonly Dictionary<Type, FieldInfo> HpFields = new Dictionary<Type, FieldInfo>();
        static float _nextCompletedAt;
        static uint _sent, _received;
        static bool _hasReceived;
        static DamageReceiver _target;
        static DamageDealer.DamageInfo _replay;
        internal static int Replayed { get; private set; }
        internal static int Missed { get; private set; }

        internal static void Reset()
        {
            Inbox.Clear();
            Stages.Clear();
            Inspected.Clear();
            _nextCompletedAt = 0;
            _sent = _received = 0;
            _hasReceived = false;
            _target = null;
            _replay = null;
            Replayed = Missed = 0;
        }

        internal static bool AllowHit(DamageReceiver receiver, DamageDealer.DamageInfo info)
        {
            if (ReferenceEquals(_target, receiver) && ReferenceEquals(_replay, info)) return true;
            var level = Level.Current;
            if (info == null || info.damage <= 0 || level == null || level.LevelType != Level.Type.Battle
                || SceneLoader.CurrentlyLoading || level.Ending || Plugin.Net == null || !Plugin.Net.IsConnected
                || EnemySyncManager.IsExcludedName(receiver.gameObject.name))
                return true;

            // DamageDealer still handles the shooter's meter, hit feedback and
            // fire rate. Only the receiver's actual damage waits for the host.
            if (!MultiplayerSession.IsHost) return false;

            if (Handlers != null && Handlers.GetValue(receiver) == null) return true;
            var pos = receiver.gameObject.transform.position;
            var hit = new BossHitPacket
            {
                Level = (int)level.CurrentLevel,
                InstanceId = EnemyRegistry.GetStableId(receiver.gameObject),
                NameId = EnemyRegistry.GetNameId(receiver.gameObject),
                UniqueName = EnemyRegistry.UniqueOnHost(receiver), TargetX = pos.x, TargetY = pos.y,
                Direction = (byte)info.direction, Source = (byte)info.damageSource,
                Damage = info.damage, StoneTime = info.stoneTime,
                OriginX = info.origin.x, OriginY = info.origin.y, TargetHp = -1
            };
            // Send before OnDamageTaken can synchronously announce the win.
            Send(hit);
            if (!Inspected.Contains(hit.InstanceId)) TrackTarget(receiver);
            return true;
        }

        static void Send(BossHitPacket hit)
        {
            if (!hit.Valid) return;
            hit.Sequence = ++_sent;
            Plugin.Net.SendBossHit(ref hit);
        }

        internal static void Send(BossStatePacket state)
        {
            state.Sequence = ++_sent;
            Plugin.Net.SendBossState(ref state);
        }

        // Some fights (e.g. the Root Pack) use one HP pool per actor.
        // Only inspect an unambiguous native subscriber, never an arbitrary
        // sibling script or a prefab's configured starting HP.
        static Target FindTarget(DamageReceiver receiver)
        {
            var handlers = Handlers == null ? null : Handlers.GetValue(receiver) as Delegate;
            if (handlers == null || Level.Current.timeline == null) return null;
            Target result = null;
            foreach (var handler in handlers.GetInvocationList())
            {
                if (handler.Target == null) continue;
                var type = handler.Target.GetType();
                FieldInfo field;
                if (!HpFields.TryGetValue(type, out field))
                {
                    field = FindField(type, "hp") ?? FindField(type, "health");
                    if (field != null && field.FieldType != typeof(float)) field = null;
                    HpFields[type] = field;
                }
                if (field == null) continue;
                // Projectiles and disposable adds often have the same field.
                // Only stage actors feed damage directly to this fight's timeline.
                var listeners = FindField(type, "OnDamageTakenEvent")?.GetValue(handler.Target) as Delegate;
                if (listeners == null) continue;
                foreach (var callback in listeners.GetInvocationList())
                {
                    if (!ReferenceEquals(callback.Target, Level.Current.timeline)) continue;
                    if (result != null) return null;
                    result = new Target { Owner = handler.Target, Health = field };
                    break;
                }
            }
            return result;
        }

        static FieldInfo FindField(Type type, string name)
        {
            for (; type != null; type = type.BaseType)
            {
                var field = type.GetField(name, BindingFlags.Instance | BindingFlags.DeclaredOnly
                    | BindingFlags.NonPublic | BindingFlags.Public);
                if (field != null) return field;
            }
            return null;
        }

        internal static void TrackTarget(DamageReceiver receiver)
        {
            if (!receiver.enabled) return;
            int id = EnemyRegistry.GetStableId(receiver.gameObject);
            Inspected.Add(id);
            var target = FindTarget(receiver);
            if (target == null || target.Hp <= 0) return;
            target.Checkpoint = new BossHitPacket
            {
                Level = (int)Level.Current.CurrentLevel, StoneTime = -1, InstanceId = id,
                NameId = EnemyRegistry.GetNameId(receiver.gameObject),
                UniqueName = EnemyRegistry.UniqueOnHost(receiver)
            };
            Stages[id] = target;
        }

        internal static void PublishTargets(float now, bool recovery)
        {
            bool repeat = recovery || now >= _nextCompletedAt;
            if (repeat) _nextCompletedAt = now + 2f;
            foreach (var target in Stages.Values)
            {
                if (target.Owner != null)
                {
                    target.Checkpoint.TargetHp = target.Hp;
                    if (target.Checkpoint.TargetHp <= 0) target.Owner = null;
                }
                else if (!repeat) continue;
                Send(target.Checkpoint);
            }
        }

        internal static void Receive(BossHitPacket hit)
        {
            if (hit.Valid) Enqueue(hit.Sequence, new Pending { IsHit = true, Hit = hit });
        }

        internal static void Receive(BossStatePacket state)
        {
            Enqueue(state.Sequence, new Pending { State = state });
        }

        static void Enqueue(uint sequence, Pending item)
        {
            if (!MultiplayerSession.IsClient || LocalDevSession.IsActive
                || (_hasReceived && !NetTick.IsNewer(sequence, _received))) return;
            _received = sequence;
            _hasReceived = true;
            if (Inbox.Count >= Capacity)
            {
                Inbox.Dequeue();
                Missed++;
            }
            item.Received = Time.unscaledTime;
            Inbox.Enqueue(item);
            if (Inbox.Count == 1) Drain();
        }

        internal static void Drain()
        {
            if (Inbox.Count == 0 || SceneLoader.CurrentlyLoading || Level.Current == null) return;
            var level = Level.Current;
            while (Inbox.Count != 0)
            {
                var item = Inbox.Peek();
                int id = item.IsHit ? item.Hit.Level : item.State.Level;
                if (!MultiplayerSession.IsClient || level.Ending || id != (int)level.CurrentLevel)
                {
                    Inbox.Dequeue();
                    continue;
                }
                bool applied;
                try
                {
                    applied = item.IsHit ? ApplyHit(item.Hit) : EnemySyncManager.ApplyBossState(item.State);
                }
                catch (Exception e)
                {
                    // A callback may have already dealt damage. Don't retry it.
                    Plugin.LogVerbose("[Boss] Native replay failed: " + e.Message);
                    applied = true;
                    Missed++;
                }
                if (Inbox.Count == 0) return; // native callback changed scenes
                if (!applied)
                {
                    if (Time.unscaledTime - item.Received < 0.65f) return;
                    Missed++;
                }
                Inbox.Dequeue();
            }
        }

        static bool ApplyHit(BossHitPacket hit)
        {
            if (Level.Current.LevelType != Level.Type.Battle) return true;
            DamageReceiver receiver;
            // Checkpoints repeat. Previous and future stage actors are normally
            // absent, so only an actual hit should wait for a delayed spawn.
            if (!EnemyRegistry.TryGet(hit.InstanceId, hit.NameId, hit.UniqueName, out receiver) || !receiver.enabled
                || (Handlers != null && Handlers.GetValue(receiver) == null))
                return hit.Damage == 0;
            if (hit.Damage > 0 && Vector2.Distance(receiver.gameObject.transform.position,
                new Vector2(hit.TargetX, hit.TargetY)) > 500f) return false;

            float amount = hit.Damage;
            if (amount == 0)
            {
                var target = FindTarget(receiver);
                if (target == null) return true;
                float local = target.Hp;
                if (local <= hit.TargetHp) return true;
                amount = local - hit.TargetHp;
            }
            var info = new DamageDealer.DamageInfo(amount, (DamageDealer.Direction)hit.Direction,
                new Vector2(hit.OriginX, hit.OriginY), (DamageDealer.DamageSource)hit.Source);
            info.SetStoneTime(hit.StoneTime);
            _target = receiver;
            _replay = info;
            try
            {
                receiver.TakeDamage(info);
                Replayed++;
            }
            finally
            {
                _target = null;
                _replay = null;
            }
            return true;
        }
    }
}
