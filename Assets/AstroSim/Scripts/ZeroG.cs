using UnityEngine;
using UnityEngine.InputSystem;

namespace AstroSim
{
    /// Chapter 3: float around the cabin, put out a fire, patch a leak, get back to the seat.
    public class ZeroG : MonoBehaviour
    {
        public Transform ship, bottle; public Figure figure; public ParticleSystem fire, spray, leak; public Light fireLight; public GameObject patch;
        public Vector3 firePos, leakPos; public static readonly Vector3 Seat = new Vector3(0, .36f, -.06f);
        [System.NonSerialized] public Vector3 pos, vel; [System.NonSerialized] public float yaw, pitch, fireLeft = 1, patching; [System.NonSerialized] public int task; [System.NonSerialized] public bool holding; [System.NonSerialized] public string prompt = "";
        Mission m; CameraRig rig; float timer;
        void Awake() { m = GetComponent<Mission>(); }

        public void Begin()
        {
            rig = FindFirstObjectByType<CameraRig>(); m.phase = Mission.Phase.ZeroG; m.chapter = 3; GetComponent<Belts>().Release(); m.seated.SetActive(false); figure.gameObject.SetActive(true); figure.floating = true; figure.speed = 0; figure.ShowHead(false);
            pos = Seat; vel = new Vector3(0, .12f, .05f); yaw = 0; pitch = 0; task = 0; m.o2 = 1; m.objective = "Float to a side window and look at Earth"; m.Say("Belts off. Push gently, nothing will stop you"); rig.SetMode(0); RocketAudio.Click();
        }

        // Same outline as the hull mesh, shrunk by the player's radius
        public static Vector3 Clamp(Vector3 p, ref Vector3 v, out bool hit)
        {
            const float r = .36f; hit = false; float z0 = p.z; p.z = Mathf.Clamp(p.z, -1.02f, p.y > .45f ? 1.05f : .5f); if (p.z != z0) { v.z *= -.3f; hit = true; }
            float a = Mathf.Lerp(1.45f, .78f, Mathf.Pow(Mathf.Clamp01((p.z - .3f) / 1.6f), 1.5f)) - r, b = Mathf.Lerp(1.25f, .42f, Mathf.Pow(Mathf.Clamp01((p.z - .25f) / 1.65f), 1.15f)) - r;
            float e = Mathf.Pow(Mathf.Pow(Mathf.Abs(p.x / a), 2.6f) + Mathf.Pow(Mathf.Abs(p.y / b), 2.6f), 1 / 2.6f);
            if (e > 1) { p.x /= e; p.y /= e; Vector3 n = new Vector3(p.x / a, p.y / b, 0).normalized; float o = Vector3.Dot(v, n); if (o > 0) { v -= n * o * 1.3f; hit = true; } }
            Vector3 s = p - new Vector3(0, -.2f, -.42f); if (s.magnitude < .56f) { s = s.sqrMagnitude < 1e-4f ? Vector3.up : s.normalized; p = new Vector3(0, -.2f, -.42f) + s * .56f; float i = Vector3.Dot(v, s); if (i < 0) v -= s * i; }
            return p;
        }

        /// Room for the body behind the eyes, with the seat left out.
        static bool Inside(Vector3 p) { if (p.z < -1.12f || p.z > 1.3f) return false; float a = Mathf.Lerp(1.45f, .78f, Mathf.Pow(Mathf.Clamp01((p.z - .3f) / 1.6f), 1.5f)) - .2f, b = Mathf.Lerp(1.25f, .42f, Mathf.Pow(Mathf.Clamp01((p.z - .25f) / 1.65f), 1.15f)) - .2f; return Mathf.Pow(Mathf.Abs(p.x / a), 2.6f) + Mathf.Pow(Mathf.Abs(p.y / b), 2.6f) < 1 && !(Mathf.Abs(p.x) < .42f && p.y < .05f && p.z < .1f); }

        void Update()
        {
            if (m.phase != Mission.Phase.ZeroG) return; var kb = Keyboard.current; var ms = Mouse.current; float dt = Mathf.Min(Time.deltaTime, .05f);
            var d = CameraRig.Look(ms); yaw += d.x; pitch = Mathf.Clamp(pitch - d.y, -88, 88); var rot = Quaternion.Euler(pitch, yaw, 0);
            Vector3 w = new Vector3((kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0), (kb.spaceKey.isPressed ? 1 : 0) - (kb.leftCtrlKey.isPressed ? 1 : 0), (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0));
            bool sprayOn = holding && ms.leftButton.isPressed && Cursor.lockState == CursorLockMode.Locked;
            Tick(rot, w, sprayOn, kb.eKey.wasPressedThisFrame, kb.eKey.isPressed, dt);
        }

