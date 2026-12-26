using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

namespace AstroSim
{
    /// Whole mission: chapter flow, manual ascent physics and failure rules.
    /// The ship stays at the origin and the world moves, so there is no float jitter.
    public class Mission : MonoBehaviour
    {
        public enum Phase { Menu, Boarding, Strapping, Prelaunch, Countdown, Stage1, Separation, Stage2, Orbit, ZeroG, Docking, Docked, Station, Eva, Entry, Splash, Failed, Moon }
        public static Mission I;
        static int startChapter;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { startChapter = 0; I = null; }

        public Transform ship, world, stage1, stage2, hatch, accessArm;
        public GameObject seated;
        public Volume volume;
        public ParticleSystem padSmoke, trail, boom;
        public Renderer[] flames1, flames2;
        public Light engineLight;

        [NonSerialized] public Phase phase;
        [NonSerialized] public int chapter;
        [NonSerialized] public double alt = 66, x, lat, vx, vy, vz, met = -10;
        [NonSerialized] public float throttle, gForce = 1, pitch, yaw, q, aoa, stress, shake, warp = 1, fuel1 = 1, fuel2 = 1, o2 = 1, targetPitch;
        [NonSerialized] public double perigee = -6000, apogee;
        [NonSerialized] public float orbitWarp = 1, fade, evaAir = 1, entryDamage; [NonSerialized] public int evaHits; [NonSerialized] public Vector3? marker; Vector3 playerPos; int playerFrame = -9; /// Where the player's body is. Empty when no chapter script has set it in the last frame.
        public Vector3? player { get { return Time.frameCount - playerFrame <= 1 ? (Vector3?)playerPos : null; } set { if (value.HasValue) { playerPos = value.Value; playerFrame = Time.frameCount; } } }
         [NonSerialized] public Gates gates; Game game; public Earth earth; public Transform lift;
        [NonSerialized] public bool autopilot, separated, alarm;
        [NonSerialized] public string callout = "", objective = "", failReason = "", warning = "";
        [NonSerialized] public float calloutTime = -99, maxStress, orbitError, o2Left = 1, dockSpeed, dockOffset, boardTime, missionTime, hatchOpen = 1, armSwing;
        [NonSerialized] public bool[] armed = new bool[6];
        public static readonly string[] SwitchNames = { "BATTERY", "COMMS", "O2 FLOW", "FUEL PUMP", "GUIDANCE", "ARM" };
        public event Action<string> Said;

        public const double G0 = 9.81, R = 6378100, MU = 3.986e14;
        public const float QLimit = 22500, QALimit = 380000;
        public static float PathAt(float t) { for (int i = 0; i < PT.Length - 1; i++) if (t >= PT[i] && t < PT[i + 1]) return Mathf.Lerp(PA[i], PA[i + 1], (t - PT[i]) / (PT[i + 1] - PT[i])); return PA[PA.Length - 1]; }
        [NonSerialized] public string cutHint = ""; double lastErr = 1e18, accel = 1;
        static readonly float[] PT = { 0, 12, 30, 60, 100, 150 }, PA = { 0, 0, 9, 27, 48, 63 };
        VisualEnvironment env; PhysicallyBasedSky sky; VolumetricClouds clouds;
        double lastSkyAlt = -1; [NonSerialized] public float pathPitch; [NonSerialized] public Vector2 steer; Vector2 steerRate; float sepTime = -1, fault1, fault2, fault3, ignored; Vector3 sepVel, sep2Vel; bool orbitCalled, s2drift, sawChase; int nextCall;
        static readonly (float t, string s)[] Calls = { (9, "Tower cleared"), (14, "Pitch program. Start tilting"), (48, "Max Q coming up. Watch the pressure"), (88, "Max Q is behind you"), (135, "Three G. Stand by for staging"), (300, "Trajectory looks good from here"), (430, "Getting close. Watch the perigee") }; CameraRig rig;

        public double Speed => Math.Sqrt(vx * vx + vy * vy + vz * vz);
        public bool AllArmed { get { foreach (var a in armed) if (!a) return false; return true; } }
        public bool Flying => phase == Phase.Stage1 || phase == Phase.Separation || phase == Phase.Stage2;
        public bool GuidanceOk => armed[4];

        void Awake() { I = this; }

