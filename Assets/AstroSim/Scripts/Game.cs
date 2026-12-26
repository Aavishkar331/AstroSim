using System.Collections.Generic;
using UnityEngine;

namespace AstroSim
{
    /// Score, combo, stars, difficulty and saved records.
    public class Game : MonoBehaviour
    {
        public static Game I; public class Pop { public string text; public float t; public Color c; public int size; }
        static int total; public static int Total => total; static int level = -1;
        [System.NonSerialized] public int score, combo, patches, gates, gateHits; [System.NonSerialized] public readonly List<Pop> pops = new List<Pop>(); [System.NonSerialized] public string cardTitle = "", cardText = ""; [System.NonSerialized] public int cardStars; [System.NonSerialized] public float cardAt = -99, comboAt = -99; [System.NonSerialized] public bool newBest;
        public static readonly string[] Names = { "", "Boarding", "Launch", "Zero-G", "Docking", "Space station", "Spacewalk", "Return to Earth", "Jetpack race", "Moon landing" };
        public static int Level { get { if (level < 0) level = PlayerPrefs.GetInt("astro.level", 1); return level; } set { level = (value + 3) % 3; PlayerPrefs.SetInt("astro.level", level); PlayerPrefs.Save(); } }
        public static string LevelName => Level == 0 ? "EASY" : Level == 1 ? "NORMAL" : "HARD";
        /// Scales everything that works against the player.
        public static float Hard => Level == 0 ? .55f : Level == 1 ? 1 : 1.35f;
        public static int Stars(int c) => PlayerPrefs.GetInt("astro.stars" + c, 0);
        public static int AllStars { get { int s = 0; for (int i = 1; i < 10; i++) s += Stars(i); return s; } }
        public static string Rank { get { int s = AllStars; return s >= 27 ? "LEGEND" : s >= 22 ? "MISSION COMMANDER" : s >= 14 ? "PILOT" : s >= 6 ? "FLIGHT ENGINEER" : "CADET"; } }
        void Awake() { I = this; }
        public void StartChapter(int c) { if (c <= 1) total = 0; ResetCount(); }
        void ResetCount() { score = combo = patches = gates = gateHits = 0; }

        public void Add(int pts, string label, Color c, bool chain = true)
        {
            if (chain) { combo = Time.time - comboAt < 9 ? combo + 1 : 1; comboAt = Time.time; } int n = Mathf.RoundToInt(pts * (1 + .15f * Mathf.Clamp(combo - 1, 0, 9))); score += n; total += n;
            pops.Add(new Pop { text = label + "  +" + n + (combo > 1 && chain ? "   x" + Mathf.Min(combo, 10) : ""), t = Time.time, c = c, size = Mathf.Min(58, 38 + combo * 3) }); if (pops.Count > 4) pops.RemoveAt(0); RocketAudio.Chime(Mathf.Min(combo, 12));
        }
        public void Miss(string label) { combo = 0; pops.Add(new Pop { text = label, t = Time.time, c = new Color(1, .4f, .3f), size = 36 }); if (pops.Count > 4) pops.RemoveAt(0); }
        public void Patch() { patches++; Add(250, "STAR " + patches + " / 3", new Color(1, .85f, .25f)); }

        /// Finishes a chapter. The first star is for finishing, the others for the two goals.
        public void Finish(int c, bool goal1, string text1, bool goal2, string text2)
        {
            int s = 1 + (goal1 ? 1 : 0) + (goal2 ? 1 : 0); score += s * 500; total += s * 500; int old = PlayerPrefs.GetInt("astro.best" + c, 0); newBest = score > old; if (newBest) PlayerPrefs.SetInt("astro.best" + c, score); if (s > Stars(c)) PlayerPrefs.SetInt("astro.stars" + c, s); PlayerPrefs.Save();
            string R(bool b, string t) => (b ? "<color=#FFD940>\u2605</color>  " : "<color=#667788>\u2606</color>  ") + t; cardTitle = Names[c].ToUpper() + " COMPLETE"; cardStars = s; cardText = R(true, "Finished") + "\n" + R(goal1, text1) + "\n" + R(goal2, text2) + "\n\nSCORE  " + score.ToString("N0") + (newBest ? "   <color=#4DFF80>NEW BEST</color>" : "   best " + old.ToString("N0")); cardAt = Time.time; RocketAudio.Fanfare(s); ResetCount();
        }
    }
}
