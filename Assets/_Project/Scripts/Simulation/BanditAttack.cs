using IronCaravan.Collections;

namespace IronCaravan.Simulation
{
    public enum AttackResult { None, BanditDefeated, CouplingCut, Repelled }

    /// <summary>
    /// A bandit wave is a FIFO line on the shared <see cref="RingQueue{T}"/>. The rider at the front closes in and
    /// cuts a coupling when its timer runs out; then the next one steps up. A rider shot out of turn gets a "down"
    /// flag and is skipped by Dequeue, exactly like an impatient passenger on the platform.
    /// Big-O: a hit is O(n) in the few riders of a wave, stepping up is O(1). No allocation after construction.
    /// </summary>
    public sealed class BanditAttack
    {
        private const int MaxRiders = 8;

        private sealed class Rider
        {
            public int Id, HitsLeft;
            public bool Down;
        }

        private readonly RingQueue<Rider> _line = new RingQueue<Rider>(MaxRiders);
        private readonly Rider[] _riders = new Rider[MaxRiders]; // reused by every wave
        private int _nextId;
        private float _autoFireTimer;

        public BanditAttack()
        {
            for (int i = 0; i < MaxRiders; i++) _riders[i] = new Rider();
        }

        public bool Active { get; private set; }
        public string WaveName { get; private set; }
        public int Total { get; private set; }
        public int Defeated { get; private set; }
        public int Remaining { get; private set; }
        public int CurrentMaxHits { get; private set; }
        public int CurrentHits => Remaining > 0 ? CurrentMaxHits - _line.Peek().HitsLeft : 0;
        public float Timer { get; private set; }
        public float TimePerBandit { get; private set; }

        public int RiderId(int slot) => Standing(slot).Id;
        public int HitsLeft(int slot) => Standing(slot).HitsLeft;

        public void Start(BanditWaveSpec spec)
        {
            _line.Clear();
            Remaining = Total = System.Math.Min(MaxRiders, spec.Count);
            for (int i = 0; i < Total; i++)
            {
                var r = _riders[i];
                r.Id = ++_nextId;
                r.HitsLeft = spec.HitsPerBandit;
                r.Down = false;
                _line.Enqueue(r);
            }
            WaveName = spec.Name;
            Defeated = 0;
            CurrentMaxHits = spec.HitsPerBandit;
            Timer = TimePerBandit = spec.TimePerBandit;
            Active = true;
        }

        public void Cancel()
        {
            Active = false;
            _line.Clear();
            Remaining = 0;
            CurrentMaxHits = 0;
        }

        /// <param name="targetHit">1-based slot of an aimed hit, 0 for none.</param>
        public AttackResult Tick(float dt, int closestHits, int targetHit, int defense, float timerScale = 1f)
        {
            if (!Active) return AttackResult.None;

            if (defense > 0)
            {
                _autoFireTimer -= dt;
                if (_autoFireTimer <= 0f)
                {
                    closestHits++;
                    _autoFireTimer = 1.8f / defense;
                }
            }

            bool defeated = false;
            if (targetHit > 0 && targetHit <= Remaining) defeated |= Damage(Standing(targetHit - 1), 1);
            if (closestHits > 0 && Remaining > 0) defeated |= Damage(_line.Peek(), closestHits);
            if (Remaining == 0)
            {
                Cancel();
                return AttackResult.Repelled;
            }
            if (defeated) return AttackResult.BanditDefeated;

            Timer -= dt * timerScale;
            if (Timer <= 0f)
            {
                Cancel(); // after a successful cut the rest of the gang rides off with the loot
                return AttackResult.CouplingCut;
            }
            return AttackResult.None;
        }

        /// <summary>The n-th rider still in the saddle, counted from the front of the line.</summary>
        private Rider Standing(int slot)
        {
            for (int i = 0; i < _line.Count; i++)
                if (!_line[i].Down && slot-- == 0) return _line[i];
            throw new System.ArgumentOutOfRangeException(nameof(slot));
        }

        private bool Damage(Rider rider, int hits)
        {
            rider.HitsLeft -= hits;
            if (rider.HitsLeft > 0) return false;
            rider.Down = true;
            Remaining--;
            Defeated++;
            if (_line.Peek() == rider) Timer = TimePerBandit; // the next one steps up
            while (!_line.IsEmpty && _line.Peek().Down) _line.Dequeue();
            return true;
        }
    }
}
