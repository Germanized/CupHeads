using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using CupheadOnline.Net;
using Object = UnityEngine.Object;

namespace CupheadOnline.Sync
{
    /// <summary>
    /// Mirrors enemy movement and playback over an unreliable stream. Boss
    /// damage, phase and attack decisions use BossCombat's ordered stream.
    /// </summary>
    public static class EnemySyncManager
    {
        static EnemySyncManager() { MultiplayerSession.OnSessionEnded += Reset; }

        private const float PriorityInterval = 1f / 30f;
        private const float NormalInterval = 1f / 15f;
        private const float RescanInterval = 0.5f;
        private const float BossHpKeepAlive = 0.5f;

        // Guest-side correction tuning (world units are pixels; players run at 490/s).
        private const float PositionDeadZone = 24f;
        private const float PositionBlend = 0.2f;
        private const float PositionIgnoreBeyond = 500f;
        private static uint _snapshot;
        private static float _nextTargetHealthAt;

        private static float _nextBroadcastAt;
        private static float _nextRescanAt;
        private static int _recoveryBurstFrames;

        private static readonly List<DamageReceiver> _hostReceivers = new List<DamageReceiver>(64);
        private static readonly Dictionary<int, Animator> _animators = new Dictionary<int, Animator>(64);
        private static readonly Dictionary<int, uint> _lastReceivedTicks = new Dictionary<int, uint>(128);
        private static readonly HashSet<int> _identityWarnings = new HashSet<int>();

        // Reflection cache for the active level's boss properties object.
        private static object _bossProperties;
        private static PropertyInfo _bossCurrentHealth;
        private static FieldInfo _bossTotalHealth;
        private static MethodInfo _bossDealDamage;
        private static FieldInfo _bossStates;
        private static FieldInfo _bossStateIndex;
        private static Level _bossPropertiesLevel;
        private static float _nextBossSearchAt;
        private static FieldInfo _propertiesField;
        private static readonly Dictionary<object, BossPatterns> _orders = new Dictionary<object, BossPatterns>();
        private static BossStatePacket _previous;
        internal static float HostTimelineTotal { get; private set; }
        internal static float DisplayMultiplier
        {
            get
            {
                var level = Level.Current;
                if (MultiplayerSession.IsClient && HostTimelineTotal > 0 && level != null
                    && level.timeline != null && level.timeline.health > 0)
                    return HostTimelineTotal / level.timeline.health;
                return BossHealthScaler.IsActive ? BossHealthScaler.CurrentMultiplier : 1f;
            }
        }
        private static float _lastBossHpSentAt = -10f;

        public static void Tick()
        {
            EnemyAnimation.Tick();
            if (Plugin.Net == null || !Plugin.Net.IsConnected || LocalDevSession.IsActive
                || SceneLoader.CurrentlyLoading || Level.Current == null)
                return;
            if (MultiplayerSession.IsClient)
            {
                BossCombat.Drain();
                return;
            }
            if (!MultiplayerSession.IsHost || Level.Current.Ending) return;

            float now = Time.unscaledTime;
            if (now < _nextBroadcastAt) return;
            if (now >= _nextRescanAt)
            {
                _nextRescanAt = now + RescanInterval;
                RescanHostReceivers();
            }

            bool battle = Level.Current.LevelType == Level.Type.Battle;
            bool priority = battle || _recoveryBurstFrames > 0 || _hostReceivers.Count <= 3;
            _nextBroadcastAt = now + (priority ? PriorityInterval : NormalInterval);
            if (_recoveryBurstFrames > 0) _recoveryBurstFrames--;

            bool targets = battle && now >= _nextTargetHealthAt;
            if (targets)
            {
                foreach (var receiver in _hostReceivers)
                    if (receiver != null && receiver.gameObject.activeInHierarchy) BossCombat.TrackTarget(receiver);
                BossCombat.PublishTargets(now, _nextTargetHealthAt == 0);
                _nextTargetHealthAt = now + BossHpKeepAlive;
            }
            if (battle) BroadcastBossState(now);
            ++_snapshot;
            for (int i = 0; i < _hostReceivers.Count; i++)
            {
                var dr = _hostReceivers[i];
                if (dr == null || !dr.gameObject.activeInHierarchy) continue;

                var go = dr.gameObject;
                var position = go.transform.position;
                var pkt = new EnemyStatePacket
                {
                    InstanceId = EnemyRegistry.GetStableId(go),
                    NameId = EnemyRegistry.GetNameId(go),
                    UniqueName = EnemyRegistry.UniqueOnHost(dr),
                    PosX = position.x, PosY = position.y, Tick = _snapshot
                };
                var anim = GetAnimator(dr);
                if (anim != null && anim.isActiveAndEnabled && !dr.IsHitPaused
                    && anim.layerCount > 0 && !anim.IsInTransition(0))
                {
                    var state = anim.GetCurrentAnimatorStateInfo(0);
                    pkt.AnimHash = state.fullPathHash;
                    pkt.AnimTime = EnemyAnimation.Progress(state.normalizedTime, state.loop);
                }
                Plugin.Net.SendEnemyState(ref pkt);
            }
        }

