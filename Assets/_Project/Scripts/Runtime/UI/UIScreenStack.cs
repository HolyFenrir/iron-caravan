using IronCaravan.Collections;

namespace IronCaravan.Runtime
{
    public enum ScreenId { Pause, TrackEditor, Ledger, Help }

    /// <summary>Menu navigation: Back always returns to the previous screen. Backed by our ArrayStack.</summary>
    public sealed class UIScreenStack
    {
        private readonly ArrayStack<ScreenId> _stack = new ArrayStack<ScreenId>(8);

        public int Count => _stack.Count;
        public bool IsEmpty => _stack.IsEmpty;
        public ScreenId Top => _stack.Peek();

        public void Push(ScreenId id)
        {
            if (!_stack.IsEmpty && _stack.Peek() == id) return;
            _stack.Push(id);
        }

        public bool Back() => _stack.TryPop(out _);

        public bool Contains(ScreenId id) => _stack.Contains(id);

        public void Clear() => _stack.Clear();
    }
}
