using System;
using System.Collections.Generic;

namespace IronCaravan.Collections
{
    /// <summary>
    /// Hand-written sorting algorithms. List.Sort / Array.Sort / OrderBy are banned in gameplay code.
    ///
    ///  Algorithm                  | Time (avg / worst)     | Extra memory | Stable | Used for
    ///  ---------------------------+------------------------+--------------+--------+-----------------------------
    ///  InsertionSort / InsertSorted | O(n) nearly sorted / O(n^2) | O(1)  | yes    | inventory, goods added one by one
    ///  MergeSort (array)          | O(n log n) / O(n log n) | O(n) buffer | yes    | multi-column market table
    ///  QuickSort (hybrid/intro)   | O(n log n) / O(n log n) | O(log n)    | no     | 10,000+ row leaderboard
    ///  MergeSort (linked list)    | O(n log n) / O(n log n) | O(log n)    | yes    | shunting yard Auto-Arrange
    ///  TopK (heap partial sort)   | O(n log k)             | O(k)         | no     | top 5 profitable routes
    /// </summary>
    public static class Sorts
    {
        private const int InsertionThreshold = 16;

        // ------------------------------------------------------------------ Insertion

        public static void InsertionSort<T>(T[] a, int start, int count, IComparer<T> cmp)
        {
            int end = start + count;
            for (int i = start + 1; i < end; i++)
            {
                T key = a[i];
                int j = i - 1;
                while (j >= start && cmp.Compare(a[j], key) > 0)
                {
                    a[j + 1] = a[j];
                    j--;
                }
                a[j + 1] = key;
            }
        }

        public static void InsertionSort<T>(DynamicArray<T> list, IComparer<T> cmp)
            => InsertionSort(list.Buffer, 0, list.Count, cmp);

        /// <summary>Inserts one item into an already sorted list, after any equal items. O(n).</summary>
        public static int InsertSorted<T>(DynamicArray<T> list, T item, IComparer<T> cmp)
        {
            int i = list.Count;
            list.Add(item);
            var a = list.Buffer;
            while (i > 0 && cmp.Compare(a[i - 1], item) > 0)
            {
                a[i] = a[i - 1];
                i--;
            }
            a[i] = item;
            return i;
        }

        // ------------------------------------------------------------------ Merge (array)

        /// <summary>Stable top-down merge sort. <paramref name="buffer"/> must hold at least count items.</summary>
        public static void MergeSort<T>(T[] a, int count, T[] buffer, IComparer<T> cmp)
        {
            if (count < 2) return;
            if (buffer == null || buffer.Length < count) throw new ArgumentException("Buffer too small.", nameof(buffer));
            MergeSortRange(a, buffer, 0, count, cmp);
        }

        public static void MergeSort<T>(DynamicArray<T> list, T[] buffer, IComparer<T> cmp)
            => MergeSort(list.Buffer, list.Count, buffer, cmp);

        private static void MergeSortRange<T>(T[] a, T[] buf, int lo, int hi, IComparer<T> cmp)
        {
            int n = hi - lo;
            if (n <= InsertionThreshold)
            {
                InsertionSort(a, lo, n, cmp); // insertion sort is stable too
                return;
            }
            int mid = lo + (n >> 1);
            MergeSortRange(a, buf, lo, mid, cmp);
            MergeSortRange(a, buf, mid, hi, cmp);
            if (cmp.Compare(a[mid - 1], a[mid]) <= 0) return; // already ordered

            Array.Copy(a, lo, buf, lo, n);
            int i = lo, j = mid, k = lo;
            while (i < mid && j < hi)
                a[k++] = cmp.Compare(buf[j], buf[i]) < 0 ? buf[j++] : buf[i++]; // ties take the left: stable
            while (i < mid) a[k++] = buf[i++];
            while (j < hi) a[k++] = buf[j++];
        }

        // ------------------------------------------------------------------ Hybrid quick sort (introsort)

        /// <summary>In-place quick sort: median-of-three, insertion sort for small ranges, heap sort fallback.</summary>
        public static void QuickSort<T>(T[] a, int count, IComparer<T> cmp)
        {
            if (count < 2) return;
            int depthLimit = 2 * FloorLog2(count);
            IntroSort(a, 0, count - 1, depthLimit, cmp);
        }

        private static void IntroSort<T>(T[] a, int lo, int hi, int depth, IComparer<T> cmp)
        {
            while (hi - lo + 1 > InsertionThreshold)
            {
                if (depth == 0)
                {
                    HeapSort(a, lo, hi, cmp);
                    return;
                }
                depth--;
                int p = Partition(a, lo, hi, cmp);
                // Recurse into the smaller half, loop on the larger: O(log n) stack.
                if (p - lo < hi - p)
                {
                    IntroSort(a, lo, p - 1, depth, cmp);
                    lo = p + 1;
                }
                else
                {
                    IntroSort(a, p + 1, hi, depth, cmp);
                    hi = p - 1;
                }
            }
            InsertionSort(a, lo, hi - lo + 1, cmp);
        }

        private static int Partition<T>(T[] a, int lo, int hi, IComparer<T> cmp)
        {
            int mid = lo + ((hi - lo) >> 1);
            if (cmp.Compare(a[mid], a[lo]) < 0) Swap(a, mid, lo);
            if (cmp.Compare(a[hi], a[lo]) < 0) Swap(a, hi, lo);
            if (cmp.Compare(a[hi], a[mid]) < 0) Swap(a, hi, mid);
            // a[lo] <= a[mid] <= a[hi]; park the pivot at hi-1.
            Swap(a, mid, hi - 1);
            T pivot = a[hi - 1];
            int i = lo, j = hi - 1;
            while (true)
            {
                while (cmp.Compare(a[++i], pivot) < 0) { }
                while (cmp.Compare(pivot, a[--j]) < 0) { }
                if (i >= j) break;
                Swap(a, i, j);
            }
            Swap(a, i, hi - 1);
            return i;
        }

