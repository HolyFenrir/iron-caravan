using System;
using System.Collections.Generic;
using IronCaravan.Collections;

namespace IronCaravan.Simulation
{
    public sealed class StationState
    {
        public readonly StationSpec Spec;
        public readonly PlatformQueue Platform;
        public readonly int[] BuyPrice;   // what the player pays here
        public readonly int[] SellPrice;  // what the station pays the player
        public readonly int[] Stock;
        public readonly float[] Saturation; // selling a lot lowers the price, it recovers over time
        public readonly float[] Rig;        // Consortium manipulation multiplier
        public bool Visited;

        public StationState(StationSpec spec, int cargoCount, int platformCapacity)
        {
            Spec = spec;
            Platform = new PlatformQueue(platformCapacity);
            BuyPrice = new int[cargoCount];
            SellPrice = new int[cargoCount];
            Stock = new int[cargoCount];
            Saturation = new float[cargoCount];
            Rig = new float[cargoCount];
            for (int i = 0; i < cargoCount; i++) Rig[i] = 1f;
        }

        public bool Produces(int cargo) => Array.IndexOf(Spec.Produces, cargo) >= 0;
        public bool Demands(int cargo) => Array.IndexOf(Spec.Demands, cargo) >= 0;
    }

    public struct MarketRow
    {
        public int CargoIndex;
        public string Name;
        public int BuyPrice;
        public int SellPrice;
        public float Weight;
        public int Rarity;
        public int Stock;
        public int Held;
    }

    public enum MarketColumn { Name, BuyPrice, SellPrice, Weight, Rarity, Held }

    /// <summary>
    /// Market table. Clicking a column runs a stable merge sort, so sorting by Rarity and then by Price
    /// keeps the rarity order inside equal prices (multi-column sorting for free).
    /// Big-O: SortBy O(n log n), Rebuild O(n). Buffers are preallocated.
    /// </summary>
    public sealed class MarketBoard
    {
        private readonly MarketRow[] _rows;
        private readonly MarketRow[] _buffer;
        private readonly IComparer<MarketRow>[] _ascending;
        private readonly IComparer<MarketRow>[] _descending;

        public MarketBoard(int cargoCount)
        {
            _rows = new MarketRow[cargoCount];
            _buffer = new MarketRow[cargoCount];
            int columns = Enum.GetValues(typeof(MarketColumn)).Length;
            _ascending = new IComparer<MarketRow>[columns];
            _descending = new IComparer<MarketRow>[columns];
            for (int i = 0; i < columns; i++)
            {
                _ascending[i] = new RowComparer((MarketColumn)i);
                _descending[i] = Sorts.Descending(_ascending[i]);
            }
        }

        public int Count { get; private set; }
        public MarketColumn SortColumn { get; private set; } = MarketColumn.Name;
        public bool Descending { get; private set; }

        public MarketRow this[int i] => _rows[i];

        /// <summary>Refreshes values in place, keeping the current row order.</summary>
        public void Rebuild(StationState station, CargoSpec[] cargo, Func<int, int> heldUnits)
        {
            if (Count != cargo.Length)
            {
                Count = cargo.Length;
                for (int i = 0; i < Count; i++) _rows[i].CargoIndex = i;
            }
            for (int i = 0; i < Count; i++)
            {
                int c = _rows[i].CargoIndex;
                _rows[i].Name = cargo[c].Name;
                _rows[i].Weight = cargo[c].Weight;
                _rows[i].Rarity = cargo[c].Rarity;
                _rows[i].BuyPrice = station.BuyPrice[c];
                _rows[i].SellPrice = station.SellPrice[c];
                _rows[i].Stock = station.Stock[c];
                _rows[i].Held = heldUnits(c);
            }
        }

        public void SortBy(MarketColumn column)
        {
            Descending = column == SortColumn ? !Descending : column != MarketColumn.Name;
            SortColumn = column;
            Sort();
        }

        public void Sort()
        {
            var cmp = Descending ? _descending[(int)SortColumn] : _ascending[(int)SortColumn];
            Sorts.MergeSort(_rows, Count, _buffer, cmp);
        }

        private sealed class RowComparer : IComparer<MarketRow>
        {
            private readonly MarketColumn _column;
            public RowComparer(MarketColumn column) { _column = column; }

            public int Compare(MarketRow a, MarketRow b)
            {
                switch (_column)
                {
                    case MarketColumn.Name: return string.CompareOrdinal(a.Name, b.Name);
                    case MarketColumn.BuyPrice: return a.BuyPrice.CompareTo(b.BuyPrice);
                    case MarketColumn.SellPrice: return a.SellPrice.CompareTo(b.SellPrice);
                    case MarketColumn.Weight: return a.Weight.CompareTo(b.Weight);
                    case MarketColumn.Rarity: return a.Rarity.CompareTo(b.Rarity);
                    default: return a.Held.CompareTo(b.Held);
                }
            }
        }
    }

    public struct ManifestLine
    {
        public int CargoIndex;
        public string Name;
        public int Units;
    }