        static void RescanHostReceivers()
        {
            _hostReceivers.Clear();
            var receivers = Object.FindObjectsOfType<DamageReceiver>();
            for (int i = 0; i < receivers.Length; i++)
            {
                var dr = receivers[i];
                if (dr == null || dr.type != DamageReceiver.Type.Enemy)
                    continue;
                if (IsExcludedName(dr.gameObject.name))
                    continue;
                _hostReceivers.Add(dr);
            }
            EnemyRegistry.IndexHost(_hostReceivers);
        }

        static Animator GetAnimator(DamageReceiver dr)
        {
            int key = dr.GetInstanceID();
            Animator anim;
            if (_animators.TryGetValue(key, out anim) && anim != null)
                return anim;

            anim = dr.GetComponentInChildren<Animator>();
            _animators[key] = anim;
            return anim;
        }

        static int Phase => _bossStateIndex == null ? 0 : (int)_bossStateIndex.GetValue(_bossProperties);

        static BossPatterns Order(int phase)
        {
            var states = _bossStates?.GetValue(_bossProperties) as Array;
            if (states == null || phase < 0 || phase >= states.Length) return null;
            var state = states.GetValue(phase);
            if (state == null) return null;
            BossPatterns result;
            if (!_orders.TryGetValue(state, out result))
                _orders[state] = result = new BossPatterns(state);
            return result;
        }

        static void BroadcastBossState(float now)
        {
            if (!TryEnsureBossProperties()) return;
            float current = (float)_bossCurrentHealth.GetValue(_bossProperties, null);
            float total = (float)_bossTotalHealth.GetValue(_bossProperties);
            if (!NetProtocol.Finite(current) || !NetProtocol.Finite(total) || total <= 0 || current > total)
                return;

            var pkt = new BossStatePacket
            {
                Level = (int)Level.Current.CurrentLevel,
                Hp = Mathf.Max(current, 0), Total = total, Phase = Phase,
                PatternIndex = -1, NextIndex = -1
            };
            var timeline = Level.Current.timeline;
            if (timeline != null && timeline.health > 0)
            {
                pkt.TimelineTotal = timeline.health * DisplayMultiplier;
                pkt.TimelineDamage = Mathf.Max(0, timeline.damage);
            }
            var order = Order(pkt.Phase);
            var next = Order(pkt.Phase + 1);
            if (order != null) pkt.Patterns = order.Read(out pkt.PatternIndex);
            if (next != null) pkt.NextPatterns = next.Read(out pkt.NextIndex);
            if (pkt.Phase == _previous.Phase && pkt.PatternIndex == _previous.PatternIndex
                && pkt.TimelineDamage == _previous.TimelineDamage && pkt.TimelineTotal == _previous.TimelineTotal
                && pkt.Patterns == _previous.Patterns && pkt.NextPatterns == _previous.NextPatterns
                && pkt.Hp == _previous.Hp && pkt.Total == _previous.Total
                && now - _lastBossHpSentAt < BossHpKeepAlive) return;

            BossCombat.Send(pkt);
            _previous = pkt;
            _lastBossHpSentAt = now;
        }

        internal static string DescribeBoss()
        {
            if (Level.Current == null || Level.Current.LevelType != Level.Type.Battle)
                return "No battle";
            float hp, total;
            if (!TryGetBossRange(out hp, out total)) return "Scripted or loading";
            var order = Order(Phase);
            int cursor = -1;
            var patterns = order?.Read(out cursor);
            return "HP " + hp.ToString("0.##") + "/" + total.ToString("0.##")
                + " | phase index " + Phase
                + (patterns == null ? "" : " | attack " + patterns[cursor] + " at index " + cursor)
                + (Level.Current.timeline == null ? "" : " | timeline damage " + Level.Current.timeline.damage.ToString("0.##"));
        }

