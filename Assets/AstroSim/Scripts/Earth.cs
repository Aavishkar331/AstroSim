using UnityEngine;

namespace AstroSim
{
    /// Feeds the satellite-map Earth. Launch site is Sriharikota, heading south east, 51 degree orbit.
    public class Earth : MonoBehaviour
    {
        const float Lat = 13.72f, Lon = 80.23f, Az = 140; static Vector3 U, F, S; static bool ready; Camera cam; MeshRenderer mr;
        [System.NonSerialized] public Vector3 sunBase = Quaternion.Euler(34, 118, 0) * Vector3.forward; [System.NonSerialized] public double sunX;
        public static float Exp = 3.3f;
        static void Basis()
        {
            float la = Lat * Mathf.Deg2Rad, lo = Lon * Mathf.Deg2Rad, a = Az * Mathf.Deg2Rad; U = new Vector3(Mathf.Cos(la) * Mathf.Cos(lo), Mathf.Sin(la), Mathf.Cos(la) * Mathf.Sin(lo)); Vector3 N = new Vector3(-Mathf.Sin(la) * Mathf.Cos(lo), Mathf.Cos(la), -Mathf.Sin(la) * Mathf.Sin(lo)), E = new Vector3(-Mathf.Sin(lo), 0, Mathf.Cos(lo));
            F = Mathf.Cos(a) * N + Mathf.Sin(a) * E; S = Mathf.Cos(a + Mathf.PI / 2) * N + Mathf.Sin(a + Mathf.PI / 2) * E; ready = true;
        }
        /// Direction in the launch frame (x right, y up, z downrange) to earth coordinates.
        public static Vector3 ToEarth(Vector3 d) { if (!ready) Basis(); return d.x * S + d.y * U + d.z * F; }
        public static string Place(double x) { if (!ready) Basis(); double t = x / Mission.R; Vector3 e = U * (float)System.Math.Cos(t) + F * (float)System.Math.Sin(t); float la = Mathf.Asin(e.y) * Mathf.Rad2Deg, lo = Mathf.Atan2(e.z, e.x) * Mathf.Rad2Deg; return Mathf.Abs(la).ToString("0") + "\u00b0" + (la >= 0 ? "N " : "S ") + Mathf.Abs(lo).ToString("0") + "\u00b0" + (lo >= 0 ? "E" : "W"); }
        void Start() { mr = GetComponent<MeshRenderer>(); cam = Camera.main; }
        void LateUpdate()
        {
            var m = Mission.I; if (!m || !cam) return; if (!ready) Basis(); double t = m.x / Mission.R; float c = (float)System.Math.Cos(t), s = (float)System.Math.Sin(t);
            float fade = m.phase == Mission.Phase.Entry || m.phase == Mission.Phase.Failed ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(9000, 24000, (float)m.alt)) : Mathf.SmoothStep(0, 1, Mathf.InverseLerp(24000, 55000, (float)m.alt)); mr.enabled = fade > .001f && !(m.chapter == 9); transform.position = cam.transform.position;
            Shader.SetGlobalVector("_ERt", S); Shader.SetGlobalVector("_EUp", U * c + F * s); Shader.SetGlobalVector("_EFw", F * c - U * s); Shader.SetGlobalVector("_SunDir", RenderSettings.sun.transform.forward); Shader.SetGlobalFloat("_AltKm", (float)(m.alt + cam.transform.position.y) / 1000f); Shader.SetGlobalFloat("_Fade", fade); Shader.SetGlobalFloat("_EExp", Exp);
        }
        public void SetSun(Vector3 euler) { sunBase = Quaternion.Euler(euler) * Vector3.forward; sunX = Mission.I.x; RenderSettings.sun.transform.rotation = Quaternion.LookRotation(sunBase); }
        /// The sun is fixed in space, so it rises and sets as the ship goes round.
        public void MoveSun(double x) { float t = (float)((x - sunX) / Mission.R), c = Mathf.Cos(t), s = Mathf.Sin(t); var q = Quaternion.LookRotation(new Vector3(sunBase.x, c * sunBase.y + s * sunBase.z, c * sunBase.z - s * sunBase.y)); if (Quaternion.Angle(q, RenderSettings.sun.transform.rotation) > .25f) RenderSettings.sun.transform.rotation = q; }
    }
}
