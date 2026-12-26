using UnityEngine;

namespace AstroSim
{
    /// Skinned astronaut. Walking and running come from motion capture of a real person, the other poses are built here.
    public class Figure : MonoBehaviour
    {
        public const int Hips = 0, Spine = 1, Chest = 2, Head = 3, ArmL = 4, ElbowL = 5, HandL = 6, ArmR = 7, ElbowR = 8, HandR = 9, LegL = 10, KneeL = 11, FootL = 12, ToeL = 13, LegR = 14, KneeR = 15, FootR = 16, ToeR = 17, N = 18;
        public Transform body; public Transform[] bones; public Transform grip; public Vector3[] rest; public Renderer[] head;
        public Quaternion[] walkQ, runQ; public Vector3[] walkH, runH; public float walkStride, runStride;
        public bool wave, floating, sitting; [System.NonSerialized] public float speed, tuck; public System.Action onStep;
        float phase, move, run; int lastStep; Quaternion[] pose, cur; Quaternion[] fix; Vector3 hip0, hip; bool ready; float seed;

        void Init()
        {
            ready = true; pose = new Quaternion[N]; cur = new Quaternion[N]; fix = new Quaternion[N]; for (int i = 0; i < N; i++) pose[i] = cur[i] = fix[i] = Quaternion.identity; hip0 = rest[Hips]; seed = Random.value * 10;
            Vector3 D(int a, int b) => rest[b] - rest[a]; fix[ArmL] = Down(D(ArmL, ElbowL)); fix[ElbowL] = Down(D(ElbowL, HandL)); fix[ArmR] = Down(D(ArmR, ElbowR)); fix[ElbowR] = Down(D(ElbowR, HandR)); fix[HandL] = Down(new Vector3(.015f, -.125f, .095f)); fix[HandR] = Down(new Vector3(-.015f, -.125f, .095f));
            fix[LegL] = Down(D(LegL, KneeL)); fix[KneeL] = Down(D(KneeL, FootL)); fix[LegR] = Down(D(LegR, KneeR)); fix[KneeR] = Down(D(KneeR, FootR)); First(1);
        }
        static Quaternion Down(Vector3 d) => Quaternion.FromToRotation(d, Vector3.down);
        /// Rotation of a limb measured from hanging straight down.
        void Limb(int j, int parent, float x, float y = 0, float z = 0) { var e = Quaternion.Euler(x, y, z) * fix[j]; pose[j] = parent < 0 ? e : Quaternion.Inverse(fix[parent]) * e; }

        void First(float k)
        {
            float t = Time.time + seed, a = Mathf.Sin(t * .7f), b = Mathf.Cos(t * .53f), br = Mathf.Sin(t * 1.5f); hip = Vector3.zero; pose[Hips] = pose[Spine] = pose[Chest] = pose[Head] = pose[ToeL] = pose[ToeR] = Quaternion.identity;
            if (sitting)
            {
                foreach (int s in new[] { 0, 1 }) { int L = s == 0 ? LegL : LegR, A = s == 0 ? ArmL : ArmR; float o = s == 0 ? -1 : 1; Limb(L, -1, -80, 0, o * 5); Limb(L + 1, L, 78); Limb(L + 2, L + 1, 0); Limb(A, -1, -50, 0, o * 9); Limb(A + 1, A, -34, 0, -o * 8); Limb(A + 2, A + 1, -10); }
            }
            else if (floating)
            {
                float q = tuck; pose[Spine] = Quaternion.Euler(5 + q * 14, 0, a * 2); pose[Chest] = Quaternion.Euler(5 + q * 10, b * 3, 0); pose[Head] = Quaternion.Euler(-10 - q * 18, 0, 0);
                Limb(LegL, -1, -30 + a * 5 - q * 62, 0, -6); Limb(LegR, -1, -16 + b * 5 - q * 72, 0, 6); Limb(KneeL, LegL, 50 + b * 6 + q * 62); Limb(KneeR, LegR, 38 + a * 6 + q * 72); Limb(FootL, KneeL, 28); Limb(FootR, KneeR, 26);
                Limb(ArmL, -1, -40 + b * 6, 0, -24); Limb(ArmR, -1, -44 + a * 6, 0, 24); Limb(ElbowL, ArmL, -46 + a * 4, 0, 10); Limb(ElbowR, ArmR, -42 + b * 4, 0, -10); Limb(HandL, ElbowL, 8); Limb(HandR, ElbowR, 8);
            }
            else
            {
                float w = Mathf.Sin(t * .45f); hip = new Vector3(w * .012f, -.006f, 0); pose[Hips] = Quaternion.Euler(0, 0, w * 1.2f); pose[Spine] = Quaternion.Euler(1 + br * .5f, 0, -w * .9f); pose[Chest] = Quaternion.Euler(1.5f + br * .9f, w * 1.5f, -w * .5f); pose[Head] = Quaternion.Euler(2 + a, b * 7, 0);
                Limb(LegL, -1, -2, 0, -4 - w * 1.2f); Limb(LegR, -1, -3, 0, 4 - w * 1.2f); Limb(KneeL, LegL, 4); Limb(KneeR, LegR, 5); Limb(FootL, KneeL, 0, -7); Limb(FootR, KneeR, 0, 7);
                Limb(ArmL, -1, 4 + br, 0, -13); Limb(ElbowL, ArmL, -13, 0, 6); Limb(HandL, ElbowL, -4); if (wave) { Limb(ArmR, -1, 0, 0, 142); Limb(ElbowR, ArmR, 0, 0, 10 + Mathf.Sin(t * 5.2f) * 24); Limb(HandR, ElbowR, 0, 0, Mathf.Sin(t * 5.2f - .7f) * 14); } else { Limb(ArmR, -1, 3 - br, 0, 13); Limb(ElbowR, ArmR, -14, 0, -6); Limb(HandR, ElbowR, -4); }
            }
            for (int i = 0; i < N; i++) cur[i] = Quaternion.Slerp(cur[i], pose[i], k);
        }