        void Start()
        {
            rig = FindFirstObjectByType<CameraRig>(); gates = GetComponent<Gates>(); game = GetComponent<Game>();
            var p = volume.profile;
            p.TryGet(out env); p.TryGet(out sky); p.TryGet(out clouds);
            SetFlames(flames1, 0); SetFlames(flames2, 0);
            fault1 = UnityEngine.Random.Range(96f, 122f); fault2 = UnityEngine.Random.Range(225f, 275f); fault3 = UnityEngine.Random.Range(320f, 380f);
            BeginChapter(startChapter);
            ApplyWorld(true);
        }

        public void Say(string s) { callout = s; calloutTime = Time.time; Said?.Invoke(s); }

        // ---------- chapters ----------
        public void BeginChapter(int c)
        {
            chapter = c; game.StartChapter(c);
            if (c == 0) { phase = Phase.Menu; seated.SetActive(false); rig.SetMode(4); return; }
            if (c == 1) { phase = Phase.Boarding; seated.SetActive(false); objective = "Walk to the tower lift"; Say("Good morning, Commander. Your rocket is waiting"); GetComponent<Walker>().Begin(); return; }
            GetComponent<Walker>().Hide(); seated.SetActive(true); GetComponent<Belts>().FastenAll(); hatchOpen = 0; armSwing = 1;
            if (c == 2) { rig.SetMode(0); EnterPrelaunch(); return; }
            // Later chapters start in orbit
            for (int i = 0; i < 6; i++) armed[i] = true;
            alt = 200000; vx = Math.Sqrt(MU / (R + alt)); vy = 0; pitch = 90; met = 560; separated = true; stage1.gameObject.SetActive(false); fuel1 = 0; fuel2 = .06f; OrbitNumbers();
            stage2.gameObject.SetActive(c <= 4);
            if (c == 3) { phase = Phase.Orbit; Track(306); rig.SetMode(0); Say("You are in orbit"); objective = "Press E to unbuckle"; }
            else if (c == 4) GetComponent<Docking>().Begin(); else if (c == 5) GetComponent<StationLife>().Begin(); else if (c == 6) GetComponent<Eva>().Begin(); else if (c == 8) GetComponent<Eva>().BeginRace(); else if (c == 9) GetComponent<Moon>().Begin(); else GetComponent<Entry>().Begin();
        }
        /// Puts the ship over a chosen part of its ground track, in degrees from the launch site.
        public void Track(float deg) { x = deg * Math.PI / 180 * R; lat = 0; earth.SetSun(new Vector3(30, 38, 0)); lastSkyAlt = -1; }
        public void Load(int c) { startChapter = c; SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); }

        public void EnterPrelaunch() { phase = Phase.Prelaunch; chapter = Mathf.Max(chapter, 2); objective = "Flip all six switches, then press LAUNCH"; Say("Hatch closed. Begin the launch checklist"); }

        public void ToggleSwitch(int i)
        {
            if (phase == Phase.Prelaunch)
            {
                armed[i] = !armed[i]; Say(AllArmed ? "All systems go. Press LAUNCH" : SwitchNames[i] + (armed[i] ? " on" : " off"));
            }
            else if (!armed[i]) { armed[i] = true; game.Add(150, "QUICK FIX", new Color(.4f, .86f, 1)); Say(SwitchNames[i] + " restored. Good work"); }
        }

        public void Launch()
        {
            if (phase != Phase.Prelaunch) return;
            if (!AllArmed) { Say("Launch inhibited: flip all six switches first"); return; }
            phase = Phase.Countdown; met = -10; FlightLog.Begin(); marker = null; objective = "Get ready to steer with W A S D"; Say("Go for launch. T minus ten");
        }

        public void Fail(string why, bool explode = false)
        {
            if (phase == Phase.Failed) return;
            if (Flying) FlightLog.End(this, why, accel); cutHint = ""; phase = Phase.Failed; failReason = why; throttle = 0; objective = ""; warning = ""; alarm = false; SetFlames(flames1, 0); SetFlames(flames2, 0);
            if (explode) { boom.transform.position = ship.position - ship.forward * 14; boom.Play(); foreach (var r in ship.GetComponentsInChildren<Renderer>()) r.enabled = false; rig.SetMode(2); rig.dist = 190; shake = 1.5f; RocketAudio.Boom(); }
            Cursor.lockState = CursorLockMode.None;
        }

