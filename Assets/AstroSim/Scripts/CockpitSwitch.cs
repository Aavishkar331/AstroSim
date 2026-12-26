using UnityEngine;

namespace AstroSim
{
    /// index 0-5 are toggle switches, 6 is the launch button.
    public class CockpitSwitch : MonoBehaviour
    {
        public int index; public Transform lever; public Renderer led; MaterialPropertyBlock mpb; float pos;
        public void Press() { RocketAudio.Click(); if (index < 6) Mission.I.ToggleSwitch(index); else Mission.I.Launch(); }
        void Update()
        {
            var m = Mission.I; if (!m) return; bool on = index < 6 ? m.armed[index] : m.phase >= Mission.Phase.Countdown;
            pos = Mathf.MoveTowards(pos, on ? 1 : 0, Time.deltaTime * 9);
            if (index < 6) lever.localRotation = Quaternion.Euler(Mathf.Lerp(-28, 28, pos), 0, 0); else lever.localPosition = new Vector3(0, 0, .012f * pos);
            if (!led) return; mpb ??= new MaterialPropertyBlock(); bool trip = index < 6 && !on && m.Flying; float bl = .55f + .45f * Mathf.Sin(Time.time * 12);
            Color c = index < 6 ? on ? new Color(.1f, 1, .35f) : trip ? new Color(1, .03f, .01f) * bl * 4 : new Color(1, .25f, .05f) : on ? new Color(.1f, 1, .3f) : m.AllArmed ? new Color(1, .05f, .03f) * (.6f + .6f * Mathf.Sin(Time.time * 7)) : new Color(.12f, .01f, .01f);
            mpb.SetVector("_EmissiveColor", (Vector4)c * (index < 6 ? 14000 : 5000)); led.SetPropertyBlock(mpb);
        }
    }
}
