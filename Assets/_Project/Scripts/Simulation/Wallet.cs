using System;

namespace IronCaravan.Simulation
{
    public sealed class Wallet
    {
        public Wallet(int money) { Money = money; }

        public int Money { get; private set; }
        public int TotalEarned { get; private set; }

        public event Action<int> Changed;

        public bool CanAfford(int amount) => Money >= amount;

        public bool TrySpend(int amount)
        {
            if (amount < 0 || Money < amount) return false;
            Money -= amount;
            Changed?.Invoke(Money);
            return true;
        }

        /// <summary>Unconditional spend (used by undo paths). Money may go negative only temporarily.</summary>
        public void Spend(int amount)
        {
            Money -= amount;
            Changed?.Invoke(Money);
        }

        public void Add(int amount)
        {
            Money += amount;
            Changed?.Invoke(Money);
        }

        public void Earn(int amount)
        {
            TotalEarned += amount;
            Add(amount);
        }
    }

    /// <summary>Deterministic xorshift RNG so simulations are reproducible in tests.</summary>
    public sealed class GameRandom
    {
        private uint _state;

        public GameRandom(int seed) { _state = (uint)seed * 747796405u + 2891336453u; if (_state == 0) _state = 1; }

        public uint NextUInt()
        {
            uint x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }

        /// <summary>[0, 1)</summary>
        public float Value() => (NextUInt() >> 8) * (1f / 16777216f);

        public float Range(float min, float max) => min + (max - min) * Value();

        /// <summary>[min, max)</summary>
        public int Range(int min, int max) => max <= min ? min : min + (int)(NextUInt() % (uint)(max - min));

        public bool Chance(float p) => Value() < p;
    }
}
