using UnityEngine;
using UnityEngine.InputSystem;

namespace AstroSim
{
    /// Chapter 4: fly the capsule by hand onto the station's docking port.
    public class Docking : MonoBehaviour
    {
        public Transform station, ship; public ParticleSystem puff;
        [System.NonSerialized] public Vector3 vel, err; [System.NonSerialized] public float angle, roll, rcs = 1, range; [System.NonSerialized] public Quaternion att;
        Vector3 rates, p; Mission m; CameraRig rig; float bump, held, clock;
        public static readonly Vector3 Nose = new Vector3(0, 0, 3.02f);
        void Awake() { m = GetComponent<Mission>(); }

        public void Begin()
        {
            rig = FindFirstObjectByType<CameraRig>(); GetComponent<Belts>().FastenAll(); m.seated.SetActive(true); m.phase = Mission.Phase.Docking; m.chapter = 4; m.alarm = false; m.o2 = 1; m.warning = "";
            m.DropStage2(); m.alt = 400000; m.Track(322); station.gameObject.SetActive(true); att = Quaternion.Euler(7, -9, 18); p = new Vector3(11, -8, 125); vel = new Vector3(0, 0, -.4f); rcs = 1; ship.rotation = att; rig.SetMode(3);
            m.objective = "Line up the green cross and dock slower than 0.4 m/s"; m.Say("Station in sight. You have manual control"); Place();
        }
        void Place() { station.position = p; station.rotation = Quaternion.identity; ship.rotation = att; err = Quaternion.Inverse(att) * (p - att * Nose); range = p.z - (att * Nose).z; angle = Vector3.Angle(att * Vector3.forward, Vector3.forward); roll = Mathf.DeltaAngle(0, att.eulerAngles.z); }

        void Update()
        {
            if (m.phase == Mission.Phase.Docked) { held += Time.deltaTime; return; }
            if (m.phase != Mission.Phase.Docking) return; var kb = Keyboard.current; float K(UnityEngine.InputSystem.Controls.KeyControl a, UnityEngine.InputSystem.Controls.KeyControl b) => (a.isPressed ? 1 : 0) - (b.isPressed ? 1 : 0);
            Tick(new Vector3(K(kb.dKey, kb.aKey), K(kb.rKey, kb.fKey), K(kb.wKey, kb.sKey)), new Vector3(K(kb.downArrowKey, kb.upArrowKey), K(kb.rightArrowKey, kb.leftArrowKey), K(kb.qKey, kb.eKey)), Mathf.Min(Time.deltaTime, .05f));
        }

        /// tr moves the ship along its own axes, ro is pitch, yaw, roll.
        public void Tick(Vector3 tr, Vector3 ro, float dt)
        {
            clock += dt; bool any = tr.sqrMagnitude > 0 || ro.sqrMagnitude > 0; if (rcs <= 0) { tr = ro = Vector3.zero; any = false; }
            rcs = Mathf.Max(0, rcs - dt * (tr.magnitude * .0055f + ro.magnitude * .002f)); vel -= att * tr * .42f * dt; // vel is the station relative to the ship
            for (int i = 0; i < 3; i++) rates[i] = Mathf.Abs(ro[i]) > 0 ? Mathf.Clamp(rates[i] + ro[i] * 11 * dt, -7, 7) : Mathf.MoveTowards(rates[i], 0, 9 * dt);
            att = att * Quaternion.Euler(rates * dt); p += vel * dt; bump -= dt; Place();
            var e = puff.emission; e.enabled = any; if (any) { puff.transform.localPosition = new Vector3(0, 0, 1.6f) - tr * 1.3f; puff.transform.localRotation = Quaternion.LookRotation(tr.sqrMagnitude > 0 ? -tr : Vector3.Cross(ro, Vector3.forward) + Vector3.forward * .01f); } RocketAudio.Hiss(any ? .35f : 0);
            float side = new Vector2(p.x - (att * Nose).x, p.y - (att * Nose).y).magnitude, close = -vel.z;
            m.warning = range < 25 && close > Mathf.Max(.45f, range * .1f) ? "TOO FAST: hold S to brake" : rcs < .15f ? "THRUSTER FUEL LOW" : "";
            if (range < .12f && bump <= 0)
            {
                if (side < .45f && angle < 6 && Mathf.Abs(roll) < 12 && close < .45f) { m.phase = Mission.Phase.Docked; m.dockSpeed = close; m.dockOffset = side; Game.I.Add(500, side < .15f && close < .25f ? "BULLSEYE" : "DOCKED", new Color(.35f, 1, .55f)); Game.I.Finish(4, close < .3f && side < .25f, "Soft and centred", clock < 130, "Docked in " + clock.ToString("0") + " s  (under 130)"); RocketAudio.Hiss(0); RocketAudio.Thud(); m.Say("Contact and capture! Welcome to the station, Commander"); m.warning = ""; var e2 = puff.emission; e2.enabled = false; m.objective = "Press E to open the hatch"; }
                else if (side > 9 && range > -3) { }
                else if (close > .9f || range < -1.2f) { RocketAudio.Hiss(0); m.Fail(close > .9f ? "Hit the station at " + close.ToString("0.0") + " m/s. Dock below 0.4 m/s" : "Collided with the station"); RocketAudio.Boom(); }
                else { vel = new Vector3(vel.x * -.3f, vel.y * -.3f, .35f); bump = 2; m.shake = .5f; RocketAudio.Thud(); m.Say(angle >= 6 || Mathf.Abs(roll) >= 12 ? "No capture. Straighten the capsule and try again" : side >= .45f ? "No capture. Line up the cross first" : "No capture. Come in slower"); }
            }
            if (range > 400 || rcs <= 0 && range > 5 && close <= .05f) { RocketAudio.Hiss(0); m.Fail(rcs <= 0 ? "Out of thruster fuel" : "Drifted too far from the station"); }
        }
        public bool Settled => held > 2.5f;
    }
}