        // ---------- loop ----------
        void Update()
        {
            var kb = Keyboard.current; if (kb == null) return;
            if (phase == Phase.Menu)
            {
                if (kb.enterKey.wasPressedThisFrame || kb.digit1Key.wasPressedThisFrame) Load(1); else if (kb.digit2Key.wasPressedThisFrame) Load(2); else if (kb.digit3Key.wasPressedThisFrame) Load(3); else if (kb.digit4Key.wasPressedThisFrame) Load(4); else if (kb.digit5Key.wasPressedThisFrame) Load(5); else if (kb.digit6Key.wasPressedThisFrame) Load(6); else if (kb.digit7Key.wasPressedThisFrame) Load(7); else if (kb.digit8Key.wasPressedThisFrame) Load(8); else if (kb.digit9Key.wasPressedThisFrame) Load(9); if (kb.dKey.wasPressedThisFrame) { Game.Level++; RocketAudio.Click(); } if (kb.qKey.wasPressedThisFrame && !Application.isEditor) Application.Quit();
                return;
            }
            if (kb.mKey.wasPressedThisFrame) { Load(0); return; } if (phase == Phase.Splash && kb.digit9Key.wasPressedThisFrame) { Load(9); return; }
            if (Flying || phase == Phase.Prelaunch) { var dk = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key, kb.digit5Key, kb.digit6Key }; for (int i = 0; i < 6; i++) if (dk[i].wasPressedThisFrame) { RocketAudio.Click(); ToggleSwitch(i); } }
            if (kb.rKey.wasPressedThisFrame && phase != Phase.Docking) { Load(chapter); return; }
            if (kb.backspaceKey.wasPressedThisFrame) { Load(chapter); return; }
            if (phase != Phase.Failed && phase != Phase.Splash) missionTime += Time.deltaTime;

            hatch.localRotation = Quaternion.Euler(0, 0, Mathf.SmoothStep(0, 115, hatchOpen)); accessArm.localRotation = Quaternion.Euler(0, Mathf.SmoothStep(0, 1, armSwing) * 80, 0);