        public static void OnEnemyStateReceived(EnemyStatePacket pkt)
        {
            uint lastReceivedTick;
            if (_lastReceivedTicks.TryGetValue(pkt.InstanceId, out lastReceivedTick)
             && !NetTick.IsNewer(pkt.Tick, lastReceivedTick))
            {
                return;
            }

            _lastReceivedTicks[pkt.InstanceId] = pkt.Tick;

            DamageReceiver dr;
            if (!EnemyRegistry.TryGet(pkt.InstanceId, pkt.NameId, pkt.UniqueName, out dr)) return;

            var go = dr.gameObject;
            if (go == null || !go.activeInHierarchy)
                return;

            // ── Position: gentle correction toward the host ───────────────────
            var current = go.transform.position;
            var targetPos = new Vector3(pkt.PosX, pkt.PosY, current.z);
            float distance = Vector2.Distance(current, targetPos);
            if (distance > PositionIgnoreBeyond)
            {
                // Almost certainly two different objects that share a hierarchy
                // hash (spawn order differed); moving it would teleport the wrong
                // enemy across the screen.
                if (_identityWarnings.Add(pkt.InstanceId))
                    Plugin.LogVerbose("[EnemySync] Ignored far correction for " + go.name + " (" + distance.ToString("0") + " units).");
                return;
            }
            if (distance > PositionDeadZone)
            {
                go.transform.position = Vector3.Lerp(current, targetPos, PositionBlend);
            }

            EnemyAnimation.Apply(pkt, GetAnimator(dr), dr.IsHitPaused);
        }

        internal static bool ApplyBossState(BossStatePacket pkt)
        {
            if (MultiplayerSession.IsHost || Level.Current.LevelType != Level.Type.Battle) return true;
            if (!TryEnsureBossProperties()) return false;
            int phase = Phase;
            if (phase > pkt.Phase) return true; // never rewind a completed transition
            var states = _bossStates?.GetValue(_bossProperties) as Array;
            if (states != null && states.Length > 0 && pkt.Phase >= states.Length) return true;

            var timeline = Level.Current.timeline;
            if (!AlignProperties(pkt, phase)) return false;
            if (timeline != null && ReferenceEquals(Level.Current, _bossPropertiesLevel) && pkt.TimelineTotal > 0)
            {
                // This counter also includes scripted skips and separate HP pools.
                // Do not turn a difference here into a second hit on the boss.
                HostTimelineTotal = pkt.TimelineTotal;
                timeline.DealDamage(pkt.TimelineDamage - timeline.damage);
            }
            return true;
        }

        static bool AlignProperties(BossStatePacket pkt, int phase)
        {
            // Seed the next phase before a native state change can select its
            // first attack. Never write stateIndex or call NextPattern directly.
            Order(pkt.Phase)?.Align(pkt.Patterns, pkt.PatternIndex, Time.unscaledTime);
            Order(pkt.Phase + 1)?.Align(pkt.NextPatterns, pkt.NextIndex, Time.unscaledTime);
            float local = (float)_bossCurrentHealth.GetValue(_bossProperties, null);
            if (local <= 0f) return true;
            float total = (float)_bossTotalHealth.GetValue(_bossProperties);
            if (total != pkt.Total && total > 0f)
            {
                // Preserve absolute damage already counted by the native timeline.
                local = Mathf.Max(0f, pkt.Total - (total - local));
                _bossTotalHealth.SetValue(_bossProperties, pkt.Total);
                _bossCurrentHealth.SetValue(_bossProperties, local, null);
            }

            if (local > pkt.Hp)
                return DealBossDamage(local - pkt.Hp);
            if (local < pkt.Hp)
                RaiseBossHpPhaseSafe(pkt.Hp);
            // Equal HP can still have a stale phase after scaling or loading.
            // DealDamage(0) evaluates the game's strict health triggers.
            if (phase < pkt.Phase && pkt.Hp > 0) return DealBossDamage(0);
            return true;
        }

        /// <summary>Guest: the host's copy of the boss is dead; finish ours the native way.</summary>
        public static bool TryForceBossDefeat()
        {
            if (!TryEnsureBossProperties())
                return false;

            float current;
            try { current = (float)_bossCurrentHealth.GetValue(_bossProperties, null); }
            catch { return false; }

            if (current <= 0f)
                return false;

            return DealBossDamage(current + 1f);
        }

