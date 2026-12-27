using System.Collections.Generic;
using IronCaravan.Runtime.Data;
using IronCaravan.Simulation;
using UnityEngine;

namespace IronCaravan.Runtime
{
    /// <summary>
    /// Builds the steppe once (ground, rails, stations, rocks) and reflects world state changes
    /// (storms, the broken canyon line, the planned route) by swapping materials only when a state changes.
    /// </summary>
    public sealed class WorldView : MonoBehaviour
    {
        [SerializeField] private int rockCount = 220;
        [SerializeField] private float railGauge = 1.0f;

        private GameDirector _director;
        private CaravanGame _game;
        private VisualTheme _theme;
        private MeshRenderer[] _railRenderers;
        private GameObject[] _stormClouds;
        private int[] _edgeState;
        private LineRenderer _route;
        private int _routeStamp = -1;
        private GameObject _canyonBridge;
        private Vector3[] _spots;
        private Quaternion[] _spotRotations;
        private List<Vector2>[] _junctionPoints;
        private readonly TrackPath _preview = new TrackPath();
        private MaterialPropertyBlock _mpb;

        public static Vector3 ToWorld(float x, float y, float height = 0f) => new Vector3(x, height, y);

        public Vector3 StationPosition(int station) => ToWorld(_game.Network.X[station], _game.Network.Y[station]);

        public void Build(GameDirector director)
        {
            _director = director;
            _game = director.Game;
            _theme = director.Config.Theme;
            _mpb = new MaterialPropertyBlock();

            BuildJunctionPoints();
            BuildGround();
            BuildRails();
            BuildJunctions();
            BuildStations();
            BuildRocks();
            BuildRouteLine();
            gameObject.AddComponent<EnvironmentView>().Build(director, this);
            RefreshRails();
        }

        private void LateUpdate()
        {
            if (_game == null) return;
            RefreshRails();
            RefreshRoute();
            AnimateClouds();
        }

        // ------------------------------------------------------------------ build

        private void BuildGround()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Steppe";
            ground.transform.SetParent(transform, false);
            ground.transform.localScale = new Vector3(260f, 1f, 260f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = _theme.ground;
            Destroy(ground.GetComponent<Collider>());
        }

        private void BuildRails()
        {
            var net = _game.Network;
            _railRenderers = new MeshRenderer[net.EdgeCount];
            _stormClouds = new GameObject[net.EdgeCount];
            _edgeState = new int[net.EdgeCount];
            for (int i = 0; i < _edgeState.Length; i++) _edgeState[i] = -1;

            for (int e = 0; e < net.EdgeCount; e++)
            {
                var edge = net.Edge(e);
                Vector3 a = StationPosition(edge.A), b = StationPosition(edge.B);
                Vector3 dir = (b - a).normalized;
                float length = Vector3.Distance(a, b);

                var root = new GameObject("Line_" + edge.Name);
                root.transform.SetParent(transform, false);
                root.transform.position = (a + b) * 0.5f;
                root.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

                // Bed + sleepers in one mesh (two submeshes).
                var bed = new BoxMeshBuilder(2);
                // Lines stop where the junction curves take over; a dead end keeps its rails up to the buffer.
                float z0 = -length * 0.5f + (net.EdgesOf(edge.A).Count > 1 ? TrackPath.JunctionRadius : 0f);
                float z1 = length * 0.5f - (net.EdgesOf(edge.B).Count > 1 ? TrackPath.JunctionRadius : 0f);
                float mid = (z0 + z1) * 0.5f, span = z1 - z0;
                bed.AddBox(new Vector3(0f, 0.05f, mid), new Vector3(2.4f, 0.1f, span), 0);
                int sleepers = Mathf.FloorToInt(span / 1.1f);
                for (int s = 0; s < sleepers; s++)
                {
                    float z = z0 + 0.55f + s * 1.1f;
                    bed.AddBox(new Vector3(0f, 0.14f, z), new Vector3(1.8f, 0.08f, 0.32f), 1);
                }
                foreach (float end in new[] { z0, z1 })
                {
                    if (Mathf.Abs(end) < length * 0.5f - 0.01f) continue;
                    bed.AddBox(new Vector3(0f, 0.6f, end), new Vector3(1.9f, 0.35f, 0.4f), 1);
                    foreach (float x in new[] { -0.6f, 0.6f }) bed.AddBox(new Vector3(x, 0.35f, end), new Vector3(0.2f, 0.7f, 0.3f), 1);
                }
                CreateMeshObject(root.transform, "Bed", bed.Build("Bed_" + e), _theme.gravel, _theme.sleeper);

                var rails = new BoxMeshBuilder(1);
                rails.AddBox(new Vector3(-railGauge * 0.5f, 0.24f, mid), new Vector3(0.12f, 0.12f, span));
                rails.AddBox(new Vector3(railGauge * 0.5f, 0.24f, mid), new Vector3(0.12f, 0.12f, span));
                _railRenderers[e] = CreateMeshObject(root.transform, "Rails", rails.Build("Rails_" + e), _theme.rail);

                _stormClouds[e] = BuildStormCloud(root.transform, length, e);

                if (edge.Broken) BuildCanyon(root.transform, length);
            }
        }