            if (phase == Phase.Countdown || Flying)
            {
                bool fast = kb.tKey.isPressed && (autopilot || phase == Phase.Stage2);
                float want = phase == Phase.Countdown || phase == Phase.Separation || met < 22 ? 1 : phase == Phase.Stage2 && perigee > -1300000 ? 1.2f : fast ? 10 : phase == Phase.Stage2 ? 6 : 2;
                warp = Mathf.MoveTowards(warp, want, Time.deltaTime * (want < warp ? 12 : 4));
                FlightInput(kb, Mathf.Min(Time.deltaTime, .05f));
                Step(Mathf.Min(Time.deltaTime, .05f) * warp);
                if (Flying) Rules(Mathf.Min(Time.deltaTime, .05f));
            }
            else
            {
                if (phase != Phase.Entry) warp = 1;
                if (phase >= Phase.Orbit && phase <= Phase.Eva) { gForce = 0; x += vx * Time.deltaTime * R / (R + alt) * orbitWarp; }
                if (phase >= Phase.Orbit && phase <= Phase.Entry && alt > 60000) earth.MoveSun(x);
                if (phase == Phase.Docked && kb.eKey.wasPressedThisFrame && GetComponent<Docking>().Settled && fade <= 0) StartCoroutine(Enter());
                if (phase == Phase.Orbit && kb.eKey.wasPressedThisFrame && fade <= 0) Blink(() => { if (chapter == 3 && x < 1e7) Track(306); GetComponent<ZeroG>().Begin(); });
            }
            Visuals(); ApplyWorld(false);
        }

        IEnumerator Enter() { RocketAudio.Hiss(.5f); while (fade < 1) { fade = Mathf.Min(1, fade + Time.deltaTime); yield return null; } RocketAudio.Hiss(0); GetComponent<StationLife>().Begin(); while (fade > 0) { fade = Mathf.Max(0, fade - Time.deltaTime); yield return null; } }
        public void Blink(Action a) { StartCoroutine(BlinkCo(a)); }
        IEnumerator BlinkCo(Action a) { while (fade < 1) { fade = Mathf.Min(1, fade + Time.deltaTime * 1.4f); yield return null; } a(); while (fade > 0) { fade = Mathf.Max(0, fade - Time.deltaTime * 1.4f); yield return null; } }

        void FlightInput(Keyboard kb, float dt)
        {
            if (kb.pKey.wasPressedThisFrame) { autopilot = !autopilot; Say(autopilot ? "Autopilot on. Rings give no points" : "You have control"); }
            float cw = (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0), cy = (kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0);
            if (phase == Phase.Countdown) return; if (met > 1.5 && !sawChase) { sawChase = true; rig.SetMode(2); rig.dist = 120; rig.orbitYaw = 215; rig.orbitPitch = 4; }
            if (kb.leftShiftKey.isPressed) throttle = Mathf.Min(1, throttle + dt * .7f);
            if (kb.leftCtrlKey.isPressed) throttle = Mathf.Max(phase == Phase.Stage1 ? .75f : .4f, throttle - dt * .7f);
            if (kb.spaceKey.wasPressedThisFrame) Stage();
            if (kb.xKey.wasPressedThisFrame && phase == Phase.Stage2) Cutoff();
            Attitude(cw, cy, dt);
        }

        /// How far the nose may leave the planned path, in degrees.
        public float SteerLimit => (Game.Level == 2 ? 20 : 17) * Mathf.Lerp(1, .6f, q / 20000f) * Mathf.InverseLerp(7, 12, (float)met);

        /// The rocket follows the planned path by itself. The player steers around it: up and right are screen directions, the nose stops when the key is released.
        public void Attitude(float up, float right, float dt)
        {
            if (autopilot || Game.Level == 0 && phase == Phase.Stage1) throttle = Mathf.MoveTowards(throttle, phase == Phase.Stage1 && q > 18500 ? .75f : 1, dt * .5f * (phase == Phase.Stage1 ? 1 : 0));
            pathPitch = Mathf.MoveTowards(pathPitch, targetPitch, (8 + 5 * warp) * dt);
            Vector2 key = Vector2.ClampMagnitude(new Vector2(right, -up), 1), gap = (gates.has ? new Vector2(gates.aimY, gates.aimP) : Vector2.zero) - steer, want;
            if (autopilot) want = Vector2.ClampMagnitude(gap * 2.5f, 12);
            else if (key.sqrMagnitude > .01f)
            {
                want = key * 15;
                // Easy: also slides gently into line with the ring, across the direction being steered
                if (Game.Level == 0 && gates.has) { Vector2 k = key.normalized; want += Vector2.ClampMagnitude((gap - k * Vector2.Dot(gap, k)) * 1.3f, 6); }
            }
            else if (!gates.has) want = Vector2.ClampMagnitude(gap, 3);
            else want = gap.magnitude < (Game.Level == 0 ? 7 : Game.Level == 1 ? 3.5f : 0) ? gap * 1.3f : Vector2.zero;
            steerRate = Vector2.MoveTowards(steerRate, want, 70 * dt); steer = Vector2.ClampMagnitude(steer + steerRate * dt, SteerLimit);
            float t = Time.time, w = (.25f + Mathf.Clamp01(q / 20000f) * .9f) * Game.Hard; if (throttle < .05f) w *= .2f;
            pitch = Mathf.Clamp(pathPitch + steer.y + (Mathf.PerlinNoise(t * .6f, 3) - .5f) * w, -40, 150); yaw = steer.x + (Mathf.PerlinNoise(8, t * .55f) - .5f) * w;
        }

        public void Stage()
        {
            if (phase == Phase.Stage1 && fuel1 <= .12f) { phase = Phase.Separation; throttle = 0; separated = true; fuel1 = 0; rig.dist = Mathf.Min(rig.dist, 62); game.Add(300, "STAGING", new Color(1, .7f, .2f)); Say("Stage separation confirmed"); objective = "Press SPACE to ignite the second stage"; }
            else if (phase == Phase.Stage1) Say("Too early. Stage 1 still has fuel");
            else if (phase == Phase.Separation && sepTime > 0 && Time.time - sepTime > 1.2f) { phase = Phase.Stage2; throttle = 1; Say("Second stage ignition"); objective = "Follow the guide. Cut engines with X when PERIGEE is above 150 km"; }
        }

        public void Cutoff()
        {
            if (perigee < 150000) { Say("Not in orbit yet. Perigee must be above 150 km"); return; }
            cutHint = ""; throttle = 0; phase = Phase.Orbit; chapter = 3; yaw = 0; alarm = false; for (int i = 0; i < 6; i++) armed[i] = true;
            orbitError = (float)(Math.Abs(apogee - 200000) + Math.Abs(perigee - 200000)) / 2000f; o2 = 1; warning = ""; FlightLog.End(this, "", accel);
            game.Finish(2, game.gates > 0 && game.gateHits >= game.gates * .6f, "Rings  " + game.gateHits + " / " + game.gates + "  (need 60%)", maxStress < .35f, "Rocket undamaged"); Say("Engine cutoff. Welcome to orbit, Commander. You are weightless"); objective = "Press E to unbuckle";
        }

        public void Step(double total) { while (total > 0) { double dt = Math.Min(total, .02); total -= dt; Tick(dt); } }

        void Tick(double dt)
        {
            met += dt;
            if (phase == Phase.Countdown) { throttle = Mathf.Clamp01((float)(met + 3) / 2f); if (met >= 0) { phase = Phase.Stage1; objective = "Steer the crosshair into the rings with W A S D"; Say("LIFTOFF! Fly through the rings"); } return; }
            if (!Flying) return;
            double r = R + alt, g = MU / (r * r), T = 0, t = met;
            if (phase == Phase.Stage1)
            {
                float f = fuel1 > 0 ? throttle : 0; T = G0 * 1.35 * f / (1 - .64 * (1 - fuel1)); if (!armed[3]) T *= .45; fuel1 = Mathf.Max(0, fuel1 - f * (float)dt / 150f);
                targetPitch = PA[PA.Length - 1]; for (int i = 0; i < PT.Length - 1; i++) if (t >= PT[i] && t < PT[i + 1]) targetPitch = Mathf.Lerp(PA[i], PA[i + 1], (float)(t - PT[i]) / (PT[i + 1] - PT[i]));
                if (fuel1 <= 0) objective = "Fuel empty. Press SPACE to separate stage 1";
            }
            else
            {
                double full = G0 * .95 / (1 - .74 * (1 - fuel2)); accel = full;
                if (phase == Phase.Stage2) { float f = fuel2 > 0 ? throttle : 0; T = full * f * (armed[3] ? 1 : .45); fuel2 = Mathf.Max(0, fuel2 - f * (float)dt / 450f); }
                double vd = Math.Max(-60, Math.Min(1300, (200000 - alt) / 90)), c = (g - vx * vx / r + .05 * (vd - vy)) / full;
                targetPitch = (float)(Math.Acos(Math.Max(-.3, Math.Min(.78, c))) * Mathf.Rad2Deg);
            }
            Vector3 d = Attitude() * Vector3.forward;
            vy += (T * d.y - g + vx * vx / r) * dt; vx += T * d.z * dt; vz += T * d.x * dt;
            if (alt <= 66 && vy < 0 && met < 15) vy = 0;
            alt += vy * dt; x += vx * dt * R / r; lat += vz * dt;
            FlightLog.Rec(met, x, alt); gForce = (float)(T / G0); q = (float)(.5 * 1.225 * Math.Exp(-alt / 7600) * Speed * Speed);
            aoa = Speed > 60 ? Vector3.Angle(d, new Vector3((float)vz, (float)vy, (float)vx)) : 0;
            OrbitNumbers();
        }

        public Quaternion Attitude() => Quaternion.Euler(-90f + pitch, 0, 0) * Quaternion.Euler(0, yaw, 0);

        void OrbitNumbers()
        {
            double r = R + alt, vh2 = vx * vx + vz * vz, E = (vh2 + vy * vy) / 2 - MU / r; if (E >= 0) { apogee = 1e8; return; }
            double a = -MU / (2 * E), e = Math.Sqrt(Math.Max(0, 1 + 2 * E * r * r * vh2 / (MU * MU))); perigee = a * (1 - e) - R; apogee = a * (1 + e) - R;
        }

        void Rules(float dt)
        {
            warning = "";
            float over = Mathf.Max(0, q / QLimit - 1) * 3f + Mathf.Max(0, q * aoa / QALimit - 1) * .35f;
            stress = Mathf.Clamp(stress + (over > 0 ? over * Game.Hard : -.06f) * dt, 0, 1.01f); maxStress = Mathf.Max(maxStress, stress);
            if (q > QLimit * .93f) warning = "AIR PRESSURE HIGH: hold CTRL to throttle down"; if (q * aoa > QALimit * .7f) warning = "SIDE LOAD: steer back to the guide"; if (phase == Phase.Stage1 && vy < -2) warning = "LOSING HEIGHT: hold SHIFT and point the nose up";
            if (phase == Phase.Stage1 && met > 20 && (Mathf.Abs(yaw) > 20 || Mathf.Abs(pitch - targetPitch) > 20)) warning = "LEAVING THE SAFE CORRIDOR: steer back to the middle";
            while (nextCall < Calls.Length && met >= Calls[nextCall].t) { if (met < Calls[nextCall].t + 6 && !alarm) Say(Calls[nextCall].s); nextCall++; }
            if (phase == Phase.Stage2 && perigee > -1500000 && perigee < 150000 && !alarm) objective = "Nearly in orbit. Hold CTRL to throttle down, press X at PERIGEE 150 km";
            // Failures the player must fix on the switch panel
            if (met > fault1 && fault1 > 0) { fault1 = -1; armed[3] = false; ignored = 0; Say("Fuel pump tripped! Thrust is dropping"); }
            if (met > fault2 && fault2 > 0 && phase == Phase.Stage2) { fault2 = -1; armed[4] = false; ignored = 0; Say("Guidance computer reset! The steering guide is gone"); }
            if (met > fault3 && fault3 > 0 && phase == Phase.Stage2) { fault3 = -1; armed[2] = false; ignored = 0; Say("Oxygen valve closed! You have 25 seconds"); }
            alarm = !armed[2] || !armed[3] || !armed[4];
            if (alarm) { ignored += dt; warning = "MASTER ALARM: turn on " + (!armed[3] ? "FUEL PUMP" : !armed[2] ? "O2 FLOW" : "GUIDANCE") + "  (press " + (!armed[3] ? "4" : !armed[2] ? "3" : "5") + ")"; }
            o2 = Mathf.Clamp01(o2 + (armed[2] ? .1f : -1f / 25f) * dt);

            if (stress >= 1) Fail(q > QLimit ? "Too fast in thick air. The rocket broke up at max Q" : "The rocket turned sideways in the airflow and broke up", true);
            else if (alt < 60 && met > 3) Fail("The rocket hit the ground", true);
            else if (o2 <= 0) Fail("The cabin ran out of oxygen");
            else if (phase == Phase.Stage1 && met > 20 && (Mathf.Abs(yaw) > 38 || Mathf.Abs(pitch - targetPitch) > 38)) Fail("Left the safe corridor. Range safety destroyed the rocket", true);
            else if (phase == Phase.Stage1 && alt < 30000 && pitch > 88) Fail("Tilted over too early. Range safety ended the flight", true);
            else if (phase == Phase.Stage2 && fuel2 <= 0 && perigee < 150000) Fail("Out of fuel " + Math.Max(0, 7790 - Math.Sqrt(vx * vx + vz * vz)).ToString("0") + " m/s short of orbit");
            else if (phase >= Phase.Separation && alt < 40000 && vy < 0) Fail("The rocket fell back into the atmosphere", true);
            else if (apogee > 1.5e6 && perigee > 0) Fail("Overshot. The orbit is far too high to reach the station");
            if (phase == Phase.Stage2)
            {
                // The best moment to cut is when highest and lowest point are both closest to 200 km
                double er = Math.Abs(apogee - 200000) + Math.Abs(perigee - 200000); bool worse = er > lastErr; lastErr = er; cutHint = perigee > 150000 ? "X   CUT THE ENGINE NOW" : perigee > -400000 ? "Get ready on X" : ""; if (perigee > 150000 && worse && (autopilot || Game.Level == 0)) { Cutoff(); return; }
            }
            if (phase == Phase.Stage2 && !orbitCalled && perigee > 150000) { orbitCalled = true; objective = "ORBIT ACHIEVED. Press X to cut the engine"; Say("Orbit achieved. Cut the engine with X"); }
            if (perigee > -1500000 && phase == Phase.Stage2) warp = Mathf.Min(warp, 1);
        }

        void Visuals()
        {
            bool s1 = phase == Phase.Countdown || phase == Phase.Stage1 && fuel1 > 0, s2 = phase == Phase.Stage2 && fuel2 > 0;
            float air = Mathf.Clamp01((float)alt / 60000f);
            SetFlames(flames1, s1 ? throttle : 0); SetFlames(flames2, s2 ? throttle : 0);
            foreach (var f in flames1) if (f) { var s = f.transform.localScale; f.transform.localScale = new Vector3(1 + 2.5f * air, 1 + 2.5f * air, s.z); }
            engineLight.intensity = s1 && alt < 3000 ? throttle * 6e6f * (.9f + .1f * Mathf.PerlinNoise(Time.time * 20, 0)) : 0;
            var pe = padSmoke.emission; pe.enabled = s1 && throttle > .05f && alt < 700; var te = trail.emission; te.enabled = phase == Phase.Stage1 && s1 && alt > 250 && alt < 35000;
            float ign = s1 ? throttle * Mathf.Lerp(.55f, .16f, Mathf.Clamp01((float)alt / 4000f)) : s2 ? .05f : 0;
            if (phase == Phase.Entry || phase == Phase.Splash) return; if (phase == Phase.Boarding) { shake = Mathf.MoveTowards(shake, 0, Time.deltaTime * 1.5f); return; }
            float want = phase == Phase.Failed ? 0 : ign + (Flying ? Mathf.Clamp01(q / 25000f) * .35f + stress * .8f : 0);
            shake = Mathf.MoveTowards(shake, want, Time.deltaTime * 1.5f);
            if (separated && stage1.gameObject.activeSelf)
            {
                if (sepTime < 0) { sepTime = Time.time; shake = .9f; stage1.SetParent(null, true); sepVel = -ship.forward * 5f; RocketAudio.Thud(); }
                sepVel -= ship.forward * gForce * 9.8f * Time.deltaTime; stage1.position += sepVel * Time.deltaTime; stage1.Rotate(Vector3.right, 1.2f * Time.deltaTime, Space.World);
                if (Time.time - sepTime > 25) stage1.gameObject.SetActive(false);
            }
            if (s2drift && stage2.gameObject.activeSelf) { sep2Vel -= ship.forward * .25f * Time.deltaTime; stage2.position += sep2Vel * Time.deltaTime; if (stage2.position.magnitude > 260) stage2.gameObject.SetActive(false); }
        }
        public void DropStage2() { s2drift = true; stage2.SetParent(null, true); sep2Vel = -ship.forward * 1.5f; }

        static void SetFlames(Renderer[] rs, float k) { foreach (var r in rs) if (r) { r.enabled = k > .02f; var s = r.transform.localScale; r.transform.localScale = new Vector3(s.x, s.y, Mathf.Max(.05f, k)); } }

        void ApplyWorld(bool force)
        {
            if (phase < Phase.Orbit) ship.rotation = Attitude(); else if (phase == Phase.Orbit || phase == Phase.ZeroG) { pitch = Mathf.MoveTowards(pitch, 90, 4 * Time.deltaTime); ship.rotation = Attitude(); }
            world.position = new Vector3(-(float)lat, -(float)alt, -(float)x);
            bool near = alt < 60000 && phase < Phase.Orbit || alt < 60000 && phase == Phase.Failed && chapter < 3; if (world.gameObject.activeSelf != near) world.gameObject.SetActive(near);
            if (force || Math.Abs(alt - lastSkyAlt) > Math.Max(2, alt * .004) || alt > 100000 && Time.frameCount % 20 == 0)
            {
                lastSkyAlt = alt;
                if (env) { env.centerMode.Override(VisualEnvironment.PlanetMode.Manual); env.planetCenter.Override(new Vector3(0, -(float)((R + alt) / 1000), 0)); }
                if (sky) { sky.planetRotation.Override(new Vector3(-(float)(x / R) * Mathf.Rad2Deg, 0, 0)); sky.spaceEmissionMultiplier.Override(9000 * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(25000, 90000, (float)alt))); }
                if (clouds) clouds.enable.Override(alt < 45000);
            }
        }
    }
}
