using System;
using System.Collections.Generic;
using IronCaravan.Collections;

namespace IronCaravan.Simulation
{
    public sealed class Wagon
    {
        public readonly int Id;
        public readonly WagonSpec Spec;
        public float Distance;           // runtime state: distance along the current track path
        public int CargoIndex = -1;      // cargo wagons hold one kind of cargo
        public int CargoUnits;
        public readonly DynamicArray<Passenger> Passengers;

        public Wagon(int id, WagonSpec spec)
        {
            Id = id;
            Spec = spec;
            if (spec.Kind == WagonKind.Passenger) Passengers = new DynamicArray<Passenger>(Math.Max(1, spec.Capacity));
        }

        public WagonKind Kind => Spec.Kind;
        public bool IsEmpty => CargoUnits == 0 && (Passengers == null || Passengers.Count == 0);
        public int FreeSeats => Spec.Kind == WagonKind.Passenger ? Spec.Capacity - Passengers.Count : 0;

        public float CargoWeight(CargoSpec[] cargo) => CargoIndex < 0 ? 0f : CargoUnits * cargo[CargoIndex].Weight;

        public float FreeWeight(CargoSpec[] cargo)
            => Spec.Kind == WagonKind.Cargo ? Spec.Capacity - CargoWeight(cargo) : 0f;
    }

    /// <summary>
    /// The train: a doubly linked list of wagons with the locomotive at the head.
    /// Breakaway = SplitAfter, recoupling = Concat, turntable = Reverse, Auto-Arrange = merge sort on the list.
    /// </summary>
    public sealed class TrainChain
    {
        private readonly DoublyLinkedList<Wagon> _chain = new DoublyLinkedList<Wagon>();

        public TrainChain(float spacing) { Spacing = spacing; }

        public float Spacing { get; }
        public DoublyLinkedList<Wagon> Chain => _chain;
        public Wagon Locomotive => _chain.Head?.Value;
        public int WagonCount => Math.Max(0, _chain.Count - 1);
        public float TailDistance => _chain.Tail != null ? _chain.Tail.Value.Distance : 0f;

        public void SetLocomotive(Wagon locomotive)
        {
            if (locomotive.Kind != WagonKind.Locomotive) throw new ArgumentException("Head must be a locomotive.");
            if (_chain.Head != null) throw new InvalidOperationException("Locomotive already set.");
            _chain.AddFirst(locomotive);
        }

        public DLNode<Wagon> AddWagon(Wagon wagon) => _chain.AddLast(wagon); // O(1)

        /// <summary>Inserts so that the wagon ends up at <paramref name="wagonIndex"/> (0 = right behind the locomotive). O(n) walk + O(1) link.</summary>
        public DLNode<Wagon> InsertWagon(int wagonIndex, Wagon wagon)
        {
            if (wagonIndex < 0) wagonIndex = 0;
            if (wagonIndex >= WagonCount) return _chain.AddLast(wagon);
            return _chain.InsertAfter(_chain.NodeAt(wagonIndex), wagon); // chain index wagonIndex = wagon before
        }

        public int IndexOf(Wagon wagon)
        {
            int i = -1;
            for (var n = _chain.Head; n != null; n = n.Next, i++)
                if (n.Value == wagon) return i;
            return -1;
        }

        public DLNode<Wagon> FindNode(Wagon wagon)
        {
            for (var n = _chain.Head; n != null; n = n.Next)
                if (n.Value == wagon) return n;
            return null;
        }

        public bool RemoveWagon(Wagon wagon)
        {
            var node = FindNode(wagon);
            if (node == null || node == _chain.Head) return false;
            _chain.Remove(node);
            return true;
        }

        /// <summary>wagonIndex 0 = first wagon behind the locomotive.</summary>
        public Wagon WagonAt(int wagonIndex) => _chain.NodeAt(wagonIndex + 1).Value;

        /// <summary>Breakaway: everything behind <paramref name="node"/> leaves the train.</summary>
        public DoublyLinkedList<Wagon> DetachAfter(DLNode<Wagon> node) => _chain.SplitAfter(node);

        /// <summary>Keeps the first <paramref name="attachedWagons"/> wagons and detaches the rest.</summary>
        public DoublyLinkedList<Wagon> DetachAfterWagonCount(int attachedWagons)
            => _chain.SplitAfter(_chain.NodeAt(Math.Max(0, Math.Min(attachedWagons, WagonCount))));

        public void Recouple(DoublyLinkedList<Wagon> detached) => _chain.Concat(detached);

        /// <summary>Turntable for the wagons only (the locomotive stays at the head).</summary>
        public void TurnAroundWagons()
        {
            if (WagonCount < 2) return;
            var wagons = _chain.SplitAfter(_chain.Head);
            wagons.Reverse();
            _chain.Concat(wagons);
        }

        /// <summary>Shunting yard: stable merge sort on the linked list. The locomotive stays first.</summary>
        public void AutoArrange(IComparer<Wagon> comparer)
        {
            if (WagonCount < 2) return;
            var wagons = _chain.SplitAfter(_chain.Head);
            Sorts.MergeSort(wagons, comparer);
            _chain.Concat(wagons);
        }

        /// <summary>Rebuilds the wagon order (used by undo). O(n) and allocates nodes: never per frame.</summary>
        public void RestoreOrder(Wagon[] order, int count)
        {
            var loco = _chain.RemoveFirst();
            _chain.Clear();
            _chain.AddFirst(loco);
            for (int i = 0; i < count; i++) _chain.AddLast(order[i]);
        }

        /// <summary>LateUpdate follow logic: each wagon keeps <see cref="Spacing"/> behind the one ahead (uses the Prev link).</summary>
        public void UpdateFollow(float locomotiveDistance) => Follow(_chain, locomotiveDistance, Spacing);

        public static void Follow(DoublyLinkedList<Wagon> chain, float headDistance, float spacing)
        {
            if (chain.Head == null) return;
            chain.Head.Value.Distance = headDistance;
            for (var n = chain.Head.Next; n != null; n = n.Next)
                n.Value.Distance = n.Prev.Value.Distance - spacing;
        }

        public float TotalMass(CargoSpec[] cargo)
        {
            float m = 0f;
            for (var n = _chain.Head; n != null; n = n.Next)
            {
                var w = n.Value;
                m += w.Spec.Mass + w.CargoWeight(cargo) * 0.35f;
                if (w.Passengers != null) m += w.Passengers.Count * 0.08f;
            }
            return m;
        }

        public int Count(WagonKind kind)
        {
            int c = 0;
            for (var n = _chain.Head; n != null; n = n.Next) if (n.Value.Kind == kind) c++;
            return c;
        }

        public int Defense()
        {
            int d = 0;
            for (var n = _chain.Head; n != null; n = n.Next) d += n.Value.Spec.Defense;
            return d;
        }
    }

    /// <summary>Default Auto-Arrange order: passengers up front, cargo in the middle, armour at the back.</summary>
    public sealed class ShuntingComparer : IComparer<Wagon>
    {
        public static readonly ShuntingComparer Instance = new ShuntingComparer();

        private static int Rank(WagonKind k)
        {
            switch (k)
            {
                case WagonKind.Locomotive: return 0;
                case WagonKind.Passenger: return 1;
                case WagonKind.Cargo: return 2;
                default: return 3;
            }
        }

        public int Compare(Wagon x, Wagon y) => Rank(x.Kind).CompareTo(Rank(y.Kind));
    }
}
