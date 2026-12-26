using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace AstroSim.EditorTools
{
    /// Astronauts made from the NASA suit models (public domain, NASA 3D Resources) and CMU motion capture.
    public static partial class Builder
    {
        const string FigDir = "Assets/AstroSim/Figure/"; class Fig { public string[] names; public int[] parent; public Vector3[] pos; public Mesh body, head; public string[] bodyM, headM; public Quaternion[][] q; public Vector3[][] h; public float[] stride; } static Fig fig;
        static string Str(BinaryReader r) => Encoding.ASCII.GetString(r.ReadBytes(r.ReadInt32())); static Vector3 V3(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        static Texture2D FigTex(string n) { var im = (TextureImporter)AssetImporter.GetAtPath(FigDir + n); if (im && im.anisoLevel != 8) { im.anisoLevel = 8; im.SaveAndReimport(); } return AssetDatabase.LoadAssetAtPath<Texture2D>(FigDir + n); }

        static void FigMats()
        {
            if (M.ContainsKey("acesorange") && M["acesorange"]) return; var wv = M["suit"].GetTexture("_NormalMap") as Texture2D;
            var fold = Normal("folds", 1024, 5, (u, v) => { float w = Fbm(u * 5, v * 9, 4); return Mathf.Pow(Mathf.Abs(Fbm(u * 7 + w * 1.6f, v * 13 + w, 4) - .5f) * 2, .6f) * .5f + Fbm(u * 90, v * 90, 2) * .05f; });
            Mat("acesorange", new Color(.86f, .285f, .045f), 0, .26f, fold, 1.5f, .75f); Mat("acesglove", new Color(.7f, .22f, .035f), 0, .3f, wv, 9, .5f); Mat("crewwhite", new Color(.78f, .8f, .82f), 0, .25f, fold, 1.5f, .75f); Mat("crewblue", new Color(.05f, .13f, .33f), 0, .25f, fold, 1.5f, .75f);
            Mat("aceswhite", new Color(.75f, .75f, .73f), 0, .35f, wv, 9, .4f); Mat("acesblue", new Color(.02f, .06f, .24f), 0, .35f, wv, 8, .5f); Mat("acesboot", new Color(.018f, .018f, .02f), 0, .55f, wv, 5, .4f); Mat("acesgrey", new Color(.42f, .42f, .42f), 0, .3f); Mat("acesmetal", new Color(.52f, .53f, .55f), 1, .72f); Mat("acesdark", new Color(.03f, .03f, .034f), 0, .4f); Mat("acesvisor", new Color(.012f, .014f, .02f), .2f, .97f, null, 1, 1, null, null, 1);
            Mat("emusuit", new Color(.8f, .8f, .785f), 0, .24f, fold, .9f, .8f); Mat("emujet", new Color(.72f, .73f, .73f), .1f, .5f); Mat("emugold", new Color(.95f, .6f, .16f), 1, .97f); Mat("emured", new Color(.6f, .02f, .02f), 0, .3f, wv, 6, .5f); Mat("emustrap", new Color(.5f, .2f, .05f), 0, .3f); Emis("emulamp", new Color(1, .93f, .8f), 9000); Mat("emuflag", Color.white, 0, .2f, null, 1, 1, FigTex("flag.png")); Mat("emupanel", Color.white, 0, .4f, null, 1, 1, FigTex("panel.png"));
        }
        static readonly Dictionary<string, string> AM = new Dictionary<string, string> { { "white", "aceswhite" }, { "dark", "acesdark" }, { "metal", "acesmetal" }, { "helmet", "helmet" }, { "visor", "acesvisor" }, { "red", "emured" }, { "orange", "acesorange" }, { "blue", "acesblue" }, { "boot", "acesboot" }, { "grey", "acesgrey" }, { "glove", "acesglove" } }, EM = new Dictionary<string, string> { { "suit", "emusuit" }, { "metal", "acesmetal" }, { "jet", "emujet" }, { "dark", "acesdark" }, { "red", "emured" }, { "panel", "emupanel" }, { "gold", "emugold" }, { "gold2", "emugold" }, { "strap", "emustrap" }, { "lamp", "emulamp" }, { "flag", "emuflag" } };

        class Acc { public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<BoneWeight> w = new List<BoneWeight>(); public SortedDictionary<string, List<int>> t = new SortedDictionary<string, List<int>>(); }
        static Mesh Bake(Acc a, string name, Matrix4x4[] bind, out string[] mats)
        {
            var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 }; m.SetVertices(a.v); m.SetNormals(a.n); m.SetUVs(0, a.uv); mats = new string[a.t.Count]; m.subMeshCount = a.t.Count; int i = 0; foreach (var k in a.t) { mats[i] = k.Key; m.SetTriangles(k.Value, i++); } if (bind != null) { m.boneWeights = a.w.ToArray(); m.bindposes = bind; } m.RecalculateTangents(); m.RecalculateBounds(); return Save(m, "M_" + name + ".asset");
        }
        static Vector2 BoxUv(Vector3 p, Vector3 n) { n = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z)); return n.x > n.y && n.x > n.z ? new Vector2(p.z, p.y) : n.y > n.z ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y); }

        static Fig Aces()
        {
            if (fig != null && fig.body) return fig; var f = new Fig(); using (var r = new BinaryReader(File.OpenRead(FigDir + "aces.bytes")))
            {
                int n = r.ReadInt32(); f.names = new string[n]; f.parent = new int[n]; f.pos = new Vector3[n]; for (int i = 0; i < n; i++) { f.names[i] = Str(r); f.parent[i] = r.ReadInt32(); f.pos[i] = V3(r); }
                var A = new[] { new Acc(), new Acc() }; int parts = r.ReadInt32(); for (int p = 0; p < parts; p++)
                {
                    string mat = Str(r); var a = A[r.ReadInt32()]; int nv = r.ReadInt32(), nf = r.ReadInt32(), k0 = a.v.Count; var vs = new Vector3[nv]; for (int i = 0; i < nv; i++) vs[i] = V3(r); for (int i = 0; i < nv; i++) { var q = -V3(r); a.v.Add(vs[i]); a.n.Add(q); a.uv.Add(BoxUv(vs[i], q)); }
                    var ix = new int[nv * 4]; for (int i = 0; i < ix.Length; i++) ix[i] = r.ReadInt32(); for (int i = 0; i < nv; i++) a.w.Add(new BoneWeight { boneIndex0 = ix[i * 4], boneIndex1 = ix[i * 4 + 1], boneIndex2 = ix[i * 4 + 2], boneIndex3 = ix[i * 4 + 3], weight0 = r.ReadSingle(), weight1 = r.ReadSingle(), weight2 = r.ReadSingle(), weight3 = r.ReadSingle() });
                    if (!a.t.TryGetValue(mat, out var tl)) a.t[mat] = tl = new List<int>(); Tris(r, nf, k0, a, tl);
                }
                var bind = new Matrix4x4[n]; for (int i = 0; i < n; i++) bind[i] = Matrix4x4.Translate(-f.pos[i]); f.body = Bake(A[0], "FigBody", bind, out f.bodyM); f.head = Bake(A[1], "FigHead", bind, out f.headM);
                int c = r.ReadInt32(); f.q = new Quaternion[c][]; f.h = new Vector3[c][]; f.stride = new float[c]; for (int k = 0; k < c; k++) { int m = r.ReadInt32(); f.stride[k] = r.ReadSingle() * r.ReadSingle(); f.q[k] = new Quaternion[m * n]; for (int i = 0; i < m * n; i++) f.q[k][i] = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); f.h[k] = new Vector3[m]; for (int i = 0; i < m; i++) f.h[k][i] = V3(r); }
            }
            return fig = f;
        }
        /// Reads triangles and turns each one so that it faces the way its normals point.
        static void Tris(BinaryReader r, int nf, int k0, Acc a, List<int> t) { for (int i = 0; i < nf; i++) { int x = k0 + r.ReadInt32(), y = k0 + r.ReadInt32(), z = k0 + r.ReadInt32(); if (Vector3.Dot(Vector3.Cross(a.v[y] - a.v[x], a.v[z] - a.v[x]), a.n[x] + a.n[y] + a.n[z]) < 0) { int s = y; y = z; z = s; } t.Add(x); t.Add(y); t.Add(z); } }

        static Figure Astro(string name, Transform parent, string cloth, bool caseInHand)
        {
            FigMats(); var f = Aces(); var root = new GameObject(name).transform; root.SetParent(parent, false); var fg = root.gameObject.AddComponent<Figure>(); int n = f.names.Length; var b = new Transform[n]; for (int i = 0; i < n; i++) { b[i] = new GameObject(f.names[i]).transform; b[i].SetParent(f.parent[i] < 0 ? root : b[f.parent[i]], false); b[i].localPosition = f.parent[i] < 0 ? f.pos[i] : f.pos[i] - f.pos[f.parent[i]]; }
            SkinnedMeshRenderer Sk(string nm, Mesh m, string[] ms) { var g = new GameObject(name + " " + nm); g.transform.SetParent(root, false); var s = g.AddComponent<SkinnedMeshRenderer>(); s.sharedMesh = m; s.bones = b; s.rootBone = b[0]; var q = new Material[ms.Length]; for (int i = 0; i < q.Length; i++) q[i] = M[cloth == "moon" && (ms[i] == "orange" || ms[i] == "white") ? "emusuit" : cloth == "moon" && ms[i] == "blue" ? "emured" : cloth == "moon" && ms[i] == "visor" ? "emugold" : cloth == "moon" && (ms[i] == "glove" || ms[i] == "boot") ? "acesgrey" : ms[i] == "orange" && cloth == "vest" ? "crewblue" : ms[i] == "glove" && cloth == "vest" ? "aceswhite" : AM[ms[i]]]; s.sharedMaterials = q; s.localBounds = new Bounds(Vector3.zero, Vector3.one * 2.6f); s.quality = SkinQuality.Bone4; s.updateWhenOffscreen = false; return s; }
            Sk("suit", f.body, f.bodyM); fg.head = new Renderer[] { Sk("helmet", f.head, f.headM) }; fg.bones = b; fg.rest = f.pos; fg.body = b[2]; fg.walkQ = f.q[0]; fg.runQ = f.q[1]; fg.walkH = f.h[0]; fg.runH = f.h[1]; fg.walkStride = f.stride[0]; fg.runStride = f.stride[1];
            if (caseInHand)
            {
                var hold = new GameObject("Case grip").transform; hold.SetParent(b[Figure.HandL], false); var q = Quaternion.Inverse(Quaternion.FromToRotation(new Vector3(.015f, -.125f, .095f), Vector3.down)); hold.localRotation = q; hold.localPosition = q * new Vector3(0, -.1f, 0); fg.grip = hold;
                var c = new MB(); c.Box(new Vector3(0, -.19f, 0), new Vector3(.13f, .24f, .34f), Quaternion.identity, .025f, 3); Obj(name + " case", hold, c, "aceswhite"); var h = new MB(); h.Tube(new[] { new Vector3(0, -.07f, -.07f), new Vector3(0, -.015f, -.06f), new Vector3(0, -.008f, 0), new Vector3(0, -.015f, .06f), new Vector3(0, -.07f, .07f) }, .011f, 8); foreach (float z in new[] { -.1f, .1f }) h.Box(new Vector3(0, -.19f, z), new Vector3(.136f, .246f, .022f), .004f); Obj(name + " case handle", hold, h, "rubber");
            }
            return fg;
        }
        /// The spacewalk suit with its jetpack, already in the flying pose.
        static Figure Emu(string name)
        {
            FigMats(); var a = new Acc(); using (var r = new BinaryReader(File.OpenRead(FigDir + "emu.bytes"))) { int parts = r.ReadInt32(); for (int p = 0; p < parts; p++) { string mat = Str(r); int nv = r.ReadInt32(), nf = r.ReadInt32(), k0 = a.v.Count; for (int i = 0; i < nv; i++) a.v.Add(V3(r)); for (int i = 0; i < nv; i++) a.n.Add(-V3(r)); for (int i = 0; i < nv; i++) a.uv.Add(new Vector2(r.ReadSingle(), r.ReadSingle())); if (!a.t.TryGetValue(mat, out var tl)) a.t[mat] = tl = new List<int>(); Tris(r, nf, k0, a, tl); } }
            var m = Bake(a, "Emu", null, out var ms); var root = new GameObject(name); var g = new GameObject(name + " suit"); g.transform.SetParent(root.transform, false); g.AddComponent<MeshFilter>().sharedMesh = m; var mr = g.AddComponent<MeshRenderer>(); var q = new Material[ms.Length]; for (int i = 0; i < q.Length; i++) q[i] = M[EM[ms[i]]]; mr.sharedMaterials = q; var fg = root.AddComponent<Figure>(); fg.body = root.transform; fg.head = new Renderer[] { mr }; fg.bones = new Transform[0]; return fg;
        }

        // ---------- cutting doorways ----------
        /// Removes every bit of a mesh inside the boxes, splitting triangles so the cut follows the box.
        static MB Cut(MB m, Bounds[] boxes, float size)
        {
            var o = new MB(); var old = m.t; bool In(Vector3 p) { foreach (var b in boxes) if (b.Contains(p)) return true; return false; } bool Near(Vector3 a, Vector3 b, Vector3 c) { var q = new Bounds(a, Vector3.zero); q.Encapsulate(b); q.Encapsulate(c); foreach (var x in boxes) if (x.Intersects(q)) return true; return false; }
            var map = new Dictionary<int, int>(); int Keep(int i) { if (!map.TryGetValue(i, out int k)) map[i] = k = o.V(m.v[i], m.n[i], m.uv[i]); return k; }
            void Split(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Vector2 ua, Vector2 ub, Vector2 uc, int d)
            {
                bool ia = In(a), ib = In(b), ic = In(c); if (ia && ib && ic && In((a + b + c) / 3)) return; float l = Mathf.Max((a - b).magnitude, Mathf.Max((b - c).magnitude, (c - a).magnitude));
                if (!Near(a, b, c) || l < size || d > 9) { if (In((a + b + c) / 3)) return; int k = o.V(a, na, ua); o.V(b, nb, ub); o.V(c, nc, uc); o.t.Add(k); o.t.Add(k + 1); o.t.Add(k + 2); return; }
                if ((a - b).magnitude >= l - 1e-6f) { Vector3 e = (a + b) / 2, n = (na + nb).normalized; Vector2 u = (ua + ub) / 2; Split(a, e, c, na, n, nc, ua, u, uc, d + (size > 0 ? 0 : 1)); Split(e, b, c, n, nb, nc, u, ub, uc, d); }
                else if ((b - c).magnitude >= l - 1e-6f) Split(b, c, a, nb, nc, na, ub, uc, ua, d); else Split(c, a, b, nc, na, nb, uc, ua, ub, d);
            }
            for (int i = 0; i < old.Count; i += 3) { int a = old[i], b = old[i + 1], c = old[i + 2]; if (!Near(m.v[a], m.v[b], m.v[c])) { o.t.Add(Keep(a)); o.t.Add(Keep(b)); o.t.Add(Keep(c)); } else Split(m.v[a], m.v[b], m.v[c], m.n[a], m.n[b], m.n[c], m.uv[a], m.uv[b], m.uv[c], 0); }
            return o;
        }
        static Bounds[] Doorways() { var l = new List<Bounds>(); foreach (var b in Vis) { var c = b; c.Expand(.3f); l.Add(c); } l.Add(Bx(-1.05f, 1.05f, -4, -3.1f, 17.1f, 19.2f)); return l.ToArray(); }
    }
}
