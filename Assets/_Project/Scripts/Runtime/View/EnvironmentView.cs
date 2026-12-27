using System.Collections.Generic;
using IronCaravan.Runtime.Data;
using IronCaravan.Simulation;
using UnityEngine;

namespace IronCaravan.Runtime
{
    /// <summary>
    /// Scenery of the steppe: trees, grass, mesas, telegraph poles, villages and one landmark per region.
    /// Everything is merged into one mesh per map cell, so thousands of props cost a few draw calls.
    /// </summary>
    public sealed class EnvironmentView : MonoBehaviour
    {
        private const float CellSize = 110f;
        private const int Wood = 0, Leaf = 1, Pine = 2, Grass = 3, Rock = 4, Sand = 5, Wall = 6, Roof = 7, Wheat = 8, Field = 9, Salt = 10, Water = 11, Red = 12, Kinds = 13;

        private readonly Dictionary<Vector2Int, BoxMeshBuilder> _cells = new Dictionary<Vector2Int, BoxMeshBuilder>();
        private WorldView _world;
        private CaravanGame _game;
        private System.Random _rng;
        private static readonly Vector3 LakeOffset = new Vector3(-48f, 0f, 30f);
        private readonly List<Vector3> _blocked = new List<Vector3>(); // x, z, radius

        public void Build(GameDirector director, WorldView world)
        {
            _world = world;
            _game = director.Game;
            _rng = new System.Random(director.Config.Seed + 5);

            BlockLandmarks();
            SandPatches(90);
            for (int s = 0; s < _game.Stations.Length; s++) Region(s);
            TelegraphLines();
            Mesas(46);
            Trees(520);
            Scatter(1900);

            var t = director.Config.Theme;
            var materials = new Material[Kinds];
            materials[Wood] = t.sleeper; materials[Leaf] = t.foliage; materials[Pine] = t.pine; materials[Grass] = t.dryGrass;
            materials[Rock] = t.rock; materials[Sand] = t.sandDark; materials[Wall] = t.stationWall; materials[Roof] = t.redRock;
            materials[Wheat] = t.wheat; materials[Field] = t.field; materials[Salt] = t.salt; materials[Water] = t.water; materials[Red] = t.redRock;
            var root = new GameObject("Environment").transform;
            root.SetParent(transform, false);
            foreach (var cell in _cells)
            {
                var go = new GameObject("Cell_" + cell.Key.x + "_" + cell.Key.y);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = cell.Value.Build(go.name);
                go.AddComponent<MeshRenderer>().sharedMaterials = materials;
            }
            _cells.Clear();
        }

        // ------------------------------------------------------------------ helpers

        private float R(float min, float max) => Mathf.Lerp(min, max, (float)_rng.NextDouble());

        private BoxMeshBuilder At(Vector3 p)
        {
            var key = new Vector2Int(Mathf.FloorToInt(p.x / CellSize), Mathf.FloorToInt(p.z / CellSize));
            if (!_cells.TryGetValue(key, out var b)) _cells[key] = b = new BoxMeshBuilder(Kinds);
            return b;
        }

        private Vector3 RandomPoint(float margin)
        {
            var b = _world.Bounds;
            return new Vector3(R(b.xMin - margin, b.xMax + margin), 0f, R(b.yMin - margin, b.yMax + margin));
        }

        /// <summary>Free space around a point: rails, stations, the salt lake and the canyon are all off limits.</summary>
        private float Clearance(Vector3 p)
        {
            float free = _world.DistanceToNearestLine(p.x, p.z);
            foreach (var c in _blocked) free = Mathf.Min(free, Vector2.Distance(new Vector2(p.x, p.z), new Vector2(c.x, c.y)) - c.z);
            return free;
        }

