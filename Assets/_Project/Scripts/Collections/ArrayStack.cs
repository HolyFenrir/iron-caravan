using System;

namespace IronCaravan.Collections
{
    /// <summary>
    /// LIFO stack backed by a growable array.
    /// Big-O: Push amortised O(1) (doubling), Pop / Peek O(1), Clear O(n) (releases references).
    /// Used by: TrackEditHistory (undo/redo), UIScreenStack, ObjectPool.
    /// </summary>
    public sealed class ArrayStack<T>
    {
        private T[] _items;
        private int _count;

        public ArrayStack(int capacity = 16)
        {
            if (capacity < 1) capacity = 1;
            _items = new T[capacity];
        }

        public int Count => _count;
        public int Capacity => _items.Length;
        public bool IsEmpty => _count == 0;

        public void Push(T item)
        {
            if (_count == _items.Length) Grow();
            _items[_count++] = item;
        }

        public T Pop()
        {
            if (_count == 0) throw new InvalidOperationException("Stack is empty.");
            T item = _items[--_count];
            _items[_count] = default; // release reference
            return item;
        }

        public bool TryPop(out T item)
        {
            if (_count == 0) { item = default; return false; }
            item = _items[--_count];
            _items[_count] = default;
            return true;
        }

        public T Peek()
        {
            if (_count == 0) throw new InvalidOperationException("Stack is empty.");
            return _items[_count - 1];
        }

        public bool TryPeek(out T item)
        {
            if (_count == 0) { item = default; return false; }
            item = _items[_count - 1];
            return true;
        }

        /// <summary>0 = top of the stack. O(1).</summary>
        public T PeekAt(int depthFromTop)
        {
            if ((uint)depthFromTop >= (uint)_count) throw new ArgumentOutOfRangeException(nameof(depthFromTop));
            return _items[_count - 1 - depthFromTop];
        }

        public bool Contains(T item)
        {
            var cmp = System.Collections.Generic.EqualityComparer<T>.Default;
            for (int i = 0; i < _count; i++)
                if (cmp.Equals(_items[i], item)) return true;
            return false;
        }

        public void Clear()
        {
            Array.Clear(_items, 0, _count);
            _count = 0;
        }

        private void Grow()
        {
            var next = new T[_items.Length * 2];
            Array.Copy(_items, next, _count);
            _items = next;
        }
    }
}
