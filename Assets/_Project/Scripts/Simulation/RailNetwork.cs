using System;
using IronCaravan.Collections;

namespace IronCaravan.Simulation
{
    public sealed class RailEdge
    {
        public int Id;
        public int A, B;
        public float Length;
        public bool Broken;
        public string Name;

        public int Other(int station) => station == A ? B : A;
    }

    /// <summary>Undirected rail graph stored as adjacency lists of edge ids.</summary>
    public sealed class RailNetwork
    {
        private readonly DynamicArray<int>[] _adjacency;
        private readonly DynamicArray<RailEdge> _edges = new DynamicArray<RailEdge>(16);

        public RailNetwork(float[] xs, float[] ys)
        {
            StationCount = xs.Length;
            X = xs;
            Y = ys;
            _adjacency = new DynamicArray<int>[StationCount];
            for (int i = 0; i < StationCount; i++) _adjacency[i] = new DynamicArray<int>(4);
        }

        public int StationCount { get; }
        public float[] X { get; }
        public float[] Y { get; }
        public int EdgeCount => _edges.Count;

        public RailEdge Edge(int id) => _edges[id];
        public DynamicArray<int> EdgesOf(int station) => _adjacency[station];

        public RailEdge AddEdge(int a, int b, string name, bool broken = false)
        {
            float dx = X[a] - X[b], dy = Y[a] - Y[b];
            var e = new RailEdge
            {
                Id = _edges.Count, A = a, B = b, Name = name, Broken = broken,
                Length = (float)Math.Sqrt(dx * dx + dy * dy),
            };
            _edges.Add(e);
            _adjacency[a].Add(e.Id);
            _adjacency[b].Add(e.Id);
            return e;
        }

        public int FindEdge(int a, int b)
        {
            var list = _adjacency[a];
            for (int i = 0; i < list.Count; i++)
            {
                var e = _edges[list[i]];
                if (e.Other(a) == b) return e.Id;
            }
            return -1;
        }

        public float StraightDistance(int a, int b)
        {
            float dx = X[a] - X[b], dy = Y[a] - Y[b];
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        public static RailNetwork FromContent(GameContent content)
        {
            int n = content.Stations.Length;
            var xs = new float[n];
            var ys = new float[n];
            for (int i = 0; i < n; i++) { xs[i] = content.Stations[i].X; ys[i] = content.Stations[i].Y; }
            var net = new RailNetwork(xs, ys);
            foreach (var l in content.Lines) net.AddEdge(l.A, l.B, l.Name, l.StartsBroken);
            return net;
        }
    }

    /// <summary>Salt storms: a per-line intensity. Intensity 3 closes the line.</summary>
    public sealed class Weather
    {
        public const float ClosedIntensity = 3f;
        private readonly float[] _intensity;
        private readonly RailNetwork _net;

        public Weather(RailNetwork net)
        {
            _net = net;
            _intensity = new float[net.EdgeCount];
        }

        public float Intensity(int edge) => _intensity[edge];
        public void SetStorm(int edge, float intensity) => _intensity[edge] = intensity;
        public bool IsStormy(int edge) => _intensity[edge] > 0f;
        public bool IsClosed(int edge) => _net.Edge(edge).Broken || _intensity[edge] >= ClosedIntensity;

        /// <summary>Travel-time multiplier of a line; +∞ when it cannot be used.</summary>
        public float Factor(int edge) => IsClosed(edge) ? float.PositiveInfinity : 1f + _intensity[edge] * 0.75f;

        public void Clear() => Array.Clear(_intensity, 0, _intensity.Length);
    }

    /// <summary>
    /// Route search. BFS (fewest hops, RingQueue) and Dijkstra (fastest, MinHeap with decrease-key)
    /// on preallocated buffers. Big-O: BFS O(V+E), Dijkstra O((V+E) log V).
    /// </summary>
    public sealed class RoutePlanner
    {
        private readonly RailNetwork _net;
        private readonly float[] _dist;
        private readonly int[] _prev;
        private readonly MinHeap<int, float> _open;
        private readonly RingQueue<int> _frontier;

        public RoutePlanner(RailNetwork net)
        {
            _net = net;
            _dist = new float[net.StationCount];
            _prev = new int[net.StationCount];
            _open = new MinHeap<int, float>(net.StationCount);
            _frontier = new RingQueue<int>(net.StationCount);
        }

        public bool FindFastest(int start, int goal, Weather weather, DynamicArray<int> route, out float cost)
        {
            for (int i = 0; i < _dist.Length; i++) { _dist[i] = float.PositiveInfinity; _prev[i] = -1; }
            _open.Clear();
            _dist[start] = 0f;
            _open.Push(start, 0f);

            while (_open.Count > 0)
            {
                int u = _open.Pop();
                if (u == goal) break;
                var edges = _net.EdgesOf(u);
                for (int k = 0; k < edges.Count; k++)
                {
                    var e = _net.Edge(edges[k]);
                    float factor = weather != null ? weather.Factor(e.Id) : (e.Broken ? float.PositiveInfinity : 1f);
                    if (float.IsPositiveInfinity(factor)) continue;
                    int to = e.Other(u);
                    float alt = _dist[u] + e.Length * factor;
                    if (alt >= _dist[to]) continue;
                    _dist[to] = alt;
                    _prev[to] = u;
                    if (!_open.TryUpdatePriority(to, alt))
                        _open.Push(to, alt);
                }
            }

            cost = _dist[goal];
            return Build(start, goal, route);
        }