        static bool DealBossDamage(float amount)
        {
            try
            {
                if (_bossDealDamage != null)
                {
                    _bossDealDamage.Invoke(_bossProperties, new object[] { amount });
                    return true;
                }

                float current = (float)_bossCurrentHealth.GetValue(_bossProperties, null);
                _bossCurrentHealth.SetValue(_bossProperties, Mathf.Max(0f, current - amount), null);
                return true;
            }
            catch (Exception ex)
            {
                Plugin.LogVerbose("[EnemySync] Boss damage sync failed: " + (ex.InnerException ?? ex).Message);
                return false;
            }
        }

        /// <summary>
        /// Raises boss HP without events, clamped so the HP ratio stays below the
        /// current phase's trigger. DealDamage recomputes the phase index from
        /// the ratio, so crossing back above a trigger would regress the phase.
        /// </summary>
        static void RaiseBossHpPhaseSafe(float target)
        {
            try
            {
                float current = (float)_bossCurrentHealth.GetValue(_bossProperties, null);
                float total = (float)_bossTotalHealth.GetValue(_bossProperties);
                if (target <= current || total <= 0f)
                    return;

                float ceiling = total;
                var states = _bossStates != null ? _bossStates.GetValue(_bossProperties) as Array : null;
                if (states != null && _bossStateIndex != null)
                {
                    int index = (int)_bossStateIndex.GetValue(_bossProperties);
                    if (index > 0 && index < states.Length)
                    {
                        var state = states.GetValue(index);
                        var trigger = state != null ? state.GetType().GetField("healthTrigger") : null;
                        if (trigger != null)
                            ceiling = (float)trigger.GetValue(state) * total - 0.01f;
                    }
                }

                float raised = Mathf.Min(target, ceiling);
                if (raised <= current)
                    return;

                _bossCurrentHealth.SetValue(_bossProperties, raised, null);
                CompensateTimeline(raised - current);
            }
            catch (Exception ex)
            {
                Plugin.LogVerbose("[EnemySync] Boss HP raise failed: " + ex.Message);
            }
        }

        /// <summary>
        /// Levels feed properties.OnBossDamaged into the death-card timeline. HP
        /// we gave back is damage that will be dealt again once the host
        /// confirms it, so take it off the timeline to avoid counting it twice.
        /// </summary>
        static void CompensateTimeline(float restored)
        {
            var level = Level.Current;
            if (level == null || level.timeline == null || restored <= 0f)
                return;

            try
            {
                var field = _bossProperties.GetType().GetField("OnBossDamaged", BindingFlags.Instance | BindingFlags.NonPublic)
                         ?? FindFieldInHierarchy(_bossProperties.GetType(), "OnBossDamaged");
                var handler = field != null ? field.GetValue(_bossProperties) as Delegate : null;
                if (handler == null)
                    return;

                foreach (var target in handler.GetInvocationList())
                {
                    if (ReferenceEquals(target.Target, level.timeline))
                    {
                        level.timeline.DealDamage(-restored);
                        return;
                    }
                }
            }
            catch
            {
            }
        }

        static FieldInfo FindFieldInHierarchy(Type type, string name)
        {
            const BindingFlags bf = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            for (var t = type; t != null; t = t.BaseType)
            {
                var field = t.GetField(name, bf);
                if (field != null)
                    return field;
            }
            return null;
        }