        public void Tick(Quaternion rot, Vector3 w, bool sprayOn, bool e, bool eHeld, float dt)
        {
            Vector3 f = rot * Vector3.forward; vel += rot * Vector3.ClampMagnitude(w, 1) * .95f * dt; if (sprayOn) vel -= f * .55f * dt; vel *= Mathf.Exp(-.35f * dt); vel = Vector3.ClampMagnitude(vel, 1.1f);
            float before = vel.magnitude; pos = Clamp(pos + vel * dt, ref vel, out bool hit); if (hit && before > .3f) RocketAudio.Step(false);
            figure.Trail(pos, yaw, Inside, dt, out var bp, out var br); figure.transform.localPosition = bp; figure.transform.localRotation = br;
            m.player = ship.TransformPoint(pos); m.marker = null; if (task == 0) m.marker = ship.TransformPoint(new Vector3(1.3f, .25f, .35f)); else if (task == 1) m.marker = ship.TransformPoint(bottle.localPosition); else if (task == 2) m.marker = ship.TransformPoint(firePos); else if (task == 4) m.marker = ship.TransformPoint(Seat);
            prompt = ""; bool Near(Vector3 p, float r) => (p - pos).magnitude < r;
            if (task == 0)
            {
                bool look = Mathf.Abs(f.x) > .75f && Mathf.Abs(pos.x) > .45f || f.y > .3f && pos.z > .35f; timer += look ? dt : 0; if (look) prompt = "Beautiful, isn't it"; if (timer > 4) { task = 1; fire.Play(); m.alarm = true; m.objective = "FIRE on the left panel! Grab the extinguisher at the back"; m.Say("Fire, fire, fire! Left breaker panel"); }
            }
            else if (task == 1 || task == 2)
            {
                m.o2 -= dt / 85f * Game.Hard; if (task == 1 && Near(bottle.localPosition, .95f)) { prompt = "E   Take the extinguisher"; if (e) { task = 2; holding = true; RocketAudio.Click(); m.objective = "Aim at the fire and hold the left mouse button"; } }
                if (task == 2)
                {
                    Vector3 to = firePos - pos; bool ok = sprayOn && Vector3.Angle(f, to) < 22 && to.magnitude < 1.7f; if (ok) fireLeft -= dt / 3.2f; else fireLeft = Mathf.Min(1, fireLeft + dt * .05f); if (!ok && to.magnitude > 1.7f) prompt = "Get closer to the fire"; else prompt = "Fire " + (Mathf.Clamp01(fireLeft) * 100).ToString("0") + "%";
                    if (fireLeft <= 0) { task = 3; Game.I.Add(400, "FIRE OUT", new Color(1, .6f, .2f)); fire.Stop(); leak.Play(); m.objective = "The hull is leaking! Follow the hiss and the white vapour"; m.Say("Fire is out. Cabin pressure is dropping, find the leak"); holding = false; }
                }
            }
            else if (task == 3)
            {
                m.o2 -= dt / 75f * Game.Hard; RocketAudio.Hiss(Mathf.Clamp01(1.3f - (leakPos - pos).magnitude * .5f));
                if (Near(leakPos, .95f)) { prompt = "Hold E to patch the hole   " + (patching * 100).ToString("0") + "%"; if (eHeld) patching += dt / 2.5f; if (patching >= 1) { task = 4; Game.I.Add(400, "SEALED", new Color(.4f, .86f, 1)); leak.Stop(); patch.SetActive(true); RocketAudio.Hiss(0); RocketAudio.Thud(); m.alarm = false; m.o2Left = m.o2; m.objective = "Float back to your seat"; m.Say("Leak sealed. Outstanding work. Take your seat for docking"); } }
                else patching = Mathf.Max(0, patching - dt);
            }
            else if (task == 4) { m.o2 = Mathf.Min(1, m.o2 + dt * .05f); if (Near(Seat, .6f)) { prompt = "E   Sit down and prepare to dock"; if (e) { task = 5; Game.I.Finish(3, m.o2Left > .7f, "Oxygen saved  " + (m.o2Left * 100).ToString("0") + "%  (need 70)", Game.I.patches >= 3, "Hidden stars  " + Game.I.patches + " / 3"); m.marker = null; m.objective = ""; m.Blink(() => { figure.gameObject.SetActive(false); GetComponent<Docking>().Begin(); }); } } }

            fireLight.intensity = task == 1 || task == 2 ? 2600 * Mathf.Clamp01(fireLeft + .2f) * (.7f + .3f * Mathf.PerlinNoise(Time.time * 11, 0)) : 0; var em = fire.emission; em.rateOverTime = 70 * Mathf.Clamp01(fireLeft + .1f);
            if (holding) { bottle.localPosition = pos + rot * new Vector3(.2f, -.2f, .36f); bottle.localRotation = rot * Quaternion.Euler(-70, 0, 0); } else if (task >= 3) bottle.Rotate(new Vector3(8, 13, 5) * dt, Space.Self);
            spray.transform.localPosition = pos + rot * new Vector3(.19f, -.1f, .5f); spray.transform.localRotation = rot * Quaternion.Euler(-9, -10, 0); var se = spray.emission; se.enabled = sprayOn; if (task < 3) RocketAudio.Hiss(sprayOn ? .9f : 0);
            m.warning = task > 0 && task < 4 ? "CABIN OXYGEN " + (m.o2 * 100).ToString("0") + "%" : "";
            if (m.o2 <= 0) { RocketAudio.Hiss(0); m.Fail("You ran out of oxygen"); }
        }
    }
}