        /// <summary>Sample points of every junction curve, per station. Buildings and scenery keep away from them.</summary>
        private void BuildJunctionPoints()
        {
            var net = _game.Network;
            _junctionPoints = new List<Vector2>[net.StationCount];
            for (int s = 0; s < net.StationCount; s++)
            {
                _junctionPoints[s] = new List<Vector2>();
                ForEachCurve(s, (points) => _junctionPoints[s].AddRange(points));
            }
        }

        private void ForEachCurve(int s, System.Action<Vector2[]> action)
        {
            var net = _game.Network;
            var edges = net.EdgesOf(s);
            for (int i = 0; i < edges.Count; i++)
            for (int k = i + 1; k < edges.Count; k++)
            {
                TrackPath.Towards(net, s, net.Edge(edges[i]).Other(s), out float ax, out float ay);
                TrackPath.Towards(net, s, net.Edge(edges[k]).Other(s), out float bx, out float by);
                var points = new Vector2[TrackPath.CurveSteps + 1];
                for (int t = 0; t < points.Length; t++)
                {
                    TrackPath.Curve(ax, ay, net.X[s], net.Y[s], bx, by, (float)t / TrackPath.CurveSteps, out float x, out float y);
                    points[t] = new Vector2(x, y);
                }
                action(points);
            }
        }

        /// <summary>Joins every pair of lines at a station with the same curve that the train follows.</summary>
        private void BuildJunctions()
        {
            for (int s = 0; s < _game.Network.StationCount; s++)
            {
                if (_junctionPoints[s].Count == 0) continue;
                var bed = new BoxMeshBuilder(2);
                var rails = new BoxMeshBuilder(1);
                ForEachCurve(s, points =>
                {
                    float walked = 0f, nextSleeper = 0.55f;
                    for (int i = 0; i < points.Length - 1; i++)
                    {
                        Vector3 a = ToWorld(points[i].x, points[i].y), b = ToWorld(points[i + 1].x, points[i + 1].y);
                        float len = Vector3.Distance(a, b);
                        Vector3 dir = (b - a) / len, mid = (a + b) * 0.5f;
                        var rot = Quaternion.LookRotation(dir, Vector3.up);
                        // A little overlap closes the wedge gaps on the outside of the bend.
                        bed.AddBox(mid + Vector3.up * 0.05f, new Vector3(2.4f, 0.1f, len + 0.35f), 0, rot);
                        foreach (float x in new[] { -railGauge * 0.5f, railGauge * 0.5f })
                            rails.AddBox(mid + rot * new Vector3(x, 0.24f, 0f), new Vector3(0.12f, 0.12f, len + 0.12f), 0, rot);
                        for (; nextSleeper <= walked + len; nextSleeper += 1.1f)
                            bed.AddBox(a + dir * (nextSleeper - walked) + Vector3.up * 0.14f, new Vector3(1.8f, 0.08f, 0.32f), 1, rot);
                        walked += len;
                    }
                });
                var root = new GameObject("Junction_" + _game.Stations[s].Spec.Name).transform;
                root.SetParent(transform, false);
                CreateMeshObject(root, "Bed", bed.Build("JunctionBed_" + s), _theme.gravel, _theme.sleeper);
                CreateMeshObject(root, "Rails", rails.Build("JunctionRails_" + s), _theme.rail);
            }
        }