        private static void HeapSort<T>(T[] a, int lo, int hi, IComparer<T> cmp)
        {
            int n = hi - lo + 1;
            for (int i = n / 2 - 1; i >= 0; i--) SiftDownMax(a, lo, i, n, cmp);
            for (int end = n - 1; end > 0; end--)
            {
                Swap(a, lo, lo + end);
                SiftDownMax(a, lo, 0, end, cmp);
            }
        }

        private static void SiftDownMax<T>(T[] a, int offset, int i, int n, IComparer<T> cmp)
        {
            while (true)
            {
                int l = 2 * i + 1;
                if (l >= n) return;
                int r = l + 1;
                int big = (r < n && cmp.Compare(a[offset + r], a[offset + l]) > 0) ? r : l;
                if (cmp.Compare(a[offset + big], a[offset + i]) <= 0) return;
                Swap(a, offset + i, offset + big);
                i = big;
            }
        }

        // ------------------------------------------------------------------ Merge sort on the linked list

        /// <summary>Stable merge sort that relinks the nodes instead of copying values. No allocation.</summary>
        public static void MergeSort<T>(DoublyLinkedList<T> list, IComparer<T> cmp)
        {
            if (list.Count < 2) return;
            var head = SortNodes(list.Head, cmp);

            // Restore Prev links and the Tail.
            DLNode<T> prev = null;
            for (var n = head; n != null; n = n.Next)
            {
                n.Prev = prev;
                prev = n;
            }
            list.Head = head;
            list.Tail = prev;
        }

        private static DLNode<T> SortNodes<T>(DLNode<T> head, IComparer<T> cmp)
        {
            if (head == null || head.Next == null) return head;
            DLNode<T> slow = head, fast = head.Next;
            while (fast != null && fast.Next != null)
            {
                slow = slow.Next;
                fast = fast.Next.Next;
            }
            var right = slow.Next;
            slow.Next = null;
            return MergeNodes(SortNodes(head, cmp), SortNodes(right, cmp), cmp);
        }

        private static DLNode<T> MergeNodes<T>(DLNode<T> l, DLNode<T> r, IComparer<T> cmp)
        {
            if (l == null) return r;
            if (r == null) return l;
            DLNode<T> head;
            if (cmp.Compare(r.Value, l.Value) < 0) { head = r; r = r.Next; }
            else { head = l; l = l.Next; }
            var tail = head;
            while (l != null && r != null)
            {
                if (cmp.Compare(r.Value, l.Value) < 0) { tail.Next = r; r = r.Next; }
                else { tail.Next = l; l = l.Next; }
                tail = tail.Next;
            }
            tail.Next = l ?? r;
            return head;
        }

        // ------------------------------------------------------------------ Heap-based partial sort

        /// <summary>
        /// Writes the k largest items (by <paramref name="cmp"/>) into <paramref name="result"/>, best first.
        /// O(n log k). Returns the number of items written.
        /// </summary>
        public static int TopK<T>(T[] source, int count, int k, IComparer<T> cmp, T[] result)
        {
            if (k <= 0 || count <= 0) return 0;
            if (k > result.Length) k = result.Length;
            int size = 0;
            for (int i = 0; i < count; i++)
            {
                T item = source[i];
                if (size < k)
                {
                    // push into the min-heap
                    int c = size++;
                    result[c] = item;
                    while (c > 0)
                    {
                        int p = (c - 1) >> 1;
                        if (cmp.Compare(result[c], result[p]) >= 0) break;
                        Swap(result, c, p);
                        c = p;
                    }
                }
                else if (cmp.Compare(item, result[0]) > 0)
                {
                    result[0] = item; // replace the smallest of the best k
                    SiftDownMin(result, 0, size, cmp);
                }
            }
            // In-place heap sort with a min-heap gives descending order (best first).
            for (int end = size - 1; end > 0; end--)
            {
                Swap(result, 0, end);
                SiftDownMin(result, 0, end, cmp);
            }
            return size;
        }

        private static void SiftDownMin<T>(T[] a, int i, int n, IComparer<T> cmp)
        {
            while (true)
            {
                int l = 2 * i + 1;
                if (l >= n) return;
                int r = l + 1;
                int small = (r < n && cmp.Compare(a[r], a[l]) < 0) ? r : l;
                if (cmp.Compare(a[small], a[i]) >= 0) return;
                Swap(a, i, small);
                i = small;
            }
        }

        // ------------------------------------------------------------------ helpers

        public static bool IsSorted<T>(T[] a, int count, IComparer<T> cmp)
        {
            for (int i = 1; i < count; i++)
                if (cmp.Compare(a[i - 1], a[i]) > 0) return false;
            return true;
        }

        public static IComparer<T> Descending<T>(IComparer<T> cmp) => new ReverseComparer<T>(cmp);

        private sealed class ReverseComparer<T> : IComparer<T>
        {
            private readonly IComparer<T> _inner;
            public ReverseComparer(IComparer<T> inner) { _inner = inner; }
            public int Compare(T x, T y) => _inner.Compare(y, x);
        }

        private static void Swap<T>(T[] a, int i, int j)
        {
            T t = a[i];
            a[i] = a[j];
            a[j] = t;
        }

        private static int FloorLog2(int n)
        {
            int r = 0;
            while ((n >>= 1) != 0) r++;
            return r;
        }
    }
}
