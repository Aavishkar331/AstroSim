using System; using System.Collections.Generic;
using UnityEngine;

namespace AstroSim
{
    /// Records the last ascent next to the planned one, so the flight report can show where they parted.
    public static class FlightLog
    {
        [Serializable] public class Data { public List<float> x = new List<float>(), y = new List<float>(), px = new List<float>(), py = new List<float>(), rx = new List<float>(), ry = new List<float>(); public List<int> hit = new List<int>(); public float ap, pe, late, dv, met, accuracy = -1; public string end = ""; }
        static Data d; public static Data D { get { if (d == null) { var s = PlayerPrefs.GetString("astro.flight", ""); d = s == "" ? new Data() : JsonUtility.FromJson<Data>(s); } return d; } }
        static double next;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { d = null; }
        public static void Begin() { d = new Data(); next = 0; Plan(d); }
        public static void Rec(double met, double x, double alt) { if (d == null || met < next) return; next = met + 2; d.x.Add((float)x / 1000); d.y.Add((float)alt / 1000); d.met = (float)met; }
        public static void Ring(Mission m, bool hit) { if (d == null) return; d.rx.Add((float)m.x / 1000); d.ry.Add((float)m.alt / 1000); d.hit.Add(hit ? 1 : 0); }
        public static void End(Mission m, string why, double accel)
        {
            if (d == null) return; d.end = why; d.ap = (float)(m.apogee / 1000); d.pe = (float)(m.perigee / 1000); d.met = (float)m.met;
            if (why == "") { d.accuracy = Mathf.Clamp01(1 - m.orbitError / 300f); d.dv = (float)(Math.Sqrt(m.vx * m.vx + m.vz * m.vz) - Math.Sqrt(Mission.MU / (Mission.R + m.alt))); d.late = d.dv / (float)Math.Max(1, accel); }
            PlayerPrefs.SetString("astro.flight", JsonUtility.ToJson(d)); PlayerPrefs.Save();
        }
        /// Height of the plan above a point on the ground.
        public static float PlanAt(float x) { var q = D; for (int i = 1; i < q.px.Count; i++) if (q.px[i] >= x) return Mathf.Lerp(q.py[i - 1], q.py[i], Mathf.InverseLerp(q.px[i - 1], q.px[i], x)); return q.py.Count > 0 ? q.py[q.py.Count - 1] : 0; }
        public static int Worst(out float gap) { int k = -1; gap = 0; var q = D; for (int i = 0; i < q.x.Count; i++) { float g = q.y[i] - PlanAt(q.x[i]); if (Mathf.Abs(g) > Mathf.Abs(gap)) { gap = g; k = i; } } return k; }

        /// The same rocket flown exactly along the guidance.
        static void Plan(Data o)
        {
            double alt = 66, x = 0, vx = 0, vy = 0, t = 0, f1 = 1, f2 = 1, sep = 0, nx = 0, best = 1e18; const double dt = .05;
            while (t < 1200)
            {
                double r = Mission.R + alt, g = Mission.MU / (r * r), T = 0, a; double q = .5 * 1.225 * Math.Exp(-alt / 7600) * (vx * vx + vy * vy);
                if (f1 > 0) { double th = q > 18500 ? .75 : 1; T = 9.81 * 1.35 * th / (1 - .64 * (1 - f1)); f1 -= th * dt / 150; a = Mission.PathAt((float)t); }
                else { double full = 9.81 * .95 / (1 - .74 * (1 - f2)); if (sep < 4) sep += dt; else { T = full; f2 -= dt / 450; } double vd = Math.Max(-60, Math.Min(1300, (200000 - alt) / 90)), c = (g - vx * vx / r + .05 * (vd - vy)) / full; a = Math.Acos(Math.Max(-.3, Math.Min(.78, c))) * 180 / Math.PI; }
                a *= Math.PI / 180; vy += (T * Math.Cos(a) - g + vx * vx / r) * dt; vx += T * Math.Sin(a) * dt; alt += vy * dt; x += vx * dt * Mission.R / r; t += dt; if (t >= nx) { nx = t + 2; o.px.Add((float)x / 1000); o.py.Add((float)alt / 1000); }
                if (f1 <= 0) { double E = (vx * vx + vy * vy) / 2 - Mission.MU / r; if (E >= 0) break; double A = -Mission.MU / (2 * E), e = Math.Sqrt(Math.Max(0, 1 + 2 * E * r * r * vx * vx / (Mission.MU * Mission.MU))), pe = A * (1 - e) - Mission.R, ap = A * (1 + e) - Mission.R, er = Math.Abs(pe - 200000) + Math.Abs(ap - 200000); if (pe > 150000 && er > best || f2 <= 0) break; best = er; }
            }
        }
    }
}
