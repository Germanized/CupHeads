using System.Collections.Generic;
using UnityEngine;

namespace CupheadOnline.Sync
{
    /// <summary>
    /// Maps stable enemy IDs → DamageReceiver components for the active level's
    /// enemies. Used by EnemySyncManager to look up enemies by the numeric ID sent
    /// in EnemyStatePacket.
    ///
    /// Unity instance IDs are process-local and can never match between two
    /// machines, so the wire ID is a deterministic FNV-1a hash of the enemy's
    /// transform path (names + sibling indices). Both peers load the same scene
    /// and spawn enemies in the same order, so the hashes line up.
    ///
    /// Populated lazily with a short cooldown so a burst of packets for unknown
    /// IDs cannot trigger a FindObjectsOfType scan every frame.
    /// </summary>
    public static class EnemyRegistry
    {
        private static readonly Dictionary<int, DamageReceiver> _map
            = new Dictionary<int, DamageReceiver>(32);
        private static readonly Dictionary<int, int> _stableIdCache
            = new Dictionary<int, int>(64);
        private static readonly Dictionary<int, int> _nameIds = new Dictionary<int, int>(64);
        private static readonly Dictionary<int, DamageReceiver> _uniqueNames = new Dictionary<int, DamageReceiver>(32);

        private const float RebuildCooldown = 0.5f;

        private static bool _dirty = true;
        private static float _lastRebuildAt = -10f;

        internal static void IndexHost(List<DamageReceiver> receivers)
        {
            _uniqueNames.Clear();
            foreach (var receiver in receivers) RegisterName(receiver);
        }

        static void RegisterName(DamageReceiver receiver)
        {
            int nameId = GetNameId(receiver.gameObject);
            _uniqueNames[nameId] = _uniqueNames.ContainsKey(nameId) ? null : receiver;
        }

        internal static bool UniqueOnHost(DamageReceiver receiver)
        {
            DamageReceiver found;
            return _uniqueNames.TryGetValue(GetNameId(receiver.gameObject), out found) && found == receiver;
        }

        public static void Clear()
        {
            _map.Clear();
            _stableIdCache.Clear();
            _nameIds.Clear();
            _uniqueNames.Clear();
            _dirty = true;
            _lastRebuildAt = -10f;
        }

        public static bool TryGet(int stableId, int nameId, bool uniqueOnHost, out DamageReceiver dr)
        {
            if (Time.unscaledTime - _lastRebuildAt >= (_dirty ? RebuildCooldown : 1f))
                Rebuild();

            if (_map.TryGetValue(stableId, out dr) && dr != null
                && dr.gameObject.activeInHierarchy && GetNameId(dr.gameObject) == nameId)
                return true;

            // A local effect can shift sibling indices. Only use the name path
            // when it selects exactly one active receiver in this scene.
            if (uniqueOnHost && _uniqueNames.TryGetValue(nameId, out dr) && dr != null && dr.gameObject.activeInHierarchy)
                return true;
            _dirty = true;
            dr = null;
            return false;
        }

        /// <summary>
        /// Deterministic ID for an enemy object, identical on host and client for
        /// objects with the same hierarchy path and sibling order. Cached per
        /// Unity instance because transform walks are not free at 60 Hz.
        /// </summary>
        public static int GetStableId(GameObject go)
        {
            if (go == null)
                return 0;

            int instanceId = go.GetInstanceID();
            int stableId;
            if (_stableIdCache.TryGetValue(instanceId, out stableId))
                return stableId;

            stableId = ComputeStableId(go, true);
            _stableIdCache[instanceId] = stableId;
            return stableId;
        }

        public static int GetNameId(GameObject go)
        {
            int key = go.GetInstanceID();
            int id;
            if (!_nameIds.TryGetValue(key, out id))
                _nameIds[key] = id = ComputeStableId(go, false);
            return id;
        }

        static int ComputeStableId(GameObject go, bool includeIndices)
        {
            unchecked
            {
                // FNV-1a over the transform path — explicit so both peers agree
                // regardless of runtime string.GetHashCode behaviour.
                uint hash = 2166136261u;
                var t = go.transform;
                while (t != null)
                {
                    string name = t.name;
                    for (int i = 0; i < name.Length; i++)
                    {
                        hash ^= name[i];
                        hash *= 16777619u;
                    }

                    hash ^= includeIndices ? (uint)t.GetSiblingIndex() : 0xffffffffu;
                    hash *= 16777619u;
                    t = t.parent;
                }

                int result = (int)hash;
                return result == 0 ? 1 : result;
            }
        }

        static void Rebuild()
        {
            _map.Clear();
            _uniqueNames.Clear();
            foreach (var dr in Object.FindObjectsOfType<DamageReceiver>())
            {
                if (dr.type != DamageReceiver.Type.Enemy)
                    continue;
                if (EnemySyncManager.IsExcludedName(dr.gameObject.name))
                    continue;

                int stableId = GetStableId(dr.gameObject);
                _map[stableId] = _map.ContainsKey(stableId) ? null : dr;
                RegisterName(dr);
            }
            _dirty = false;
            _lastRebuildAt = Time.unscaledTime;
        }
    }
}