        /// <summary>
        /// Finds the closest place to the station centre where the whole building, its workshop and the waiting
        /// line fit between the tracks. Places behind the rails (seen from the camera) win, so nothing hides the train.
        /// </summary>
        private void FindStationSpot(int s, out Vector3 position, out Quaternion rotation)
        {
            Vector3 centre = StationPosition(s);
            Vector3 away = new Vector3(1f, 0f, 1f).normalized;
            float best = float.MaxValue;
            position = centre + away * 40f;
            rotation = Quaternion.LookRotation(away, Vector3.up);
            for (float d = 8f; d <= 44f; d += 1f)
            for (int angle = 0; angle < 360; angle += 5)
            {
                var rot = Quaternion.Euler(0f, angle, 0f); // the door (local -z) faces the junction
                Vector3 dir = rot * Vector3.forward;
                float facing = Vector3.Dot(dir, away);
                float score = d + (1f - facing) * 4f + (facing < -0.1f ? 12f : 0f);
                if (score >= best) continue;
                Vector3 p = centre + dir * d;
                bool free = true;
                for (float x = -3.6f; free && x <= 6.4f; x += 1.25f)
                for (float z = -4.6f; free && z <= 2.7f; z += 1.2f)
                {
                    Vector3 q = p + rot * new Vector3(x, 0f, z);
                    free = DistanceToTracks(q.x, q.z) > 2.3f;
                }
                if (!free) continue;
                best = score;
                position = p;
                rotation = rot;
            }
        }

        /// <summary>The station building. Its local -z side is the platform.</summary>
        public Vector3 StationSpot(int station) => _spots[station];

        /// <summary>Where the n-th waiting passenger stands: two rows in front of the building.</summary>
        public Vector3 WaitingSpot(int station, int slot)
            => _spots[station] + _spotRotations[station] * new Vector3(-2.8f + slot / 2 * 0.8f, 0f, -2.9f - slot % 2 * 0.75f);

        private MeshRenderer CreateMeshObject(Transform parent, string name, Mesh mesh, params Material[] materials)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = materials;
            return mr;
        }

        private GameObject BuildStormCloud(Transform parent, float length, int seed)
        {
            var cloud = new GameObject("SaltStorm");
            cloud.transform.SetParent(parent, false);
            var rng = new System.Random(seed * 31 + 7);
            int puffs = Mathf.Clamp(Mathf.RoundToInt(length / 8f), 4, 30);
            for (int i = 0; i < puffs; i++)
            {
                var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(puff.GetComponent<Collider>());
                puff.transform.SetParent(cloud.transform, false);
                float z = Mathf.Lerp(-length * 0.45f, length * 0.45f, (float)rng.NextDouble());
                puff.transform.localPosition = new Vector3((float)rng.NextDouble() * 8f - 4f, 1.5f + (float)rng.NextDouble() * 2f, z);
                float s = 3f + (float)rng.NextDouble() * 4f;
                puff.transform.localScale = new Vector3(s, s * 0.45f, s);
                puff.GetComponent<MeshRenderer>().sharedMaterial = _theme.stormCloud;
            }
            cloud.SetActive(false);
            return cloud;
        }

