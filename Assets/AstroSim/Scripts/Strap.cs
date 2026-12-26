using UnityEngine;

namespace AstroSim
{
    /// One belt drawn as a ribbon along a curve that moves between a loose and a fastened shape.
    public class Strap : MonoBehaviour
    {
        public Vector3 a, midLoose, endLoose, midTight, endTight; public Transform tongue; public bool on;
        Mesh mesh; float k = -1; const int N = 20; readonly Vector3[] v = new Vector3[(N + 1) * 4], n = new Vector3[(N + 1) * 4];
        void Awake()
        {
            mesh = new Mesh(); var t = new int[N * 12]; for (int i = 0; i < N; i++) { int b = i * 4, o = i * 12; int[] q = { b, b + 1, b + 5, b, b + 5, b + 4, b + 2, b + 7, b + 3, b + 2, b + 6, b + 7 }; q.CopyTo(t, o); }
            var uv = new Vector2[v.Length]; for (int i = 0; i <= N; i++) for (int j = 0; j < 4; j++) uv[i * 4 + j] = new Vector2(j % 2 * .05f, i * .03f); mesh.vertices = v; mesh.uv = uv; mesh.triangles = t; GetComponent<MeshFilter>().sharedMesh = mesh; Shape(on ? 1 : 0);
        }
        public void Click() { if (on) return; on = true; RocketAudio.Click(); }
        public void Snap(bool s) { on = s; if (mesh) Shape(s ? 1 : 0); }
        void Update() { float w = on ? 1 : 0; if (!Mathf.Approximately(k, w)) { Shape(Mathf.MoveTowards(k, w, Time.deltaTime * 2.6f)); if (k == 1) RocketAudio.Thud(); } }
        void Shape(float s)
        {
            k = s; float e = Mathf.SmoothStep(0, 1, s); Vector3 m = Vector3.Lerp(midLoose, midTight, e), b = Vector3.Lerp(endLoose, endTight, e) + new Vector3(0, .05f, .12f) * Mathf.Sin(e * Mathf.PI);
            for (int i = 0; i <= N; i++)
            {
                float t = i / (float)N; Vector3 p = Vector3.Lerp(Vector3.Lerp(a, m, t), Vector3.Lerp(m, b, t), t), d = (Vector3.Lerp(m, b, t) - Vector3.Lerp(a, m, t)).normalized, nn = Vector3.ProjectOnPlane(new Vector3(0, .35f, 1), d).normalized, w = Vector3.Cross(nn, d) * .024f;
                v[i * 4] = p - w; v[i * 4 + 1] = p + w; v[i * 4 + 2] = p - w - nn * .003f; v[i * 4 + 3] = p + w - nn * .003f; n[i * 4] = n[i * 4 + 1] = nn; n[i * 4 + 2] = n[i * 4 + 3] = -nn;
                if (i == N) { tongue.localPosition = p; tongue.localRotation = Quaternion.LookRotation(d, nn); }
            }
            mesh.vertices = v; mesh.normals = n; mesh.RecalculateBounds();
        }
    }
}
