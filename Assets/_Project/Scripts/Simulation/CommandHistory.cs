using IronCaravan.Collections;

namespace IronCaravan.Simulation
{
    public interface IEditorCommand
    {
        string Label { get; }
        /// <summary>Returns false when the command could not run (e.g. not enough money); it is then not recorded.</summary>
        bool Execute();
        void Undo();
    }

    /// <summary>
    /// Undo / redo with two stacks and the Command pattern.
    /// Big-O: Do / Undo / Redo O(1) amortised; a new Do clears the redo branch.
    /// </summary>
    public class CommandHistory
    {
        private readonly ArrayStack<IEditorCommand> _undo = new ArrayStack<IEditorCommand>(64);
        private readonly ArrayStack<IEditorCommand> _redo = new ArrayStack<IEditorCommand>(64);

        public int UndoCount => _undo.Count;
        public int RedoCount => _redo.Count;
        public bool CanUndo => _undo.Count > 0;
        public bool CanRedo => _redo.Count > 0;

        public bool Do(IEditorCommand cmd)
        {
            if (!cmd.Execute()) return false;
            _undo.Push(cmd);
            _redo.Clear(); // a new branch began
            return true;
        }

        public bool Undo()
        {
            if (!_undo.TryPop(out var c)) return false;
            c.Undo();
            _redo.Push(c);
            return true;
        }

        public bool Redo()
        {
            if (!_redo.TryPop(out var c)) return false;
            if (!c.Execute())
            {
                _redo.Push(c); // still not possible (e.g. money); keep it for later
                return false;
            }
            _undo.Push(c);
            return true;
        }

        public string PeekUndoLabel() => _undo.TryPeek(out var c) ? c.Label : null;
        public string PeekRedoLabel() => _redo.TryPeek(out var c) ? c.Label : null;

        public void Clear()
        {
            _undo.Clear();
            _redo.Clear();
        }
    }

    /// <summary>Undo / redo while laying track in the canyon.</summary>
    public sealed class TrackEditHistory : CommandHistory { }

    /// <summary>Undo / redo for purchases and shunting at the workshop (the Upgrade phase).</summary>
    public sealed class WorkshopHistory : CommandHistory { }
}