        private void BuildCanyon(Transform lineRoot, float length)
        {
            // A dark chasm across the line, and a bridge that appears once the player repairs it.
            var chasm = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(chasm.GetComponent<Collider>());
            chasm.name = "Chasm";
            chasm.transform.SetParent(lineRoot, false);
            chasm.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            chasm.transform.localScale = new Vector3(220f, 0.05f, Mathf.Min(14f, length * 0.3f));
            chasm.GetComponent<MeshRenderer>().sharedMaterial = _theme.rock;
            _mpb.SetColor("_BaseColor", new Color(0.12f, 0.08f, 0.07f));
            chasm.GetComponent<MeshRenderer>().SetPropertyBlock(_mpb);

            var bridgeMesh = new BoxMeshBuilder(1);
            float span = Mathf.Min(14f, length * 0.3f) + 2f;
            bridgeMesh.AddBox(new Vector3(-1.5f, 0.3f, 0f), new Vector3(0.25f, 0.6f, span));
            bridgeMesh.AddBox(new Vector3(1.5f, 0.3f, 0f), new Vector3(0.25f, 0.6f, span));
            for (float z = -span * 0.5f; z < span * 0.5f; z += 2f)
            {
                bridgeMesh.AddBox(new Vector3(-1.5f, 0.9f, z), new Vector3(0.18f, 1.2f, 0.18f));
                bridgeMesh.AddBox(new Vector3(1.5f, 0.9f, z), new Vector3(0.18f, 1.2f, 0.18f));
            }
            var bridge = CreateMeshObject(lineRoot, "Bridge", bridgeMesh.Build("Bridge"), _theme.sleeper);
            _canyonBridge = bridge.gameObject;
            _canyonBridge.SetActive(false);
        }

        private void BuildStations()
        {
            var stations = _game.Stations;
            _spots = new Vector3[stations.Length];
            _spotRotations = new Quaternion[stations.Length];
            for (int i = 0; i < stations.Length; i++)
            {
                FindStationSpot(i, out var pos, out var rot);
                _spots[i] = pos;
                _spotRotations[i] = rot;
                var yard = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(yard.GetComponent<Collider>());
                yard.name = "Yard_" + stations[i].Spec.Name;
                yard.transform.SetParent(transform, false);
                yard.transform.position = pos + Vector3.up * 0.02f;
                yard.transform.localScale = new Vector3(15f, 0.03f, 15f);
                yard.GetComponent<MeshRenderer>().sharedMaterial = _theme.platform;

                if (_theme.stationPrefab == null) continue;
                var st = Instantiate(_theme.stationPrefab, transform);
                st.name = "Station_" + stations[i].Spec.Name;
                st.transform.position = pos;
                st.transform.rotation = rot;

                var view = st.GetComponent<StationView>();
                var def = _director.Config.Stations[i];
                if (view != null) view.Setup(def.RoofColor, stations[i].Spec.HasWorkshop);
            }
        }

