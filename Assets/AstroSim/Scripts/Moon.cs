using UnityEngine;
using UnityEngine.InputSystem;

namespace AstroSim
{
    /// Shape of the lunar ground. The mesh and the physics use the same function.
    public static class MoonMap
    {
        static float Ha(int x, int y, int s) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + s * 974711); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffffff) / 16777216f; } }
        static float P(float x, float z, float s) => Mathf.PerlinNoise(x / s + 517.3f, z / s + 291.7f) - .5f;
        static float Craters(float x, float z, float cell, float r0, float r1, int seed, float chance)
        {
            float h = 0; int cx = Mathf.FloorToInt(x / cell), cz = Mathf.FloorToInt(z / cell);
            for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) { int a = cx + i, b = cz + j; if (Ha(a, b, seed) > chance) continue; float r = Mathf.Lerp(r0, r1, Ha(a, b, seed + 1) * Ha(a, b, seed + 4)), px = (a + .2f + .6f * Ha(a, b, seed + 2)) * cell, pz = (b + .2f + .6f * Ha(a, b, seed + 3)) * cell, t = Mathf.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz)) / r; if (t < 1) h += r * (.17f * (t * t - 1) + .05f * t * t * t * t); else if (t < 2.6f) h += r * .05f * Mathf.Exp(-(t - 1) * 4) * (2.6f - t) / 1.6f; }
            return h;
        }
        public static float H(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z), far = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(600, 3200, r)); float h = P(x, z, 420) * 30 + P(x, z, 110) * 8 + P(x, z, 31) * 1.5f + P(x, z, 9) * .22f + Craters(x, z, 270, 34, 105, 5, .75f) + Craters(x, z, 92, 9, 30, 17, .8f) + Craters(x, z, 33, 3, 9, 31, .8f) + far * (P(x, z, 1400) + .35f) * 620 + far * P(x, z, 380) * 130;
            float k = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(12, 34, r)); return h * k;
        }
        public static Vector3 N(float x, float z, float e = .7f) => new Vector3(H(x - e, z) - H(x + e, z), 2 * e, H(x, z - e) - H(x, z + e)).normalized;
    }

    /// Chapter 9: fly the lander down, walk in one sixth of the weight, plant the flag and drive for samples.
    public class Moon : MonoBehaviour
    {
        public Transform root, lander, rover, flag, earthBall; public Transform[] wheels, samples; public Figure man; public Renderer flame; public ParticleSystem dust, puff; public const float G = 1.62f;
        [System.NonSerialized] public int step, got; [System.NonSerialized] public bool driving, planted, air; [System.NonSerialized] public Vector3 pos, vel, tilt, rp = new Vector3(9, 0, -7); [System.NonSerialized] public float fuel = 1, thr, yaw = 30, pitch = 20, heading = 60, speed, landErr; [System.NonSerialized] public string prompt = "";
        Mission m; CameraRig rig; float wait, vy, face, dist = 24, rvy, rAir, steer, roll, plantT, airT; bool rfly, finished; Quaternion rrot = Quaternion.identity; Vector3 cam; readonly bool[] taken = new bool[3];
        static readonly Vector2 FlagAt = new Vector2(-9, 7);
        void Awake() { m = GetComponent<Mission>(); }
        static Vector3 At(float x, float z) => new Vector3(x, MoonMap.H(x, z), z);

        public void Begin()
        {
            rig = FindFirstObjectByType<CameraRig>(); m.phase = Mission.Phase.Moon; m.chapter = 9; m.alt = 400000; m.o2 = 1; m.alarm = false; m.seated.SetActive(false); m.ship.gameObject.SetActive(false); m.stage2.gameObject.SetActive(false); root.gameObject.SetActive(true); m.earth.SetSun(new Vector3(27, 62, 0));
            pos = new Vector3(-95, 330, -140); vel = new Vector3(5, -13, 8); man.gameObject.SetActive(false); flag.gameObject.SetActive(false); rp.y = MoonMap.H(rp.x, rp.z); PlaceRover(1); rig.SetMode(8); m.objective = "Land on the glowing ring"; m.Say("Two minutes from the surface. Hold SPACE for the engine, W A S D to tilt"); Place();
        }
        void Update()
        {
            if (m.phase != Mission.Phase.Moon) { if (thr > 0) { thr = 0; flame.enabled = false; } return; } var kb = Keyboard.current; float dt = Mathf.Min(Time.deltaTime, .05f); var d = CameraRig.Look(Mouse.current); yaw += d.x; pitch = Mathf.Clamp(pitch - d.y, -25, 80);
            Tick(new Vector3((kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0), 0, (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0)), kb.spaceKey.isPressed, kb.leftShiftKey.isPressed, kb.eKey.wasPressedThisFrame, dt);
        }
        public void Tick(Vector3 w, bool space, bool shift, bool e, float dt)
        {
            prompt = ""; m.marker = null; if (step == 0) Fly(w, space, dt); else if (step == 1) { wait += dt; thr = 0; if (wait > 1.6f) Out(); } else { if (driving) Drive(w, shift, e, dt); else Walk(w, space, shift, e, dt); Tasks(e, dt); }
            flame.enabled = thr > .02f; flame.transform.localScale = new Vector3(1, 1, Mathf.Max(.05f, thr) * (.92f + .16f * Mathf.PerlinNoise(Time.time * 18, 0))); var em = dust.emission; float h = pos.y - MoonMap.H(pos.x, pos.z); em.rateOverTime = step == 0 && h < 35 ? 170 * thr * (1 - h / 35) : 0; if (step == 0) dust.transform.position = At(pos.x, pos.z) + Vector3.up * .2f; m.throttle = thr; for (int i = 0; i < 3; i++) if (!taken[i]) samples[i].Rotate(0, 50 * dt, 0);
        }
        // ---- landing ----
        void Fly(Vector3 w, bool on, float dt)
        {
            Vector3 dir = Quaternion.Euler(0, yaw, 0) * Vector3.ClampMagnitude(w, 1) * Mathf.Lerp(10, 24, (pos.y - MoonMap.H(pos.x, pos.z)) / 40), side = new Vector3(vel.x, 0, vel.z); if (w.sqrMagnitude < .01f && Game.Level < 2) dir = Vector3.ClampMagnitude(-side * (Game.Level == 0 ? 7 : 4), 15); tilt = Vector3.MoveTowards(tilt, dir, 55 * dt); if (fuel <= 0) on = false; thr = Mathf.MoveTowards(thr, on ? 1 : 0, 5 * dt); fuel = Mathf.Max(0, fuel - thr * dt / (Game.Level == 0 ? 75 : Game.Level == 1 ? 55 : 42));
            Quaternion q = Rot(); vel += (q * Vector3.up * thr * 5.2f + Vector3.down * G) * dt; pos += vel * dt; float g = MoonMap.H(pos.x, pos.z), h = pos.y - g, sd = new Vector2(vel.x, vel.z).magnitude; landErr = new Vector2(pos.x, pos.z).magnitude; m.marker = root.position + Vector3.up * 1.5f; m.warning = fuel < .15f ? "FUEL LOW" : -vel.y > 3 + h * .11f ? "TOO FAST: hold SPACE" : h < 25 && sd > 3 ? "SLIDING: tilt the other way" : ""; m.shake = thr * .1f;
            if (h > 700 || landErr > 700) { m.Fail("You drifted away from the landing site"); return; } if (h > 0) { Place(); return; }
            pos.y = g; Place(); m.warning = ""; thr = 0; if (-vel.y > 4 || sd > 3.2f || tilt.magnitude > 20) { dust.transform.position = pos + Vector3.up; dust.Emit(260); RocketAudio.Boom(); lander.gameObject.SetActive(false); m.shake = 1; m.Fail(-vel.y > 4 ? "Too fast: " + (-vel.y).ToString("0.0") + " m/s down. Hold SPACE earlier and touch down below 4 m/s" : sd > 3.2f ? "Sliding sideways at " + sd.ToString("0.0") + " m/s. Let go of W A S D near the ground, the limit is 3" : "Tipped over: tilted " + tilt.magnitude.ToString("0") + " degrees. Let go of W A S D before touchdown"); return; }
            step = 1; m.shake = .5f; RocketAudio.Thud(); m.marker = null; m.objective = ""; m.Say("Contact. Engine stop. You are on the Moon!"); Game.I.Add(Mathf.Max(100, 900 - (int)(landErr * 25)), landErr < 5 ? "BULLSEYE" : landErr < 15 ? "ON THE RING" : "TOUCHDOWN", new Color(.35f, 1, .55f)); if (-vel.y < 1.5f) Game.I.Add(300, "SOFT AS A FEATHER", new Color(1, .85f, .25f)); vel = tilt = Vector3.zero;
        }
        Quaternion Rot() => tilt.sqrMagnitude < 1e-4f ? Quaternion.identity : Quaternion.AngleAxis(tilt.magnitude, Vector3.Cross(Vector3.up, tilt.normalized)); void Place() => lander.SetPositionAndRotation(pos, Rot());
        // ---- on foot ----
        void Out() { step = 2; Vector3 n = MoonMap.N(pos.x, pos.z, 3); lander.rotation = Quaternion.FromToRotation(Vector3.up, n); land = pos; pos = At(pos.x + 4.6f, pos.z); rp = At(land.x + 11, land.z - 7); rrot = Quaternion.identity; PlaceRover(1); face = yaw = 40; pitch = 10; man.gameObject.SetActive(true); m.Say("One small step. SPACE jumps, and you weigh one sixth here"); }
        Vector3 land; Vector3 FlagPos => At(land.x + FlagAt.x, land.z + FlagAt.y);
        bool Hits(Vector3 p, float r) => new Vector2(p.x - land.x, p.z - land.z).magnitude < 3.3f + r;
        void Walk(Vector3 w, bool jump, bool run, bool e, float dt)
        {
            w = Quaternion.Euler(0, yaw, 0) * Vector3.ClampMagnitude(w, 1); float top = run ? 4.4f : 1.9f; Vector3 want = w * top, v = new Vector3(vel.x, 0, vel.z); v = Vector3.MoveTowards(v, want, (air ? 1.4f : 7) * dt); vel.x = v.x; vel.z = v.z; Vector3 p = pos + v * dt; bool block = Hits(p, .4f) && !Hits(pos, .35f) || !driving && new Vector2(p.x - rp.x, p.z - rp.z).magnitude < 1.5f && new Vector2(p.x - rp.x, p.z - rp.z).magnitude < new Vector2(pos.x - rp.x, pos.z - rp.z).magnitude; if (Hits(p, .4f) && Hits(pos, .4f) && (p - land).sqrMagnitude > (pos - land).sqrMagnitude) block = false; if (block) { p = pos; vel.x = vel.z = 0; } p = Fence(p);
            float g = MoonMap.H(p.x, p.z); if (!air) { if (jump) { air = true; vy = 2.75f; airT = 0; } else if (pos.y - g > .5f) { air = true; vy = 0; airT = 0; } else p.y = g; } if (air) { airT += dt; vy -= G * dt; p.y = pos.y + vy * dt; if (p.y <= g && vy < 0) { p.y = g; air = false; RocketAudio.Step(false); puff.transform.position = p; puff.Emit(10); } } pos = p;
            if (w.sqrMagnitude > .01f) face = Mathf.MoveTowardsAngle(face, Mathf.Atan2(w.x, w.z) * Mathf.Rad2Deg, 420 * dt); man.speed = air ? 0 : v.magnitude; man.floating = air; man.tuck = Mathf.MoveTowards(man.tuck, 0, dt); man.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, face, 0)); m.player = pos + Vector3.up;
            if (!air && new Vector2(pos.x - rp.x, pos.z - rp.z).magnitude < 3) { prompt = "E   Drive the rover"; if (e) { driving = true; man.floating = false; man.sitting = true; man.speed = 0; dist = 8; RocketAudio.Click(); } }
        }
        Vector3 Fence(Vector3 p) { float r = new Vector2(p.x, p.z).magnitude; if (r > 235) { p.x *= 235 / r; p.z *= 235 / r; if (Time.time - m.calloutTime > 6) m.Say("That is far enough. The lander is the other way"); speed *= .9f; } return p; }
        // ---- rover ----
        void Drive(Vector3 w, bool boost, bool e, float dt)
        {
            float top = boost ? 17 : 11; steer = Mathf.MoveTowards(steer, w.x, 4 * dt); if (!rfly) { speed = Mathf.MoveTowards(speed, w.z > 0 ? top : w.z < 0 ? -5 : 0, (w.z != 0 ? 7 : 3) * dt); heading += steer * Mathf.Clamp(speed, -5, 8) * 10 * dt; } Vector3 f = Quaternion.Euler(0, heading, 0) * Vector3.forward, p = Fence(rp + f * speed * dt); if (Hits(p, 1.5f) && (p - land).sqrMagnitude < (rp - land).sqrMagnitude) { p = rp; if (Mathf.Abs(speed) > 3) { RocketAudio.Thud(); m.shake = .4f; } speed *= -.4f; }
            float g = MoonMap.H(p.x, p.z); roll += speed * dt; if (!rfly) { float up = (g - rp.y) / Mathf.Max(dt, 1e-4f); if (rp.y + (rvy - G * dt) * dt > g + .012f && rvy > .5f && Mathf.Abs(speed) > 4) { rfly = true; rAir = 0; rvy = Mathf.Min(rvy, 5.5f); } else { p.y = g; rvy = Mathf.Lerp(rvy, up, 1 - Mathf.Exp(-14 * dt)); } }
            if (rfly) { rAir += dt; rvy -= G * dt; p.y = rp.y + rvy * dt; if (p.y <= g) { p.y = g; rfly = false; m.shake = Mathf.Min(.6f, rAir * .25f); if (rAir > .6f) RocketAudio.Thud(); puff.transform.position = p; puff.Emit(18); if (rAir > .9f) Game.I.Add(Mathf.RoundToInt(rAir * 90), rAir > 3 ? "MOON JUMP " + rAir.ToString("0.0") + " s" : "JUMP " + rAir.ToString("0.0") + " s", new Color(1, .7f, .2f)); rvy = 0; } } rp = p; PlaceRover(dt);
            if (Mathf.Abs(speed) > 5 && !rfly) { puff.transform.position = rp - f * 1.2f; if (Random.value < dt * 22) puff.Emit(1); } yaw = Mathf.LerpAngle(yaw, heading, (Mathf.Abs(speed) > 3 ? 1.3f : 0) * dt); pos = rp; man.transform.SetPositionAndRotation(rover.TransformPoint(new Vector3(0, -.13f, -.32f)), rover.rotation); m.player = rp + Vector3.up; RocketAudio.Hum(.1f + Mathf.Abs(speed) * .018f);
            if (Mathf.Abs(speed) < 2 && !rfly) { prompt = "E   Get out"; if (e) { driving = false; man.sitting = false; RocketAudio.Hum(0); speed = 0; Vector3 r = Quaternion.Euler(0, heading, 0) * Vector3.right * 2; pos = At(rp.x + r.x, rp.z + r.z); vel = Vector3.zero; vy = 0; air = false; face = heading; } }
        }
        void PlaceRover(float dt) { Vector3 n = rfly ? Vector3.Slerp(rrot * Vector3.up, Vector3.up, dt * .6f) : MoonMap.N(rp.x, rp.z, 1.3f); Quaternion q = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0, heading, 0); rrot = Quaternion.Slerp(rrot, q, dt >= 1 ? 1 : 1 - Mathf.Exp(-9 * dt)); rover.SetPositionAndRotation(rp, rrot); for (int i = 0; i < wheels.Length; i++) wheels[i].localRotation = Quaternion.Euler(0, i < 2 ? steer * 26 : 0, 0) * Quaternion.Euler(Mathf.Repeat(roll * 130, 360), 0, 0); }
        // ---- jobs ----
        void Tasks(bool e, float dt)
        {
            if (!planted)
            {
                m.objective = "Plant the flag"; m.marker = FlagPos + Vector3.up; if (!driving && (pos - FlagPos).magnitude < 2.4f && !air) { prompt = "E   Plant the flag"; if (e) { planted = true; plantT = 0; flag.position = FlagPos; flag.rotation = Quaternion.Euler(0, 205, 0); flag.gameObject.SetActive(true); RocketAudio.Thud(); Game.I.Add(500, "TIRANGA ON THE MOON", new Color(1, .6f, .2f)); RocketAudio.Fanfare(3); m.Say("The flag is up. Now take the rover and find three glowing rocks"); } } return;
            }
            plantT += dt; flag.localScale = new Vector3(1, Mathf.SmoothStep(.05f, 1, plantT / 1.4f), 1);
            if (got < 3) { int b = -1; float bd = 1e9f; for (int i = 0; i < 3; i++) if (!taken[i]) { float q = (samples[i].position - pos).magnitude; if (q < bd) { bd = q; b = i; } } m.objective = "Collect glowing rocks  (" + got + " / 3)"; m.marker = samples[b].position + Vector3.up; if (bd < 3.6f) { taken[b] = true; samples[b].gameObject.SetActive(false); got++; Game.I.Add(400, "MOON ROCK " + got + " / 3", new Color(.5f, .8f, 1)); if (got == 3) m.Say("That is all of them. Drive back to the lander"); } return; }
            if (!finished) { m.objective = "Return to the lander"; m.marker = land + Vector3.up * 4; if ((pos - land).magnitude < 9) { finished = true; Game.I.Finish(9, landErr < 15, "Landed " + landErr.ToString("0") + " m from the centre  (under 15)", Game.I.patches >= 3, "Hidden stars  " + Game.I.patches + " / 3"); m.Say("Samples aboard. Stay as long as you like, Commander"); } } else m.objective = "Free drive. The crater rims are ramps";
        }
        public void Cam(Camera c)
        {
            Vector3 t; float want; if (step < 2) { t = lander.position + Vector3.up * 3; float h = pos.y - MoonMap.H(pos.x, pos.z); want = Mathf.Lerp(16, 26, h / 120); } else if (driving) { t = rp + Vector3.up * 1.6f; want = 7.5f + Mathf.Abs(speed) * .12f; } else { t = pos + Vector3.up * 1.6f; want = 4; } dist = Mathf.Lerp(dist, want, 1 - Mathf.Exp(-3 * Time.deltaTime));
            var q = Quaternion.Euler(pitch, yaw, 0); Vector3 p = t + q * new Vector3(step == 2 && !driving ? .5f : 0, .1f, -dist); p.y = Mathf.Max(p.y, MoonMap.H(p.x, p.z) + .45f); float s = m.shake; m.shake = Mathf.MoveTowards(m.shake, 0, Time.deltaTime); Quaternion lk = Quaternion.Slerp(q, Quaternion.LookRotation(t + q * Vector3.forward * 3 - p), .8f); c.transform.SetPositionAndRotation(p, lk * Quaternion.Euler((Mathf.PerlinNoise(Time.time * 17, 0) - .5f) * 4 * s, (Mathf.PerlinNoise(0, Time.time * 17) - .5f) * 4 * s, 0)); c.fieldOfView = 60 + (driving ? Mathf.Abs(speed) : 0); earthBall.position = p + new Vector3(.10f, .25f, .96f).normalized * 9000;
        }
        public string Info() => step == 0 ? "HEIGHT  " + Mathf.Max(0, pos.y - MoonMap.H(pos.x, pos.z)).ToString("0") + " m\nDOWN  " + (-vel.y).ToString("0.0") + " m/s\nSIDEWAYS  " + new Vector2(vel.x, vel.z).magnitude.ToString("0.0") + " m/s\nTO THE RING  " + landErr.ToString("0") + " m\nFUEL  " + (fuel * 100).ToString("0") + "%" : driving ? "SPEED  " + (Mathf.Abs(speed) * 3.6f).ToString("0") + " km/h" + (rfly ? "\nAIR  " + rAir.ToString("0.0") + " s" : "") : "";
    }
}
