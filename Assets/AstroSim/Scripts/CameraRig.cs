using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace AstroSim
{
    /// Modes: 0 eyes, 1 cabin camera, 2 outside, 3 docking camera, 4 menu, 5 boarding, 6 station, 7 spacewalk.
    public class CameraRig : MonoBehaviour
    {
        public Transform ship; public Volume volume; public Renderer[] helmet; public Vector3 eye = new Vector3(0, .36f, -.06f); public Walker walker; public StationLife life; public Eva eva; public ZeroG zero; public Moon moon;
        public int mode; [System.NonSerialized] public float yaw, look = 5, orbitYaw = 215, orbitPitch = 4, dist = 120;
        [System.NonSerialized] public CockpitSwitch hover; [System.NonSerialized] public Strap hoverStrap;
        Camera cam; Exposure exposure; IndirectLightingController indirect; HDShadowSettings shadows; float looked = -9, lag, cabYaw, cabPitch, side = -1; Vector3 fwd;

        void Awake() { cam = GetComponent<Camera>(); var p = volume.profile; p.TryGet(out exposure); p.TryGet(out indirect); p.TryGet(out shadows); }

        /// Mouse movement in degrees. Bad values from the input device are dropped, they would freeze the camera.
        public static Vector2 Look(Mouse ms)
        {
            if (ms == null || Cursor.lockState != CursorLockMode.Locked) return Vector2.zero; Vector2 d = ms.delta.ReadValue() * .07f;
            return float.IsFinite(d.x) && float.IsFinite(d.y) ? Vector2.ClampMagnitude(d, 40) : Vector2.zero;
        }

        public void SetMode(int m)
        {
            mode = m; foreach (var r in helmet) if (r) r.shadowCastingMode = m == 0 ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            if (zero && zero.figure && Mission.I && Mission.I.phase == Mission.Phase.ZeroG) zero.figure.ShowHead(m != 0);
            Env(m >= 2 && m != 6);
        }
        public void Env(bool outside)
        {
            exposure.fixedExposure.Override(outside ? 13.1f : 12f); indirect.indirectDiffuseLightingMultiplier.Override(outside ? 1f : .22f); shadows.maxShadowDistance.Override(mode == 8 ? 260 : (mode == 5 || mode == 7) && outside ? 180 : outside ? 500 : 40);
            Earth.Exp = 35000f / (1.2f * Mathf.Pow(2, outside ? 13.1f : 12f)) * (outside ? 1 : .8f); cam.nearClipPlane = mode == 5 || mode == 7 || mode == 8 ? .06f : outside && mode != 3 ? .5f : .03f; cam.farClipPlane = 60000;
        }

        void Update()
        {
            var m = Mission.I; var kb = Keyboard.current; var ms = Mouse.current; if (!m || kb == null || ms == null) return;
            if (kb.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
            if (m.phase == Mission.Phase.Menu) return;
            if (ms.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked && m.phase != Mission.Phase.Failed && m.phase != Mission.Phase.Splash) { Cursor.lockState = CursorLockMode.Locked; return; }
            if (mode >= 5) return;
            if (kb.vKey.wasPressedThisFrame && m.phase != Mission.Phase.Splash && m.phase != Mission.Phase.Strapping && m.phase != Mission.Phase.Failed) SetMode(m.phase == Mission.Phase.Docking || m.phase == Mission.Phase.Docked ? (mode + 1) % 4 : (mode + 1) % 3);
            var d = Look(ms);
            if (mode == 0) { yaw = Mathf.Clamp(yaw + d.x, -115, 115); look = Mathf.Clamp(look - d.y, -70, 82); }
            else if (mode == 1) { cabYaw = Mathf.Clamp(cabYaw + d.x, -25, 25); cabPitch = Mathf.Clamp(cabPitch - d.y, -20, 20); }
            else if (mode == 2) { orbitYaw += d.x * 2; orbitPitch = Mathf.Clamp(orbitPitch - d.y * 2, -35, 85); float sc = ms.scroll.ReadValue().y; if (float.IsFinite(sc)) dist = Mathf.Clamp(dist * (1 - Mathf.Clamp(sc, -1, 1) * .12f), 12, 900); if (d.sqrMagnitude > .001f) looked = Time.time; else if (m.Flying && Time.time - looked > .8f) { orbitYaw = Mathf.LerpAngle(orbitYaw, 215, 3 * Time.deltaTime); orbitPitch = Mathf.Lerp(orbitPitch, 4, 3 * Time.deltaTime); } }
            hover = null; hoverStrap = null;
            if (mode == 0 && m.phase != Mission.Phase.ZeroG && Physics.Raycast(transform.position, transform.forward, out var hit, 2f)) { hover = hit.collider.GetComponentInParent<CockpitSwitch>(); hoverStrap = hit.collider.GetComponentInParent<Strap>(); if (hoverStrap && (hoverStrap.on || m.phase != Mission.Phase.Strapping)) hoverStrap = null; }
            if (ms.leftButton.wasPressedThisFrame) { if (hover) hover.Press(); if (hoverStrap) hoverStrap.Click(); }
        }

        void LateUpdate()
        {
            var m = Mission.I; if (!m) return; float t = Time.time, s = Mathf.Clamp(m.shake, 0, 1.5f);
            Vector3 n = new Vector3(Mathf.PerlinNoise(t * 17, 0) - .5f, Mathf.PerlinNoise(0, t * 19) - .5f, Mathf.PerlinNoise(t * 15, 9) - .5f);
            float load = m.Flying || m.phase == Mission.Phase.Entry ? m.gForce - 1 : 0; lag = Mathf.Lerp(lag, load, 1 - Mathf.Exp(-3 * Time.deltaTime));
            if (mode == 5) { walker.Cam(cam); transform.SetPositionAndRotation(walker.camPos, walker.camRot); return; }
            if (mode == 6) { life.Cam(cam); return; }
            if (mode == 7) { eva.Cam(cam); return; } if (mode == 8) { moon.Cam(cam); return; }
            if (mode == 0 && m.phase == Mission.Phase.ZeroG) { transform.SetPositionAndRotation(ship.TransformPoint(zero.pos), ship.rotation * Quaternion.Euler(zero.pitch, zero.yaw, Mathf.Sin(t * .4f) * 2)); cam.fieldOfView = 74; }
            else if (mode == 0)
            {
                transform.position = ship.TransformPoint(eye + new Vector3(0, -.006f * lag, -.018f * lag) + n * .022f * s);
                transform.rotation = ship.rotation * Quaternion.Euler(look + n.x * 2.2f * s, yaw + n.y * 2.2f * s, n.z * 1.6f * s); cam.fieldOfView = 66 + 2.2f * lag;
            }
            else if (mode == 1)
            {
                if (m.phase == Mission.Phase.ZeroG) side = Mathf.MoveTowards(side, zero.pos.x > .15f ? -1 : zero.pos.x < -.15f ? 1 : side < 0 ? -1 : 1, 2 * Time.deltaTime); else side = -1; Vector3 p = new Vector3(.72f * side, .66f, .72f) + n * .015f * s, to = new Vector3(.04f, .1f, -.08f); if (m.phase == Mission.Phase.ZeroG) to = zero.pos - Vector3.up * .3f; to -= p;
                transform.position = ship.TransformPoint(p); transform.rotation = ship.rotation * Quaternion.LookRotation(to) * Quaternion.Euler(cabPitch, cabYaw, 0); cam.fieldOfView = 72;
            }
            else if (mode == 3) { transform.SetPositionAndRotation(ship.TransformPoint(new Vector3(0, 0, 3.0f)), ship.rotation); cam.fieldOfView = 48; }
            else
            {
                bool menu = mode == 4; bool orbit = m.phase >= Mission.Phase.Orbit && m.phase != Mission.Phase.Failed; Vector3 c = ship.position - ship.forward * (orbit ? 0 : m.separated ? 8 : 30); float d = menu ? 105 : orbit ? Mathf.Min(dist, m.phase == Mission.Phase.Entry ? 90 : 28) : dist;
                bool landing = m.phase == Mission.Phase.Entry && m.GetComponent<Entry>().step >= 2; if (landing) c += Vector3.up * (m.GetComponent<Entry>().step == 3 ? 13 : 6);
                Vector3 pos = c + Quaternion.Euler(menu ? 3 : orbitPitch, menu ? 200 + t * 4 : orbitYaw, 0) * Vector3.back * d; float ground = (m.phase >= Mission.Phase.Orbit ? m.phase == Mission.Phase.Splash || m.phase == Mission.Phase.Entry ? -(float)m.alt - 1.5f : -1e9f : m.world.position.y) + 1.7f; if (pos.y < ground) pos.y = ground;
                transform.position = pos + n * .6f * s * Mathf.Clamp01(d / 100); var lk = Quaternion.LookRotation(c - pos); float ch = m.Flying ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(5, 11, (float)m.met)) : 0; fwd = Vector3.Slerp(fwd == Vector3.zero ? ship.forward : fwd, ship.forward, 1 - Mathf.Exp(-3.2f * Time.deltaTime)).normalized;
                if (ch > 0) { var q = Quaternion.LookRotation(fwd, ship.up) * Quaternion.Euler(Mathf.Clamp(orbitPitch - 4, -40, 60) + 21, orbitYaw - 215, 0); Vector3 cp = c - q * Vector3.forward * d; transform.position = Vector3.Lerp(transform.position, cp + n * .6f * s, ch); lk = Quaternion.Slerp(lk, q * Quaternion.Euler(-13, 0, 0), ch); }
                if (m.phase == Mission.Phase.Entry && m.GetComponent<Entry>().step == 3)
                {
                    // Under the parachutes, looking down past the capsule: the target is always in view and no lines cross it
                    float low = Mathf.InverseLerp(260, 25, (float)m.alt); var y = Quaternion.Euler(0, orbitYaw, 0); transform.position = ship.position + y * new Vector3(0, Mathf.Lerp(9, 7, low), Mathf.Lerp(-9, -17, low)) + n * .3f * s; transform.rotation = y * Quaternion.Euler(Mathf.Lerp(66, 32, low), 0, 0); cam.fieldOfView = 74; return;
                }
                transform.rotation = lk; cam.fieldOfView = Mathf.Lerp(50, 62, ch);
            }
        }
    }
}
