using System;
using System.Collections.Generic;

namespace IronCaravan.Collections
{
    /// <summary>
    /// Binary min-heap priority queue with decrease-key.
    /// Equal priorities are broken by arrival order (a monotonically increasing sequence number),
    /// so the heap is stable: the governor that arrived first boards first.
    /// Big-O: Push / Pop / TryUpdatePriority O(log n), Peek O(1), Contains O(1) when tracking is on.
    /// Used by: EventScheduler, VIP passengers, Dijkstra in RoutePlanner, top-k routes.
    /// </summary>
    public sealed class MinHeap<TItem, TPriority> where TPriority : IComparable<TPriority>
    {
        private struct Entry
        {
            public TItem Item;
            public TPriority Priority;
            public long Sequence;
        }

        private Entry[] _heap;
        private int _count;
        private long _sequence;
        private readonly Dictionary<TItem, int> _positions; // null when tracking is off

        /// <param name="trackItems">Enables Contains / TryUpdatePriority. Items must then be unique.</param>
        public MinHeap(int capacity = 16, bool trackItems = true, IEqualityComparer<TItem> comparer = null)
        {
            if (capacity < 1) capacity = 1;
            _heap = new Entry[capacity];
            if (trackItems) _positions = new Dictionary<TItem, int>(capacity, comparer ?? EqualityComparer<TItem>.Default);
        }

        public int Count => _count;
        public bool IsEmpty => _count == 0;

        /// <summary>Unordered access for UI listings. O(1).</summary>
        public TItem ItemAt(int index)
        {
            if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException(nameof(index));
            return _heap[index].Item;
        }

        public TPriority PriorityAt(int index)
        {
            if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException(nameof(index));
            return _heap[index].Priority;
        }

        public void Push(TItem item, TPriority priority)
        {
            if (_positions != null && _positions.ContainsKey(item))
                throw new InvalidOperationException("Item is already in the heap; use TryUpdatePriority.");
            if (_count == _heap.Length) Array.Resize(ref _heap, _heap.Length * 2);

            _heap[_count] = new Entry { Item = item, Priority = priority, Sequence = _sequence++ };
            if (_positions != null) _positions[item] = _count;
            _count++;
            SiftUp(_count - 1);
        }

        public TItem Peek()
        {
            if (_count == 0) throw new InvalidOperationException("Heap is empty.");
            return _heap[0].Item;
        }

        public TPriority PeekPriority()
        {
            if (_count == 0) throw new InvalidOperationException("Heap is empty.");
            return _heap[0].Priority;
        }

        public TItem Pop()
        {
            if (!TryPop(out var item, out _)) throw new InvalidOperationException("Heap is empty.");
            return item;
        }

        public bool TryPop(out TItem item, out TPriority priority)
        {
            if (_count == 0) { item = default; priority = default; return false; }
            item = _heap[0].Item;
            priority = _heap[0].Priority;
            RemoveAtIndex(0);
            return true;
        }

        public bool Contains(TItem item)
        {
            if (_positions == null) throw new InvalidOperationException("Item tracking is disabled.");
            return _positions.ContainsKey(item);
        }

        /// <summary>Decrease-key (or increase-key). Returns false when the item is not in the heap.</summary>
        public bool TryUpdatePriority(TItem item, TPriority priority)
        {
            if (_positions == null) throw new InvalidOperationException("Item tracking is disabled.");
            if (!_positions.TryGetValue(item, out int index)) return false;
            int cmp = priority.CompareTo(_heap[index].Priority);
            _heap[index].Priority = priority;
            if (cmp < 0) SiftUp(index);
            else if (cmp > 0) SiftDown(index);
            return true;
        }

        public bool Remove(TItem item)
        {
            if (_positions == null) throw new InvalidOperationException("Item tracking is disabled.");
            if (!_positions.TryGetValue(item, out int index)) return false;
            RemoveAtIndex(index);
            return true;
        }

        public void Clear()
        {
            Array.Clear(_heap, 0, _count);
            _count = 0;
            _positions?.Clear();
        }

        private void RemoveAtIndex(int index)
        {
            _positions?.Remove(_heap[index].Item);
            _count--;
            if (index == _count) { _heap[_count] = default; return; }

            _heap[index] = _heap[_count];
            _heap[_count] = default;
            if (_positions != null) _positions[_heap[index].Item] = index;
            SiftDown(index);
            SiftUp(index);
        }

        private bool Less(int a, int b)
        {
            int c = _heap[a].Priority.CompareTo(_heap[b].Priority);
            if (c != 0) return c < 0;
            return _heap[a].Sequence < _heap[b].Sequence; // arrival order as secondary key
        }

        private void SiftUp(int i)
        {
            while (i > 0)
            {
                int parent = (i - 1) >> 1;
                if (!Less(i, parent)) break;
                Swap(i, parent);
                i = parent;
            }
        }

        private void SiftDown(int i)
        {
            while (true)
            {
                int left = 2 * i + 1;
                if (left >= _count) break;
                int right = left + 1;
                int smallest = (right < _count && Less(right, left)) ? right : left;
                if (!Less(smallest, i)) break;
                Swap(i, smallest);
                i = smallest;
            }
        }

        private void Swap(int a, int b)
        {
            var t = _heap[a];
            _heap[a] = _heap[b];
            _heap[b] = t;
            if (_positions != null)
            {
                _positions[_heap[a].Item] = a;
                _positions[_heap[b].Item] = b;
            }
        }
    }
}