        private void BlockLandmarks()
        {
            for (int s = 0; s < _game.Stations.Length; s++)
            {
                if (!_game.Stations[s].Spec.Id.Contains("tuzgolu")) continue;
                Vector3 lake = _world.StationPosition(s) + LakeOffset;
                _blocked.Add(new Vector3(lake.x, lake.z, 47f));
            }
            if (_game.CanyonLine < 0) return;
            var edge = _game.Network.Edge(_game.CanyonLine);
            Vector3 a = _world.StationPosition(edge.A), b = _world.StationPosition(edge.B);
            Vector3 along = Vector3.Cross(Vector3.up, (b - a).normalized);
            for (float d = -110f; d <= 110f; d += 10f)
            {
                Vector3 p = (a + b) * 0.5f + along * d;
                _blocked.Add(new Vector3(p.x, p.z, 9f));
            }
        }

        // ------------------------------------------------------------------ props

        private void Poplar(Vector3 p, float h)
        {
            var b = At(p);
            b.AddFrustum(p, 0.16f, 0.12f, h * 0.25f, 5, Wood);
            b.AddFrustum(p + Vector3.up * h * 0.18f, h * 0.08f, h * 0.14f, h * 0.35f, 7, Leaf, R(0f, 1f));
            b.AddFrustum(p + Vector3.up * h * 0.53f, h * 0.14f, 0f, h * 0.47f, 7, Leaf, R(0f, 1f));
        }

        private void PineTree(Vector3 p, float h)
        {
            var b = At(p);
            b.AddFrustum(p, 0.2f, 0.15f, h * 0.25f, 5, Wood);
            for (int i = 0; i < 3; i++)
                b.AddFrustum(p + Vector3.up * h * (0.2f + i * 0.22f), h * (0.28f - i * 0.07f), 0f, h * 0.36f, 7, Pine, R(0f, 1f));
        }

        private void Bush(Vector3 p, float r, int kind)
        {
            var b = At(p);
            float yaw = R(0f, 6f);
            b.AddFrustum(p, r * 0.7f, r, r * 0.55f, 6, kind, yaw);
            b.AddFrustum(p + Vector3.up * r * 0.55f, r, r * 0.35f, r * 0.55f, 6, kind, yaw);
        }

        private void GrassTuft(Vector3 p)
        {
            var b = At(p);
            for (int i = 0; i < 3; i++)
                b.AddFrustum(p + new Vector3(R(-0.35f, 0.35f), 0f, R(-0.35f, 0.35f)), 0.12f, 0f, R(0.4f, 0.9f), 3, Grass, R(0f, 6f));
        }

        private void House(Vector3 p)
        {
            var rot = Quaternion.Euler(0f, _rng.Next(4) * 90f + R(-8f, 8f), 0f);
            float w = R(2.6f, 4.2f), d = R(2.4f, 3.4f), h = R(1.8f, 2.8f);
            var b = At(p);
            b.AddBox(p + Vector3.up * h * 0.5f, new Vector3(w, h, d), Wall, rot);
            float roof = d * 0.78f; // a box turned 45 degrees makes the gable
            b.AddBox(p + Vector3.up * h, new Vector3(w + 0.4f, roof, roof), Roof, rot * Quaternion.Euler(45f, 0f, 0f));
            b.AddBox(p + rot * new Vector3(0f, 0.7f, -d * 0.5f), new Vector3(0.7f, 1.4f, 0.1f), Wood, rot);
            b.AddBox(p + rot * new Vector3(w * 0.3f, h + roof * 0.6f, 0.3f), new Vector3(0.35f, 1.1f, 0.35f), Rock, rot);
        }

        private void Mesa(Vector3 p, float r, float h, int kind)
        {
            var b = At(p);
            float yaw = R(0f, 6f);
            int sides = _rng.Next(7, 11);
            b.AddFrustum(p, r, r * 0.84f, h * 0.4f, sides, kind, yaw);
            b.AddFrustum(p + Vector3.up * h * 0.4f, r * 0.76f, r * 0.68f, h * 0.35f, sides, Rock, yaw + 0.2f);
            b.AddFrustum(p + Vector3.up * h * 0.75f, r * 0.6f, r * 0.5f, h * 0.25f, sides, kind, yaw + 0.4f);
        }

