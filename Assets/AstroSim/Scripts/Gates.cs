using UnityEngine;

namespace AstroSim
{
    /// Rings in the sky during the ascent. Each one asks for a small turn away from the planned path.
    public class Gates : MonoBehaviour
    {
        public Transform ringPrefab; [System.NonSerialized] public float aimP, aimY, aimD = Far; [System.NonSerialized] public bool has; [System.NonSerialized] public Vector3 ringPos; class G { public Transform t; public Renderer r; public float age, p, y; public bool live, hit; } readonly G[] g = new G[3]; MaterialPropertyBlock mpb; Mission m; float next = 1; const float Travel = 3.6f, Far = 1300, Radius = 24;
        void Start() { m = GetComponent<Mission>(); mpb = new MaterialPropertyBlock(); for (int i = 0; i < 3; i++) { var t = Instantiate(ringPrefab); t.gameObject.SetActive(false); g[i] = new G { t = t, r = t.GetComponentInChildren<Renderer>() }; } }
        static Vector3 Dir(float p, float y) => Quaternion.Euler(-90 + p, 0, 0) * Quaternion.Euler(0, y, 0) * Vector3.forward;
        void LateUpdate()
        {
            bool on = (m.phase == Mission.Phase.Stage1 && m.met > 12 && m.fuel1 > .06f || m.phase == Mission.Phase.Stage2) && m.GuidanceOk && !m.alarm && m.perigee < -1400000; float dt = Mathf.Min(Time.deltaTime, .05f);
            if (on) { next -= dt; if (next <= 0) foreach (var a in g) if (!a.live) { next = Mathf.Lerp(5.4f, 4.2f, Game.Level * .5f); a.live = true; a.hit = false; a.age = 0; float k = m.q > 16000 ? .45f : 1; a.p = Random.Range(-6f, 6f) * k; a.y = (Random.value < .5f ? -1 : 1) * Random.Range(3f, 11f) * k; aimP = a.p; aimY = a.y; a.t.gameObject.SetActive(true); break; } } has = false; float near = Far;
            Vector3 now = m.ship.forward, o = m.ship.position;
            float good = Game.Level == 0 ? 11 : Game.Level == 1 ? 9 : 7, perfect = Game.Level == 0 ? 4.5f : Game.Level == 1 ? 3.5f : 3;
            foreach (var a in g)
            {
                if (!a.live) continue; a.age += dt; if (!m.Flying) { a.live = false; a.t.gameObject.SetActive(false); continue; } float u = a.age / Travel, d = Far * (1 - u); Vector3 dir = Dir(m.pathPitch + a.p, a.y); float miss = Vector3.Angle(dir, now);
                // The ring slides sideways by the steering error, so it only surrounds the rocket when the nose points at it
                a.t.position = o + dir * d + (dir - now) * (Radius / Mathf.Sin(9 * Mathf.Deg2Rad)) * Mathf.Clamp01(u * u); if (!a.hit) { has = true; near = d; ringPos = a.t.position; } a.t.rotation = Quaternion.LookRotation(dir, Vector3.right); float s = Radius * (a.hit ? 1 + (u - 1) * 5 : 1); a.t.localScale = Vector3.one * s * Mathf.Lerp(2.4f, 1, u);
                if (!a.hit && u >= 1) { a.hit = true; Game.I.gates++; FlightLog.Ring(m, miss < good); if (m.autopilot) { } else if (miss < perfect) { Game.I.gateHits++; Game.I.Add(200, "PERFECT", new Color(.35f, 1, .55f)); m.shake += .15f; } else if (miss < good) { Game.I.gateHits++; Game.I.Add(100, "GOOD", new Color(.4f, .86f, 1)); } else Game.I.Miss("MISSED"); }
                Color c = a.hit ? miss < good ? new Color(.2f, 1, .4f) : new Color(1, .2f, .1f) : miss < perfect ? new Color(.25f, 1, .45f) : miss < good ? new Color(.2f, .75f, 1) : new Color(1, .55f, .08f); mpb.SetVector("_EmissiveColor", (Vector4)c * 52000 * (a.hit ? Mathf.Clamp01(1 - (u - 1) * 4) : 1)); a.r.SetPropertyBlock(mpb); if (u > 1.3f) { a.live = false; a.t.gameObject.SetActive(false); }
            }
            aimD = Mathf.Lerp(aimD, has ? near : Far, 1 - Mathf.Exp(-9 * dt));
        }
    }
}
