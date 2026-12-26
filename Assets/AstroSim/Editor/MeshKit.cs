using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AstroSim.EditorTools
{
    /// Small mesh builder. Triangle winding is always fixed from the vertex normals.
    public class MB
    {
        public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<int> t = new List<int>();

        public int V(Vector3 p, Vector3 nn, Vector2 u) { v.Add(p); n.Add(nn); uv.Add(u); return v.Count - 1; }
        public void T(int a, int b, int c)
        {
            Vector3 g = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            if (Vector3.Dot(g, n[a] + n[b] + n[c]) < 0) { t.Add(a); t.Add(c); t.Add(b); } else { t.Add(a); t.Add(b); t.Add(c); }
        }
        public void Q(int a, int b, int c, int d) { T(a, b, c); T(a, c, d); }

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); m.RecalculateTangents(); return m;
        }

        /// Box with rounded edges.
        public MB Box(Vector3 c, Vector3 s, Quaternion r, float bevel = 0.01f, int seg = 2)
        {
            bevel = Mathf.Min(bevel, Mathf.Min(s.x, Mathf.Min(s.y, s.z)) * .49f);
            Vector3 h = s * .5f, inner = h - Vector3.one * bevel;
            int N = seg * 2 + 2;
            for (int f = 0; f < 6; f++)
            {
                int ax = f / 2; float sg = f % 2 == 0 ? 1 : -1; int ay = (ax + 1) % 3, az = (ax + 2) % 3; int b0 = v.Count;
                for (int i = 0; i < N; i++) for (int j = 0; j < N; j++)
                {
                    Vector3 cp = Vector3.zero, d = Vector3.zero; cp[ax] = sg * inner[ax]; d[ax] = 1 * sg;
                    Ed(i, seg, inner[ay], out float py, out float dy); Ed(j, seg, inner[az], out float pz, out float dz);
                    cp[ay] = py; cp[az] = pz; d[ay] = dy; d[az] = dz; d.Normalize();
                    Vector3 p = cp + d * bevel; V(c + r * p, r * d, new Vector2(p[ay], p[az]));
                }
                for (int i = 0; i < N - 1; i++) for (int j = 0; j < N - 1; j++) Q(b0 + i * N + j, b0 + (i + 1) * N + j, b0 + (i + 1) * N + j + 1, b0 + i * N + j + 1);
            }
            return this;
        }
        static void Ed(int i, int seg, float inner, out float p, out float d)
        {
            if (i <= seg) { p = -inner; d = -Mathf.Tan((1 - i / (float)seg) * Mathf.PI / 4); } else { p = inner; d = Mathf.Tan((i - seg - 1) / (float)seg * Mathf.PI / 4); }
        }
        public MB Box(Vector3 c, Vector3 s, float bevel = 0.01f) => Box(c, s, Quaternion.identity, bevel);

        /// Tube through points, with parallel transported frame.
        public MB Tube(IList<Vector3> p, float r, int seg = 10, bool closed = false, bool caps = true)
        {
            int c = p.Count, b0 = v.Count; Vector3 up = Vector3.zero; float len = 0;
            int rings = closed ? c + 1 : c;
            for (int i = 0; i < rings; i++)
            {
                Vector3 a = p[closed ? (i - 1 + c) % c : Mathf.Max(0, i - 1)], b = p[closed ? (i + 1) % c : Mathf.Min(c - 1, i + 1)], o = p[i % c], d = (b - a).normalized;
                if (i == 0) up = Vector3.Cross(d, Mathf.Abs(d.y) < .9f ? Vector3.up : Vector3.right).normalized; else { up = Vector3.ProjectOnPlane(up, d).normalized; len += (o - p[(i - 1) % c]).magnitude; }
                Vector3 s = Vector3.Cross(d, up);
                for (int k = 0; k <= seg; k++) { float a2 = k * 2 * Mathf.PI / seg; Vector3 nn = up * Mathf.Cos(a2) + s * Mathf.Sin(a2); V(o + nn * r, nn, new Vector2(k / (float)seg * r * 6.28f, len)); }
            }
            int w = seg + 1;
            for (int i = 0; i < rings - 1; i++) for (int k = 0; k < seg; k++) Q(b0 + i * w + k, b0 + i * w + k + 1, b0 + (i + 1) * w + k + 1, b0 + (i + 1) * w + k);
            if (!closed && caps) for (int e = 0; e < 2; e++)
            {
                Vector3 o = p[e == 0 ? 0 : c - 1], d = e == 0 ? (p[0] - p[1]).normalized : (p[c - 1] - p[c - 2]).normalized; int ring = b0 + (e == 0 ? 0 : (c - 1) * w), m = V(o, d, Vector2.zero), f = v.Count;
                for (int k = 0; k <= seg; k++) V(v[ring + k], d, Vector2.zero);
                for (int k = 0; k < seg; k++) T(m, f + k, f + k + 1);
            }
            return this;
        }
        public MB Cyl(Vector3 a, Vector3 b, float r, int seg = 12) => Tube(new[] { a, b }, r, seg);

        /// Surface of revolution around the z axis. Points are (radius, z). Sharp corners are kept when the angle is large.
        public MB Lathe(Vector3 o, IList<Vector2> p, int seg = 48, bool inward = false, float uvScale = 1)
        {
            float len = 0;
            for (int i = 0; i < p.Count - 1; i++)
            {
                Vector2 d = p[i + 1] - p[i]; if (d.sqrMagnitude < 1e-10f) continue;
                Vector2 N(int k) { if (k < 0 || k >= p.Count - 1) k = i; Vector2 e = (p[k + 1] - p[k]).normalized; if (Vector2.Dot(e, d.normalized) < .8f) e = d.normalized; Vector2 q = new Vector2(-e.y, e.x); return q; }
                Vector2 n0 = (N(i - 1) + N(i)).normalized, n1 = (N(i) + N(i + 1)).normalized; int b0 = v.Count; float sg = inward ? 1 : -1;
                if (d.y > 0 == false) sg = -sg; if (Mathf.Abs(d.y) < 1e-5f) sg = (inward ? 1 : -1);
                for (int k = 0; k <= seg; k++)
                {
                    float a = k * 2 * Mathf.PI / seg, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
                    V(o + new Vector3(p[i].x * cs, p[i].x * sn, p[i].y), new Vector3(n0.x * cs, n0.x * sn, n0.y) * sg, new Vector2(k / (float)seg * 6.2832f * Mathf.Max(p[i].x, .01f), len) * uvScale);
                    V(o + new Vector3(p[i + 1].x * cs, p[i + 1].x * sn, p[i + 1].y), new Vector3(n1.x * cs, n1.x * sn, n1.y) * sg, new Vector2(k / (float)seg * 6.2832f * Mathf.Max(p[i].x, .01f), len + d.magnitude) * uvScale);
                }
                for (int k = 0; k < seg; k++) Q(b0 + k * 2, b0 + k * 2 + 1, b0 + k * 2 + 3, b0 + k * 2 + 2);
                len += d.magnitude;
            }
            return this;
        }

        /// Polygonises a signed distance function with marching tetrahedra.
        public static Mesh Sdf(string name, Func<Vector3, float> f, Bounds b, float cell)
        {
            int nx = Mathf.CeilToInt(b.size.x / cell) + 1, ny = Mathf.CeilToInt(b.size.y / cell) + 1, nz = Mathf.CeilToInt(b.size.z / cell) + 1;
            var g = new float[nx * ny * nz]; Vector3 o = b.min;
            Vector3 P(int id) => o + new Vector3(id % nx, id / nx % ny, id / (nx * ny)) * cell;
            System.Threading.Tasks.Parallel.For(0, nz, z => { for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++) { int id = x + nx * (y + ny * z); g[id] = f(o + new Vector3(x, y, z) * cell); } });
            var m = new MB(); var edge = new Dictionary<long, int>(); float e = cell * .5f;
            int E(int a, int c)
            {
                if (a > c) { int s = a; a = c; c = s; }
                long key = (long)a << 32 | (uint)c; if (edge.TryGetValue(key, out int r)) return r;
                Vector3 p = Vector3.Lerp(P(a), P(c), Mathf.Clamp(g[a] / (g[a] - g[c]), .02f, .98f));
                Vector3 nn = new Vector3(f(p + Vector3.right * e) - f(p - Vector3.right * e), f(p + Vector3.up * e) - f(p - Vector3.up * e), f(p + Vector3.forward * e) - f(p - Vector3.forward * e)).normalized;
                r = m.V(p, nn, new Vector2(p.x + p.z * .7f, p.y + p.z * .7f)); edge[key] = r; return r;
            }
            int[,] tet = { { 0, 1, 3, 7 }, { 0, 3, 2, 7 }, { 0, 2, 6, 7 }, { 0, 6, 4, 7 }, { 0, 4, 5, 7 }, { 0, 5, 1, 7 } };
            var cn = new int[8]; var ins = new int[4]; var outs = new int[4];
            for (int z = 0; z < nz - 1; z++) for (int y = 0; y < ny - 1; y++) for (int x = 0; x < nx - 1; x++)
            {
                int neg = 0; for (int k = 0; k < 8; k++) { cn[k] = x + (k & 1) + nx * (y + (k >> 1 & 1) + ny * (z + (k >> 2))); if (g[cn[k]] < 0) neg++; }
                if (neg == 0 || neg == 8) continue;
                for (int q = 0; q < 6; q++)
                {
                    int a = 0, c = 0; for (int k = 0; k < 4; k++) { int id = cn[tet[q, k]]; if (g[id] < 0) ins[a++] = id; else outs[c++] = id; }
                    if (a == 1) m.T(E(ins[0], outs[0]), E(ins[0], outs[1]), E(ins[0], outs[2]));
                    else if (a == 3) m.T(E(ins[0], outs[0]), E(ins[1], outs[0]), E(ins[2], outs[0]));
                    else if (a == 2) m.Q(E(ins[0], outs[0]), E(ins[0], outs[1]), E(ins[1], outs[1]), E(ins[1], outs[0]));
                }
            }
            return m.Build(name);
        }
    }

    public static class Sd
    {
        public static float Cap(Vector3 p, Vector3 a, Vector3 b, float ra, float rb) { Vector3 pa = p - a, ba = b - a; float h = Mathf.Clamp01(Vector3.Dot(pa, ba) / ba.sqrMagnitude); return (pa - ba * h).magnitude - Mathf.Lerp(ra, rb, h); }
        public static float Ell(Vector3 p, Vector3 c, Vector3 r) { p -= c; Vector3 q = new Vector3(p.x / r.x, p.y / r.y, p.z / r.z); float k = q.magnitude, k1 = new Vector3(q.x / r.x, q.y / r.y, q.z / r.z).magnitude; return k1 < 1e-5f ? -r.x : k * (k - 1) / k1; }
        public static float Box(Vector3 p, Vector3 c, Vector3 h, float r) { p -= c; Vector3 q = new Vector3(Mathf.Abs(p.x) - h.x + r, Mathf.Abs(p.y) - h.y + r, Mathf.Abs(p.z) - h.z + r); return Vector3.Max(q, Vector3.zero).magnitude + Mathf.Min(Mathf.Max(q.x, Mathf.Max(q.y, q.z)), 0) - r; }
        public static float U(float a, float b, float k) { float h = Mathf.Clamp01(.5f + .5f * (b - a) / k); return Mathf.Lerp(b, a, h) - k * h * (1 - h); }
        /// Limb with fabric folds that get stronger at the joints.
        public static float Limb(Vector3 p, Vector3 a, Vector3 b, float ra, float rb, float folds = .004f)
        {
            Vector3 ba = b - a; float L = ba.magnitude, h = Mathf.Clamp01(Vector3.Dot(p - a, ba) / (L * L)); float joint = Mathf.Pow(Mathf.Abs(h * 2 - 1), 2) * .8f + .2f;
            return Cap(p, a, b, ra, rb) - folds * joint * Mathf.Sin(h * L * 170 + 2.5f * Mathf.Sin(p.x * 23 + p.y * 17 + p.z * 11));
        }
    }
}
