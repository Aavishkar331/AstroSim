using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AstroSim
{
    /// Chapter 5: wake the station up. Also the walk back to the capsule after the spacewalk.
    public class StationLife : MonoBehaviour
    {
        public Transform station, robot, armPivot; public Figure figure; public Light[] white, red; public Renderer lamps, screens; public Renderer[] pads; public Collider[] padCols; public Transform[] filters; public Transform slot; public Renderer eyes;
        [System.NonSerialized] public Vector3 pos, vel; [System.NonSerialized] public float yaw, pitch, power, flash; [System.NonSerialized] public int task; [System.NonSerialized] public bool third; [System.NonSerialized] public string prompt = "";
        public static readonly Vector3 Panel = new Vector3(.95f, 0, 9.35f), Airlock = new Vector3(10.2f, 0, 14.85f), Dome = new Vector3(0, -3.25f, 18.15f), Exit = new Vector3(0, 0, .95f);
        static readonly Color[] PC = { new Color(1, .16f, .1f), new Color(.15f, .5f, 1), new Color(.2f, 1, .3f), new Color(1, .75f, .1f) }; static readonly float[] Tone = { 330, 440, 554, 660 };
        Mission m; CameraRig rig; MaterialPropertyBlock mpb; int[] seq = new int[5]; int round, step, got, held = -1, errors; bool showing, busy; float lit = -1, look, wait; int litPad = -1; Vector3 rv; bool[] taken = new bool[3]; readonly Vector3[] home = new Vector3[3];
        void Awake() { m = GetComponent<Mission>(); mpb = new MaterialPropertyBlock(); for (int i = 0; i < 3; i++) home[i] = filters[i].localPosition; }

        // Free space of the modules, seen as overlapping boxes
        static readonly Bounds[] Rooms = { B(-.55f, .55f, -.55f, .55f, .35f, 5), B(-1.1f, 1.1f, -1.1f, 1.1f, 3.85f, 32.45f), B(0, 11, -1.1f, 1.1f, 13.75f, 15.95f), B(-1.1f, 1.1f, -3.3f, 0, 17.05f, 19.25f), B(-.75f, .75f, -3.85f, -2, 17.4f, 18.9f) };
        static Bounds B(float x0, float x1, float y0, float y1, float z0, float z1) { var b = new Bounds(); b.SetMinMax(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1)); return b; }
        public static bool Free(Vector3 p, float r) { foreach (var b in Rooms) { Vector3 a = b.min + Vector3.one * r, c = b.max - Vector3.one * r; if (p.x >= a.x && p.x <= c.x && p.y >= a.y && p.y <= c.y && p.z >= a.z && p.z <= c.z) return true; } return false; }

        void Common()
        {
            rig = FindFirstObjectByType<CameraRig>(); m.phase = Mission.Phase.Station; station.gameObject.SetActive(true); station.SetPositionAndRotation(Docking.Nose, Quaternion.identity); m.ship.rotation = Quaternion.identity; GetComponent<Docking>().att = Quaternion.identity; m.seated.SetActive(false); m.warning = ""; m.alarm = false; m.o2 = 1;
            figure.gameObject.SetActive(true); figure.floating = true; figure.ShowHead(third); vel = Vector3.zero; robot.gameObject.SetActive(true); GetComponent<Eva>().pack.SetActive(false); rig.SetMode(6); if (m.stage2.gameObject.activeSelf) m.stage2.gameObject.SetActive(false);
        }
        public void Begin()
        {
            Common(); m.chapter = 5; m.alt = 400000; m.Track(337); pos = new Vector3(0, 0, .8f); yaw = pitch = 0; task = 0; power = 0; robot.localPosition = new Vector3(.35f, .1f, 6.2f); for (int i = 0; i < 5; i++) seq[i] = Random.Range(0, 4); if (seq[0] == seq[1] && seq[1] == seq[2]) seq[2] = (seq[2] + 1) % 4;
            m.objective = "Float into the station"; m.Say("BIT: Hello Commander! I am BIT, the station robot. Follow me, the power is out");
        }
        public void Return() { Common(); m.chapter = 6; pos = new Vector3(9.6f, 0, 14.85f); yaw = 270; pitch = 0; task = 6; power = 1; robot.localPosition = new Vector3(6.5f, .2f, 14.85f); m.objective = "Float back to your capsule"; m.Say("BIT: You saved the station! Your capsule is ready to take you home"); }

        void Update()
        {
            if (m.phase != Mission.Phase.Station) return; var kb = Keyboard.current; var ms = Mouse.current; float dt = Mathf.Min(Time.deltaTime, .05f); var d = CameraRig.Look(ms); yaw += d.x; pitch = Mathf.Clamp(pitch - d.y, -88, 88);
            if (kb.vKey.wasPressedThisFrame) { third = !third; figure.ShowHead(third); }
            Vector3 w = new Vector3((kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0), (kb.spaceKey.isPressed ? 1 : 0) - (kb.leftCtrlKey.isPressed ? 1 : 0), (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0)); if (kb.gKey.wasPressedThisFrame) ballKey = true; m.orbitWarp = task == 3 && kb.tKey.isPressed ? 45 : 1;
            Tick(w, kb.eKey.wasPressedThisFrame, ms.leftButton.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked, dt);
        }

        public void Tick(Vector3 w, bool e, bool click, float dt)
        {
            var rot = Quaternion.Euler(pitch, yaw, 0); Vector3 f = rot * Vector3.forward; vel += rot * Vector3.ClampMagnitude(w, 1) * 1.9f * dt; vel *= Mathf.Exp(-.55f * dt); vel = Vector3.ClampMagnitude(vel, 2.4f); m.player = station.position + pos; Ball(f, dt);
            if (!busy) for (int i = 0; i < 3; i++) { Vector3 q = pos; q[i] += vel[i] * dt; if (Free(q, .4f)) pos = q; else { if (Mathf.Abs(vel[i]) > .5f) RocketAudio.Step(true); vel[i] *= -.25f; } }
            figure.Trail(pos, yaw, p => Free(p, .24f), dt, out var bp, out var br); figure.transform.SetPositionAndRotation(station.position + bp, br);
            prompt = ""; m.marker = null; bool Near(Vector3 p, float r) => (p - pos).magnitude < r; Vector3 goal = pos;
            if (task == 0) { goal = Panel + new Vector3(-1.4f, .45f, -.5f); m.marker = W(Panel); if (Near(Panel, 1.9f)) { task = 1; m.objective = "Repeat the light pattern to restart the power"; m.Say("BIT: Watch the coloured pads, then click them in the same order"); round = 3; StartCoroutine(Show()); } else if (pos.z > 2.5f) m.objective = "Follow BIT to the power panel"; }
            else if (task == 1)
            {
                goal = Panel + new Vector3(-1.5f, .5f, .75f); prompt = showing ? "Watch" : "Your turn   " + step + " / " + round; if (!Near(Panel, 2.2f)) m.marker = W(Panel);
                if (click && !showing && Physics.Raycast(station.position + pos, f, out var hit, 2.4f)) for (int i = 0; i < 4; i++) if (hit.collider == padCols[i]) Press(i);
            }
            else if (task == 2)
            {
                if (held < 0)
                {
                    int best = -1; float bd = 99; for (int i = 0; i < 3; i++) if (!taken[i]) { float q = (filters[i].localPosition - pos).magnitude; if (q < bd) { bd = q; best = i; } }
                    if (best >= 0) { m.marker = W(filters[best].localPosition); goal = filters[best].localPosition + new Vector3(0, .5f, .3f); if (bd < 1.15f) { prompt = "E   Grab the filter"; if (e) { held = best; taken[best] = true; RocketAudio.Click(); } } }
                    m.objective = "Catch the floating air filters  (" + got + " / 3 fitted)";
                }
                else { m.marker = W(slot.localPosition); goal = slot.localPosition + new Vector3(.9f, .5f, 0); m.objective = "Fit the filter into the air cleaner  (" + got + " / 3)"; filters[held].localPosition = pos + rot * new Vector3(.24f, -.22f, .5f); if (Near(slot.localPosition, 1.35f)) { prompt = "E   Fit the filter"; if (e) { filters[held].localPosition = slot.localPosition + new Vector3(.06f, .3f - got * .3f, 0); filters[held].localRotation = Quaternion.Euler(0, 0, 90); held = -1; got++; Game.I.Add(200, "FILTER FITTED", new Color(.35f, 1, .55f)); RocketAudio.Thud(); if (got == 3) { task = 3; look = 0; m.objective = "Go down into the window dome and look at Earth"; m.Say("BIT: Fresh air! It smelled like feet in here. Take a break, the window dome is below the next module"); } } } }
                for (int i = 0; i < 3; i++) if (!taken[i]) { filters[i].Rotate(new Vector3(11, 17, 7) * dt); filters[i].localPosition = home[i] + new Vector3(Mathf.Sin(Time.time * .4f + i), Mathf.Cos(Time.time * .33f + i * 2), Mathf.Sin(Time.time * .27f + i)) * .16f; }
            }
            else if (task == 3)
            {
                goal = new Vector3(.6f, -1.5f, 18.6f); if (!Near(Dome, 1.5f)) m.marker = W(Dome);
                if (pos.y < -1.9f && f.y < -.05f) { look += dt; prompt = look < 5 ? "Earth, " + Earth.Place(m.x) + "      Hold T for time lapse" : "Click to take a photo      " + Earth.Place(m.x); if (look > 5 && click) { flash = 1; RocketAudio.Click(); Game.I.Add(300, "NICE SHOT", new Color(1, .85f, .25f)); task = 4; wait = 0; m.orbitWarp = 1; m.Say("BIT: Beautiful picture. My lens cap was on for mine"); m.objective = ""; } }
            }
            else if (task == 4) { wait += dt; if (wait > 3.5f) { task = 5; m.alarm = true; wait = 0; RocketAudio.Thud(); m.shake = .8f; m.objective = "Go to the airlock"; m.Say("BIT: Something hit us! The right solar wing has folded. Someone has to go outside"); } }
            else if (task == 5) { wait += dt; if (wait > 5) m.alarm = false; m.marker = W(Airlock); goal = new Vector3(8.4f, .4f, 14.85f); if (Near(Airlock, 1.3f)) { prompt = "E   Put on the jetpack and go outside"; if (e && !busy) { Game.I.Finish(5, errors == 0, "No mistakes at the power panel", Game.I.patches >= 3, "Hidden stars  " + Game.I.patches + " / 3"); StartCoroutine(Leave(() => GetComponent<Eva>().Begin(), "Airlock depressurising")); } } }
            else if (task == 6) { m.marker = W(Exit); goal = new Vector3(.3f, .35f, 5.5f); if (Near(Exit, 1.2f)) { prompt = "E   Board the capsule and undock"; if (e && !busy) StartCoroutine(Leave(() => GetComponent<Entry>().Begin(), "Hatch closed. Undocking")); } }

            // BIT glides to its goal and faces the player
            goal = new Vector3(goal.x, goal.y, goal.z); Vector3 to = goal - robot.localPosition; if (Mathf.Abs(to.z) > 1.5f && Mathf.Abs(robot.localPosition.x) > .8f && robot.localPosition.x > 1) to = new Vector3(-robot.localPosition.x, 0, 0); else if (goal.x > 1.2f && Mathf.Abs(robot.localPosition.z - 14.85f) > .5f) to = new Vector3(0, 0, 14.85f - robot.localPosition.z);
            rv = Vector3.Lerp(rv, Vector3.ClampMagnitude(to * 1.4f, 2.3f), 3 * dt); robot.localPosition += (rv + new Vector3(0, Mathf.Sin(Time.time * 1.7f) * .05f, 0)) * dt; Vector3 fp = pos - robot.localPosition; if (fp.sqrMagnitude < .35f) robot.localPosition -= fp.normalized * dt * .8f; if (fp.sqrMagnitude > .01f) robot.localRotation = Quaternion.Slerp(robot.localRotation, Quaternion.LookRotation(fp), 4 * dt); eyes.transform.localScale = new Vector3(1, Mathf.Repeat(Time.time, 3.4f) < .12f ? .1f : 1, 1);
            Lights(dt); flash = Mathf.MoveTowards(flash, 0, dt * 1.6f); lit -= dt; for (int i = 0; i < 4; i++) { float g = litPad == i && lit > 0 ? 1 : .05f; mpb.SetVector("_EmissiveColor", (Vector4)PC[i] * g * 26000); pads[i].SetPropertyBlock(mpb); }
        }
        // ---- zero-G basketball: G grabs and throws ----
        public Transform ball, hoop; [System.NonSerialized] public bool ballHeld, ballKey; [System.NonSerialized] public int baskets; Vector3 bv; float thrown = 99; Vector3 from;
        void Ball(Vector3 f, float dt)
        {
            bool key = ballKey; ballKey = false; thrown += dt; if (ballHeld) { ball.localPosition = pos + f * .62f + Vector3.down * .16f; if (key) { ballHeld = false; ball.localPosition = pos + f * .5f; bv = f * 5.2f + vel; vel -= f * .5f; thrown = 0; from = pos; RocketAudio.Thud(); } return; }
            if (key && (ball.localPosition - pos).magnitude < 1.5f) { ballHeld = true; RocketAudio.Click(); return; }
            Vector3 p = ball.localPosition, q0 = p; for (int i = 0; i < 3; i++) { Vector3 q = p; q[i] += bv[i] * dt; if (Free(q, .13f)) p = q; else { if (Mathf.Abs(bv[i]) > .6f) RocketAudio.Step(false); bv[i] *= -.82f; } } bv *= Mathf.Exp(-.12f * dt); if ((p - pos).magnitude < .4f && thrown > .6f) bv += (p - pos).normalized * .5f + vel * .4f; ball.localPosition = p; ball.Rotate(bv.z * 160 * dt, 0, -bv.x * 160 * dt, Space.World);
            Vector3 h = hoop.localPosition; if ((q0.z - h.z) * (p.z - h.z) <= 0 && thrown < 6 && q0.z != p.z) { float r = new Vector2(p.x - h.x, p.y - h.y).magnitude; if (r < .34f) { float range = Mathf.Abs(from.z - h.z); baskets++; thrown = 99; Game.I.Add(100 + Mathf.RoundToInt(range * 40), range > 5 ? "LONG SHOT  " + range.ToString("0") + " m" : "BASKET", new Color(1, .6f, .15f)); if (baskets == 1) m.Say("BIT: Beginner's luck"); else if (baskets == 3) m.Say("BIT: Okay, you are actually good at this"); } }
        }
        Vector3 W(Vector3 l) => station.position + l;
        void Lights(float dt)
        {
            float want = task >= 2 ? 1 : 0; power = Mathf.MoveTowards(power, want, dt * .7f); float p = power > 0 && power < 1 ? (Mathf.PerlinNoise(Time.time * 22, 0) > .45f ? power : power * .15f) : power; foreach (var l in white) l.intensity = 15000 * p; float rl = (1 - power) * (.55f + .45f * Mathf.Sin(Time.time * 2.4f)); foreach (var l in red) l.intensity = 11000 * rl + 1500 * (1 - power);
            mpb.SetVector("_EmissiveColor", Color.Lerp(new Color(9000 * rl + 900, 300, 120), new Color(30000, 32500, 35000), p)); lamps.SetPropertyBlock(mpb); mpb.SetVector("_EmissiveColor", new Vector4(900, 4200, 6200) * (p + .04f)); screens.SetPropertyBlock(mpb);
        }
        IEnumerator Show() { showing = true; step = 0; yield return new WaitForSeconds(1.5f); for (int i = 0; i < round; i++) { Lit(seq[i]); yield return new WaitForSeconds(.62f); } showing = false; }
        void Lit(int i) { litPad = i; lit = .4f; RocketAudio.Tone(Tone[i], .32f); }
        public int Expected => showing || task != 1 ? -1 : seq[step];
        public void Press(int i)
        {
            if (showing || task != 1) return; Lit(i); if (seq[step] != i) { errors++; Game.I.Miss("WRONG PAD"); m.Say("BIT: So close! Well, not really. Watch again"); RocketAudio.Thud(); StartCoroutine(Show()); return; }
            if (++step < round) return; Game.I.Add(round * 60, "PATTERN " + round, new Color(.4f, .86f, 1)); round++; if (round <= 5) { m.Say(round == 4 ? "BIT: Good! One more light" : "BIT: Last one"); StartCoroutine(Show()); } else { task = 2; m.Say("BIT: Power is back! Catch three air filters. Or play some zero-G basketball, I won't tell anyone"); RocketAudio.Thud(); }
        }
        IEnumerator Leave(System.Action next, string say) { busy = true; m.Say(say); RocketAudio.Hiss(.7f); while (m.fade < 1) { m.fade = Mathf.Min(1, m.fade + Time.deltaTime / 1.3f); yield return null; } RocketAudio.Hiss(0); busy = false; figure.gameObject.SetActive(false); m.marker = null; next(); while (m.fade > 0) { m.fade = Mathf.Max(0, m.fade - Time.deltaTime / 1.3f); yield return null; } }
        public void Cam(Camera cam)
        {
            Vector3 p = station.position + pos; var r = Quaternion.Euler(pitch, yaw, Mathf.Sin(Time.time * .4f) * 1.5f); if (third) { Vector3 b = pos + Vector3.up * .3f; float k = 0; while (k < 1.9f && Free(b - r * Vector3.forward * (k + .1f), .1f)) k += .08f; p = station.position + b - r * Vector3.forward * k; } cam.transform.SetPositionAndRotation(p, r); cam.fieldOfView = 76;
        }
    }
}
