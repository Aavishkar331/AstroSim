using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AstroSim
{
    /// Polygon and line drawing for cockpit displays.
    [RequireComponent(typeof(CanvasRenderer))]
    public class ScreenGraphic : MaskableGraphic
    {
        public System.Action<ScreenGraphic, VertexHelper> draw;
        protected override void OnPopulateMesh(VertexHelper vh) { vh.Clear(); draw?.Invoke(this, vh); }
        public static void Line(VertexHelper vh, Vector2 a, Vector2 b, float w, Color c)
        {
            Vector2 n = new Vector2(a.y - b.y, b.x - a.x).normalized * w * .5f; int k = vh.currentVertCount;
            vh.AddVert(a - n, c, Vector2.zero); vh.AddVert(a + n, c, Vector2.zero); vh.AddVert(b + n, c, Vector2.zero); vh.AddVert(b - n, c, Vector2.zero);
            vh.AddTriangle(k, k + 1, k + 2); vh.AddTriangle(k, k + 2, k + 3);
        }
        public static void Poly(VertexHelper vh, List<Vector2> p, Color c)
        {
            int k = vh.currentVertCount; foreach (var v in p) vh.AddVert(v, c, Vector2.zero);
            for (int i = 1; i < p.Count - 1; i++) vh.AddTriangle(k, k + i, k + i + 1);
        }
    }

    public class Displays : MonoBehaviour
    {
        public Transform left, center, right, labels;
        static readonly Color Cy = new Color(.35f, .85f, 1f), Wh = new Color(.92f, .96f, 1f), Dim = new Color(.38f, .47f, .56f), Gr = new Color(.25f, 1f, .5f), Am = new Color(1f, .65f, .15f), Bg = new Color(.008f, .014f, .024f);
        Font font; Text met, altT, spd, gT, vs, phaseT, sysHead, warpT; Text[] sys = new Text[6]; Image[] bars = new Image[3];
        ScreenGraphic ball, plot; 
        readonly List<Vector2> path = new List<Vector2>(); float nextTick;

        RectTransform Canv(Transform parent, float w, float h, float px)
        {
            var go = new GameObject("Canvas", typeof(Canvas)); go.transform.SetParent(parent, false);
            var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(w * px, h * px); rt.localScale = Vector3.one / px; rt.localPosition = Vector3.zero;
            return rt;
        }
        Text Tx(RectTransform p, string s, float x, float y, int size, Color c, TextAnchor a = TextAnchor.MiddleLeft, float w = 600)
        {
            var go = new GameObject("t", typeof(Text)); go.transform.SetParent(p, false); var t = go.GetComponent<Text>();
            t.font = font; t.text = s; t.fontSize = size; t.color = c; t.alignment = a; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            var r = t.rectTransform; r.sizeDelta = new Vector2(w, size * 1.3f); r.pivot = new Vector2(a == TextAnchor.MiddleLeft ? 0 : a == TextAnchor.MiddleRight ? 1 : .5f, .5f); r.anchoredPosition = new Vector2(x, y); return t;
        }
        Image Im(RectTransform p, float x, float y, float w, float h, Color c)
        {
            var go = new GameObject("i", typeof(Image)); go.transform.SetParent(p, false); var i = go.GetComponent<Image>(); i.color = c; i.raycastTarget = false;
            i.rectTransform.sizeDelta = new Vector2(w, h); i.rectTransform.anchoredPosition = new Vector2(x, y); return i;
        }
        ScreenGraphic Gx(RectTransform p, float x, float y, float w, float h)
        {
            var go = new GameObject("g", typeof(ScreenGraphic)); go.transform.SetParent(p, false); var g = go.GetComponent<ScreenGraphic>(); g.raycastTarget = false;
            g.rectTransform.sizeDelta = new Vector2(w, h); g.rectTransform.anchoredPosition = new Vector2(x, y); return g;
        }

        void Start()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            // Screens are 0.52 x 0.34 m, 1040 x 680 units
            var c = Canv(center, .52f, .34f, 2000); Im(c, 0, 0, 1040, 680, Bg);
            phaseT = Tx(c, "", -490, 300, 38, Cy); met = Tx(c, "", 490, 300, 48, Wh, TextAnchor.MiddleRight); Im(c, 0, 262, 980, 2, Dim);
            Tx(c, "ALTITUDE", -490, 215, 26, Dim); altT = Tx(c, "", -490, 160, 62, Wh);
            Tx(c, "VELOCITY", -490, 70, 26, Dim); spd = Tx(c, "", -490, 15, 62, Wh);
            Tx(c, "VERT SPEED", -490, -75, 26, Dim); vs = Tx(c, "", -490, -125, 48, Wh);
            Tx(c, "G LOAD", -490, -205, 26, Dim); gT = Tx(c, "", -490, -262, 62, Am);
            ball = Gx(c, 235, -30, 500, 500); ball.draw = DrawBall;

            var l = Canv(left, .52f, .34f, 2000); Im(l, 0, 0, 1040, 680, Bg);
            Tx(l, "ASCENT TRAJECTORY", -490, 300, 38, Cy); Im(l, 0, 262, 980, 2, Dim); warpT = Tx(l, "", 490, 300, 34, Am, TextAnchor.MiddleRight);
            plot = Gx(l, 20, -20, 900, 500); plot.draw = DrawPlot; Tx(l, "200 km", -420, 205, 24, Dim); Tx(l, "DOWNRANGE", 470, -300, 24, Dim, TextAnchor.MiddleRight);

            var r = Canv(right, .52f, .34f, 2000); Im(r, 0, 0, 1040, 680, Bg);
            sysHead = Tx(r, "SYSTEMS", -490, 300, 38, Cy); Im(r, 0, 262, 980, 2, Dim);
            for (int i = 0; i < 6; i++) { Tx(r, Mission.SwitchNames[i], -490, 200 - i * 78, 36, Wh); sys[i] = Tx(r, "", 20, 200 - i * 78, 36, Am, TextAnchor.MiddleRight); }
            string[] bn = { "STAGE 1", "STAGE 2", "THRUST" };
            for (int i = 0; i < 3; i++) { float x = 170 + i * 135; Im(r, x, -10, 74, 424, Dim * .45f); bars[i] = Im(r, x, -220, 66, 416, i == 2 ? Am : Cy); bars[i].rectTransform.pivot = new Vector2(.5f, 0); bars[i].rectTransform.anchoredPosition = new Vector2(x, -218); Tx(r, bn[i], x, -258, 24, Dim, TextAnchor.MiddleCenter); }

            var lb = Canv(labels, 1.12f, .2f, 2000);
            for (int i = 0; i < 7; i++) Tx(lb, i < 6 ? Mission.SwitchNames[i] : "LAUNCH", (-.45f + i * .15f) * 2000, -124, i < 6 ? 30 : 36, i < 6 ? Wh : Am, TextAnchor.MiddleCenter);

        }

        void Update()
        {
            var m = Mission.I;
            if (Time.time < nextTick) return; nextTick = Time.time + .05f;

            double t = System.Math.Abs(m.met); met.text = m.phase < Mission.Phase.Countdown ? "HOLD" : (m.met < 0 ? "T-" : "T+") + ((int)t / 60).ToString("00") + ":" + ((int)t % 60).ToString("00");
            phaseT.text = m.phase switch { <= Mission.Phase.Prelaunch => "PRELAUNCH", Mission.Phase.Countdown => "COUNTDOWN", Mission.Phase.Stage1 => "STAGE 1 BURN", Mission.Phase.Separation => "SEPARATION", Mission.Phase.Stage2 => "STAGE 2 BURN", Mission.Phase.Docking => "DOCKING", Mission.Phase.Docked => "DOCKED", Mission.Phase.Entry => "RE-ENTRY", Mission.Phase.Splash => "SPLASHDOWN", _ => "ORBIT" };
            altT.text = m.alt < 10000 ? m.alt.ToString("0") + " m" : (m.alt / 1000).ToString("0.0") + " km";
            spd.text = (m.Speed * 3.6).ToString("N0") + " km/h"; vs.text = m.vy.ToString("0") + " m/s"; gT.text = (m.phase < Mission.Phase.Stage1 ? 1 : m.gForce).ToString("0.0") + " G";
            warpT.text = m.warp > 1.2f ? "TIME x" + m.warp.ToString("0") : "";
            for (int i = 0; i < 6; i++) { sys[i].text = m.armed[i] ? "ON" : "OFF"; sys[i].color = m.armed[i] ? Gr : Am; }
            float[] v = { m.fuel1, m.fuel2, m.throttle }; for (int i = 0; i < 3; i++) bars[i].rectTransform.sizeDelta = new Vector2(66, 416 * Mathf.Clamp01(v[i]));
            sysHead.text = m.AllArmed ? "SYSTEMS  -  ALL GO" : "SYSTEMS";
            var pt = new Vector2((float)(m.x / 1.75e6), (float)(m.alt / 230000)); if (m.Flying && (path.Count == 0 || (path[^1] - pt).magnitude > .004f)) path.Add(pt);
            ball.SetVerticesDirty(); plot.SetVerticesDirty();
        }

        void DrawPlot(ScreenGraphic g, VertexHelper vh)
        {
            Vector2 o = new Vector2(-450, -250);
            for (int i = 0; i <= 5; i++) { ScreenGraphic.Line(vh, o + new Vector2(0, i * 87), o + new Vector2(900, i * 87), 1.5f, Dim * .5f); ScreenGraphic.Line(vh, o + new Vector2(i * 180, 0), o + new Vector2(i * 180, 435), 1.5f, Dim * .5f); }
            Vector2 prev = o; for (int i = 1; i <= 60; i++) { float u = i / 60f; var p = o + new Vector2(u * 900, 435 * (1 - Mathf.Pow(1 - u, 3.6f))); if (i % 2 == 0) ScreenGraphic.Line(vh, prev, p, 3, Dim); prev = p; }
            for (int i = 1; i < path.Count; i++) ScreenGraphic.Line(vh, o + Vector2.Scale(path[i - 1], new Vector2(900, 500)), o + Vector2.Scale(path[i], new Vector2(900, 500)), 7, Cy);
            Vector2 e = path.Count > 0 ? o + Vector2.Scale(path[^1], new Vector2(900, 500)) : o;
            ScreenGraphic.Line(vh, e - Vector2.right * 14, e + Vector2.right * 14, 28, Am);
        }

        void DrawBall(ScreenGraphic g, VertexHelper vh)
        {
            const float R = 235; float elev = 90 - Mission.I.pitch; float h = Mathf.Clamp(-elev * 4.6f, -R * .98f, R * .98f);
            var skyP = new List<Vector2>(); var gr = new List<Vector2>(); float a0 = Mathf.Asin(h / R);
            for (int i = 0; i <= 48; i++) { float a = Mathf.Lerp(a0, Mathf.PI - a0, i / 48f); skyP.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * R); float b = Mathf.Lerp(Mathf.PI - a0, 2 * Mathf.PI + a0, i / 48f); gr.Add(new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * R); }
            ScreenGraphic.Poly(vh, skyP, new Color(.03f, .22f, .5f)); ScreenGraphic.Poly(vh, gr, new Color(.28f, .13f, .05f));
            for (int d = -80; d <= 90; d += 10) { float y = (d - elev) * 4.6f; if (Mathf.Abs(y) > R * .85f) continue; float w = d == 0 ? 190 : d % 30 == 0 ? 80 : 42; ScreenGraphic.Line(vh, new Vector2(-w, y), new Vector2(w, y), d == 0 ? 5 : 3, Wh); }
            ScreenGraphic.Line(vh, new Vector2(-120, 0), new Vector2(-40, 0), 9, Am); ScreenGraphic.Line(vh, new Vector2(40, 0), new Vector2(120, 0), 9, Am); ScreenGraphic.Line(vh, new Vector2(-7, 0), new Vector2(7, 0), 14, Am);
            for (int i = 0; i < 72; i++) { float a = i * Mathf.PI / 36, b = (i + 1) * Mathf.PI / 36; ScreenGraphic.Line(vh, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * R, new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * R, 6, Dim); }
        }
    }

}
