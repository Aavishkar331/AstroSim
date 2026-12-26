using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AstroSim
{
    /// Chapter 7: deorbit burn, re-entry, parachutes and splashdown.
    public class Entry : MonoBehaviour
    {
        public Transform ship, station, sea, drogues, mains, boat; public Renderer[] plasma; public Light glow, burnLight; public ParticleSystem splash; public Renderer burn;
        [NonSerialized] public int step; [NonSerialized] public Vector2 err; [NonSerialized] public float heat, damage, g, v, gamma; [NonSerialized] public string prompt = ""; [NonSerialized] public float cardT;
        Vector2 rate; Mission m; CameraRig rig; float burnT, B = 350, open, sway, bob, impact; Vector3 sepV; float hold, hotT, goodT; Vector2 drift; [NonSerialized] public Vector2 aim; public Transform target; public Renderer targetR;
        void Awake() { m = GetComponent<Mission>(); }
        public void Begin()
        {
            rig = FindFirstObjectByType<CameraRig>(); m.phase = Mission.Phase.Entry; m.chapter = 7; GetComponent<Belts>().FastenAll(); m.seated.SetActive(true); m.hatchOpen = 0; m.alarm = false; m.warning = ""; m.o2 = 1; m.autopilot = false; m.stage2.gameObject.SetActive(false); m.Track(340); GetComponent<StationLife>().robot.gameObject.SetActive(false); station.gameObject.SetActive(true); station.SetPositionAndRotation(Docking.Nose + new Vector3(0, .5f, 9), Quaternion.identity); sepV = new Vector3(0, .5f, 2.6f); ship.rotation = Quaternion.identity;
            step = 0; m.alt = 400000; v = 7790; m.gForce = 0; rig.SetMode(2); rig.dist = 26; rig.orbitYaw = 28; rig.orbitPitch = 10; m.objective = "Press SPACE to start the engine and leave orbit"; m.Say("Undocked. The station is drifting away. Time to go home"); err = Vector2.zero;
        }
        void Update()
        {
            if (m.phase == Mission.Phase.Splash) { After(); return; } if (m.phase != Mission.Phase.Entry) return; var kb = Keyboard.current;
            if (kb.pKey.wasPressedThisFrame) { m.autopilot = !m.autopilot; m.Say(m.autopilot ? "Autopilot steering on" : "You have control"); }
            Tick(new Vector2((kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0), (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0)), kb.spaceKey.wasPressedThisFrame, Mathf.Min(Time.deltaTime, .05f));
        }
        public void Tick(Vector2 w, bool space, float dt)
        {
            prompt = ""; if (station.gameObject.activeSelf) { station.position += sepV * dt; if (station.position.magnitude > 260) station.gameObject.SetActive(false); }
            if (step == 0)
            {
                Quaternion back = Quaternion.LookRotation(Vector3.back, Vector3.down); ship.rotation = Quaternion.Slerp(ship.rotation, back, dt); m.x += 7790 * dt * Mission.R / (Mission.R + m.alt);
                if (burnT <= 0) { prompt = "SPACE   Deorbit burn"; if (space) { burnT = .01f; m.Say("Engine burning against the orbit. We are falling home"); RocketAudio.Thud(); } }
                else { burnT += dt; burn.enabled = burnT < 6; m.throttle = burnT < 6 ? .5f : 0; m.shake = burnT < 6 ? .12f : 0; if (burnT > 6) m.fade = Mathf.Min(1, m.fade + dt); if (burnT > 7.2f) { step = 1; m.alt = 102000; v = 7815; gamma = 1.72f * Mathf.Deg2Rad; station.gameObject.SetActive(false); burn.enabled = false; m.throttle = 0; rig.SetMode(0); rig.look = 8; rig.yaw = 0; err = new Vector2(3, -4); m.objective = "W A S D: keep the square inside the circle"; m.Say("Entry interface. The air is starting to glow"); } }
                return;
            }
            m.fade = Mathf.Max(0, m.fade - dt); double h = m.alt; float warp = step == 1 ? h > 9500 ? 6 : 2 : step == 2 ? 2 : h > 1500 ? 6 : h > 60 ? 2.2f : 1; m.warp = Mathf.MoveTowards(m.warp, warp, dt * 6); float left = dt * m.warp;
            float Bw = step < 2 ? 350 : step == 2 ? 95 : 3.4f; open = Mathf.MoveTowards(open, step >= 2 ? 1 : 0, dt * .8f);
            while (left > 0 && m.alt > 0)
            {
                float s = Mathf.Min(left, .02f); left -= s; B = Mathf.Exp(Mathf.MoveTowards(Mathf.Log(B), Mathf.Log(Bw), s * .55f)); double r = Mission.R + m.alt, gr = Mission.MU / (r * r); float rho = 1.225f * Mathf.Exp(-(float)m.alt / 7200f), D = rho * v * v / 2 / B, L = v > 1500 ? .16f * D : 0; v += (-D + (float)gr * Mathf.Sin(gamma)) * s; gamma += ((float)(gr - v * v / r) * Mathf.Cos(gamma) / Mathf.Max(v, 5) - L / Mathf.Max(v, 5)) * s; gamma = Mathf.Clamp(gamma, -.1f, Mathf.PI / 2); m.alt -= v * Mathf.Sin(gamma) * s; m.x += v * Mathf.Cos(gamma) * s; g = D / 9.81f; heat = Mathf.Sqrt(rho) * v * v * v / 6e9f;
            }
            m.gForce = Mathf.Lerp(m.gForce, g, 4 * dt); m.vy = -v * Mathf.Sin(gamma); m.vx = v * Mathf.Cos(gamma); float hot = Mathf.Clamp01(heat), dyn = Mathf.Clamp01(g / 3f);
            // Buffeting pushes the capsule around. Steer against it
            if (step == 1) { if (m.autopilot) w = new Vector2(Mathf.Clamp(-err.x * .35f, -1, 1), Mathf.Clamp(-err.y * .35f, -1, 1)); float t = Time.time, k = .5f + 2.6f * hot + 1.6f * dyn; rate += (new Vector2(Mathf.PerlinNoise(t * .5f, 4) - .5f, Mathf.PerlinNoise(9, t * .46f) - .5f) * 6 * k * Game.Hard + err * (.05f + .1f * hot) * Game.Hard + w * 42 - rate * 3.4f) * dt; err += rate * dt; err = Vector2.ClampMagnitude(err, 60); float bad = Mathf.Max(0, err.magnitude - 9) / 12; damage = Mathf.Clamp01(damage + (hot * bad * .16f - .012f * (bad > 0 ? 0 : 1)) * dt); m.entryDamage = Mathf.Max(m.entryDamage, damage); m.warning = bad > 0 && hot > .1f ? "HEAT SHIELD OFF CENTRE: move the square back" : m.gForce > 4 ? "HIGH G. Breathe" : ""; if (damage >= 1) { m.Fail("The flames got past the heat shield", true); Off(); return; } }
            else { err = Vector2.Lerp(err, Vector2.zero, dt); m.warning = ""; }
            if (step == 1 && hot > .12f) { bool good = err.magnitude < 5.5f && !m.autopilot; hotT += dt; if (good) { goodT += dt; hold += dt; if (hold > 3) { hold = 0; Game.I.Add(120, "STEADY", new Color(1, .7f, .2f)); } } else hold = 0; }
            if (step == 3) { Vector3 gw = Quaternion.Euler(0, rig.orbitYaw, 0) * new Vector3(w.x, 0, w.y); if (m.autopilot) { Vector2 ap = Vector2.ClampMagnitude(aim * .12f, 1); gw = new Vector3(ap.x, 0, ap.y); } drift = Vector2.Lerp(drift, new Vector2(gw.x, gw.z) * 15 + new Vector2(Mathf.PerlinNoise(Time.time * .2f, 1) - .5f, Mathf.PerlinNoise(2, Time.time * .2f) - .5f) * 5 * Game.Hard, 2.4f * dt); aim -= drift * dt; }
            Vector3 vd = new Vector3(0, -Mathf.Sin(gamma), Mathf.Cos(gamma)), up = Vector3.Cross(vd, Vector3.right).normalized; sway += dt; Quaternion q = Quaternion.LookRotation(-vd, Mathf.Abs(vd.y) > .99f ? Vector3.back : -up) * Quaternion.Euler(err.y, err.x, 0); if (step >= 2) q *= Quaternion.Euler(Mathf.Sin(sway * 1.1f) * 5 * open, Mathf.Cos(sway * .83f) * 5 * open, 0); ship.rotation = Quaternion.Slerp(ship.rotation, q, 8 * dt);
            float flick = .8f + .35f * Mathf.PerlinNoise(Time.time * 13, 0); foreach (var p in plasma) { p.enabled = hot > .03f; p.transform.localScale = new Vector3(1 + .1f * flick, 1 + .1f * flick, Mathf.Lerp(.35f, 1, hot) * flick); p.material.SetFloat("_Power", hot * (rig.mode == 0 ? .55f : 1) * flick); } glow.intensity = hot * 5200 * flick; m.shake = Mathf.Max(hot * .28f + dyn * .3f, step >= 2 ? .05f : 0);
            // Parachutes
            if (step == 1 && h < 10000) { m.objective = "Slow enough. Open the small parachutes below 8 km"; if (h < 8000) { prompt = "SPACE   Small parachutes"; if (space) { step = 2; open = 0; drogues.gameObject.SetActive(true); RocketAudio.Thud(); m.shake = 1; m.Say("Small parachutes out"); m.objective = "Wait until 2.5 km, then open the main parachutes"; } } }
            else if (step == 2 && h < 2500) { prompt = "SPACE   Main parachutes"; if (space) { step = 3; open = 0; drogues.gameObject.SetActive(false); mains.gameObject.SetActive(true); RocketAudio.Thud(); m.shake = 1.1f; m.Say("Four good main parachutes!"); m.objective = "W A S D: move the square into the circle to land on the yellow ring"; aim = UnityEngine.Random.insideUnitCircle.normalized * 210; rig.SetMode(2); rig.orbitYaw = 0; } }
            Chute(drogues, 14, 1.2f); Chute(mains, 30, 2.4f);
            sea.gameObject.SetActive(m.alt < 21000); SeaLook(); sea.position = new Vector3(0, -(float)m.alt - 1.9f, 0); boat.gameObject.SetActive(m.alt < 4000); boat.position = new Vector3(aim.x + 34, -(float)m.alt - 1.9f, aim.y + 40); target.gameObject.SetActive(step == 3); target.position = new Vector3(aim.x, -(float)m.alt - 1.9f + Mathf.Lerp(.4f, 3, Mathf.Clamp01((float)m.alt / 150)), aim.y); if (step == 3) { m.marker = target.position; prompt = aim.magnitude < 12 ? "ON TARGET" : ""; }
            if (m.alt <= 0) { impact = v; m.alt = 0; if (v > 13) { m.Fail(step == 1 ? "No parachutes. The capsule hit the sea at " + (v * 3.6f).ToString("0") + " km/h" : "Too fast. The main parachutes were not open", true); Off(); return; } m.phase = Mission.Phase.Splash; m.gForce = 1; m.warp = 1; m.marker = null; bool on = aim.magnitude < 30; Game.I.Add(Mathf.Max(50, 800 - (int)(aim.magnitude * 9)), aim.magnitude < 10 ? "BULLSEYE LANDING" : aim.magnitude < 30 ? "ON TARGET" : aim.magnitude.ToString("0") + " m FROM TARGET", new Color(1, .85f, .25f)); Game.I.Finish(7, on, "Landed " + aim.magnitude.ToString("0") + " m from the target  (under 30)", hotT > 0 && goodT > hotT * .7f, "Heat shield steady  " + (goodT / Mathf.Max(hotT, .1f) * 100).ToString("0") + "%  (need 70)"); splash.Play(); RocketAudio.Boom(); m.shake = 1; m.warning = ""; m.objective = ""; prompt = ""; mains.gameObject.SetActive(false); rig.SetMode(2); rig.dist = 21; rig.orbitPitch = 9; rig.orbitYaw = 215; m.Say("SPLASHDOWN! Welcome home, Commander"); }
        }
        void Off() { foreach (var p in plasma) p.enabled = false; glow.intensity = 0; drogues.gameObject.SetActive(false); mains.gameObject.SetActive(false); }
        void Chute(Transform c, float len, float s) { if (!c.gameObject.activeSelf) return; float o = Mathf.SmoothStep(0, 1, open); c.position = ship.TransformPoint(new Vector3(0, 0, 2.7f)); c.rotation = Quaternion.FromToRotation(Vector3.up, new Vector3(Mathf.Sin(sway * .7f) * .05f, 1, -Mathf.Cos(gamma) + Mathf.Cos(sway * .6f) * .05f).normalized); c.localScale = new Vector3(Mathf.Lerp(.12f, 1, o), Mathf.Lerp(.6f, 1, o), Mathf.Lerp(.12f, 1, o)) * (1 + Mathf.Sin(sway * 5) * .012f); }
        /// The waves keep their place in the world while the capsule drifts over them.
        void SeaLook() { Shader.SetGlobalVector("_SeaOff", new Vector4(-aim.x, (float)(m.x % 16384) - aim.y, 0, 0)); Shader.SetGlobalFloat("_SeaT", Mathf.Repeat(Time.time, 3600)); Shader.SetGlobalFloat("_SeaFade", Mathf.InverseLerp(20000, 9000, (float)m.alt)); }
        void After()
        {
            SeaLook();             cardT += Time.deltaTime; bob += Time.deltaTime; m.shake = Mathf.MoveTowards(m.shake, 0, Time.deltaTime); foreach (var p in plasma) p.enabled = false; glow.intensity = 0; float y = Mathf.Sin(bob * 1.3f) * .22f; if (bob > 1.5f) target.gameObject.SetActive(false); target.position = new Vector3(aim.x, sea.position.y + .35f, aim.y); sea.position = new Vector3(0, -1.75f - y - Mathf.Exp(-bob * 1.2f) * Mathf.Cos(bob * 4) * -.9f, 0); ship.rotation = Quaternion.Slerp(ship.rotation, Quaternion.Euler(-90, 0, 0) * Quaternion.Euler(Mathf.Sin(bob * .9f) * 7, Mathf.Cos(bob * .75f) * 6, 0), 3 * Time.deltaTime);
            boat.gameObject.SetActive(true); Vector3 to = new Vector3(17, 0, 13), p2 = Vector3.MoveTowards(new Vector3(boat.position.x, 0, boat.position.z), to, 9 * Time.deltaTime); Vector3 dir = to - p2; boat.position = p2 + Vector3.up * (sea.position.y + Mathf.Sin(bob * 1.1f + 1) * .15f); if (dir.magnitude > 2) boat.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(Mathf.Sin(bob) * 2, 0, Mathf.Cos(bob * .8f) * 2);
        }
        public bool ShowCard => cardT > 11; public float Impact => impact;
    }
}
