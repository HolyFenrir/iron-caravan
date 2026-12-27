using System;
using System.Collections.Generic;
using IronCaravan.Collections;
using NUnit.Framework;

namespace IronCaravan.Tests
{
    public sealed class CollectionTests
    {
        private static int[] Drain(RingQueue<int> q)
        {
            var r = new int[q.Count];
            for (int i = 0; i < r.Length; i++) r[i] = q.Dequeue();
            return r;
        }

        private static int[] Items(DoublyLinkedList<int> l)
        {
            var r = new int[l.Count];
            int i = 0;
            for (var n = l.Head; n != null; n = n.Next) r[i++] = n.Value;
            Assert.That(i, Is.EqualTo(l.Count), "forward links");
            for (var n = l.Tail; n != null; n = n.Prev) Assert.That(n.Value, Is.EqualTo(r[--i]), "backward links");
            Assert.That(i, Is.Zero);
            return r;
        }

        private static DoublyLinkedList<int> ListOf(params int[] values)
        {
            var l = new DoublyLinkedList<int>();
            foreach (int v in values) l.AddLast(v);
            return l;
        }

        private static readonly IComparer<int> Ascending = Comparer<int>.Default;

        // ---------------------------------------------------------------- ArrayStack

        [Test]
        public void Stack_GrowsAndReturnsNewestFirst()
        {
            var s = new ArrayStack<int>(2);
            for (int i = 0; i < 100; i++) s.Push(i);
            Assert.That(s.Peek(), Is.EqualTo(99));
            for (int i = 99; i >= 0; i--) Assert.That(s.Pop(), Is.EqualTo(i));
            Assert.That(s.IsEmpty);
        }

        [Test]
        public void Stack_EmptyIsSafeWithTryAndThrowsWithout()
        {
            var s = new ArrayStack<int>();
            Assert.That(s.TryPop(out _), Is.False);
            Assert.That(s.TryPeek(out _), Is.False);
            Assert.Catch<Exception>(() => s.Pop());
        }

        // ---------------------------------------------------------------- RingQueue

        [Test]
        public void Enqueue_AfterWrap_GrowKeepsOrder()
        {
            var q = new RingQueue<int>(capacity: 4);
            q.Enqueue(1); q.Enqueue(2); q.Enqueue(3);
            q.Dequeue(); q.Dequeue(); // head moved on
            for (int i = 4; i <= 7; i++) q.Enqueue(i); // wrap + grow
            Assert.That(Drain(q), Is.EqualTo(new[] { 3, 4, 5, 6, 7 }));
        }

        [Test]
        public void Queue_IndexerCountsFromTheFront()
        {
            var q = new RingQueue<int>(4);
            for (int i = 0; i < 4; i++) q.Enqueue(i);
            q.Dequeue(); q.Enqueue(4);
            Assert.That(q[0], Is.EqualTo(1));
            Assert.That(q[3], Is.EqualTo(4));
        }

        [Test]
        public void Queue_EmptyIsSafeWithTryAndThrowsWithout()
        {
            var q = new RingQueue<int>();
            Assert.That(q.TryDequeue(out _), Is.False);
            Assert.Catch<Exception>(() => q.Dequeue());
        }

        // ---------------------------------------------------------------- RingBuffer

        [Test]
        public void Buffer_FullDropsOldestAndRewindsNewestFirst()
        {
            var b = new RingBuffer<int>(3);
            for (int i = 1; i <= 5; i++) b.PushBack(i);
            Assert.That(b.Count, Is.EqualTo(3));
            Assert.That(b.TryPeekFront(out int oldest) && oldest == 3);
            foreach (int expected in new[] { 5, 4, 3 })
            {
                Assert.That(b.TryPopBack(out int v));
                Assert.That(v, Is.EqualTo(expected));
            }
            Assert.That(b.TryPopBack(out _), Is.False);
        }

        [Test]
        public void Buffer_RecordsAgainAfterRewind()
        {
            var b = new RingBuffer<int>(3);
            for (int i = 1; i <= 4; i++) b.PushBack(i);
            b.TryPopBack(out _);
            b.PushBack(9); b.PushBack(10);
            Assert.That(new[] { b[0], b[1], b[2] }, Is.EqualTo(new[] { 3, 9, 10 }));
        }

        // ---------------------------------------------------------------- DoublyLinkedList

        [Test]
        public void List_InsertAndRemoveAtEveryPosition()
        {
            var l = ListOf(1, 3);
            l.InsertAfter(l.Head, 2);
            l.InsertBefore(l.Head, 0);
            l.InsertAfter(l.Tail, 4);
            Assert.That(Items(l), Is.EqualTo(new[] { 0, 1, 2, 3, 4 }));
            l.Remove(l.Head); l.Remove(l.Tail); l.Remove(l.Head.Next);
            Assert.That(Items(l), Is.EqualTo(new[] { 1, 3 }));
            l.Remove(l.Head); l.Remove(l.Head);
            Assert.That(l.IsEmpty && l.Head == null && l.Tail == null);
        }

        [Test]
        public void List_SplitThenConcatRestoresTheChain([Values(0, 1, 2, 3)] int at)
        {
            var l = ListOf(0, 1, 2, 3);
            var tail = l.SplitAfter(l.NodeAt(at));
            Assert.That(l.Count, Is.EqualTo(at + 1));
            Assert.That(tail.Count, Is.EqualTo(3 - at));
            Items(tail);
            l.Concat(tail);
            Assert.That(Items(l), Is.EqualTo(new[] { 0, 1, 2, 3 }));
            Assert.That(tail.IsEmpty);
        }

