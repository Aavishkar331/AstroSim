using UnityEngine;

namespace AstroSim
{
    /// Zero-G indicator: a small ball on a tether that shows which way the acceleration points.
    public class Tether : MonoBehaviour
    {
        public Transform anchor; public LineRenderer line; public float length = .17f;
        Vector3 p, v;
        void Start() { p = new Vector3(0, 0, -length); }
        void Update()
        {
            var m = Mission.I; float dt = Mathf.Min(Time.deltaTime, .02f);
            var ship = anchor.parent;
            Vector3 a = m.phase < Mission.Phase.Stage1 ? ship.InverseTransformDirection(Vector3.down * 9.8f) : Vector3.back * 9.8f * Mathf.Min(m.gForce, 2.5f);
            if (m.gForce < .05f && m.phase >= Mission.Phase.Stage1) a = new Vector3(Mathf.Sin(Time.time * .5f), Mathf.Cos(Time.time * .37f), Mathf.Sin(Time.time * .29f)) * .05f;
            v += (a + Random.insideUnitSphere * m.shake * 14) * dt; v *= Mathf.Exp(-.9f * dt); p += v * dt;
            if (p.magnitude > length) { p = p.normalized * length; v -= Vector3.Project(v, p) * 1.15f; }
            transform.localPosition = anchor.localPosition + p;
            line.SetPosition(0, anchor.position); line.SetPosition(1, transform.position);
        }
    }
}
