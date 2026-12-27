using IronCaravan.Collections;

namespace IronCaravan.Simulation
{
    /// <summary>One FixedUpdate worth of train state. A plain struct: recording is zero-GC.</summary>
    public struct TrainSnapshot
    {
        public float LocoDistance;
        public float Speed;
        public float DetachedDistance;
        public float DetachedSpeed;
        public int AttachedWagons;
        public float JourneyTime;
    }

    /// <summary>
    /// The Time Compass: records a snapshot every FixedUpdate into a fixed-capacity ring buffer
    /// (50 Hz x 10 s = 500 records). Recording drops the oldest, rewinding takes the newest.
    /// Big-O: Record / TryRewindStep O(1), zero allocation after construction.
    /// </summary>
    public sealed class TimeCompass
    {
        private readonly RingBuffer<TrainSnapshot> _buffer;

        public TimeCompass(int hz = 50, float seconds = 10f)
        {
            Hz = hz;
            _buffer = new RingBuffer<TrainSnapshot>((int)(hz * seconds));
        }

        public int Hz { get; }
        public int Count => _buffer.Count;
        public int Capacity => _buffer.Capacity;
        public float SecondsStored => (float)_buffer.Count / Hz;

        public void Record(in TrainSnapshot snapshot) => _buffer.PushBack(snapshot);

        public bool TryRewindStep(out TrainSnapshot snapshot) => _buffer.TryPopBack(out snapshot);

        public bool TryPeekOldest(out TrainSnapshot snapshot) => _buffer.TryPeekFront(out snapshot);

        public void Clear() => _buffer.Clear();
    }
}
