using System;
using System.Reflection;
using CupheadOnline.Net;

namespace CupheadOnline.Sync
{
    // Each native state rolls both an order and a starting cursor. Reading
    // NextPattern as a probe would itself advance the attack on that machine.
    internal sealed class BossPatterns
    {
        readonly object _state;
        readonly FieldInfo _patterns, _cursor;
        readonly Type _element;
        Array _order;
        int[] _values;
        bool _initialized;
        int _pendingIndex = -1;
        float _pendingSince;

        internal BossPatterns(object state)
        {
            _state = state;
            for (var t = state.GetType(); t != null; t = t.BaseType)
            {
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public
                    | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                var field = t.GetField("patterns", flags);
                var cursor = t.GetField("patternIndex", flags);
                if (field == null || cursor == null || !field.FieldType.IsArray
                    || cursor.FieldType != typeof(int)) continue;
                _element = field.FieldType.GetElementType();
                if (!_element.IsEnum) return;
                _patterns = field;
                _cursor = cursor;
                break;
            }
        }

        internal int[] Read(out int index)
        {
            index = -1;
            if (_patterns == null) return null;
            var array = _patterns.GetValue(_state) as Array;
            if (array == null || array.Length == 0 || array.Length > BossStatePacket.MaxPatterns)
                return null;
            int cursor = (int)_cursor.GetValue(_state);
            if (cursor < 0 || cursor >= array.Length) return null;
            index = cursor;
            if (!ReferenceEquals(_order, array))
            {
                var values = new int[array.Length];
                for (int i = 0; i < values.Length; i++) values[i] = Convert.ToInt32(array.GetValue(i));
                _order = array;
                _values = values;
            }
            return _values;
        }

        internal void Align(int[] values, int index, float now)
        {
            if (_patterns == null || values == null || index < 0 || index >= values.Length) return;
            int cursor;
            int[] local = Read(out cursor);
            if (!SameOrder(local, values))
            {
                var replacement = Array.CreateInstance(_element, values.Length);
                for (int i = 0; i < values.Length; i++)
                {
                    object item = Enum.ToObject(_element, values[i]);
                    if (Convert.ToInt32(item) != values[i] || !Enum.IsDefined(_element, item)) return;
                    replacement.SetValue(item, i);
                }
                _patterns.SetValue(_state, replacement);
                _initialized = false;
            }

            // A host can enter an attack a few frames before its guest. Moving
            // the cursor immediately would make the guest skip that attack.
            if (_initialized && index != cursor)
            {
                if (index != _pendingIndex)
                {
                    _pendingIndex = index;
                    _pendingSince = now;
                    return;
                }
                if (now - _pendingSince < 0.3f) return;
            }
            if (index != cursor) _cursor.SetValue(_state, index);
            _pendingIndex = -1;
            _initialized = true;
        }

        static bool SameOrder(int[] a, int[] b)
        {
            if (a == null || a.Length != b.Length) return false;
            for (int i = 0; i < b.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }
    }
}
