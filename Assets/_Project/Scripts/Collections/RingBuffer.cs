using System;

namespace IronCaravan.Collections
{
    /// <summary>
    /// Fixed-capacity ring buffer usable as a deque. When full, PushBack overwrites the oldest entry.
    /// Recording behaves like a queue (drops the oldest), rewinding like a stack (takes the newest).
    /// Big-O: PushBack / PushFront / TryPopBack / TryPopFront / indexer O(1). Never allocates after construction.
    /// Used by: TimeCompass (50 Hz x 10 s = 500 records).
    /// </summary>
    public sealed class RingBuffer<T>
    {
        private readonly T[] _items;
        private int _start; // index of the oldest
        private int _end;   // one past the newest
        private int _count;

        public RingBuffer(int capacity)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
            _items = new T[capacity];
        }

        public int Count => _count;
        public int Capacity => _items.Length;
        public bool IsFull => _count == _items.Length;
        public bool IsEmpty => _count == 0;

        /// <summary>0 = oldest, Count-1 = newest.</summary>
        public T this[int index]
        {
            get
            {
                if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException(nameof(index));
                return _items[(_start + index) % _items.Length];
            }
        }

        public void PushBack(in T item)
        {
            _items[_end] = item;
            _end = (_end + 1) % _items.Length;
            if (_count == _items.Length)
                _start = (_start + 1) % _items.Length; // drop oldest
            else _count++;
        }

        public void PushFront(in T item)
        {
            _start = (_start - 1 + _items.Length) % _items.Length;
            _items[_start] = item;
            if (_count == _items.Length)
                _end = (_end - 1 + _items.Length) % _items.Length; // drop newest
            else _count++;
        }

        public bool TryPopBack(out T item)
        {
            if (_count == 0) { item = default; return false; }
            _end = (_end - 1 + _items.Length) % _items.Length;
            item = _items[_end];
            _items[_end] = default;
            _count--;
            return true;
        }

        public bool TryPopFront(out T item)
        {
            if (_count == 0) { item = default; return false; }
            item = _items[_start];
            _items[_start] = default;
            _start = (_start + 1) % _items.Length;
            _count--;
            return true;
        }

        public bool TryPeekBack(out T item)
        {
            if (_count == 0) { item = default; return false; }
            item = _items[(_end - 1 + _items.Length) % _items.Length];
            return true;
        }

        public bool TryPeekFront(out T item)
        {
            if (_count == 0) { item = default; return false; }
            item = _items[_start];
            return true;
        }

        public void Clear()
        {
            Array.Clear(_items, 0, _items.Length);
            _start = _end = _count = 0;
        }
    }
}