        /// <summary>Crop rows; anything too close to the rails is left out.</summary>
        private void Crop(Vector3 center, float width, float depth, int kind, float height)
        {
            var rot = Quaternion.Euler(0f, R(0f, 90f), 0f);
            for (float z = -depth * 0.5f; z < depth * 0.5f; z += 1.3f)
            for (float x = -width * 0.5f; x < width * 0.5f; x += 4f)
            {
                var p = center + rot * new Vector3(x, height * 0.5f, z);
                if (Clearance(p) < 5f) continue;
                At(p).AddBox(p, new Vector3(3.9f, height * R(0.85f, 1.1f), 0.8f), kind, rot);
            }
        }

        private void Windmill(Vector3 p)
        {
            var b = At(p);
            b.AddFrustum(p, 2.2f, 1.5f, 6.5f, 8, Wall);
            b.AddFrustum(p + Vector3.up * 6.5f, 1.8f, 0f, 1.8f, 8, Roof);
            var facing = Quaternion.Euler(0f, 45f, 0f); // towards the isometric camera
            for (int i = 0; i < 4; i++)
            {
                var blade = facing * Quaternion.Euler(0f, 0f, 20f + i * 90f);
                b.AddBox(p + Vector3.up * 6.3f + facing * new Vector3(0f, 0f, -1.9f) + blade * new Vector3(0f, 2.2f, 0f), new Vector3(0.8f, 4f, 0.08f), Salt, blade);
            }
        }

        // ------------------------------------------------------------------ placement

        private void SandPatches(int count)
        {
            for (int i = 0; i < count; i++)
            {
                var p = RandomPoint(120f);
                At(p).AddFrustum(p, R(8f, 26f), R(6f, 8f), 0.012f, 12, Sand, R(0f, 6f));
            }
        }

        private void Region(int station)
        {
            Vector3 c = _world.StationPosition(station);
            string id = _game.Stations[station].Spec.Id;

            int houses = id.Contains("demirhisar") || id.Contains("altinova") ? 26 : 14;
            var placed = new List<Vector3>();
            for (int tries = 0; tries < 400 && placed.Count < houses; tries++)
            {
                float a = R(0f, 2f * Mathf.PI), r = R(18f, 48f);
                var p = c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                if (Clearance(p) < 6f || Vector3.Distance(p, _world.StationSpot(station)) < 12f) continue;
                if (placed.Exists(q => Vector3.Distance(p, q) < 6f)) continue;
                placed.Add(p);
                House(p);
            }

            if (id.Contains("tuzgolu"))
            {
                var lake = c + LakeOffset;
                At(lake).AddFrustum(lake, 46f, 45f, 0.03f, 28, Salt);
                At(lake).AddFrustum(lake, 31f, 30.5f, 0.04f, 24, Water);
                for (int i = 0; i < 16; i++)
                {
                    float a = R(0f, 6.28f);
                    var p = lake + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * R(33f, 43f);
                    if (_world.DistanceToNearestLine(p.x, p.z) > 5f) At(p).AddFrustum(p, R(1f, 2f), 0f, R(0.9f, 1.8f), 9, Salt);
                }
            }
            else if (id.Contains("bozkir"))
            {
                Crop(c + new Vector3(42f, 0f, 24f), 46f, 32f, Wheat, 0.9f);
                Crop(c + new Vector3(-44f, 0f, 30f), 40f, 30f, Wheat, 0.9f);
                foreach (var o in new[] { new Vector3(20f, 0f, 34f), new Vector3(-20f, 0f, 38f), new Vector3(3f, 0f, 48f) })
                    if (Clearance(c + o) > 6f) Windmill(c + o);
            }
            else if (id.Contains("yesilvadi"))
            {
                Crop(c + new Vector3(38f, 0f, 22f), 44f, 34f, Field, 0.6f);
                Crop(c + new Vector3(24f, 0f, -36f), 44f, 28f, Field, 0.6f);
                Grove(c, 90, 18f, 85f, true);
            }
            else if (id.Contains("kizilkaya"))
            {
                for (int i = 0; i < 26; i++) TryMesa(c + new Vector3(R(-90f, 90f), 0f, R(-90f, 90f)), R(5f, 14f), R(5f, 13f), Red);
            }
            else if (id.Contains("kanyonagzi") || id.Contains("altinova"))
            {
                for (int i = 0; i < 12; i++) TryMesa(c + new Vector3(R(-80f, 80f), 0f, R(-80f, 80f)), R(5f, 11f), R(4f, 10f), Red);
            }
            else if (id.Contains("kervansaray")) Grove(c, 40, 16f, 60f, false);
        }

