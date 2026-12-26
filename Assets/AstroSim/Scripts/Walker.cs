using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AstroSim
{
    /// Chapter 1: walk across the pad, ride the lift, cross the access arm and climb in.
    public class Walker : MonoBehaviour
    {
        public Figure figure; public Transform lift, world, ship; public Buggy buggy; [System.NonSerialized] public bool driving;
        public const float Ground = .6f, Top = 64.6f;
        [System.NonSerialized] public Vector3 pos = new Vector3(24, Ground, 36); [System.NonSerialized] public float yaw = 208, pitch = 2; [System.NonSerialized] public bool first, ingress; [System.NonSerialized] public string prompt = "";
        [System.NonSerialized] public Vector3 camPos; [System.NonSerialized] public Quaternion camRot;
        float face = 208, vel, liftY = Ground, dist = 3.4f; bool riding; float raise, pull = 1; Mission m; CameraRig rig;

        void Awake() { m = GetComponent<Mission>(); }
        public void Hide() { figure.gameObject.SetActive(false); prompt = ""; }
        public void Begin() { rig = FindFirstObjectByType<CameraRig>(); rig.SetMode(5); buggy.Place(); lift.localPosition = new Vector3(13.5f, Ground + .03f, -1); figure.gameObject.SetActive(true); figure.onStep = () => RocketAudio.Step(pos.y > 10); Place(); }

        static bool In(float v, float a, float b) => v > a && v < b;
        public bool OnLift => In(pos.x, 11.9f, 15.1f) && In(pos.z, -2.6f, .6f);
        // Props on the pad: x from, x to, z from, z to, height
        static readonly float[][] Props = { new[] { 27.9f, 30.5f, 30.8f, 38.9f, 2.8f }, new[] { -60.2f, -8.4f, 8.7f, 11.4f, 1.3f }, new[] { -9.4f, -4.4f, 3, 11.4f, 1.4f }, new[] { 19.8f, 23.9f, -5.1f, -2.3f, 2.7f }, new[] { 25.8f, 26.2f, 11.8f, 12.2f, 16 }, new[] { -22.2f, -21.8f, 23.8f, 24.2f, 16 }, new[] { -22.2f, -21.8f, -24.2f, -23.8f, 16 }, new[] { 27.8f, 28.2f, -22.2f, -21.8f, 16 } };
        static bool Blocked(Vector3 p, float m) { foreach (var b in Props) if (In(p.x, b[0] - m, b[1] + m) && In(p.z, b[2] - m, b[3] + m)) return true; return false; }
        float InBuggy(Vector3 p) { Vector3 l = Quaternion.Euler(0, -buggy.heading, 0) * (p - buggy.pos); return Mathf.Max(Mathf.Abs(l.x) / 1.35f, Mathf.Abs(l.z) / 1.85f); }
        bool Solid(Vector3 p) { foreach (var b in Props) if (In(p.x, b[0] - .25f, b[1] + .25f) && In(p.z, b[2] - .25f, b[3] + .25f) && p.y < Ground + b[4] + .2f) return true; return false; }
        float Clear(Vector3 a, Vector3 b) { for (int i = 1; i <= 24; i++) if (Solid(Vector3.Lerp(a, b, i / 24f) - world.position)) return Mathf.Max(0, i - 1.5f) / 24f; return 1; }
        void Case() { foreach (var r in figure.GetComponentsInChildren<Renderer>(true)) if (r.name.Contains(" case")) r.enabled = !driving; }
        bool Allowed(Vector3 p)
        {
            if (riding) return In(p.x, 12.15f, 14.85f) && In(p.z, -2.35f, .35f);
            if (pos.y > 10) return In(p.x, 9.7f, 17.3f) && In(p.z, -4.8f, 2.8f) || In(p.x, 2.05f, 9.9f) && In(p.z, -.8f, .8f);
            if (Mathf.Abs(p.x) > 70 || Mathf.Abs(p.z) > 70 || new Vector2(p.x, p.z).magnitude < 7) return false;
            if (Blocked(p, driving ? .95f : .35f)) return false;
            if (In(p.x, 8.7f, 18.3f) && In(p.z, -5.8f, 3.8f)) return In(p.x, 12.1f, 14.9f) && p.z > -2.4f;
            return true;
        }

        void Update()
        {
            if (m.phase != Mission.Phase.Boarding || ingress) return;
            var kb = Keyboard.current; var ms = Mouse.current; float dt = Mathf.Min(Time.deltaTime, .05f); m.boardTime += dt;
            var d = CameraRig.Look(ms); yaw += d.x; pitch = Mathf.Clamp(pitch - d.y, -55, 65);
            if (kb.vKey.wasPressedThisFrame) { first = !first; figure.ShowHead(!first); }
            m.player = world.position + pos + Vector3.up;
            if (driving)
            {
                float gas = (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0), turn = (kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0); Ride(gas, turn, kb.leftShiftKey.isPressed, dt); prompt = Mathf.Abs(buggy.speed) < 2 ? "E   Get out" : ""; m.marker = world.position + new Vector3(13.5f, 2.2f, -1); m.objective = "Drive to the lift. Try the jump ramps"; if (kb.eKey.wasPressedThisFrame) Leave(); return;
            }
            Vector3 w = new Vector3((kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0), 0, (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0)); w = Quaternion.Euler(0, yaw, 0) * Vector3.ClampMagnitude(w, 1);
            Move(w, kb.leftShiftKey.isPressed, dt);
            prompt = ""; if (pos.y < 10 && !riding && (buggy.pos - pos).magnitude < 3) { prompt = "E   Drive the buggy"; if (kb.eKey.wasPressedThisFrame) Enter(); }
            if (!riding && OnLift) { prompt = pos.y < 10 ? "E   Ride the lift up" : ""; if (kb.eKey.wasPressedThisFrame && pos.y < 10) StartCoroutine(Ride()); }
            if (pos.y > 10 && !riding && pos.x < 3.6f) { prompt = "E   Climb into the capsule"; if (kb.eKey.wasPressedThisFrame) { StartCoroutine(Ingress()); return; } }
            m.marker = riding ? (Vector3?)null : world.position + (pos.y < 10 ? new Vector3(13.5f, 2.2f, -1) : new Vector3(2.2f, 65.4f, 0)); if (!riding) m.objective = pos.y < 10 ? OnLift ? "Ride the lift up" : "Walk to the tower lift (yellow line)" : "Cross the access arm to the capsule";
        }

        public void Enter() { driving = true; Case(); dist = 6.5f; yaw = buggy.heading; figure.speed = 0; figure.sitting = true; RocketAudio.Click(); }
        public void Leave() { driving = false; Case(); figure.sitting = false; RocketAudio.Hum(0); RocketAudio.Click(); Vector3 r = Quaternion.Euler(0, buggy.heading, 0) * Vector3.right; for (int i = 0; i < 4; i++) { Vector3 p = buggy.pos + Quaternion.Euler(0, i * 90, 0) * r * (i % 2 == 0 ? 1.8f : 2.4f); p.y = Ground; if (Allowed(p)) { pos = p; break; } } face = buggy.heading; Place(); }
        public void Ride(float gas, float turn, bool boost, float dt)
        {
            float h = buggy.heading; buggy.Drive(gas, turn, boost, p => { p.y = Ground; return Allowed(p) && !(In(p.x, 8, 19) && In(p.z, -6.5f, 5.2f)); }, dt); buggy.Place(); yaw += Mathf.DeltaAngle(h, buggy.heading); yaw = Mathf.LerpAngle(yaw, buggy.heading, (Mathf.Abs(buggy.speed) > 3 ? 1.4f : 0) * dt); pos = buggy.pos; figure.transform.SetPositionAndRotation(buggy.transform.TransformPoint(new Vector3(0, -.13f, -.32f)), buggy.transform.rotation); RocketAudio.Hum(.12f + Mathf.Abs(buggy.speed) * .02f);
        }
        public void Move(Vector3 w, bool run, float dt)
        {
            float want = w.magnitude * (run ? 4.6f : 1.75f); vel = Mathf.MoveTowards(vel, want, dt * 14);
            if (w.sqrMagnitude > .01f)
            {
                Vector3 s = w.normalized * vel * dt; if (Step(new Vector3(s.x, 0, 0))) pos.x += s.x; if (Step(new Vector3(0, 0, s.z))) pos.z += s.z;
                face = Mathf.MoveTowardsAngle(face, Mathf.Atan2(w.x, w.z) * Mathf.Rad2Deg, 540 * dt);
            }
            if (pos.y < 10 && !riding) pos.y = buggy.Height(pos); figure.speed = vel; Place();
        }
        bool Step(Vector3 s) => Allowed(pos + s) && (pos.y > 10 || InBuggy(pos + s) >= 1 || InBuggy(pos + s) > InBuggy(pos)) && (pos.y > 10 || riding || buggy.Height(pos + s) - buggy.Height(pos) < .3f);
        void Place() { figure.transform.position = world.position + pos; figure.transform.rotation = Quaternion.Euler(0, first ? yaw : face, 0); }

        public IEnumerator Ride()
        {
            riding = true; pos.x = Mathf.Clamp(pos.x, 12.2f, 14.8f); pos.z = Mathf.Clamp(pos.z, -2.3f, .3f); m.objective = "Enjoy the view"; m.Say("Lift going up. The access arm is at 64 metres"); RocketAudio.Hum(.5f);
            float t = 0; while (t < 1) { t += Time.deltaTime / (Keyboard.current != null && Keyboard.current.tKey.isPressed ? 3.5f : 8f); liftY = Mathf.Lerp(Ground, Top, Mathf.SmoothStep(0, 1, t)); pos.y = liftY; lift.localPosition = new Vector3(13.5f, liftY + .03f, -1); Place(); yield return null; }
            pos.y = Top; Place(); riding = false; RocketAudio.Hum(0); RocketAudio.Thud(); m.Say("Access arm level. Watch your step");
        }

        public IEnumerator Ingress()
        {
            ingress = true; m.marker = null; prompt = ""; m.objective = "Climbing in"; Vector3 p0 = camPos; Quaternion r0 = camRot; figure.speed = 0; figure.gameObject.SetActive(false); RocketAudio.Step(true);
            Vector3 L(float x, float y, float z) => ship.TransformPoint(new Vector3(x, y, z));
            // Ducks through the side hatch, then turns onto the seat, which lies on its back
            Vector3[] p = { p0, L(2.7f, .05f, -.35f), L(1.55f, .02f, -.62f), L(.75f, .3f, -.3f), L(0, .5f, .12f), L(0, .36f, -.06f) };
            Quaternion q1 = Quaternion.LookRotation(Vector3.left, Vector3.up), q2 = Quaternion.LookRotation(new Vector3(-1, -.15f, .1f), Vector3.up), q3 = Quaternion.LookRotation(new Vector3(-.7f, .5f, 0), new Vector3(0, .6f, -.8f)), q4 = ship.rotation * Quaternion.Euler(12, -12, 0), q5 = ship.rotation * Quaternion.Euler(5, 0, 0);
            Quaternion[] q = { r0, q1, q2, q3, q4, q5 }; float[] T = { .9f, 1f, 1.3f, 1.2f, .9f };
            for (int i = 0; i < 5; i++) { if (i == 2) { rig.Env(false); RocketAudio.Thud(); } for (float t = 0; t < 1; t += Time.deltaTime / T[i]) { float s = Mathf.SmoothStep(0, 1, t); camPos = Vector3.Lerp(p[i], p[i + 1], s); camRot = Quaternion.Slerp(q[i], q[i + 1], s); yield return null; } }
            ingress = false; m.seated.SetActive(true); m.phase = Mission.Phase.Strapping; rig.SetMode(0); GetComponent<Belts>().Begin();
        }

        public void Cam(Camera cam)
        {
            if (ingress) { cam.fieldOfView = 70; return; }
            Vector3 b = world.position + pos; var r = Quaternion.Euler(pitch, yaw, 0);
            if (first && !driving) { camPos = b + Vector3.up * 1.72f + Quaternion.Euler(0, yaw, 0) * Vector3.forward * .1f; camRot = r; cam.fieldOfView = 70; return; }
            dist = Mathf.Lerp(dist, driving ? 7 : pos.y > 10 || riding ? 2.3f : 3.6f, 3 * Time.deltaTime); Vector3 pv = b + Vector3.up * 1.6f;
            camPos = pv + r * new Vector3(.55f, .1f, -dist); 
            // Something behind the player: raise the camera over it, never push it into the head
            float need = 0; if (pos.y < 10 && !riding) { float best = -1; for (float h = 0; h < 2.7f; h += .3f) { float c = Clear(pv + Vector3.up * h, camPos + Vector3.up * h); if (c > best + .05f) { best = c; need = h; } if (c >= .99f) break; } }
            raise = Mathf.Lerp(raise, need, 1 - Mathf.Exp(-7 * Time.deltaTime)); Vector3 pr = pv + Vector3.up * raise, full = camPos + Vector3.up * raise; float clear = pos.y < 10 && !riding ? Clear(pr, full) : 1; pull = clear < pull ? clear : Mathf.Lerp(pull, clear, 1 - Mathf.Exp(-5 * Time.deltaTime)); camPos = Vector3.Lerp(pr, full, pull);
            if (!driving && (riding || OnLift && pos.y < 10)) { camPos.x = Mathf.Clamp(camPos.x, world.position.x + 12.12f, world.position.x + 14.88f); camPos.z = Mathf.Clamp(camPos.z, world.position.z - 2.38f, world.position.z + .38f); camPos.y = Mathf.Clamp(camPos.y, b.y + .3f, b.y + 2.5f); } else if (pos.y > 10) camPos.y = Mathf.Min(camPos.y, b.y + 3); camPos.y = Mathf.Max(camPos.y, b.y + .25f); camRot = raise > .02f ? Quaternion.Slerp(r, Quaternion.LookRotation(pv + r * Vector3.forward * 2 - camPos), Mathf.Clamp01(raise)) : r; figure.ShowHead((camPos - pv).magnitude > .75f); if (driving) camRot = r * Quaternion.Euler(4, 0, 0); cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 58 + (driving ? Mathf.Abs(buggy.speed) * 1.3f : 0), 5 * Time.deltaTime);
        }
    }
}
