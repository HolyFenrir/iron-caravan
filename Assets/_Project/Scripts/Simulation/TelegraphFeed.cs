using System;
using IronCaravan.Collections;

namespace IronCaravan.Simulation
{
    /// <summary>
    /// Telegraph messages arrive one by one (FIFO). A small ring buffer keeps the recent history for the HUD.
    /// </summary>
    public sealed class TelegraphFeed
    {
        private readonly RingQueue<string> _pending = new RingQueue<string>(16);
        private readonly RingBuffer<string> _history = new RingBuffer<string>(8);
        private float _timer;

        public float DisplaySeconds = 4.5f;
        public string Current { get; private set; }
        public float CurrentAge { get; private set; }
        public int PendingCount => _pending.Count;
        public RingBuffer<string> History => _history;

        public event Action<string> MessageShown;

        public void Post(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            _pending.Enqueue(message);
        }

        public void Tick(float dt)
        {
            _timer -= dt;
            CurrentAge += dt;
            // Messages queue up: a busy line shortens each message's screen time a little.
            if ((Current == null || _timer <= 0f) && _pending.Count > 0)
            {
                Current = _pending.Dequeue();
                _history.PushBack(Current);
                _timer = _pending.Count > 2 ? DisplaySeconds * 0.6f : DisplaySeconds;
                CurrentAge = 0f;
                MessageShown?.Invoke(Current);
            }
            else if (Current != null && _timer <= -2f)
            {
                Current = null;
            }
        }

        public void Clear()
        {
            _pending.Clear();
            _history.Clear();
            Current = null;
            _timer = 0f;
        }
    }
}