        public bool FindFewestHops(int start, int goal, Weather weather, DynamicArray<int> route)
        {
            for (int i = 0; i < _prev.Length; i++) { _prev[i] = -1; _dist[i] = float.PositiveInfinity; }
            _frontier.Clear();
            _dist[start] = 0f;
            _frontier.Enqueue(start);
            while (_frontier.Count > 0)
            {
                int u = _frontier.Dequeue();
                if (u == goal) break;
                var edges = _net.EdgesOf(u);
                for (int k = 0; k < edges.Count; k++)
                {
                    var e = _net.Edge(edges[k]);
                    if (weather != null ? weather.IsClosed(e.Id) : e.Broken) continue;
                    int to = e.Other(u);
                    if (!float.IsPositiveInfinity(_dist[to])) continue;
                    _dist[to] = _dist[u] + 1f;
                    _prev[to] = u;
                    _frontier.Enqueue(to);
                }
            }
            return Build(start, goal, route);
        }

        private bool Build(int start, int goal, DynamicArray<int> route)
        {
            route?.Clear();
            if (float.IsPositiveInfinity(_dist[goal])) return false;
            if (route == null) return true;
            for (int s = goal; s != -1; s = _prev[s])
            {
                route.Add(s);
                if (s == start) break;
            }
            route.Reverse();
            return true;
        }
    }

    /// <summary>A polyline through station positions; the train moves along it by distance.</summary>
    public sealed class TrackPath
    {
        private readonly DynamicArray<float> _x = new DynamicArray<float>(8);
        private readonly DynamicArray<float> _y = new DynamicArray<float>(8);
        private readonly DynamicArray<float> _cumulative = new DynamicArray<float>(8);
        private readonly DynamicArray<int> _edges = new DynamicArray<int>(8);

        public float Length { get; private set; }
        public int PointCount => _x.Count;

        /// <summary>Tracks leave the straight line this far from a station centre and curve into the next line.</summary>
        public const float JunctionRadius = 16f;
        public const int CurveSteps = 16;

        /// <summary>
        /// A route becomes straight pieces joined by curves at every station on the way. It ends one junction
        /// radius before the last station: the train parks there, exactly where the next curve begins.
        /// </summary>
        public void Build(RailNetwork net, DynamicArray<int> route)
        {
            _x.Clear(); _y.Clear(); _cumulative.Clear(); _edges.Clear();
            Length = 0f;
            if (route.Count == 0) return;
            AddPoint(net.X[route[0]], net.Y[route[0]], -1);
            for (int i = 1; i < route.Count; i++)
            {
                int from = route[i - 1], at = route[i];
                int edge = net.FindEdge(from, at);
                Towards(net, at, from, out float inX, out float inY);
                AddPoint(inX, inY, edge);
                if (i == route.Count - 1) break;
                int next = net.FindEdge(at, route[i + 1]);
                Towards(net, at, route[i + 1], out float outX, out float outY);
                for (int k = 1; k <= CurveSteps; k++)
                {
                    Curve(inX, inY, net.X[at], net.Y[at], outX, outY, (float)k / CurveSteps, out float px, out float py);
                    AddPoint(px, py, k * 2 <= CurveSteps ? edge : next);
                }
            }
        }

        /// <summary>The point on the line to a neighbour where the junction of a station begins.</summary>
        public static void Towards(RailNetwork net, int station, int neighbour, out float x, out float y)
        {
            float dx = net.X[neighbour] - net.X[station], dy = net.Y[neighbour] - net.Y[station];
            float k = JunctionRadius / (float)Math.Sqrt(dx * dx + dy * dy);
            x = net.X[station] + dx * k;
            y = net.Y[station] + dy * k;
        }

        /// <summary>Quadratic Bezier through a junction; the station centre is the control point.</summary>
        public static void Curve(float ax, float ay, float cx, float cy, float bx, float by, float t, out float x, out float y)
        {
            float u = 1f - t;
            x = u * u * ax + 2f * u * t * cx + t * t * bx;
            y = u * u * ay + 2f * u * t * cy + t * t * by;
        }

        private void AddPoint(float x, float y, int edge)
        {
            if (_x.Count > 0)
            {
                float dx = x - _x[_x.Count - 1], dy = y - _y[_y.Count - 1];
                Length += (float)Math.Sqrt(dx * dx + dy * dy);
                _edges.Add(edge);
            }
            _x.Add(x);
            _y.Add(y);
            _cumulative.Add(Length);
        }

        public float PointX(int i) => _x[i];
        public float PointY(int i) => _y[i];

        /// <summary>Segment (edge) index at a distance. Binary search: O(log n).</summary>
        public int SegmentAt(float d)
        {
            int n = _x.Count;
            if (n < 2) return -1;
            int lo = 0, hi = n - 2;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (_cumulative[mid] <= d) lo = mid; else hi = mid - 1;
            }
            return lo;
        }

        public int EdgeAt(float d)
        {
            int seg = SegmentAt(d);
            return seg < 0 ? -1 : _edges[seg];
        }

        /// <summary>Position and direction at a distance. Distances outside [0, Length] extrapolate the end segments.</summary>
        public void Evaluate(float d, out float x, out float y, out float dirX, out float dirY)
        {
            int n = _x.Count;
            if (n == 0) { x = y = 0f; dirX = 1f; dirY = 0f; return; }
            if (n == 1) { x = _x[0]; y = _y[0]; dirX = 1f; dirY = 0f; return; }

            int seg = SegmentAt(d);
            float x0 = _x[seg], y0 = _y[seg], x1 = _x[seg + 1], y1 = _y[seg + 1];
            float segLen = _cumulative[seg + 1] - _cumulative[seg];
            dirX = segLen > 1e-5f ? (x1 - x0) / segLen : 1f;
            dirY = segLen > 1e-5f ? (y1 - y0) / segLen : 0f;
            float t = d - _cumulative[seg];
            x = x0 + dirX * t;
            y = y0 + dirY * t;
        }
    }
}