        private void Grove(Vector3 c, int count, float min, float max, bool pines)
        {
            for (int i = 0; i < count; i++)
            {
                float a = R(0f, 6.28f), r = R(min, max);
                var p = c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                if (Clearance(p) < 6f) continue;
                if (pines && _rng.Next(2) == 0) PineTree(p, R(4f, 7f)); else Poplar(p, R(5f, 8f));
            }
        }

        private void TelegraphLines()
        {
            var net = _game.Network;
            for (int e = 0; e < net.EdgeCount; e++)
            {
                Vector3 a = _world.StationPosition(net.Edge(e).A), b = _world.StationPosition(net.Edge(e).B);
                Vector3 dir = (b - a).normalized, side = Vector3.Cross(Vector3.up, dir) * 3.6f;
                var rot = Quaternion.LookRotation(dir, Vector3.up);
                const float step = 16f;
                for (float d = 18f; d < Vector3.Distance(a, b) - 18f; d += step)
                {
                    var p = a + dir * d + side;
                    if (Clearance(p) < 2.4f) continue; // would stand on a neighbouring track
                    var m = At(p);
                    m.AddBox(p + Vector3.up * 2.5f, new Vector3(0.18f, 5f, 0.18f), Wood, rot);
                    m.AddBox(p + Vector3.up * 4.6f, new Vector3(1.5f, 0.12f, 0.12f), Wood, rot);
                    if (d + step >= Vector3.Distance(a, b) - 18f || Clearance(p + dir * step) < 2.4f) continue;
                    foreach (float x in new[] { -0.65f, 0.65f })
                        m.AddBox(p + dir * step * 0.5f + rot * new Vector3(x, 4.7f, 0f), new Vector3(0.04f, 0.04f, step), Wood, rot);
                }
            }
        }

        private void TryMesa(Vector3 p, float r, float h, int kind)
        {
            // Keep them low or far enough that they never hide the rails from the isometric camera.
            if (Clearance(p) > r + h * 1.5f + 3f) Mesa(p, r, h, kind);
        }

        private void Mesas(int count)
        {
            for (int i = 0; i < count; i++) TryMesa(RandomPoint(150f), R(8f, 26f), R(5f, 15f), _rng.Next(3) == 0 ? Red : Sand);
        }

        private void Trees(int count)
        {
            for (int i = 0; i < count; i++)
            {
                var p = RandomPoint(80f);
                if (Clearance(p) < 9f) continue;
                if (_rng.Next(3) == 0) PineTree(p, R(3.5f, 6f)); else Poplar(p, R(4f, 7.5f));
            }
        }

        private void Scatter(int count)
        {
            for (int i = 0; i < count; i++)
            {
                var p = RandomPoint(60f);
                if (Clearance(p) < 3f) continue;
                switch (_rng.Next(5))
                {
                    case 0: Bush(p, R(0.5f, 1.1f), Leaf); break;
                    case 1: At(p).AddFrustum(p, R(0.4f, 1f), R(0.1f, 0.4f), R(0.3f, 0.8f), 6, Rock, R(0f, 6f)); break;
                    default: GrassTuft(p); break;
                }
            }
        }
    }
}
