using IronCaravan.Collections;

namespace IronCaravan.Simulation
{
    public enum WorldEventType
    {
        Telegraph,
        BanditAttack,
        StormStart,
        StormEnd,
        ConsortiumRig,
        ConsortiumEnd,
        VipArrival,
    }

    public struct WorldEvent
    {
        public WorldEventType Type;
        public int Target;   // edge, station or wave index depending on the type
        public int Value;    // cargo index / intensity
        public int Token;    // journey number for journey-bound events
        public string Text;
    }

    /// <summary>
    /// Scheduled world events on a min-heap keyed by world time; equal times keep scheduling order.
    /// Big-O: Schedule / TryPopDue O(log n), NextTime O(1).
    /// </summary>
    public sealed class EventScheduler
    {
        private readonly MinHeap<WorldEvent, float> _heap = new MinHeap<WorldEvent, float>(32, trackItems: false);

        public int Count => _heap.Count;
        public float NextTime => _heap.Count > 0 ? _heap.PeekPriority() : float.PositiveInfinity;

        public void Schedule(float time, WorldEvent e) => _heap.Push(e, time);

        public bool TryPopDue(float now, out WorldEvent e)
        {
            if (_heap.Count > 0 && _heap.PeekPriority() <= now)
                return _heap.TryPop(out e, out _);
            e = default;
            return false;
        }

        public void Clear() => _heap.Clear();
    }
}
