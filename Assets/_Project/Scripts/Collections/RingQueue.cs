using System;

namespace IronCaravan.Collections
{
    /// <summary>
    /// FIFO queue on a circular buffer (head / tail indices that wrap).
    /// Big-O: Enqueue amortised O(1) (2x growth keeps order), Dequeue / Peek O(1), indexer O(1).
    /// Used by: PlatformQueue, TelegraphFeed, bandit waves and BFS in RoutePlanner / TrackGrid.
    /// </summary>
    public sealed class RingQueue<T>
    {
        private T[] _buffer;
        private int _head;
        private int _tail;
        private int _count;

        public RingQueue(int capacity = 16)
        {
            if (capacity < 1) capacity = 1;
            _buffer = new T[capacity];
        }

        public int Count => _count;
        public int Capacity => _buffer.Length;
        public bool IsEmpty => _count == 0;

        /// <summary>0 = front (next to be dequeued).</summary>
        public T this[int index]
        {
            get
            {
                if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException(nameof(index));
                return _buffer[(_head + index) % _buffer.Length];
            }
        }

        public void Enqueue(T item)
        {
            if (_count == _buffer.Length) Grow(); // 2x
            _buffer[_tail] = item;
            _tail = (_tail + 1) % _buffer.Length; // wrap
            _count++;
        }

        public T Dequeue()
        {
            if (_count == 0) throw new InvalidOperationException("Queue is empty.");
            T item = _buffer[_head];
            _buffer[_head] = default; // release reference
            _head = (_head + 1) % _buffer.Length;
            _count--;
            return item;
        }

        public bool TryDequeue(out T item)
        {
            if (_count == 0) { item = default; return false; }
            item = Dequeue();
            return true;
        }

        public T Peek()
        {
            if (_count == 0) throw new InvalidOperationException("Queue is empty.");
            return _buffer[_head];
        }

        public bool TryPeek(out T item)
        {
            if (_count == 0) { item = default; return false; }
            item = _buffer[_head];
            return true;
        }

        public void Clear()
        {
            if (_count > 0)
            {
                if (_head < _tail) Array.Clear(_buffer, _head, _count);
                else
                {
                    Array.Clear(_buffer, _head, _buffer.Length - _head);
                    Array.Clear(_buffer, 0, _tail);
                }
            }
            _head = _tail = _count = 0;
        }

        private void Grow()
        {
            var next = new T[_buffer.Length * 2];
            // Unroll the wrapped buffer so the order is preserved: head..end, then 0..tail.
            int firstPart = Math.Min(_count, _buffer.Length - _head);
            Array.Copy(_buffer, _head, next, 0, firstPart);
            Array.Copy(_buffer, 0, next, firstPart, _count - firstPart);
            _buffer = next;
            _head = 0;
            _tail = _count;
        }
    }
}
