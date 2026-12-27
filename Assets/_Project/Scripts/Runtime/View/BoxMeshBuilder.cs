using System.Collections.Generic;
using UnityEngine;

namespace IronCaravan.Runtime
{
    /// <summary>Tiny procedural mesh builder for boxes, used to batch rails and sleepers into one mesh per line.</summary>
    public sealed class BoxMeshBuilder
    {
        private readonly List<Vector3> _vertices = new List<Vector3>(1024);
        private readonly List<Vector3> _normals = new List<Vector3>(1024);
        private readonly List<int>[] _triangles;

        public BoxMeshBuilder(int submeshes = 1)
        {
            _triangles = new List<int>[submeshes];
            for (int i = 0; i < submeshes; i++) _triangles[i] = new List<int>(1024);
        }

        public void AddBox(Vector3 center, Vector3 size, int submesh = 0, Quaternion? rotation = null)
        {
            var rot = rotation ?? Quaternion.identity;
            Vector3 h = size * 0.5f;
            AddFace(center, rot, Vector3.up, Vector3.right, Vector3.forward, h.y, h.x, h.z, submesh);
            AddFace(center, rot, Vector3.down, Vector3.right, Vector3.back, h.y, h.x, h.z, submesh);
            AddFace(center, rot, Vector3.right, Vector3.back, Vector3.up, h.x, h.z, h.y, submesh);
            AddFace(center, rot, Vector3.left, Vector3.forward, Vector3.up, h.x, h.z, h.y, submesh);
            AddFace(center, rot, Vector3.forward, Vector3.right, Vector3.up, h.z, h.x, h.y, submesh);
            AddFace(center, rot, Vector3.back, Vector3.left, Vector3.up, h.z, h.x, h.y, submesh);
        }

        private void AddFace(Vector3 c, Quaternion rot, Vector3 n, Vector3 u, Vector3 v, float dn, float du, float dv, int submesh)
        {
            // Unity front faces are clockwise: keep v x u pointing along the normal.
            if (Vector3.Dot(Vector3.Cross(v, u), n) < 0f) u = -u;
            int start = _vertices.Count;
            Vector3 center = c + rot * (n * dn);
            Vector3 ru = rot * (u * du), rv = rot * (v * dv), rn = rot * n;
            _vertices.Add(center - ru - rv);
            _vertices.Add(center - ru + rv);
            _vertices.Add(center + ru + rv);
            _vertices.Add(center + ru - rv);
            for (int i = 0; i < 4; i++) _normals.Add(rn);
            var t = _triangles[submesh];
            t.Add(start); t.Add(start + 1); t.Add(start + 2);
            t.Add(start); t.Add(start + 2); t.Add(start + 3);
        }

        /// <summary>A flat-shaded n-sided cone, cylinder or anything between, standing on <paramref name="foot"/>.</summary>
        public void AddFrustum(Vector3 foot, float bottom, float top, float height, int sides, int submesh = 0, float yaw = 0f)
        {
            Vector3 up = Vector3.up * height, peak = foot + up;
            for (int i = 0; i < sides; i++)
            {
                float a = yaw + i * 2f * Mathf.PI / sides, b = yaw + (i + 1) * 2f * Mathf.PI / sides;
                Vector3 da = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), db = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b));
                Vector3 outward = da + db + Vector3.up * 0.01f;
                AddTriangle(foot + da * bottom, peak + da * top, foot + db * bottom, outward, submesh);
                if (top > 0.001f)
                {
                    AddTriangle(peak + da * top, peak + db * top, foot + db * bottom, outward, submesh);
                    AddTriangle(peak, peak + da * top, peak + db * top, Vector3.up, submesh);
                }
            }
        }

        private void AddTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, int submesh)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, outward) < 0f) { (b, c) = (c, b); n = -n; }
            n.Normalize();
            int start = _vertices.Count;
            _vertices.Add(a); _vertices.Add(b); _vertices.Add(c);
            for (int i = 0; i < 3; i++) { _normals.Add(n); _triangles[submesh].Add(start + i); }
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            if (_vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.subMeshCount = _triangles.Length;
            for (int i = 0; i < _triangles.Length; i++) mesh.SetTriangles(_triangles[i], i);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
