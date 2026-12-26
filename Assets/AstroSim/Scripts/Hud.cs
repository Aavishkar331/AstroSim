using UnityEngine;
using UnityEngine.UI;

namespace AstroSim
{
    /// Screen overlay: menu, objectives, prompts, steering guide, docking guide and result cards.
    public class Hud : MonoBehaviour
    {
        Font font; RectTransform root; Text obj, sub, prompt, warn, keys, left, title, menu, big, card; Image shade, cardBg, objBg, stressBar, stressBg, reticle; ScreenGraphic guide;
        Walker w; Belts b; ZeroG z; Docking d; StationLife sl; Eva ev; Entry en; Image black, dia; Text dist, scoreT, starRow, cTitle, cText; Image cBg; Text[] pops = new Text[4]; CameraRig rig; Moon mo; Text menuL, menuR;
        static readonly Color Wh = new Color(.95f, .97f, 1), Cy = new Color(.4f, .86f, 1), Gr = new Color(.3f, 1, .5f), Am = new Color(1, .7f, .2f), Rd = new Color(1, .28f, .2f);

        Text Tx(float ax, float ay, float x, float y, int size, Color c, TextAnchor al, float width = 900, float height = 60)
        {
            var g = new GameObject("t", typeof(Text), typeof(Shadow)); g.transform.SetParent(root, false); var t = g.GetComponent<Text>(); t.font = font; t.fontSize = size; t.color = c; t.alignment = al; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false; g.GetComponent<Shadow>().effectDistance = new Vector2(2, -2); g.GetComponent<Shadow>().effectColor = new Color(0, 0, 0, .8f);
            var r = t.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(ax, ay); r.sizeDelta = new Vector2(width, height); r.anchoredPosition = new Vector2(x, y); return t;
        }
        Image Im(float ax, float ay, float x, float y, float wd, float h, Color c) { var g = new GameObject("i", typeof(Image)); g.transform.SetParent(root, false); var i = g.GetComponent<Image>(); i.color = c; i.raycastTarget = false; var r = i.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(ax, ay); r.sizeDelta = new Vector2(wd, h); r.anchoredPosition = new Vector2(x, y); return i; }

