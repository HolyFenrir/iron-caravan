using System;

namespace IronCaravan.Collections
{
    /// <summary>
    /// Stack-based object pool: the most recently released object is reused first (cache friendly).
    /// Big-O: Get / Release O(1) amortised.
    /// </summary>
    public sealed class ObjectPool<T> where T : class
    {
        private readonly ArrayStack<T> _free;
        private readonly Func<T> _create;
        private readonly Action<T> _onGet;
        private readonly Action<T> _onRelease;

        public ObjectPool(Func<T> create, Action<T> onGet = null, Action<T> onRelease = null, int capacity = 16)
        {
            _create = create ?? throw new ArgumentNullException(nameof(create));
            _onGet = onGet;
            _onRelease = onRelease;
            _free = new ArrayStack<T>(capacity);
        }

        public int FreeCount => _free.Count;
        public int CreatedCount { get; private set; }

        public void Prewarm(int count)
        {
            for (int i = 0; i < count; i++)
            {
                var item = _create();
                CreatedCount++;
                _onRelease?.Invoke(item);
                _free.Push(item);
            }
        }

        public T Get()
        {
            if (!_free.TryPop(out var item))
            {
                item = _create();
                CreatedCount++;
            }
            _onGet?.Invoke(item);
            return item;
        }

        public void Release(T item)
        {
            if (item == null) return;
            _onRelease?.Invoke(item);
            _free.Push(item);
        }
    }
}
