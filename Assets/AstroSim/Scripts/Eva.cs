using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AstroSim
{
    /// Chapter 6: jetpack repair of the folded solar wing while debris flies past.
    public class Eva : MonoBehaviour
    {
        public Transform station, wing; public Figure figure; public CharacterController body; public ParticleSystem jet; public ParticleSystem[] sparks; public Vector3[] points; public Transform rockPrefab; public GameObject pack;
        [System.NonSerialized] public Vector3 vel; [System.NonSerialized] public float yaw, pitch, fuel = 1, air = 1, unfold; [System.NonSerialized] public int done, hits; [System.NonSerialized] public bool third = true; [System.NonSerialized] public string prompt = "";
        Mission m; CameraRig rig; float work, storm = -1, warnT, cool; bool stormed, busy; readonly Transform[] rocks = new Transform[34]; readonly Vector3[] rockV = new Vector3[34]; static readonly Vector3 Door = new Vector3(13.1f, 0, 14.85f); Vector3 stormDir = new Vector3(-.93f, .12f, -.35f).normalized;
        void Awake() { m = GetComponent<Mission>(); }
        public void Begin()
        {
            rig = FindFirstObjectByType<CameraRig>(); m.phase = Mission.Phase.Eva; m.chapter = 6; m.seated.SetActive(false); m.o2 = 1; m.alarm = false; m.alt = 400000; m.Track(344); station.gameObject.SetActive(true); station.SetPositionAndRotation(Docking.Nose, Quaternion.identity); m.ship.rotation = Quaternion.identity; GetComponent<Docking>().att = Quaternion.identity; m.stage2.gameObject.SetActive(false);
            var sl = GetComponent<StationLife>(); sl.robot.gameObject.SetActive(false); foreach (var l in sl.white) l.intensity = 0; foreach (var l in sl.red) l.intensity = 0; figure.gameObject.SetActive(true); figure.floating = true; figure.ShowHead(third); pack.SetActive(true); body.enabled = false; body.transform.position = station.position + Door + Vector3.right * .8f; body.enabled = true; body.gameObject.SetActive(true); vel = new Vector3(.5f, .1f, 0); yaw = 60; pitch = -12; done = 0; fuel = air = 1; rig.SetMode(7); foreach (var s in sparks) s.Play();
            m.objective = "Fly to the damaged wing and repair three joints"; m.Say("You are outside. Use the jetpack gently, and do not drift away");
        }
        // ---- jetpack race ----
        public Transform racePrefab; [System.NonSerialized] public bool race, raceDone; [System.NonSerialized] public int ring; [System.NonSerialized] public float clock, best, go; Transform[] rings; MaterialPropertyBlock mpb;
        public static readonly Vector3[] Track = { new Vector3(18, 1, 9), new Vector3(13, 6, 1), new Vector3(3, 7, -5), new Vector3(-7, 3, -4), new Vector3(-14, -2, 4), new Vector3(-13, -7, 14), new Vector3(-4, -8, 21), new Vector3(5, -7, 30), new Vector3(9, 0, 38), new Vector3(1, 6, 43), new Vector3(-9, 13, 36), new Vector3(-17, 14, 24), new Vector3(-16, 13, 9), new Vector3(-2, 13, 2), new Vector3(13, 11, 5), new Vector3(20, 3, 12) };
        public void BeginRace()
        {
            Begin(); m.chapter = 8; race = true; foreach (var s in sparks) s.Stop(); mpb = new MaterialPropertyBlock(); best = PlayerPrefs.GetFloat("astro.race", 0); go = 3; body.enabled = false; body.transform.position = station.position + new Vector3(20, -5, 20); body.enabled = true; vel = Vector3.zero; Vector3 d = Track[0] - Local; var q = Quaternion.LookRotation(d); yaw = q.eulerAngles.y; pitch = Mathf.DeltaAngle(0, q.eulerAngles.x); unfold = 1; wing.localScale = Vector3.one;
            rings = new Transform[Track.Length]; for (int i = 0; i < Track.Length; i++) { rings[i] = Instantiate(racePrefab); rings[i].position = station.position + Track[i]; Vector3 a = i > 0 ? Track[i - 1] : Local, b = i < Track.Length - 1 ? Track[i + 1] : Track[i] + (Track[i] - a); rings[i].rotation = Quaternion.LookRotation(b - a); rings[i].localScale = Vector3.one * 2.5f; } m.Say("Jetpack race! Sixteen rings. Hold SHIFT to boost"); m.objective = "Get ready";
        }
        void Race(Vector3 w, bool boost, float dt)
        {
            var rot = Quaternion.Euler(pitch, yaw, 0); if (go > 0) { int a = Mathf.CeilToInt(go); go -= dt; m.warning = a.ToString(); if (Mathf.CeilToInt(go) != a) RocketAudio.Tone(go <= 0 ? 990 : 495, go <= 0 ? .5f : .15f); w = Vector3.zero; if (go <= 0) { m.warning = ""; m.objective = "Fly through the rings"; } } else if (!raceDone) clock += dt;
            float acc = boost ? 13 : 8, top = boost ? 13 : 8.5f; Vector3 want = rot * Vector3.ClampMagnitude(w, 1) * top; bool thrust = w.sqrMagnitude > 0; vel = Vector3.MoveTowards(vel, want, (thrust ? acc : 3.5f) * dt); if (thrust) vel = Vector3.Slerp(vel, want.normalized * vel.magnitude, 1.6f * dt);
            Vector3 p0 = body.transform.position; body.Move(vel * dt); Vector3 real = (body.transform.position - p0) / Mathf.Max(dt, 1e-4f); if ((real - vel).magnitude > 1.2f) { if (vel.magnitude > 3) { RocketAudio.Thud(); m.shake = .5f; Game.I.combo = 0; } vel = real * .5f; }
            figure.transform.rotation = Quaternion.Slerp(figure.transform.rotation, rot * Quaternion.Euler(thrust ? 48 : 12, 0, -w.x * 18), 6 * dt); figure.transform.position = body.transform.position - figure.transform.rotation * new Vector3(0, 1.25f, 0); var em = jet.emission; em.enabled = thrust; if (thrust) jet.transform.rotation = Quaternion.LookRotation(-(rot * w)); RocketAudio.Hiss(thrust ? boost ? .55f : .3f : 0);
            prompt = ""; m.marker = null; if (!raceDone)
            {
                Vector3 r = rings[ring].position, me = body.transform.position; m.marker = r; Vector3 cl = p0 + Vector3.ClampMagnitude(Vector3.Project(r - p0, me - p0), (me - p0).magnitude); if ((cl - r).magnitude < 2.6f) { float c = (cl - r).magnitude; Game.I.gateHits++; Game.I.Add(c < .9f ? 200 : 100, c < .9f ? "PERFECT" : "RING " + (ring + 1), new Color(.35f, 1, .55f)); ring++; if (ring >= rings.Length) { raceDone = true; bool nb = best <= 0 || clock < best; if (nb) { best = clock; PlayerPrefs.SetFloat("astro.race", best); } Game.I.Finish(8, clock < 45, "Under 45 seconds", clock < 32, "Under 32 seconds"); m.Say((nb ? "NEW BEST TIME  " : "Finished  ") + clock.ToString("0.00") + " s.  R to race again, M for menu"); m.objective = "Free flight. Press R to race again"; } }
            }
            for (int i = 0; i < rings.Length; i++) { bool on = i >= ring && i < ring + 3; if (rings[i].gameObject.activeSelf != on) rings[i].gameObject.SetActive(on); if (!on) continue; Color c = i == ring ? new Color(.2f, 1, .4f) : new Color(.15f, .5f, 1) * .35f; mpb.SetVector("_EmissiveColor", (Vector4)c * 42000); rings[i].GetComponentInChildren<Renderer>().SetPropertyBlock(mpb); }
            if (Local.magnitude > 120) End("You flew too far away");
        }

        void Update()
        {
            if (m.phase != Mission.Phase.Eva) return; var kb = Keyboard.current; float dt = Mathf.Min(Time.deltaTime, .05f); var d = CameraRig.Look(Mouse.current); yaw += d.x; pitch = Mathf.Clamp(pitch - d.y, -88, 88); if (kb.vKey.wasPressedThisFrame) { third = !third; figure.ShowHead(third); }
            Tick(new Vector3((kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0), (kb.spaceKey.isPressed ? 1 : 0) - (kb.leftCtrlKey.isPressed ? 1 : 0), (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0)), kb.leftShiftKey.isPressed, kb.eKey.isPressed, kb.eKey.wasPressedThisFrame, dt);
        }
        public Vector3 Local => body.transform.position - station.position;
        public void Tick(Vector3 w, bool brake, bool eHeld, bool e, float dt)
        {
            m.player = body.transform.position; if (race) { Race(w, brake, dt); return; }
            var rot = Quaternion.Euler(pitch, yaw, 0); bool thrust = (w.sqrMagnitude > 0 || brake && vel.magnitude > .08f) && fuel > 0; if (w.sqrMagnitude > 0 && fuel > 0) vel += rot * Vector3.ClampMagnitude(w, 1) * 2.4f * dt; if (brake && fuel > 0) vel = Vector3.MoveTowards(vel, Vector3.zero, 3.2f * dt); vel = Vector3.ClampMagnitude(vel, 5.5f); if (thrust) fuel = Mathf.Max(.0f, fuel - dt * .0045f); else fuel = Mathf.Min(1, fuel + dt * .0012f);
            Vector3 p0 = body.transform.position; if (!busy) body.Move(vel * dt); Vector3 real = (body.transform.position - p0) / Mathf.Max(dt, 1e-4f); if ((real - vel).magnitude > .4f) { if (vel.magnitude > 1.2f) RocketAudio.Thud(); vel = Vector3.Lerp(real, vel, .1f) * .6f; }
            figure.transform.rotation = Quaternion.Slerp(figure.transform.rotation, rot * Quaternion.Euler(12, 0, 0), 5 * dt); figure.transform.position = body.transform.position - figure.transform.rotation * new Vector3(0, 1.25f, 0); var em = jet.emission; em.enabled = thrust; if (thrust) jet.transform.rotation = Quaternion.LookRotation(w.sqrMagnitude > 0 ? -(rot * w) : vel); RocketAudio.Hiss(thrust ? .3f : 0);
            air -= dt / 540f; m.o2 = air; prompt = ""; m.marker = null; cool -= dt; Vector3 l = Local;
            if (done < 3)
            {
                Vector3 g = points[done]; m.marker = station.position + g; m.objective = "Repair the wing joints  (" + done + " / 3)"; float q = (g - l).magnitude;
                if (q < 2.3f) { prompt = "Hold E to weld   " + (work * 100).ToString("0") + "%"; if (eHeld) { work += dt / 3.2f; if (Random.value < dt * 14) RocketAudio.Click(); if (work >= 1) { sparks[done].Stop(); done++; Game.I.Add(400, "JOINT " + done + " FIXED", new Color(1, .7f, .2f)); work = 0; RocketAudio.Thud(); m.Say(done == 1 ? "Joint one fixed. Two to go" : done == 2 ? "Joint two fixed. One more" : "All joints fixed. Stand clear, the wing is opening"); if (done == 2 && !stormed) { stormed = true; storm = -8; m.alarm = true; m.Say("BIT: Debris cloud incoming! Hide behind the station or keep moving"); } } } }
            }
            else { unfold = Mathf.MoveTowards(unfold, 1, dt / 6); m.objective = "Return to the airlock"; m.marker = station.position + Door; if ((l - Door).magnitude < 2.2f && unfold >= 1) { prompt = "E   Enter the airlock"; if (e && !busy) StartCoroutine(In()); } }
            wing.localScale = new Vector3(1, Mathf.Lerp(.1f, 1, Mathf.SmoothStep(0, 1, unfold)), 1);
            if (stormed && storm < 15) { storm += dt; m.warning = storm < 0 ? "DEBRIS IN " + Mathf.CeilToInt(-storm) + " SECONDS" : "DEBRIS: keep moving or stay behind cover"; if (storm >= 15) { if (hits == 0) Game.I.Add(600, "UNTOUCHED", new Color(.35f, 1, .55f)); m.alarm = false; m.warning = ""; m.Say("The debris has passed. Well done"); } }
            Rocks(dt); if (!stormed || storm >= 15) m.warning = air < .25f ? "SUIT OXYGEN LOW" : fuel < .15f ? "JETPACK FUEL LOW" : l.magnitude > 75 ? "TOO FAR: fly back to the station" : "";
            m.evaHits = hits; m.evaAir = air; if (air <= 0) End("Your suit ran out of oxygen"); else if (l.magnitude > 130) End("You drifted away from the station");
        }
        void End(string s) { RocketAudio.Hiss(0); var em = jet.emission; em.enabled = false; m.marker = null; m.Fail(s); }
        void Rocks(float dt)
        {
            Vector3 me = body.transform.position; bool on = storm > 0 && storm < 13; for (int i = 0; i < rocks.Length; i++)
            {
                if (!rocks[i]) { rocks[i] = Instantiate(rockPrefab); rocks[i].gameObject.SetActive(false); }
                if (!rocks[i].gameObject.activeSelf) { if (on && Random.value < dt * .55f * Game.Hard) { Vector3 aim = me + vel * 1.3f + Random.insideUnitSphere * 11; rocks[i].position = aim - stormDir * 48; rockV[i] = stormDir * Random.Range(27f, 40f); rocks[i].localScale = Vector3.one * Random.Range(.25f, .95f); rocks[i].rotation = Random.rotation; rocks[i].gameObject.SetActive(true); } continue; }
                Vector3 a = rocks[i].position, b = a + rockV[i] * dt; if (Physics.Linecast(a, b, out var hit) && hit.collider != body) { rocks[i].gameObject.SetActive(false); if ((hit.point - me).magnitude < 14) { RocketAudio.Thud(); m.shake = .25f; } continue; }
                Vector3 n = a + Vector3.ClampMagnitude(Vector3.Project(me - a, rockV[i]), (b - a).magnitude); if (cool <= 0 && Vector3.Dot(me - a, rockV[i]) > 0 && (n - me).magnitude < .5f + rocks[i].localScale.x * .5f) { cool = 1.5f; hits++; Game.I.Miss("HIT"); air -= .16f; vel += stormDir * 2.6f; m.shake = 1; RocketAudio.Thud(); m.Say("You are hit! The suit is leaking"); rocks[i].gameObject.SetActive(false); continue; }
                rocks[i].position = b; rocks[i].Rotate(90 * dt, 140 * dt, 0); if ((b - me).magnitude > 75) rocks[i].gameObject.SetActive(false);
            }
        }
        IEnumerator In() { busy = true; Game.I.Finish(6, hits == 0, "Not hit by debris", Game.I.patches >= 3, "Hidden stars  " + Game.I.patches + " / 3"); var em = jet.emission; em.enabled = false; RocketAudio.Hiss(.7f); while (m.fade < 1) { m.fade = Mathf.Min(1, m.fade + Time.deltaTime / 1.2f); yield return null; } RocketAudio.Hiss(0); body.gameObject.SetActive(false); figure.gameObject.SetActive(false); m.marker = null; busy = false; GetComponent<StationLife>().Return(); while (m.fade > 0) { m.fade = Mathf.Max(0, m.fade - Time.deltaTime / 1.2f); yield return null; } }
        public void Cam(Camera cam)
        {
            var r = Quaternion.Euler(pitch, yaw, 0); Vector3 c = body.transform.position + r * new Vector3(0, .45f, .12f); if (third) { Vector3 b = body.transform.position + r * new Vector3(.55f, .55f, 0); Vector3 back = r * Vector3.back; float k = 3.6f; if (Physics.SphereCast(b, .2f, back, out var h, k) && h.collider != body) k = h.distance; c = b + back * k; }
            float s = m.shake; cam.transform.SetPositionAndRotation(c, r * Quaternion.Euler((Mathf.PerlinNoise(Time.time * 17, 0) - .5f) * 4 * s, (Mathf.PerlinNoise(0, Time.time * 17) - .5f) * 4 * s, 0)); cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 62 + (race ? vel.magnitude * 1.5f : 0), 5 * Time.deltaTime);
        }
    }
}