        void Start()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); var m = Mission.I; w = m.GetComponent<Walker>(); b = m.GetComponent<Belts>(); z = m.GetComponent<ZeroG>(); d = m.GetComponent<Docking>(); sl = m.GetComponent<StationLife>(); ev = m.GetComponent<Eva>(); en = m.GetComponent<Entry>(); rig = FindFirstObjectByType<CameraRig>(); mo = m.GetComponent<Moon>(); gameObject.AddComponent<FlightChart>();
            var h = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler)); h.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay; var cs = h.GetComponent<CanvasScaler>(); cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; cs.referenceResolution = new Vector2(1920, 1080); cs.matchWidthOrHeight = 1; root = (RectTransform)h.transform;
            shade = Im(.5f, .5f, 0, 0, 6000, 3000, Color.clear); dia = Im(0, 0, 0, 0, 18, 18, Cy); dia.rectTransform.pivot = Vector2.one * .5f; dia.rectTransform.localRotation = Quaternion.Euler(0, 0, 45); dist = Tx(0, 0, 0, 0, 24, Cy, TextAnchor.UpperCenter, 200, 30); dist.rectTransform.pivot = new Vector2(.5f, 1); objBg = Im(0, 1, 32, -28, 10, 46, Cy); obj = Tx(0, 1, 56, -26, 32, Wh, TextAnchor.UpperLeft, 1250, 50); left = Tx(0, 0, 36, 74, 28, Wh, TextAnchor.LowerLeft, 620, 300);
            sub = Tx(.5f, 1, 0, -110, 34, Wh, TextAnchor.UpperCenter, 1100); warn = Tx(.5f, 1, 0, -166, 38, Rd, TextAnchor.UpperCenter, 1200); prompt = Tx(.5f, .5f, 0, -150, 34, Gr, TextAnchor.MiddleCenter, 900); keys = Tx(.5f, 0, 0, 14, 23, new Color(1, 1, 1, .75f), TextAnchor.LowerCenter, 1800, 34);
            reticle = Im(.5f, .5f, 0, 0, 7, 7, Wh); var gg = new GameObject("guide", typeof(ScreenGraphic)); gg.transform.SetParent(root, false); guide = gg.GetComponent<ScreenGraphic>(); guide.raycastTarget = false; guide.draw = Guide; guide.rectTransform.sizeDelta = new Vector2(900, 700);
            stressBg = Im(1, 0, -36, 84, 330, 20, new Color(0, 0, 0, .55f)); stressBar = Im(1, 0, -36, 84, 330, 20, Am);
            scoreT = Tx(1, 1, -36, -26, 34, Wh, TextAnchor.UpperRight, 700, 50); for (int i = 0; i < 4; i++) pops[i] = Tx(.5f, .5f, 0, 150, 40, Wh, TextAnchor.MiddleCenter, 1000, 70); cBg = Im(1, .5f, -36, 60, 560, 400, new Color(.01f, .025f, .05f, .84f)); cTitle = Tx(1, .5f, -56, 215, 32, Cy, TextAnchor.MiddleCenter, 520, 50); starRow = Tx(1, .5f, -56, 140, 88, Am, TextAnchor.MiddleCenter, 520, 100); cText = Tx(1, .5f, -56, -10, 26, Wh, TextAnchor.MiddleLeft, 520, 220);
            title = Tx(.5f, .5f, 0, 250, 120, Wh, TextAnchor.MiddleCenter, 1500, 150); menu = Tx(.5f, .5f, 0, 95, 34, Wh, TextAnchor.MiddleCenter, 1500, 150); menuL = Tx(.5f, .5f, -245, -110, 30, Wh, TextAnchor.UpperLeft, 450, 260); menuR = Tx(.5f, .5f, 265, -110, 30, Wh, TextAnchor.UpperLeft, 450, 260); cardBg = Im(.5f, .5f, 0, 0, 980, 660, new Color(.01f, .02f, .04f, .86f)); big = Tx(.5f, .5f, 0, 235, 66, Wh, TextAnchor.MiddleCenter, 940, 100); card = Tx(.5f, .5f, 0, -50, 33, Wh, TextAnchor.MiddleCenter, 900, 440); black = Im(.5f, .5f, 0, 0, 6000, 3000, Color.clear);
        }

        static string F(float s) => ((int)s / 60) + ":" + ((int)s % 60).ToString("00");
        void Update()
        {
            var m = Mission.I; var P = m.phase; bool isMenu = P == Mission.Phase.Menu, fail = P == Mission.Phase.Failed, done = P == Mission.Phase.Splash && en.ShowCard; black.color = new Color(sl.flash, sl.flash, sl.flash, Mathf.Max(m.fade, sl.flash)); Marker(m, isMenu || fail || done);
            title.text = isMenu ? "ASTROSIM" : ""; menu.text = isMenu ? MenuText() : ""; menuL.text = isMenu ? Col(1, 5) : ""; menuR.text = isMenu ? Col(6, 9) : ""; menu.supportRichText = true;
            shade.color = isMenu ? new Color(0, 0, 0, .35f) : fail ? new Color(.08f, 0, 0, .35f) : P == Mission.Phase.ZeroG || m.Flying ? new Color(0, 0, 0, Mathf.Clamp01(.45f - m.o2) * 1.6f) : Color.clear;
            bool play = !isMenu && !fail && !done; Fun(m, play); obj.enabled = objBg.enabled = play && m.objective != ""; obj.text = m.objective; float age = Time.time - m.calloutTime; var c = Wh; c.a = Mathf.Clamp01(5 - age); sub.color = c; sub.text = isMenu ? "" : m.callout; warn.text = play ? m.warning : ""; warn.color = new Color(Rd.r, Rd.g, Rd.b, .65f + .35f * Mathf.Sin(Time.time * 9));
            string pr = P switch { Mission.Phase.Boarding => w.prompt, Mission.Phase.Strapping => b.prompt, Mission.Phase.ZeroG => z.prompt, Mission.Phase.Docked => d.Settled ? "E   Open the hatch" : "", Mission.Phase.Station => sl.prompt, Mission.Phase.Eva => ev.prompt, Mission.Phase.Entry => en.prompt, Mission.Phase.Moon => mo.prompt, Mission.Phase.Stage2 => m.cutHint, _ => "" }; if (rig.hover) pr = rig.hover.index < 6 ? Mission.SwitchNames[rig.hover.index] : "LAUNCH"; if (rig.hoverStrap) pr = "Click to fasten";
            if (play && P != Mission.Phase.Menu && Cursor.lockState != CursorLockMode.Locked && P != Mission.Phase.Splash) pr = "Click to take control"; prompt.text = play ? pr : "";
            reticle.enabled = play && (rig.mode == 0 || rig.mode == 6); bool hot = rig.hover || rig.hoverStrap; reticle.color = hot ? Gr : new Color(1, 1, 1, .7f); reticle.rectTransform.sizeDelta = Vector2.one * (hot ? 14 : 7);
            keys.text = !play ? "" : P switch
            {
                Mission.Phase.Boarding => "W A S D walk, drive   |   SHIFT run, boost   |   E use   |   V first / third person   |   M menu", Mission.Phase.Strapping => "Mouse look   |   Click belts   |   M menu", Mission.Phase.Prelaunch => "Mouse look   |   Click switches   |   V camera   |   R retry   |   M menu",
                Mission.Phase.ZeroG => "W A S D float   |   SPACE / CTRL up, down   |   E use   |   Left mouse spray   |   V camera   |   R retry", Mission.Phase.Docking => "W S forward, brake   |   A D left, right   |   R F up, down   |   ARROWS turn   |   Q E roll   |   V camera   |   BACKSPACE retry",
                Mission.Phase.Orbit => "E unbuckle   |   C flight report   |   V camera", Mission.Phase.Docked => "E open hatch   |   V camera", Mission.Phase.Station => "W A S D float   |   SPACE / CTRL up, down   |   E use   |   Click press   |   G grab, throw ball   |   V first / third person   |   R retry", Mission.Phase.Eva => ev.race ? "Mouse aim   |   W A S D fly   |   SHIFT boost   |   V camera   |   R restart race   |   M menu" : "W A S D fly   |   SPACE / CTRL up, down   |   SHIFT brake   |   E weld   |   V first / third person   |   R retry", Mission.Phase.Entry => "W A S D move the square   |   SPACE burn, parachutes   |   P autopilot   |   V camera   |   R retry", Mission.Phase.Splash => "Mouse look   |   M menu", Mission.Phase.Moon => mo.step == 0 ? "SPACE engine   |   W A S D tilt   |   Mouse look   |   R retry   |   M menu" : mo.driving ? "W A S D drive   |   SHIFT boost   |   E get out   |   R retry   |   M menu" : "W A S D walk   |   SHIFT run   |   SPACE jump   |   E use   |   R retry   |   M menu", _ => "W A S D steer to the ring   |   SHIFT CTRL throttle   |   1-6 switches   |   SPACE stage   |   X cut engine   |   T fast forward   |   P autopilot   |   V camera   |   R retry" };
            if (m.Flying) left.text = "ALTITUDE  " + (m.alt / 1000).ToString("0.0") + " km\nSPEED  " + (m.Speed * 3.6).ToString("N0") + " km/h\nPERIGEE  " + (m.perigee < 0 ? "below ground" : (m.perigee / 1000).ToString("0") + " km") + (m.phase == Mission.Phase.Stage2 ? "\nAPOGEE  " + (m.apogee > 9e6 ? "far" : (m.apogee / 1000).ToString("0") + " km") + "     (aim: both 200)" : "") + "\nTHROTTLE  " + (m.throttle * 100).ToString("0") + "%     FUEL  " + ((m.phase == Mission.Phase.Stage1 ? m.fuel1 : m.fuel2) * 100).ToString("0") + "%" + (m.warp > 1.3f ? "     TIME x" + m.warp.ToString("0") : "") + (m.autopilot ? "\nAUTOPILOT" : "");
            else if (P == Mission.Phase.Moon) left.text = mo.Info();
            else if (P == Mission.Phase.Docking) left.text = "RANGE  " + d.range.ToString("0.0") + " m\nCLOSING  " + (-d.vel.z).ToString("0.00") + " m/s\nOFFSET  " + new Vector2(d.err.x, d.err.y).magnitude.ToString("0.0") + " m\nANGLE  " + d.angle.ToString("0") + "\u00b0     ROLL  " + d.roll.ToString("0") + "\u00b0\nTHRUSTER FUEL  " + (d.rcs * 100).ToString("0") + "%"; else if (P == Mission.Phase.Eva && ev.race) left.text = "SPEED  " + (ev.vel.magnitude * 3.6f).ToString("0") + " km/h"; else if (P == Mission.Phase.Eva) left.text = "SUIT OXYGEN  " + (ev.air * 100).ToString("0") + "%\nJETPACK FUEL  " + (ev.fuel * 100).ToString("0") + "%\nSPEED  " + ev.vel.magnitude.ToString("0.0") + " m/s"; else if (P == Mission.Phase.Entry && en.step > 0) left.text = "ALTITUDE  " + (m.alt > 3000 ? (m.alt / 1000).ToString("0.0") + " km" : m.alt.ToString("0") + " m") + "\nSPEED  " + (en.v * 3.6f).ToString("N0") + " km/h\nG LOAD  " + m.gForce.ToString("0.0") + "\nHEAT  " + (Mathf.Clamp01(en.heat) * 1600).ToString("0") + " \u00b0C" + (m.warp > 1.3f ? "     TIME x" + m.warp.ToString("0") : ""); else left.text = "";
            if (!play) left.text = ""; bool st = m.Flying || P == Mission.Phase.Entry && en.step == 1; stressBg.enabled = stressBar.enabled = st; float sv = Mathf.Clamp01(P == Mission.Phase.Entry ? en.damage : m.stress); stressBar.rectTransform.sizeDelta = new Vector2(330 * sv, 20); stressBar.color = Color.Lerp(Am, Rd, sv);
            guide.enabled = play && (m.Flying && m.GuidanceOk || P == Mission.Phase.Entry && (en.step == 1 || en.step == 3) || P == Mission.Phase.Docking && rig.mode == 3); guide.rectTransform.anchoredPosition = P == Mission.Phase.Entry && en.step == 3 ? new Vector2(520, -230) : m.Flying || P == Mission.Phase.Entry ? new Vector2(0, -290) : Vector2.zero; guide.SetVerticesDirty();
            cardBg.enabled = fail || done; big.text = fail ? "MISSION FAILED" : done ? "MISSION COMPLETE" : ""; big.color = fail ? Rd : Gr; card.text = fail ? m.failReason + "\n\n<color=#66DBFF>R</color>  Try this chapter again        <color=#66DBFF>M</color>  Menu" + (m.chapter == 2 ? "\n<color=#66DBFF>C</color>  Flight report: see where it went wrong" : "") : done ? Report(m) : "";
        }

        static string St(int c) { int n = Game.Stars(c); string t = ""; for (int i = 0; i < 3; i++) t += i < n ? "<color=#FFD940>\u2605</color>" : "<color=#556677>\u2605</color>"; return t; }
        static string MenuText() { float b = PlayerPrefs.GetFloat("astro.race", 0); return "<color=#FFD940>" + Game.Rank + "    \u2605 " + Game.AllStars + " / 27</color>\n\n<color=#66DBFF>ENTER</color>  Start the mission        <color=#66DBFF>D</color>  " + Game.LevelName + "        <color=#66DBFF>C</color>  Flight report" + (Application.isEditor ? "" : "        <color=#66DBFF>Q</color>  Quit") + (b > 0 ? "        Race  " + b.ToString("0.00") + " s" : ""); }
        static string Col(int a, int b) { string t = ""; for (int i = a; i <= b; i++) t += "<color=#66DBFF>" + i + "</color>   " + St(i) + "   " + Game.Names[i] + "\n"; return t; }
        void Fun(Mission m, bool play)
        {
            var g = Game.I; scoreT.text = play ? "SCORE  " + g.score.ToString("N0") + (m.chapter == 8 ? "\n<size=52>" + ev.clock.ToString("0.00") + "</size>" + (ev.best > 0 ? "\nbest " + ev.best.ToString("0.00") : "") + "\nring " + Mathf.Min(ev.ring + 1, Eva.Track.Length) + " / " + Eva.Track.Length : "") : "";
            for (int i = 0; i < 4; i++) { int k = g.pops.Count - 1 - i; if (k < 0 || !play) { pops[i].text = ""; continue; } var p = g.pops[k]; float a = Time.time - p.t; if (a > 1.7f) { pops[i].text = ""; continue; } pops[i].text = p.text; var c = p.c; c.a = Mathf.Clamp01((1.7f - a) * 2); pops[i].color = c; float s = a < .14f ? Mathf.Lerp(.4f, 1.25f, a / .14f) : Mathf.Lerp(1.25f, 1, (a - .14f) / .14f); pops[i].fontSize = p.size; pops[i].rectTransform.localScale = Vector3.one * s; pops[i].rectTransform.anchoredPosition = new Vector2(0, 150 + i * 62 + a * 26); }
            float t = Time.time - g.cardAt; bool on = t < 9 && !(m.phase == Mission.Phase.Failed) && m.phase != Mission.Phase.Menu; cBg.enabled = on; float slide = Mathf.SmoothStep(650, 0, t / .35f) + Mathf.SmoothStep(0, 650, (t - 8.4f) / .5f); cBg.rectTransform.anchoredPosition = new Vector2(-36 + slide, 60); cTitle.rectTransform.anchoredPosition = new Vector2(-56 + slide, 215); starRow.rectTransform.anchoredPosition = new Vector2(-56 + slide, 140); cText.rectTransform.anchoredPosition = new Vector2(-56 + slide, -10); if (!on) { cTitle.text = starRow.text = cText.text = ""; return; }
            cTitle.text = g.cardTitle; cText.text = g.cardText; string r = ""; for (int i = 0; i < 3; i++) r += i < g.cardStars && t > .5f + i * .35f ? "<color=#FFD940>\u2605</color>" : "<color=#3A4756>\u2605</color>"; starRow.text = r;
        }

        void Marker(Mission m, bool hide)
        {
            var cam = Camera.main; bool on = !hide && m.marker.HasValue && m.fade < .5f; dia.enabled = dist.enabled = on; if (!on) return;
            Vector3 v = cam.WorldToViewportPoint(m.marker.Value); if (v.z < 0) { v.x = 1 - v.x; v.y = 0; } float W = root.rect.width, H = root.rect.height; bool off = v.z < 0 || v.x < .03f || v.x > .97f || v.y < .1f || v.y > .9f; Vector2 p = new Vector2(Mathf.Clamp(v.x, .03f, .97f) * W, Mathf.Clamp(v.y, .1f, .9f) * H);
            dia.rectTransform.anchoredPosition = p; dia.color = off ? Am : Cy; dia.rectTransform.sizeDelta = Vector2.one * (off ? 26 : 16 + 3 * Mathf.Sin(Time.time * 5)); dist.rectTransform.anchoredPosition = p + Vector2.down * 18; dist.text = (m.marker.Value - cam.transform.position).magnitude.ToString("0") + " m";
        }

        string Report(Mission m)
        {
            float a = Mathf.Clamp01(1 - m.orbitError / 300f), s = 1 - Mathf.Clamp01(m.maxStress), k = Mathf.Clamp01(1 - m.dockSpeed / .45f * .5f - m.dockOffset / .45f * .5f), v = Mathf.Clamp01(1 - m.evaHits * .25f), h = 1 - Mathf.Clamp01(m.entryDamage), t = (a + s + k + v + h) / 5; string g = t > .88f ? "S" : t > .74f ? "A" : t > .55f ? "B" : "C";
            string Row(string n, float q) => n + "   " + (q * 100).ToString("0") + "%\n"; return Row("Orbit accuracy  (how close to a round 200 km orbit)", a) + Row("Rocket condition", s) + Row("Docking", k) + Row("Spacewalk", v) + Row("Heat shield", h) + "Splashdown speed   " + (en.Impact * 3.6f).ToString("0") + " km/h\n\n<size=62>GRADE  " + g + "</size>\n\n<color=#66DBFF>C</color>  Flight report      <color=#66DBFF>9</color>  Go to the Moon      <color=#66DBFF>M</color>  Menu";
        }

        void Guide(ScreenGraphic g, VertexHelper vh)
        {
            var m = Mission.I; if (!m) return;
            if (m.Flying && rig.mode == 2)
            {
                // Crosshair where the nose points, at the distance of the next ring, with an arrow to that ring
                if (m.met < 9 || m.phase == Mission.Phase.Separation) return; var cam = Camera.main; Vector2 o0 = guide.rectTransform.anchoredPosition; Vector2 n = Scr(cam, m.ship.position + m.ship.forward * Mathf.Max(m.gates.aimD, 40)) - o0; Vector2 to = Scr(cam, m.gates.ringPos) - o0 - n; var k = !m.gates.has ? new Color(1, 1, 1, .5f) : Vector3.Angle(m.ship.forward, Quaternion.Euler(-90 + m.pathPitch + m.gates.aimP, 0, 0) * Quaternion.Euler(0, m.gates.aimY, 0) * Vector3.forward) < 4 ? Gr : Am;
                Ring(vh, n, 26, 4, k); for (int i = 0; i < 4; i++) { Vector2 ax = new Vector2(i == 0 ? 1 : i == 1 ? -1 : 0, i == 2 ? 1 : i == 3 ? -1 : 0); ScreenGraphic.Line(vh, n + ax * 18, n + ax * 42, 4, k); }
                if (m.gates.has && to.magnitude > 60) { Vector2 ar = to.normalized, side = new Vector2(-ar.y, ar.x), tip = n + ar * Mathf.Min(to.magnitude - 12, 130); ScreenGraphic.Line(vh, n + ar * 50, tip, 5, k); ScreenGraphic.Line(vh, tip, tip - ar * 20 + side * 14, 5, k); ScreenGraphic.Line(vh, tip, tip - ar * 20 - side * 14, 5, k); } return;
            }
            if (m.Flying)
            {
                const float S = 95; var q = new Color(1, 1, 1, .45f); ScreenGraphic.Line(vh, new Vector2(-S, 0), new Vector2(S, 0), 2, q); ScreenGraphic.Line(vh, new Vector2(0, -S), new Vector2(0, S), 2, q); Ring(vh, Vector2.zero, S, 3, q); Ring(vh, Vector2.zero, 20, 3, Gr);
                // The square is the nose, the circle is the next ring: W moves the square up
                Vector2 e = Vector2.ClampMagnitude(new Vector2(m.yaw - (m.gates.has ? m.gates.aimY : 0), m.pathPitch + (m.gates.has ? m.gates.aimP : 0) - m.pitch) * 7, S); float a = e.magnitude / 7; var c = a < 3 ? Gr : a < 8 ? Am : Rd; ScreenGraphic.Line(vh, e + Vector2.left * 10, e + Vector2.right * 10, 20, c); return;
            }
            if (m.phase == Mission.Phase.Entry && en.step == 3)
            {
                // Same rule for landing: the square is the capsule seen from above, the green circle is the target
                var q3 = new Color(1, 1, 1, .5f); Ring(vh, Vector2.zero, 120, 3, q3); Ring(vh, Vector2.zero, 38, 5, Gr); Vector3 o = Quaternion.Euler(0, -rig.orbitYaw, 0) * new Vector3(-en.aim.x, 0, -en.aim.y); Vector2 p = new Vector2(o.x, o.z); float dm = p.magnitude; p = dm < .01f ? Vector2.zero : p / dm * Mathf.Min(120, 120 * Mathf.Sqrt(dm / 260)); Color c3 = dm < 26 ? Gr : dm < 90 ? Am : Rd; ScreenGraphic.Line(vh, p + Vector2.left * 12, p + Vector2.right * 12, 24, c3); if (p.magnitude > 60) { Vector2 n = -p.normalized; ScreenGraphic.Line(vh, p + n * 18, p + n * 44, 4, c3); } return;
            }
            if (m.phase == Mission.Phase.Entry) { var q2 = new Color(1, 1, 1, .45f); Ring(vh, Vector2.zero, 95, 3, q2); Ring(vh, Vector2.zero, 36, 3, Gr); Vector2 e2 = Vector2.ClampMagnitude(new Vector2(en.err.x, en.err.y) * 4, 95); float a2 = en.err.magnitude; ScreenGraphic.Line(vh, e2 + Vector2.left * 10, e2 + Vector2.right * 10, 20, a2 < 6 ? Gr : a2 < 9 ? Am : Rd); return; }
            if (m.phase != Mission.Phase.Docking) return; var cr = new Color(1, 1, 1, .5f); foreach (float s in new[] { 1f, -1f }) { ScreenGraphic.Line(vh, new Vector2(s * 26, 0), new Vector2(s * 150, 0), 2, cr); ScreenGraphic.Line(vh, new Vector2(0, s * 26), new Vector2(0, s * 150), 2, cr); } Ring(vh, Vector2.zero, 150, 2, cr);
            Vector2 of = Vector2.ClampMagnitude(new Vector2(d.err.x, d.err.y) * Mathf.Lerp(120, 14, Mathf.InverseLerp(0, 40, d.range)), 240); bool ok = new Vector2(d.err.x, d.err.y).magnitude < .45f && d.angle < 6; var cc = ok ? Gr : Am; float r = d.roll * Mathf.Deg2Rad; Vector2 ux = new Vector2(Mathf.Cos(-r), Mathf.Sin(-r)) * 34, uy = new Vector2(-ux.y, ux.x); ScreenGraphic.Line(vh, of - ux, of + ux, 5, cc); ScreenGraphic.Line(vh, of - uy, of + uy, 5, cc);
        }
        Vector2 Scr(Camera cam, Vector3 w) { Vector3 v = cam.WorldToViewportPoint(w); return new Vector2((v.x - .5f) * root.rect.width, (v.y - .5f) * root.rect.height); }
        static void Ring(VertexHelper vh, Vector2 o, float r, float w, Color c) { for (int i = 0; i < 48; i++) { float a = i * Mathf.PI / 24, b = (i + 1) * Mathf.PI / 24; ScreenGraphic.Line(vh, o + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, o + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * r, w, c); } }
    }
}