    /// <summary>The cargo manifest; new goods are inserted one by one with insertion sort (O(n) on nearly sorted data).</summary>
    public sealed class CargoManifest
    {
        private readonly DynamicArray<ManifestLine> _lines = new DynamicArray<ManifestLine>(8);
        private static readonly IComparer<ManifestLine> ByName = new NameComparer();

        public int Count => _lines.Count;
        public ManifestLine this[int i] => _lines[i];

        public void Rebuild(TrainChain train, CargoSpec[] cargo)
        {
            _lines.Clear();
            for (var n = train.Chain.Head; n != null; n = n.Next)
            {
                var w = n.Value;
                if (w.CargoIndex < 0 || w.CargoUnits == 0) continue;
                int found = -1;
                for (int i = 0; i < _lines.Count; i++)
                    if (_lines[i].CargoIndex == w.CargoIndex) { found = i; break; }
                if (found >= 0)
                {
                    var l = _lines[found];
                    l.Units += w.CargoUnits;
                    _lines[found] = l;
                }
                else
                {
                    Sorts.InsertSorted(_lines, new ManifestLine { CargoIndex = w.CargoIndex, Name = cargo[w.CargoIndex].Name, Units = w.CargoUnits }, ByName);
                }
            }
        }

        private sealed class NameComparer : IComparer<ManifestLine>
        {
            public int Compare(ManifestLine a, ManifestLine b) => string.CompareOrdinal(a.Name, b.Name);
        }
    }

    public struct LeaderboardEntry
    {
        public string Name;
        public int Score;
        public bool IsPlayer;
    }

    /// <summary>10,000+ rival caravans, sorted in place with the hybrid quick sort.</summary>
    public sealed class Leaderboard
    {
        private readonly LeaderboardEntry[] _entries;
        private static readonly IComparer<LeaderboardEntry> ByScoreDesc = new ScoreDesc();

        public Leaderboard(int rivals, GameRandom rng)
        {
            _entries = new LeaderboardEntry[rivals + 1];
            string[] prefixes = { "Demir", "Bozkır", "Kızıl", "Tuz", "Gümüş", "Rüzgâr", "Kara", "Altın" };
            string[] suffixes = { "Kervanı", "Ekspresi", "Hattı", "Yolcusu", "Atı", "Seferi" };
            for (int i = 0; i < rivals; i++)
            {
                float r = rng.Value();
                _entries[i] = new LeaderboardEntry
                {
                    Name = prefixes[rng.Range(0, prefixes.Length)] + " " + suffixes[rng.Range(0, suffixes.Length)] + " #" + (i + 1),
                    Score = (int)(r * r * r * 9000f) + rng.Range(0, 200),
                };
            }
            _entries[rivals] = new LeaderboardEntry { Name = "Nevra Demirci (Sen)", IsPlayer = true };
            Count = _entries.Length;
        }

        public int Count { get; }
        public LeaderboardEntry this[int i] => _entries[i];
        public int PlayerRank { get; private set; }

        public void UpdatePlayer(int score)
        {
            for (int i = 0; i < _entries.Length; i++)
                if (_entries[i].IsPlayer) { _entries[i].Score = score; break; }
            Sorts.QuickSort(_entries, _entries.Length, ByScoreDesc);
            for (int i = 0; i < _entries.Length; i++)
                if (_entries[i].IsPlayer) { PlayerRank = i + 1; break; }
        }

        private sealed class ScoreDesc : IComparer<LeaderboardEntry>
        {
            public int Compare(LeaderboardEntry a, LeaderboardEntry b) => b.Score.CompareTo(a.Score);
        }
    }

    public struct RouteTip
    {
        public int From, To, Cargo;
        public int ProfitPerUnit;
    }

    /// <summary>Top-k most profitable trades via the heap-based partial sort (O(n log k)).</summary>
    public sealed class RouteTips
    {
        private readonly RouteTip[] _all;
        private readonly RouteTip[] _top;
        private static readonly IComparer<RouteTip> ByProfit = new ProfitComparer();

        public RouteTips(int stations, int cargo, int k)
        {
            _all = new RouteTip[stations * stations * cargo];
            _top = new RouteTip[k];
        }

        public int Count { get; private set; }
        public RouteTip this[int i] => _top[i];

        public void Compute(StationState[] stations, int cargoCount)
        {
            int n = 0;
            for (int a = 0; a < stations.Length; a++)
            for (int b = 0; b < stations.Length; b++)
            {
                if (a == b) continue;
                for (int c = 0; c < cargoCount; c++)
                {
                    if (stations[a].Stock[c] <= 0) continue;
                    _all[n++] = new RouteTip { From = a, To = b, Cargo = c, ProfitPerUnit = stations[b].SellPrice[c] - stations[a].BuyPrice[c] };
                }
            }
            Count = Sorts.TopK(_all, n, _top.Length, ByProfit, _top);
        }

        private sealed class ProfitComparer : IComparer<RouteTip>
        {
            public int Compare(RouteTip a, RouteTip b) => a.ProfitPerUnit.CompareTo(b.ProfitPerUnit);
        }
    }
}
