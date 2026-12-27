using System;

namespace IronCaravan.Collections
{
    /// <summary>
    /// Growable array list (our own List&lt;T&gt;).
    /// Big-O: Add amortised O(1), indexer O(1), Insert / RemoveAt O(n), Clear O(n).
    /// The raw buffer is exposed for the in-place sorting algorithms in <see cref="Sorts"/>.
    /// </summary>
    public sealed class DynamicArray<T>
    {
        private T[] _items;
        private int _count;

        public DynamicArray(int capacity = 8)
        {
            if (capacity < 1) capacity = 1;
            _items = new T[capacity];
        }

        public int Count => _count;
        public int Capacity => _items.Length;

        /// <summary>The backing array. Only the first <see cref="Count"/> slots are valid.</summary>
        public T[] Buffer => _items;

        public T this[int index]
        {
            get
            {
                if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException(nameof(index));
                return _items[index];
            }
            set
            {
                if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException(nameof(index));
                _items[index] = value;
            }
        }

        public void Add(T item)
        {
            if (_count == _items.Length) Grow(_count + 1);
            _items[_count++] = item;
        }

        public void Insert(int index, T item)
        {
            if ((uint)index > (uint)_count) throw new ArgumentOutOfRangeException(nameof(index));
            if (_count == _items.Length) Grow(_count + 1);
            if (index < _count) Array.Copy(_items, index, _items, index + 1, _count - index);
            _items[index] = item;
            _count++;
        }

        public void RemoveAt(int index)
        {
            if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException(nameof(index));
            _count--;
            if (index < _count) Array.Copy(_items, index + 1, _items, index, _count - index);
            _items[_count] = default;
        }

        /// <summary>O(1) removal that does not keep order.</summary>
        public void RemoveAtSwapBack(int index)
        {
            if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException(nameof(index));
            _count--;
            _items[index] = _items[_count];
            _items[_count] = default;
        }

        public int IndexOf(T item)
        {
            var cmp = System.Collections.Generic.EqualityComparer<T>.Default;
            for (int i = 0; i < _count; i++)
                if (cmp.Equals(_items[i], item)) return i;
            return -1;
        }

        public bool Remove(T item)
        {
            int i = IndexOf(item);
            if (i < 0) return false;
            RemoveAt(i);
            return true;
        }

        public void Reverse()
        {
            for (int i = 0, j = _count - 1; i < j; i++, j--)
            {
                var t = _items[i];
                _items[i] = _items[j];
                _items[j] = t;
            }
        }

        public void Clear()
        {
            Array.Clear(_items, 0, _count);
            _count = 0;
        }

        public void EnsureCapacity(int capacity)
        {
            if (capacity > _items.Length) Grow(capacity);
        }

        private void Grow(int min)
        {
            int next = Math.Max(min, _items.Length * 2);
            Array.Resize(ref _items, next);
        }
    }
}