        static bool TryEnsureBossProperties()
        {
            var level = Level.Current;
            if (level == null)
            {
                ResetBossPropertiesCache();
                return false;
            }

            if (_bossProperties != null && ReferenceEquals(_bossPropertiesLevel, level))
            {
                if (ReferenceEquals(_propertiesField.GetValue(level), _bossProperties)) return true;
                ResetBossPropertiesCache();
            }

            // Properties are assigned during the level's own startup, so a miss
            // is retried, but at most once a second (platforming levels never
            // have one and should not pay for a reflection scan every frame).
            if (ReferenceEquals(_bossPropertiesLevel, level) && Time.unscaledTime < _nextBossSearchAt)
                return false;

            ResetBossPropertiesCache();
            _bossPropertiesLevel = level;
            _nextBossSearchAt = Time.unscaledTime + 1f;

            const BindingFlags bf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            foreach (var field in level.GetType().GetFields(bf))
            {
                object value;
                try { value = field.GetValue(level); }
                catch { continue; }

                if (value == null)
                    continue;

                var type = value.GetType();
                var currentHealth = type.GetProperty("CurrentHealth", bf);
                var totalHealth = type.GetField("TotalHealth", bf);
                if (currentHealth == null
                 || currentHealth.PropertyType != typeof(float)
                 || !currentHealth.CanRead
                 || !currentHealth.CanWrite
                 || totalHealth == null
                 || totalHealth.FieldType != typeof(float))
                {
                    continue;
                }

                _propertiesField = field;
                _bossProperties = value;
                _bossCurrentHealth = currentHealth;
                _bossTotalHealth = totalHealth;
                _bossDealDamage = type.GetMethod("DealDamage", bf, null, new[] { typeof(float) }, null);
                _bossStates = FindFieldInHierarchy(type, "states");
                _bossStateIndex = FindFieldInHierarchy(type, "stateIndex");
                return true;
            }

            return false;
        }

        static void ResetBossPropertiesCache()
        {
            _bossProperties = null;
            _bossCurrentHealth = null;
            _bossTotalHealth = null;
            _bossDealDamage = null;
            _bossStates = null;
            _bossStateIndex = null;
            _bossPropertiesLevel = null;
            _propertiesField = null;
            HostTimelineTotal = 0;
            _orders.Clear();
            _previous = default(BossStatePacket);
            _lastBossHpSentAt = -10f;
        }

        public static void Reset()
        {
            _nextBroadcastAt = 0f;
            _nextRescanAt = 0f;
            _recoveryBurstFrames = 0;
            _hostReceivers.Clear();
            _animators.Clear();
            _snapshot = 0;
            _nextTargetHealthAt = 0;
            EnemyAnimation.Tick(true);
            BossCombat.Reset();
            Patches.BossRollPatch.Reset();
            EnemyRegistry.Clear();
            _lastReceivedTicks.Clear();
            _identityWarnings.Clear();
            ResetBossPropertiesCache();
        }

        public static void TriggerRecoveryBurst(int frames = 150)
        {
            _nextTargetHealthAt = _nextRescanAt = 0;
            _lastBossHpSentAt = -10f;
            _recoveryBurstFrames = Mathf.Max(_recoveryBurstFrames, frames);
        }

        internal static bool TryGetBossRange(out float current, out float total)
        {
            total = 0f;
            if (!TryGetLocalBossHp(out current)) return false;
            total = (float)_bossTotalHealth.GetValue(_bossProperties);
            return total > 0f && current >= 0f && current <= total;
        }

        /// <summary>Reads the active level's boss health, if a boss properties object exists.</summary>
        public static bool TryGetLocalBossHp(out float currentHp)
        {
            currentHp = 0f;
            if (!TryEnsureBossProperties())
                return false;

            try
            {
                currentHp = (float)_bossCurrentHealth.GetValue(_bossProperties, null);
                return true;
            }
            catch
            {
                return false;
            }
        }

        // ── User-configurable sync exclusions ─────────────────────────────────
        // Escape hatch for objects whose spawn order is nondeterministic (their
        // stable IDs would cross-match). Configured via
        // Networking.EnemySyncExcludeNames, comma-separated name substrings.
        static string _excludeRaw;
        static string[] _excludeParsed = new string[0];

        internal static bool IsExcludedName(string objectName)
        {
            string raw = Plugin.EnemySyncExcludeNames;
            if (!ReferenceEquals(raw, _excludeRaw))
            {
                _excludeRaw = raw;
                if (string.IsNullOrEmpty(raw))
                {
                    _excludeParsed = new string[0];
                }
                else
                {
                    var parts = raw.Split(',');
                    var cleaned = new List<string>(parts.Length);
                    for (int i = 0; i < parts.Length; i++)
                    {
                        string trimmed = parts[i].Trim().ToLowerInvariant();
                        if (trimmed.Length > 0)
                            cleaned.Add(trimmed);
                    }
                    _excludeParsed = cleaned.ToArray();
                }
            }

            if (_excludeParsed.Length == 0 || string.IsNullOrEmpty(objectName))
                return false;

            string lower = objectName.ToLowerInvariant();
            for (int i = 0; i < _excludeParsed.Length; i++)
            {
                if (lower.Contains(_excludeParsed[i]))
                    return true;
            }

            return false;
        }
    }
}
