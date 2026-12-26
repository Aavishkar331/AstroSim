using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AstroSim
{
    /// Flight report: planned path against the flown one, and the orbit that came out of it. Opens with C.
    public class FlightChart : MonoBehaviour
    {
        public static bool Open; GameObject h; Font font; readonly List<Text> ts = new List<Text>(); ScreenGraphic g; int used;
        static readonly Color Cy = new Color(.4f, .86f, 1), Am = new Color(1, .62f, .15f), Gr = new Color(.3f, 1, .5f), Rd = new Color(1, .3f, .22f), Gy = new Color(1, 1, 1, .16f), Wh = new Color(.95f, .97f, 1);
        const float X0 = -690, X1 = 210, Y0 = -170, Y1 = 270; static readonly Vector2 O = new Vector2(525, 60);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { Open = false; }

        void Start()
        {
            Open = false; font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); h = new GameObject("Flight report", typeof(Canvas), typeof(CanvasScaler)); var c = h.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 5; var s = h.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 1;
            var b = new GameObject("back", typeof(Image)); b.transform.SetParent(h.transform, false); b.GetComponent<Image>().color = new Color(.012f, .022f, .04f, 1); b.GetComponent<Image>().rectTransform.sizeDelta = new Vector2(1660, 940); var q = new GameObject("lines", typeof(ScreenGraphic)); q.transform.SetParent(h.transform, false); g = q.GetComponent<ScreenGraphic>(); g.raycastTarget = false; g.draw = Draw; g.rectTransform.sizeDelta = new Vector2(1660, 940); h.SetActive(false);
        }
        void Update()
        {
            var m = Mission.I; var kb = Keyboard.current; if (!m || kb == null) return; bool can = m.phase == Mission.Phase.Menu || m.phase == Mission.Phase.Orbit || m.phase == Mission.Phase.Splash || m.phase == Mission.Phase.Failed && m.chapter == 2;
            if (kb.cKey.wasPressedThisFrame && (can || Open)) Show(!Open); if (Open && !can) Show(false);
        }
        public void Show(bool on) { Open = on; h.SetActive(on); if (on) { Label(); g.SetVerticesDirty(); } RocketAudio.Click(); }

        void T(string s, float x, float y, int size, Color c, TextAnchor a = TextAnchor.MiddleCenter, float w = 700)
        {
            if (used == ts.Count) { var o = new GameObject("t", typeof(Text)); o.transform.SetParent(h.transform, false); var n = o.GetComponent<Text>(); n.font = font; n.raycastTarget = false; n.verticalOverflow = VerticalWrapMode.Overflow; ts.Add(n); }
            var t = ts[used++]; t.text = s; t.fontSize = size; t.color = c; t.alignment = a; var r = t.rectTransform; r.sizeDelta = new Vector2(w, 40); r.pivot = new Vector2(a == TextAnchor.MiddleLeft ? 0 : a == TextAnchor.MiddleRight ? 1 : .5f, .5f); r.anchoredPosition = new Vector2(x, y);
        }
        float mx, my; static float Nice(float v) { foreach (float s in new[] { 10f, 25, 50, 100, 250, 500, 1000, 1500, 2000, 2500, 3000, 4000, 6000 }) if (v <= s) return s; return 8000; }
        Vector2 P(float x, float y) => new Vector2(Mathf.Lerp(X0, X1, x / mx), Mathf.LerpUnclamped(Y0, Y1, Mathf.Clamp(y, 0, my * 1.05f) / my));

        void Label()
        {
            used = 0; var d = FlightLog.D; mx = 5; foreach (float v in d.x) mx = Mathf.Max(mx, v); mx = Nice(mx); my = 5; foreach (float v in d.y) my = Mathf.Max(my, v); for (int i = 0; i < d.py.Count && d.px[i] <= mx; i++) my = Mathf.Max(my, d.py[i]); my = my <= 10 ? 10 : my <= 25 ? 25 : my <= 50 ? 50 : my <= 100 ? 100 : my <= 250 ? 250 : my <= 500 ? 500 : 1000;
            T("FLIGHT REPORT", 0, 425, 46, Wh); T("C   Close", 790, 425, 24, new Color(1, 1, 1, .6f), TextAnchor.MiddleRight);
            if (d.x.Count < 3) { T("Nothing recorded yet. Fly chapter 2 and come back.", 0, 0, 34, Cy, TextAnchor.MiddleCenter, 1200); foreach (var t in ts) t.enabled = ts.IndexOf(t) < used; return; }
            T("YOUR PATH", X0, 360, 26, Am, TextAnchor.MiddleLeft); T("PLANNED PATH", X0 + 190, 360, 26, Cy, TextAnchor.MiddleLeft); T("RINGS  hit", X0 + 440, 360, 26, Gr, TextAnchor.MiddleLeft); T("missed", X0 + 585, 360, 26, Rd, TextAnchor.MiddleLeft);
            for (int i = 0; i <= 5; i++) { T((my * i / 5).ToString("0"), X0 - 14, Mathf.Lerp(Y0, Y1, i / 5f), 20, Wh, TextAnchor.MiddleRight, 90); if (i > 0) T((mx * i / 5).ToString("0"), Mathf.Lerp(X0, X1, i / 5f), Y0 - 24, 20, Wh); }
            T("HEIGHT  km", X0, Y1 + 34, 20, new Color(1, 1, 1, .6f), TextAnchor.MiddleLeft); T("DISTANCE FROM THE PAD  km", (X0 + X1) / 2, Y0 - 54, 20, new Color(1, 1, 1, .6f));
            int k = FlightLog.Worst(out float gap); if (k >= 0 && Mathf.Abs(gap) > 5) { Vector2 p = P(d.x[k], d.y[k]); T(Mathf.Abs(gap).ToString("0") + " km too " + (gap > 0 ? "high" : "low"), Mathf.Clamp(p.x, X0 + 110, X1 - 110), p.y + (p.y > 200 ? -40 : 38), 24, Rd); }
            bool orb = d.accuracy >= 0; T("ORBIT  (height x11 so you can see it)", O.x, 360, 24, Wh);
            string a, b2; Color c = Wh;
            if (orb)
            {
                T("Accuracy  " + (d.accuracy * 100).ToString("0") + "%", O.x, O.y, 30, d.accuracy > .7f ? Gr : d.accuracy > .4f ? Am : Rd); T("Lowest  " + d.pe.ToString("0") + " km      Highest  " + d.ap.ToString("0") + " km", O.x, Y0 - 54, 24, Am);
                a = "Target: a round orbit, 200 km everywhere. Yours was " + d.pe.ToString("0") + " to " + d.ap.ToString("0") + " km.";
                if (d.accuracy > .85f) { b2 = "Cut at the right moment. Excellent flying."; c = Gr; } else if (d.late > .4f) { b2 = "Engine ran about " + d.late.ToString("0.0") + " s too long (+" + d.dv.ToString("0") + " m/s). That pushed the far side up to " + d.ap.ToString("0") + " km."; c = Rd; } else if (d.late < -.4f) { b2 = "Engine was cut about " + (-d.late).ToString("0.0") + " s early. The far side stayed low."; c = Rd; } else { b2 = "Speed was right, but the rocket was still " + (Mathf.Abs(d.y[d.y.Count - 1] - 200) > 20 ? "at the wrong height" : "climbing") + " at cutoff."; c = Am; }
            }
            else { T("No orbit reached", O.x, O.y, 28, Rd); a = d.end == "" ? "The engine is still burning, or the flight was left early." : d.end; b2 = "Last contact at T+" + d.met.ToString("0") + " s."; c = Rd; }
            T(a, X0 - 40, -300, 28, Wh, TextAnchor.MiddleLeft, 1500); T(b2, X0 - 40, -346, 28, c, TextAnchor.MiddleLeft, 1500); T(k >= 0 && Mathf.Abs(gap) > 5 ? "Furthest from the plan: " + Mathf.Abs(gap).ToString("0") + " km too " + (gap > 0 ? "high" : "low") + ", " + d.x[k].ToString("0") + " km from the pad." : "You stayed on the planned path all the way.", X0 - 40, -392, 28, Wh, TextAnchor.MiddleLeft, 1500);
            for (int i = 0; i < ts.Count; i++) ts[i].enabled = i < used;
        }
        void Draw(ScreenGraphic s, VertexHelper vh)
        {
            var d = FlightLog.D; if (d.x.Count < 3) return; void L(Vector2 a, Vector2 b, float w, Color c) => ScreenGraphic.Line(vh, a, b, w, c);
            for (int i = 0; i <= 5; i++) { float y = Mathf.Lerp(Y0, Y1, i / 5f), x = Mathf.Lerp(X0, X1, i / 5f); L(new Vector2(X0, y), new Vector2(X1, y), 2, Gy); L(new Vector2(x, Y0), new Vector2(x, Y1), 2, Gy); }
            for (int i = 1; i < d.px.Count && d.px[i] <= mx; i++) if (i % 4 != 0) L(P(d.px[i - 1], d.py[i - 1]), P(d.px[i], d.py[i]), 4, Cy); for (int i = 1; i < d.x.Count; i++) L(P(d.x[i - 1], d.y[i - 1]), P(d.x[i], d.y[i]), 5, Am);
            void Sq(Vector2 p, float r, Color c) => L(p + Vector2.left * r, p + Vector2.right * r, r * 2, c); for (int i = 0; i < d.rx.Count; i++) Sq(P(d.rx[i], d.ry[i]), 6, d.hit[i] == 1 ? Gr : Rd);
            int k = FlightLog.Worst(out float gap); if (k >= 0 && Mathf.Abs(gap) > 5) { Vector2 p = P(d.x[k], d.y[k]); L(p, P(d.x[k], FlightLog.PlanAt(d.x[k])), 3, Rd); Circle(vh, p, 15, 4, Rd); }
            // Orbit seen from above the plane. Heights are stretched, the planet is not
            const float E = 112, S = .2f; var fill = new List<Vector2>(); for (int i = 0; i < 72; i++) { float a = i * Mathf.PI / 36; fill.Add(O + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * E); } ScreenGraphic.Poly(vh, fill, new Color(.05f, .17f, .36f, 1)); Circle(vh, O, E, 3, new Color(.35f, .6f, 1, .8f)); for (int i = 0; i < 72; i += 2) { float a = i * Mathf.PI / 36, b = a + .07f; L(O + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (E + 200 * S), O + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * (E + 200 * S), 4, Cy); }
            if (d.accuracy >= 0) { float R = 6378.1f, ra = R + d.ap, rp = R + d.pe, sm = (ra + rp) / 2, ec = (ra - rp) / (ra + rp); Vector2 Q(float a) { float hh = sm * (1 - ec * ec) / (1 + ec * Mathf.Cos(a)) - R; return O + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (E + Mathf.Clamp(hh, 0, 620) * S); } for (int i = 0; i < 120; i++) L(Q(i * Mathf.PI / 60), Q((i + 1) * Mathf.PI / 60), 5, Am); Sq(Q(0), 8, Gr); Sq(Q(Mathf.PI), 8, Rd); }
        }
        static void Circle(VertexHelper vh, Vector2 o, float r, float w, Color c) { for (int i = 0; i < 48; i++) { float a = i * Mathf.PI / 24, b = a + Mathf.PI / 24; ScreenGraphic.Line(vh, o + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, o + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * r, w, c); } }
    }
}