        [Test]
        public void List_Reverse()
        {
            var l = ListOf(1, 2, 3, 4);
            l.Reverse();
            Assert.That(Items(l), Is.EqualTo(new[] { 4, 3, 2, 1 }));
        }

        // ---------------------------------------------------------------- MinHeap

        [Test]
        public void Heap_PopsInPriorityOrder()
        {
            var rng = new Random(3);
            var h = new MinHeap<int, float>();
            for (int i = 0; i < 500; i++) h.Push(i, (float)rng.NextDouble());
            float last = -1f;
            while (h.TryPop(out _, out float p)) { Assert.That(p, Is.GreaterThanOrEqualTo(last)); last = p; }
        }

        [Test]
        public void Heap_EqualPriorityKeepsArrivalOrder()
        {
            var h = new MinHeap<int, int>();
            for (int i = 0; i < 20; i++) h.Push(i, 7);
            for (int i = 0; i < 20; i++) Assert.That(h.Pop(), Is.EqualTo(i));
        }

        [Test]
        public void Heap_DecreaseKeyMovesItemUp()
        {
            var h = new MinHeap<int, float>();
            h.Push(1, 5f); h.Push(2, 6f); h.Push(3, 7f);
            Assert.That(h.TryUpdatePriority(3, 1f));
            Assert.That(h.TryUpdatePriority(99, 1f), Is.False);
            Assert.That(h.Pop(), Is.EqualTo(3));
        }

        // ---------------------------------------------------------------- DynamicArray, ObjectPool

        [Test]
        public void Array_InsertRemoveSwapBack()
        {
            var a = new DynamicArray<int>(1);
            a.Add(1); a.Add(3); a.Insert(1, 2); a.Add(4);
            a.RemoveAt(0);
            a.RemoveAtSwapBack(0);
            Assert.That(new[] { a[0], a[1] }, Is.EqualTo(new[] { 4, 3 }));
            Assert.That(a.Count, Is.EqualTo(2));
        }

        [Test]
        public void Pool_ReusesReleasedObjects()
        {
            var pool = new ObjectPool<object>(() => new object());
            var first = pool.Get();
            pool.Release(first);
            Assert.That(pool.Get(), Is.SameAs(first));
            Assert.That(pool.CreatedCount, Is.EqualTo(1));
        }

        // ---------------------------------------------------------------- Sorts

        private static int[] Shuffled(int n, int range)
        {
            var rng = new Random(n);
            var a = new int[n];
            for (int i = 0; i < n; i++) a[i] = rng.Next(range);
            return a;
        }

        [Test]
        public void Sorts_AgreeOnEveryShape([Values(0, 1, 2, 17, 1000)] int n, [Values(3, 1000000)] int range)
        {
            var expected = Shuffled(n, range);
            Array.Sort(expected); // allowed here: tests check our code against the library
            var insertion = Shuffled(n, range); Sorts.InsertionSort(insertion, 0, n, Ascending);
            var merge = Shuffled(n, range); Sorts.MergeSort(merge, n, new int[n], Ascending);
            var quick = Shuffled(n, range); Sorts.QuickSort(quick, n, Ascending);
            var list = ListOf(Shuffled(n, range)); Sorts.MergeSort(list, Ascending);
            Assert.That(insertion, Is.EqualTo(expected));
            Assert.That(merge, Is.EqualTo(expected));
            Assert.That(quick, Is.EqualTo(expected));
            Assert.That(Items(list), Is.EqualTo(expected));
        }

        [Test]
        public void QuickSort_SortedAndReversedInputStayFast()
        {
            const int n = 20000;
            var up = new int[n]; var down = new int[n];
            for (int i = 0; i < n; i++) { up[i] = i; down[i] = n - i; }
            Sorts.QuickSort(up, n, Ascending);
            Sorts.QuickSort(down, n, Ascending);
            Assert.That(Sorts.IsSorted(up, n, Ascending) && Sorts.IsSorted(down, n, Ascending));
        }

        private sealed class ByTens : IComparer<int> { public int Compare(int a, int b) => (a / 10).CompareTo(b / 10); }

        [Test]
        public void MergeSort_IsStable()
        {
            var a = new[] { 21, 13, 22, 11, 23, 12 };
            Sorts.MergeSort(a, a.Length, new int[a.Length], new ByTens());
            Assert.That(a, Is.EqualTo(new[] { 13, 11, 12, 21, 22, 23 }));
            var l = ListOf(21, 13, 22, 11, 23, 12);
            Sorts.MergeSort(l, new ByTens());
            Assert.That(Items(l), Is.EqualTo(new[] { 13, 11, 12, 21, 22, 23 }));
        }

        [Test]
        public void TopK_ReturnsBestFirst()
        {
            var a = Shuffled(500, 100000);
            var top = new int[5];
            Assert.That(Sorts.TopK(a, a.Length, 5, Ascending, top), Is.EqualTo(5));
            Array.Sort(a);
            Assert.That(top, Is.EqualTo(new[] { a[499], a[498], a[497], a[496], a[495] }));
        }
    }
}