        static void Sample(Quaternion[] q, Vector3[] h, float p, int j, out Quaternion r) { int n = h.Length; float f = Mathf.Repeat(p, 1) * n; int a = (int)f % n, b = (a + 1) % n; r = Quaternion.Slerp(q[a * N + j], q[b * N + j], f - Mathf.Floor(f)); }
        static Vector3 Hip(Vector3[] h, float p) { int n = h.Length; float f = Mathf.Repeat(p, 1) * n; int a = (int)f % n; return Vector3.Lerp(h[a], h[(a + 1) % n], f - Mathf.Floor(f)); }

        void Update()
        {
            if (bones == null || bones.Length == 0) return; if (!ready) Init(); float dt = Time.deltaTime; First(1 - Mathf.Exp(-9 * dt));
            bool still = sitting || floating; move = Mathf.MoveTowards(move, still ? 0 : Mathf.Clamp01(speed / .9f), dt * 4.5f); run = Mathf.MoveTowards(run, Mathf.InverseLerp(2.1f, 3.6f, speed), dt * 2.6f);
            // The step length follows the ground speed, so the feet do not slide
            phase += speed * dt / Mathf.Lerp(walkStride, runStride, run); int st = Mathf.FloorToInt(phase * 2 + .3f); if (st != lastStep) { lastStep = st; if (move > .4f) onStep?.Invoke(); }
            float m = Mathf.SmoothStep(0, 1, move); for (int i = 0; i < N; i++) { Quaternion q = cur[i]; if (m > .001f) { Quaternion w, r; Sample(walkQ, walkH, phase, i, out w); if (run > .001f) { Sample(runQ, runH, phase, i, out r); w = Quaternion.Slerp(w, r, run); } q = Quaternion.Slerp(q, w, wave && (i == ArmR || i == ElbowR || i == HandR) ? 0 : m); } bones[i].localRotation = q; }
            if (grip) grip.rotation = transform.rotation * Quaternion.Euler(Mathf.Sin(phase * 6.2832f) * 9 * m, 0, 0);
            Vector3 h = Vector3.Lerp(hip, Vector3.Lerp(Hip(walkH, phase), Hip(runH, phase), run), m); bones[Hips].localPosition = hip0 + h;
        }
        public void ShowHead(bool on) { foreach (var r in head) if (r) r.shadowCastingMode = on ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly; }

        // ---- weightless body placement ----
        Vector3 axis = Vector3.down;
        /// Keeps the whole body inside the room: from the eyes, the body trails in the direction with the most free space.
        public void Trail(Vector3 eye, float yaw, System.Func<Vector3, bool> free, float dt, out Vector3 pos, out Quaternion rot)
        {
            Quaternion y = Quaternion.Euler(0, yaw, 0); Vector3 best = axis; float bs = -9, bc = 0;
            for (int a = -100; a <= 180; a += 20) for (int b = -80; b <= 80; b += 40) { Vector3 d = y * Quaternion.Euler(a, 0, b) * Vector3.down; Vector3 q = Vector3.ProjectOnPlane(y * Vector3.forward, d); if (q.sqrMagnitude < .02f) q = Vector3.ProjectOnPlane(y * Vector3.up, d); q = q.normalized * .34f; float c = 0; while (c < 1.45f) { float n = c + .1f, k = Mathf.Clamp01((n - .45f) / .6f); Vector3 e = eye + d * n; if (!free(e) || k > 0 && (!free(e + q * k) || !free(e - q * k))) break; c = n; } float s = Mathf.Min(c, 1.3f) - (a < 0 ? -a * .0022f : a * .0016f) - Mathf.Abs(b) * .003f + Vector3.Dot(d, axis) * .06f; if (s > bs) { bs = s; best = d; bc = c; } }
            axis = Vector3.Slerp(axis, best, 1 - Mathf.Exp(-4.5f * dt)).normalized; tuck = Mathf.Lerp(tuck, Mathf.Clamp01((1.3f - bc) / .4f), 1 - Mathf.Exp(-5 * dt)); Vector3 up = -axis, f = Vector3.ProjectOnPlane(y * Vector3.forward, up); if (f.sqrMagnitude < .02f) f = Vector3.ProjectOnPlane(y * Vector3.up, up); rot = Quaternion.LookRotation(f, up); pos = eye - rot * new Vector3(0, 1.66f, .1f);
        }
    }
}
