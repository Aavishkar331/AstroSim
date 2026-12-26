using UnityEngine;

namespace AstroSim
{
    /// All sound is synthesised, no audio files.
    [RequireComponent(typeof(AudioSource))]
    public class RocketAudio : MonoBehaviour
    {
        static RocketAudio me;
        volatile float rumble, wind, crackle, beepFreq, beepLeft, clickLeft, hissT, humT, stepLeft, stepTone, thud, boom; volatile bool alarm;
        float rate = 48000, lp1, lp2, lp3, hs, phase, rv, wv, hv, uv, humP, alP, thP, at; uint seed = 12345; int lastSec = 99;
        void Awake() { me = this; rate = AudioSettings.outputSampleRate; var s = GetComponent<AudioSource>(); s.spatialBlend = 0; s.loop = true; s.clip = AudioClip.Create("silence", 4096, 1, (int)rate, false); s.Play(); }
        public static void Click() { if (me) me.clickLeft = .03f; }
        public static void Hiss(float v) { if (me) me.hissT = v; }
        public static void Hum(float v) { if (me) me.humT = v; }
        public static void Step(bool metal) { if (me) { me.stepTone = metal ? 1 : 0; me.stepLeft = .09f; } }
        public static void Thud() { if (me) me.thud = 1; }
        public static void Boom() { if (me) me.boom = 1; }
        public static void Tone(float f, float d) { if (me) me.Beep(f, d); }
        volatile float chF, chL, fan = -1; int fanN; float chP;
        public static void Chime(int n) { if (me) { me.chF = 523.25f * Mathf.Pow(2, new[] { 0, 2, 4, 7, 9, 12, 14, 16, 19, 21, 24, 26, 28 }[Mathf.Clamp(n - 1, 0, 12)] / 12f); me.chL = .42f; } }
        public static void Fanfare(int stars) { if (me) { me.fanN = stars; me.fan = 0; } }
        void Beep(float f, float d) { beepFreq = f; beepLeft = d; }
        void Start() { Mission.I.Said += s => { if (s.StartsWith("BIT")) Beep(1750, .14f); else Beep(1150, .09f); }; }
        void Update()
        {
            if (fan >= 0) { int k = (int)(fan / .22f); fan += Time.deltaTime; int k2 = (int)(fan / .22f); if (fan < Time.deltaTime * 1.5f || k2 != k && k2 < 2 + fanN) { chF = 392 * Mathf.Pow(2, new[] { 0, 5, 9, 12, 17 }[Mathf.Min(k2, 4)] / 12f); chL = .5f; } if (k2 > 5) fan = -1; }
            var m = Mission.I; if (!m) return; float air = Mathf.Exp(-(float)m.alt / 9000f); bool inside = GetComponentInParent<CameraRig>().mode < 2, on = m.throttle > .01f && (m.phase == Mission.Phase.Countdown || m.Flying);
            // In vacuum only vibration carried through the structure is heard, and nothing outside
            rumble = on ? m.throttle * (inside ? .25f + .6f * air : .95f * air) : 0; if (m.phase == Mission.Phase.Entry) { float air2 = Mathf.Clamp01(m.gForce / 3); rumble = m.throttle * .5f + air2 * .55f; } wind = m.phase == Mission.Phase.Entry ? Mathf.Clamp01(m.gForce / 4 + (m.alt < 12000 ? .25f : 0)) : m.phase == Mission.Phase.Splash ? .12f : m.phase <= Mission.Phase.Boarding ? .1f : m.Flying ? Mathf.Clamp01(m.q / 25000f) * (inside ? .3f : .5f) : 0; crackle = on && !inside ? air : 0; alarm = m.alarm;
            if (m.phase == Mission.Phase.Moon) { rumble = m.throttle * .5f; wind = 0; }
            if (m.phase == Mission.Phase.Countdown) { int s = Mathf.CeilToInt(-(float)m.met); if (s != lastSec && s >= 0) { lastSec = s; Beep(s == 0 ? 1500 : 880, s == 0 ? .5f : .12f); } }
        }
        float Noise() { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return seed / 2147483648f - 1f; }
        void OnAudioFilterRead(float[] data, int ch)
        {
            float dt = 1f / rate;
            for (int i = 0; i < data.Length; i += ch)
            {
                rv += (rumble - rv) * .00004f; wv += (wind - wv) * .00004f; hv += (hissT - hv) * .001f; uv += (humT - uv) * .0002f; float n = Noise();
                lp1 += (n - lp1) * .012f; lp2 += (lp1 - lp2) * .012f; lp3 += (n - lp3) * .09f; hs += (n - hs) * .4f; float pop = lp2 * 14f; float o = rv * (pop + crackle * Mathf.Max(0, pop * pop * pop) * .5f + lp3 * .35f) + wv * lp3 * .9f + hs * .003f + hv * (n - hs) * .16f;
                humP += dt * 58; o += uv * (Mathf.Sin(humP * 6.2832f) * .1f + Mathf.Sin(humP * 12.566f) * .05f);
                if (beepLeft > 0) { phase += beepFreq * dt; o += Mathf.Sin(phase * 6.2832f) * .09f; beepLeft -= dt; }
                if (alarm) { at += dt; if (at > .7f) at = 0; alP += dt * (at < .35f ? 740 : 988); o += (Mathf.Sin(alP * 6.2832f) > 0 ? .035f : -.035f); }
                if (chL > 0) { chP += chF * dt; float ce = chL * chL * 4; o += (Mathf.Sin(chP * 6.2832f) + .4f * Mathf.Sin(chP * 12.566f) + .2f * Mathf.Sin(chP * 18.85f)) * ce * .13f; chL -= dt; }
                if (clickLeft > 0) { o += n * clickLeft * 9f; clickLeft -= dt; }
                if (stepLeft > 0) { o += (stepTone > .5f ? lp3 * 2.2f + Mathf.Sin(stepLeft * 2600) * .12f : lp3 * 2.2f) * stepLeft * 4.5f; stepLeft -= dt; }
                if (thud > .001f) { thP += dt * (45 + 50 * thud); o += Mathf.Sin(thP * 6.2832f) * thud * .5f + lp3 * thud * .4f; thud *= 1 - 9 * dt; }
                if (boom > .001f) { o += (lp2 * 26 + lp3 * .9f) * boom; boom *= 1 - .8f * dt; }
                o = o / (1 + Mathf.Abs(o)); for (int c = 0; c < ch; c++) data[i + c] = o;
            }
        }
    }
}
