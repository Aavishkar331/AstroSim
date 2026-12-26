using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AstroSim
{
    /// Four seat straps. Click each one, then hold F to tighten, then close the hatch.
    public class Belts : MonoBehaviour
    {
        public Strap[] straps; [System.NonSerialized] public float tension; [System.NonSerialized] public string prompt = "";
        Mission m; bool closing;
        void Awake() { m = GetComponent<Mission>(); }
        public void Begin() { tension = 0; m.objective = "Look down and click all four belts"; m.Say("Welcome aboard. Strap in"); }
        public void FastenAll() { foreach (var s in straps) { s.gameObject.SetActive(true); s.Snap(true); } tension = 1; }
        public void Release() { foreach (var s in straps) { s.on = false; s.gameObject.SetActive(false); } tension = 0; }
        public int Count { get { int c = 0; foreach (var s in straps) if (s.on) c++; return c; } }
        void Update()
        {
            prompt = ""; if (m.phase != Mission.Phase.Strapping || closing) return; var kb = Keyboard.current;
            if (Count < 4) { m.objective = "Look down and click all four belts  (" + Count + " / 4)"; return; }
            if (tension < 1) { m.objective = "Tighten the harness"; prompt = "Hold F to tighten   " + (tension * 100).ToString("0") + "%"; if (kb.fKey.isPressed) { tension = Mathf.Min(1, tension + Time.deltaTime / 1.8f); if (Time.frameCount % 9 == 0) RocketAudio.Click(); if (tension >= 1) { RocketAudio.Thud(); m.Say("Harness tight"); } } return; }
            m.objective = "Close the hatch"; prompt = "E   Close the hatch"; if (kb.eKey.wasPressedThisFrame) StartCoroutine(Close());
        }
        public IEnumerator Close()
        {
            closing = true; prompt = ""; m.objective = "Hatch closing. Look right to see the arm swing away"; RocketAudio.Hum(.4f);
            while (m.hatchOpen > 0) { m.hatchOpen = Mathf.Max(0, m.hatchOpen - Time.deltaTime / 2.2f); yield return null; }
            RocketAudio.Thud(); m.Say("Hatch sealed. Access arm retracting"); while (m.armSwing < 1) { m.armSwing = Mathf.Min(1, m.armSwing + Time.deltaTime / 4.5f); yield return null; }
            RocketAudio.Hum(0); closing = false; Game.I.Finish(1, Game.I.patches >= 3, "Hidden stars  " + Game.I.patches + " / 3", m.boardTime < 110, "Reached the capsule in " + m.boardTime.ToString("0") + " s  (under 110)"); m.EnterPrelaunch();
        }
    }
}
