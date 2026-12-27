using System;

namespace IronCaravan.Collections
{
    public sealed class DLNode<T>
    {
        public T Value;
        public DLNode<T> Next { get; internal set; }
        public DLNode<T> Prev { get; internal set; }
        public DoublyLinkedList<T> List { get; internal set; }

        internal DLNode(T value) { Value = value; }
    }

    /// <summary>
    /// Doubly linked list: the wagon chain.
    /// Big-O: AddFirst / AddLast / InsertAfter / InsertBefore / Remove O(1);
    /// SplitAfter O(k) and Concat O(k) where k = moved nodes (ownership is re-stamped);
    /// Reverse O(n); NodeAt O(n).
    /// Player terms: breakaway = SplitAfter, recoupling = Concat, turntable = Reverse.
    /// </summary>
    public sealed class DoublyLinkedList<T>
    {
        public DLNode<T> Head { get; internal set; }
        public DLNode<T> Tail { get; internal set; }
        public int Count { get; internal set; }

        public bool IsEmpty => Count == 0;

        public DLNode<T> AddFirst(T value)
        {
            var node = new DLNode<T>(value) { List = this };
            if (Head == null) { Head = Tail = node; }
            else
            {
                node.Next = Head;
                Head.Prev = node;
                Head = node;
            }
            Count++;
            return node;
        }

        public DLNode<T> AddLast(T value) // O(1)
        {
            var node = new DLNode<T>(value) { List = this };
            if (Tail == null) { Head = Tail = node; }
            else
            {
                node.Prev = Tail;
                Tail.Next = node;
                Tail = node;
            }
            Count++;
            return node;
        }

        public DLNode<T> InsertAfter(DLNode<T> node, T value) // O(1)
        {
            Validate(node);
            if (node == Tail) return AddLast(value);
            var created = new DLNode<T>(value) { List = this, Prev = node, Next = node.Next };
            node.Next.Prev = created;
            node.Next = created;
            Count++;
            return created;
        }

        public DLNode<T> InsertBefore(DLNode<T> node, T value) // O(1)
        {
            Validate(node);
            if (node == Head) return AddFirst(value);
            return InsertAfter(node.Prev, value);
        }

        public void Remove(DLNode<T> node) // O(1)
        {
            Validate(node);
            if (node.Prev != null) node.Prev.Next = node.Next; else Head = node.Next;
            if (node.Next != null) node.Next.Prev = node.Prev; else Tail = node.Prev;
            node.Next = node.Prev = null;
            node.List = null;
            Count--;
        }

        public T RemoveFirst()
        {
            if (Head == null) throw new InvalidOperationException("List is empty.");
            var node = Head;
            Remove(node);
            return node.Value;
        }

        public T RemoveLast()
        {
            if (Tail == null) throw new InvalidOperationException("List is empty.");
            var node = Tail;
            Remove(node);
            return node.Value;
        }

        /// <summary>
        /// Breakaway: every node after <paramref name="node"/> moves into a new list. O(k).
        /// Returns an empty list when <paramref name="node"/> is the tail.
        /// </summary>
        public DoublyLinkedList<T> SplitAfter(DLNode<T> node)
        {
            Validate(node);
            var detached = new DoublyLinkedList<T>();
            if (node.Next == null) return detached;

            var first = node.Next;
            detached.Head = first;
            detached.Tail = Tail;
            first.Prev = null;
            node.Next = null;
            Tail = node;

            int moved = 0;
            for (var n = first; n != null; n = n.Next) { n.List = detached; moved++; }
            detached.Count = moved;
            Count -= moved;
            return detached;
        }

        /// <summary>Recoupling: appends <paramref name="other"/> and leaves it empty. O(k).</summary>
        public void Concat(DoublyLinkedList<T> other)
        {
            if (other == null || other == this) throw new ArgumentException("Cannot concat a list with itself or null.");
            if (other.Head == null) return;
            for (var n = other.Head; n != null; n = n.Next) n.List = this;

            if (Tail == null) { Head = other.Head; }
            else
            {
                Tail.Next = other.Head;
                other.Head.Prev = Tail;
            }
            Tail = other.Tail;
            Count += other.Count;

            other.Head = other.Tail = null;
            other.Count = 0;
        }

        /// <summary>Turntable: reverses the links in place. O(n), no allocation.</summary>
        public void Reverse()
        {
            var current = Head;
            Tail = Head;
            DLNode<T> prev = null;
            while (current != null)
            {
                var next = current.Next;
                current.Next = prev;
                current.Prev = next;
                prev = current;
                current = next;
            }
            Head = prev;
        }

        public DLNode<T> NodeAt(int index) // O(n), walks from the closer end
        {
            if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
            if (index < Count / 2)
            {
                var n = Head;
                for (int i = 0; i < index; i++) n = n.Next;
                return n;
            }
            var m = Tail;
            for (int i = Count - 1; i > index; i--) m = m.Prev;
            return m;
        }

        public int IndexOf(DLNode<T> node)
        {
            int i = 0;
            for (var n = Head; n != null; n = n.Next, i++)
                if (n == node) return i;
            return -1;
        }

        public void Clear()
        {
            var n = Head;
            while (n != null)
            {
                var next = n.Next;
                n.Next = n.Prev = null;
                n.List = null;
                n = next;
            }
            Head = Tail = null;
            Count = 0;
        }

        /// <summary>Copies values head→tail into <paramref name="target"/>. Returns the count written.</summary>
        public int CopyTo(T[] target)
        {
            int i = 0;
            for (var n = Head; n != null && i < target.Length; n = n.Next) target[i++] = n.Value;
            return i;
        }

        public Enumerator GetEnumerator() => new Enumerator(this);

        /// <summary>Allocation-free foreach.</summary>
        public struct Enumerator
        {
            private DLNode<T> _next;
            private T _current;

            internal Enumerator(DoublyLinkedList<T> list) { _next = list.Head; _current = default; }

            public T Current => _current;

            public bool MoveNext()
            {
                if (_next == null) return false;
                _current = _next.Value;
                _next = _next.Next;
                return true;
            }
        }

        private void Validate(DLNode<T> node)
        {
            if (node == null) throw new ArgumentNullException(nameof(node));
            if (node.List != this) throw new InvalidOperationException("Node does not belong to this list.");
        }
    }
}