        private void BuildRocks()
        {
            var rng = new System.Random(_director.Config.Seed);
            var parent = new GameObject("Rocks").transform;
            parent.SetParent(transform, false);
            int placed = 0, attempts = 0;
            while (placed < rockCount && attempts < rockCount * 10)
            {
                attempts++;
                float x = Mathf.Lerp(Bounds.xMin - 60f, Bounds.xMax + 60f, (float)rng.NextDouble());
                float z = Mathf.Lerp(Bounds.yMin - 60f, Bounds.yMax + 60f, (float)rng.NextDouble());
                if (DistanceToNearestLine(x, z) < 7f) continue;

                var rock = GameObject.CreatePrimitive(rng.NextDouble() < 0.6 ? PrimitiveType.Sphere : PrimitiveType.Cube);
                Destroy(rock.GetComponent<Collider>());
                rock.transform.SetParent(parent, false);
                float s = 0.6f + (float)rng.NextDouble() * 2.8f;
                rock.transform.position = new Vector3(x, s * 0.2f, z);
                rock.transform.localScale = new Vector3(s * (0.8f + (float)rng.NextDouble()), s * 0.6f, s);
                rock.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 10f);
                rock.GetComponent<MeshRenderer>().sharedMaterial = _theme.rock;
                placed++;
            }
        }

        /// <summary>The rectangle that holds every station (x, z).</summary>
        public Rect Bounds
        {
            get
            {
                var net = _game.Network;
                return Rect.MinMaxRect(Mathf.Min(net.X), Mathf.Min(net.Y), Mathf.Max(net.X), Mathf.Max(net.Y));
            }
        }

        /// <summary>Free space around a point: tracks, junctions and station buildings.</summary>
        public float DistanceToNearestLine(float x, float z)
        {
            float best = DistanceToTracks(x, z);
            foreach (var spot in _spots) best = Mathf.Min(best, Vector2.Distance(new Vector2(x, z), new Vector2(spot.x, spot.z)) - 6f);
            return best;
        }

        private float DistanceToTracks(float x, float z)
        {
            var net = _game.Network;
            float best = float.MaxValue;
            var p = new Vector2(x, z);
            for (int e = 0; e < net.EdgeCount; e++)
            {
                var edge = net.Edge(e);
                var a = new Vector2(net.X[edge.A], net.Y[edge.A]);
                var b = new Vector2(net.X[edge.B], net.Y[edge.B]);
                var ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            for (int s = 0; s < net.StationCount; s++)
            {
                if (Vector2.Distance(p, new Vector2(net.X[s], net.Y[s])) > TrackPath.JunctionRadius + 30f) continue;
                foreach (var q in _junctionPoints[s]) best = Mathf.Min(best, Vector2.Distance(p, q));
            }
            return best;
        }

        private void BuildRouteLine()
        {
            var go = new GameObject("RoutePreview");
            go.transform.SetParent(transform, false);
            _route = go.AddComponent<LineRenderer>();
            _route.sharedMaterial = _theme.routeLine;
            _route.widthMultiplier = 0.7f;
            _route.numCapVertices = 4;
            _route.numCornerVertices = 4;
            _route.alignment = LineAlignment.TransformZ;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            _route.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _route.positionCount = 0;
        }

        // ------------------------------------------------------------------ refresh

        public void RefreshRails()
        {
            if (_railRenderers == null) return;
            var net = _game.Network;
            for (int e = 0; e < net.EdgeCount; e++)
            {
                int state = net.Edge(e).Broken ? 2 : (_game.Weather.IsStormy(e) ? 1 : 0);
                if (state == _edgeState[e]) continue; // only touch renderers on change
                _edgeState[e] = state;
                _railRenderers[e].sharedMaterial = state == 2 ? _theme.railBroken : state == 1 ? _theme.railStorm : _theme.rail;
                _stormClouds[e].SetActive(state == 1);
                if (e == _game.CanyonLine && _canyonBridge != null) _canyonBridge.SetActive(state != 2);
            }
        }

        private void RefreshRoute()
        {
            var route = _game.PlannedRoute;
            int stamp = _game.Phase == GamePhase.Station ? route.Count * 1000 + _game.Destination * 10 + (int)_game.PlannedCost : -2;
            if (stamp == _routeStamp) return;
            _routeStamp = stamp;

            if (_game.Phase != GamePhase.Station || route.Count < 2)
            {
                _route.positionCount = 0;
                return;
            }
            _preview.Build(_game.Network, route);
            _route.positionCount = _preview.PointCount;
            for (int i = 0; i < _preview.PointCount; i++)
                _route.SetPosition(i, ToWorld(_preview.PointX(i), _preview.PointY(i), 0.45f));
        }

        private void AnimateClouds()
        {
            float t = Time.time;
            for (int e = 0; e < _stormClouds.Length; e++)
            {
                if (!_stormClouds[e].activeSelf) continue;
                var tr = _stormClouds[e].transform;
                tr.localPosition = new Vector3(Mathf.Sin(t * 0.7f + e) * 1.5f, 0f, Mathf.Cos(t * 0.4f + e) * 2f);
            }
        }
    }
}
