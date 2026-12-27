using System;
using IronCaravan.Collections;

namespace IronCaravan.Simulation
{
    public enum TileType : byte { Empty = 0, Rock = 1, Track = 2, Start = 3, End = 4 }

    /// <summary>
    /// The canyon puzzle grid. Connectivity is checked with BFS on a <see cref="RingQueue{T}"/>.
    /// Big-O: Get / Set O(1), IsConnected O(W·H) with preallocated buffers (no GC).
    /// </summary>
    public sealed class TrackGrid
    {
        private readonly TileType[] _tiles;
        private readonly bool[] _visited;
        private readonly int[] _parent;
        private readonly RingQueue<int> _frontier;

        public int Width { get; }
        public int Height { get; }
        public int StartIndex { get; }
        public int EndIndex { get; }
        public int TrackCount { get; private set; }

        public TrackGrid(string[] layout)
        {
            if (layout == null || layout.Length == 0) throw new ArgumentException("Empty layout.");
            Height = layout.Length;
            Width = layout[0].Length;
            _tiles = new TileType[Width * Height];
            _visited = new bool[_tiles.Length];
            _parent = new int[_tiles.Length];
            _frontier = new RingQueue<int>(_tiles.Length);
            StartIndex = EndIndex = -1;

            for (int y = 0; y < Height; y++)
            {
                if (layout[y].Length != Width) throw new ArgumentException("Layout rows must have equal length.");
                for (int x = 0; x < Width; x++)
                {
                    char ch = layout[y][x];
                    int i = y * Width + x;
                    switch (ch)
                    {
                        case '#': _tiles[i] = TileType.Rock; break;
                        case 'S': _tiles[i] = TileType.Start; StartIndex = i; break;
                        case 'E': _tiles[i] = TileType.End; EndIndex = i; break;
                        case '=': _tiles[i] = TileType.Track; TrackCount++; break;
                        default: _tiles[i] = TileType.Empty; break;
                    }
                }
            }
            if (StartIndex < 0 || EndIndex < 0) throw new ArgumentException("Layout needs an S and an E.");
        }

        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
        public TileType Get(int x, int y) => _tiles[y * Width + x];

        internal void Set(int x, int y, TileType t)
        {
            int i = y * Width + x;
            if (_tiles[i] == TileType.Track) TrackCount--;
            _tiles[i] = t;
            if (t == TileType.Track) TrackCount++;
        }

        /// <summary>BFS from S to E over track tiles. Fills <paramref name="pathMask"/> (optional) with the found path.</summary>
        public bool IsConnected(bool[] pathMask = null)
        {
            Array.Clear(_visited, 0, _visited.Length);
            _frontier.Clear();
            if (pathMask != null) Array.Clear(pathMask, 0, pathMask.Length);

            _visited[StartIndex] = true;
            _parent[StartIndex] = -1;
            _frontier.Enqueue(StartIndex);

            while (_frontier.Count > 0)
            {
                int cur = _frontier.Dequeue();
                if (cur == EndIndex)
                {
                    if (pathMask != null)
                        for (int p = cur; p >= 0; p = _parent[p]) pathMask[p] = true;
                    return true;
                }
                int cx = cur % Width, cy = cur / Width;
                TryVisit(cur, cx + 1, cy);
                TryVisit(cur, cx - 1, cy);
                TryVisit(cur, cx, cy + 1);
                TryVisit(cur, cx, cy - 1);
            }
            return false;
        }

        private void TryVisit(int from, int x, int y)
        {
            if (!InBounds(x, y)) return;
            int i = y * Width + x;
            if (_visited[i]) return;
            var t = _tiles[i];
            if (t != TileType.Track && t != TileType.End) return;
            _visited[i] = true;
            _parent[i] = from;
            _frontier.Enqueue(i);
        }

        /// <summary>Order-sensitive hash of the grid, used by tests to check that undo restores the exact state.</summary>
        public ulong StateHash()
        {
            ulong h = 1469598103934665603UL;
            for (int i = 0; i < _tiles.Length; i++) { h ^= (byte)_tiles[i]; h *= 1099511628211UL; }
            return h;
        }
    }

    public sealed class PlaceTrackCommand : IEditorCommand
    {
        private readonly TrackGrid _grid;
        private readonly Wallet _wallet;
        private readonly int _x, _y, _cost;

        public PlaceTrackCommand(TrackGrid grid, Wallet wallet, int x, int y, int cost)
        { _grid = grid; _wallet = wallet; _x = x; _y = y; _cost = cost; }

        public string Label => "Ray döşe";

        public bool Execute()
        {
            if (!_grid.InBounds(_x, _y) || _grid.Get(_x, _y) != TileType.Empty) return false;
            if (_wallet != null && !_wallet.TrySpend(_cost)) return false;
            _grid.Set(_x, _y, TileType.Track);
            return true;
        }

        public void Undo()
        {
            _grid.Set(_x, _y, TileType.Empty);
            _wallet?.Add(_cost);
        }
    }

    public sealed class RemoveTrackCommand : IEditorCommand
    {
        private readonly TrackGrid _grid;
        private readonly Wallet _wallet;
        private readonly int _x, _y, _refund;

        public RemoveTrackCommand(TrackGrid grid, Wallet wallet, int x, int y, int refund)
        { _grid = grid; _wallet = wallet; _x = x; _y = y; _refund = refund; }

        public string Label => "Rayı sök";

        public bool Execute()
        {
            if (!_grid.InBounds(_x, _y) || _grid.Get(_x, _y) != TileType.Track) return false;
            _grid.Set(_x, _y, TileType.Empty);
            _wallet?.Add(_refund);
            return true;
        }

        public void Undo()
        {
            _wallet?.Spend(_refund);
            _grid.Set(_x, _y, TileType.Track);
        }
    }
}
