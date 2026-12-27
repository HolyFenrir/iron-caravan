using IronCaravan.Collections;

namespace IronCaravan.Simulation
{
    public sealed class Passenger
    {
        public int Id;
        public string Name;
        public int Destination;
        public int Fare;
        public float Patience;
        public float MaxPatience;
        public bool IsVip;
        public int VipRank;     // lower = more important (governor = 0)
        public bool Cancelled;  // ran out of patience: Dequeue skips them
    }

    /// <summary>
    /// The platform line. Regular passengers wait in a FIFO <see cref="RingQueue{T}"/>;
    /// VIPs jump the line through a <see cref="MinHeap{TItem,TPriority}"/> (rank, then arrival order).
    /// Big-O: Arrive O(1) / O(log v), TryBoardNext amortised O(1) / O(log v), Tick O(n).
    /// </summary>
    public sealed class PlatformQueue
    {
        private readonly RingQueue<Passenger> _line;
        private readonly MinHeap<Passenger, int> _vip;
        private int _cancelledInLine;

        public PlatformQueue(int capacity = 16)
        {
            _line = new RingQueue<Passenger>(capacity);
            _vip = new MinHeap<Passenger, int>(4);
        }

        /// <summary>Waiting passengers, excluding those who already left.</summary>
        public int WaitingCount => _line.Count - _cancelledInLine + _vip.Count;
        public int VipCount => _vip.Count;
        public int LineCount => _line.Count;

        public Passenger LineAt(int index) => _line[index];
        public Passenger VipAt(int index) => _vip.ItemAt(index);

        public void Arrive(Passenger p)
        {
            if (p.IsVip) _vip.Push(p, p.VipRank);
            else _line.Enqueue(p);
        }

        /// <summary>Patience runs down; when it hits zero the passenger gets a cancel flag. Returns how many gave up.</summary>
        public int Tick(float dt)
        {
            int gaveUp = 0;
            for (int i = 0; i < _line.Count; i++)
            {
                var p = _line[i];
                if (p.Cancelled) continue;
                p.Patience -= dt;
                if (p.Patience <= 0f)
                {
                    p.Cancelled = true;
                    _cancelledInLine++;
                    gaveUp++;
                }
            }
            // VIPs wait patiently: the station master keeps them happy.
            DropCancelledAtFront();
            return gaveUp;
        }

        public bool TryBoardNext(out Passenger passenger)
        {
            if (_vip.Count > 0)
            {
                passenger = _vip.Pop();
                return true;
            }
            while (_line.Count > 0)
            {
                var p = _line.Dequeue();
                if (p.Cancelled) { _cancelledInLine--; continue; } // skip the ones who left
                passenger = p;
                return true;
            }
            passenger = null;
            return false;
        }

        public void Clear()
        {
            _line.Clear();
            _vip.Clear();
            _cancelledInLine = 0;
        }

        private void DropCancelledAtFront()
        {
            while (_line.Count > 0 && _line.Peek().Cancelled)
            {
                _line.Dequeue();
                _cancelledInLine--;
            }
        }
    }
}
