using UnityEngine;

namespace AstroSim
{
    /// Little pad buggy with arcade handling and jump ramps.
    public class Buggy : MonoBehaviour
    {
        public Transform world; public Transform[] wheels; public Vector3[] ramps; [System.NonSerialized] public Vector3 pos = new Vector3(20.2f, .6f, 33.5f); [System.NonSerialized] public float heading = 200, speed; float vy, air, steer, slide, tilt, roll; bool fly; public const float RampL = 9, RampH = 1.9f;
        void Awake() { transform.SetParent(world, false); transform.localPosition = pos; }
        public float Height(Vector3 p) { foreach (var r in ramps) { Vector3 l = Quaternion.Euler(0, -r.y, 0) * new Vector3(p.x - r.x, 0, p.z - r.z); if (Mathf.Abs(l.x) < 2.3f && l.z > 0 && l.z < RampL) return Walker.Ground + l.z / RampL * RampH; } return Walker.Ground; }
        public void Place()
        {
            transform.position = world.position + pos; Vector3 f = Quaternion.Euler(0, heading, 0) * Vector3.forward; float t = fly ? Mathf.Clamp(-vy * 2.2f, -25, 25) : -Mathf.Atan2(Height(pos + f * 1.1f) - Height(pos - f * 1.1f), 2.2f) * Mathf.Rad2Deg; if (Mathf.Abs(t) > 30) t = 0; tilt = Mathf.Lerp(tilt, t, 10 * Time.deltaTime); roll = Mathf.Lerp(roll, -steer * speed * .35f, 6 * Time.deltaTime); transform.rotation = Quaternion.Euler(tilt, heading, roll);
            for (int i = 0; i < wheels.Length; i++) { var e = wheels[i]; e.localRotation = Quaternion.Euler(0, i < 2 ? steer * 26 : 0, 0) * Quaternion.Euler(Mathf.Repeat(slide * 130, 360), 0, 0); }
        }
        public void Drive(float gas, float turn, bool boost, System.Func<Vector3, bool> free, float dt)
        {
            steer = Mathf.MoveTowards(steer, turn, 5 * dt); if (!fly) { float top = boost ? 17 : 10.5f; if (gas > 0) speed = Mathf.MoveTowards(speed, top, (boost ? 11 : 8) * dt); else if (gas < 0) speed = Mathf.MoveTowards(speed, -5, 17 * dt); else speed = Mathf.MoveTowards(speed, 0, 4 * dt); heading += steer * Mathf.Clamp(speed, -5, 9) * 11 * dt; }
            Vector3 f = Quaternion.Euler(0, heading, 0) * Vector3.forward, n = pos + f * speed * dt; float h0 = Height(pos), h1 = Height(n); if (!free(n + f * Mathf.Sign(speed) * 1.3f) || !fly && h1 - h0 > .5f) { if (Mathf.Abs(speed) > 4) { RocketAudio.Thud(); Mission.I.shake = .4f; } speed *= -.35f; n = pos; h1 = h0; }
            slide += speed * dt; if (!fly) { if (h1 < h0 - .4f && speed > 3) { fly = true; vy = speed * RampH / RampL + .8f; air = 0; } else n.y = h1; }
            if (fly) { air += dt; vy -= 7.5f * dt; n.y = pos.y + vy * dt; if (n.y <= h1 && vy < 0) { n.y = h1; fly = false; RocketAudio.Thud(); Mission.I.shake = .5f; if (air > .5f) Game.I.Add(Mathf.RoundToInt(air * 150), air > 1.15f ? "HUGE JUMP" : "JUMP", new Color(1, .7f, .2f)); } } pos = n;
        }
    }
}
