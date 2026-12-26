using UnityEngine;

namespace AstroSim
{
    /// Hidden star. Three in some chapters.
    public class Pickup : MonoBehaviour
    {
        public int chapter; public float reach = 1.4f; Vector3 home; Renderer[] rs; bool got; float gone;
        void Start() { home = transform.localPosition; rs = GetComponentsInChildren<Renderer>(); }
        void Update()
        {
            var m = Mission.I; if (!m) return; bool on = !got && m.chapter == chapter && m.player.HasValue || gone > 0; foreach (var r in rs) r.enabled = on; if (!on) return; transform.Rotate(0, 120 * Time.deltaTime * (got ? 8 : 1), 0, Space.Self); transform.localPosition = home + Vector3.up * Mathf.Sin(Time.time * 2 + home.x) * .05f * reach;
            if (got) { gone -= Time.deltaTime; transform.localScale *= 1 - 5 * Time.deltaTime; return; } if ((m.player.Value - transform.position).magnitude < reach) { got = true; gone = .5f; Game.I.Patch(); }
        }
    }
}
