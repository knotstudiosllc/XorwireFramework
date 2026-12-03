using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

using Fusion;

namespace Xorwire.Network
{
    public struct OldProperty<T> where T : unmanaged
    {
        private readonly NetworkBehaviour _owner;
        private NetworkBehaviour.PropertyReader<T> _reader;
        private T _old;
        private T _value;
        private bool _hasOld;
        private bool _hasValue;

        public OldProperty(NetworkBehaviour owner, string property)
        {
            _owner = owner;
            _reader = owner.GetPropertyReader<T>(property);
            _old = default;
            _value = default;
            _hasOld = false;
            _hasValue = false;
        }

        public readonly T Old => _old;
        public readonly T New => _value;
        public readonly bool HasOld => _hasOld;
        public readonly bool HasNew => _hasValue;
        public readonly bool IsValid => _owner != null;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly bool TryGetOld(out T old)
        {
            old = _old;
            return _hasOld;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Changed()
        {
            T current = _reader.Read(_owner.StateBuffer);
            if (!_hasValue)
            {
                _value = current;
                _hasValue = true;
                return true;
            }
            if (EqualityComparer<T>.Default.Equals(current, _value)) return false;
            _old = _value;
            _value = current;
            _hasOld = true;
            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Changed(out T old, out T value)
        {
            bool changed = Changed();
            old = _old;
            value = _value;
            return changed;
        }

        public void Reset()
        {
            _old = default;
            _hasOld = false;
            _value = _reader.Read(_owner.StateBuffer);
            _hasValue = true;
        }
        
    }

    public sealed class OldLinkedList<T> where T : unmanaged
    {
        private readonly T[] _old;
        private readonly T[] _value;
        private int _oldCount;
        private int _valueCount;
        private bool _hasOld;
        private bool _hasValue;

        public OldLinkedList(int capacity)
        {
            _old = new T[capacity];
            _value = new T[capacity];
        }

        public ReadOnlySpan<T> Old => new(_old, 0, _oldCount);
        public ReadOnlySpan<T> New => new(_value, 0, _valueCount);
        public bool HasOld => _hasOld;
        public bool HasNew => _hasValue;

        public bool OldContains(T item) => IndexOf(_old, _oldCount, item) >= 0;
        public bool Contains(T item) => IndexOf(_value, _valueCount, item) >= 0;
        public bool WasAdded(T item) => Contains(item) && !OldContains(item);
        public bool WasRemoved(T item) => OldContains(item) && !Contains(item);

        public bool Changed(NetworkLinkedList<T> current)
        {
            if (_hasValue && Same(current)) return false;
            if (_hasValue)
            {
                Array.Copy(_value, _old, _valueCount);
                _oldCount = _valueCount;
                _hasOld = true;
            }
            Copy(current);
            _hasValue = true;
            return true;
        }

        public void Clear()
        {
            _oldCount = 0;
            _valueCount = 0;
            _hasOld = false;
            _hasValue = false;
        }

        private bool Same(NetworkLinkedList<T> current)
        {
            if (current.Count != _valueCount) return false;
            var comparer = EqualityComparer<T>.Default;
            int i = 0;
            foreach (var item in current)
                if (!comparer.Equals(item, _value[i++])) return false;
            return true;
        }

        private void Copy(NetworkLinkedList<T> current)
        {
            int count = Math.Min(current.Count, _value.Length);
            int i = 0;
            foreach (var item in current)
            {
                if (i == count) break;
                _value[i++] = item;
            }
            _valueCount = count;
        }

        private static int IndexOf(T[] items, int count, T item)
        {
            var comparer = EqualityComparer<T>.Default;
            for (int i = 0; i < count; i++)
                if (comparer.Equals(items[i], item)) return i;
            return -1;
        }
    }
}
