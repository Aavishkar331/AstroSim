#if UNITY_EDITOR
using System; using System.Collections; using System.Collections.Generic; using System.Reflection;
using UnityEditor; using UnityEditor.Media; using UnityEngine; using UnityEngine.InputSystem; using UnityEngine.InputSystem.LowLevel;

namespace AstroSim
{
    /// Plays a few moments of the game with a virtual keyboard and films them into Recordings/. Editor only.
    /// Press Play, then use AstroSim > Record Clip. Saved stars and scores are put back at the end.
    [DefaultExecutionOrder(5000)]
    public class ClipRecorder : MonoBehaviour
    {
        public static string Status = "idle"; public static string Only = "";
        MediaEncoder enc; bool rec, open; int frames, level; InputSettings.BackgroundBehavior oldA; InputSettings.EditorInputBehaviorInPlayMode oldB; Keyboard bot; readonly List<Key> keys = new List<Key>(); readonly List<InputDevice> off = new List<InputDevice>();
        readonly Dictionary<string, object> saved = new Dictionary<string, object>(); static readonly BindingFlags BF = BindingFlags.NonPublic | BindingFlags.Instance;
        Mission M => Mission.I; CameraRig Rig => FindFirstObjectByType<CameraRig>();
        [MenuItem("AstroSim/Record Clip", true)] static bool CanRecord() => Application.isPlaying;
        [MenuItem("AstroSim/Record Clip")] public static void Go() { var g = new GameObject("Clip recorder"); DontDestroyOnLoad(g); g.AddComponent<ClipRecorder>(); }

        void Save(bool back)
        {
            var names = new List<(string, int)> { ("astro.level", 0), ("astro.race", 1), ("astro.flight", 2) }; for (int i = 1; i < 10; i++) { names.Add(("astro.best" + i, 0)); names.Add(("astro.stars" + i, 0)); }
            foreach (var (n, t) in names)
                if (!back) saved[n] = !PlayerPrefs.HasKey(n) ? null : t == 0 ? PlayerPrefs.GetInt(n) : t == 1 ? PlayerPrefs.GetFloat(n) : (object)PlayerPrefs.GetString(n);
                else if (saved[n] == null) PlayerPrefs.DeleteKey(n); else if (t == 0) PlayerPrefs.SetInt(n, (int)saved[n]); else if (t == 1) PlayerPrefs.SetFloat(n, (float)saved[n]); else PlayerPrefs.SetString(n, (string)saved[n]);
            PlayerPrefs.Save();
        }
        IEnumerator Start()
        {
            Application.runInBackground = true; Save(false); level = Game.Level; foreach (var d in InputSystem.devices) if ((d is Keyboard || d is Mouse) && d.enabled) off.Add(d);
            foreach (var d in off) if (d is Keyboard) InputSystem.DisableDevice(d); bot = InputSystem.AddDevice<Keyboard>("BotKeys"); bot.MakeCurrent(); var st = InputSystem.settings; oldA = st.backgroundBehavior; oldB = st.editorInputBehaviorInPlayMode; st.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; st.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView; open = true; Time.captureFramerate = 30; Game.Level = 0;
            System.IO.Directory.CreateDirectory("Recordings"); string file = "Recordings/astrosim" + Only + ".webm"; Status = "recording"; yield return null; yield return null;
            enc = new MediaEncoder(file, new VideoTrackAttributes { frameRate = new MediaRational(30), width = (uint)Screen.width, height = (uint)Screen.height, includeAlpha = false, bitRateMode = VideoBitrateMode.High });
            StartCoroutine(Film());
            var parts = new (string n, Func<IEnumerator> f)[] { ("menu", Menu), ("walk", Walk), ("launch", Launch), ("zero", Zero), ("dock", Dock), ("race", Race), ("entry", Entry_), ("moon", Moon_), ("hero", Hero) };
            foreach (var p in parts) { if (Only != "" && Only.IndexOf(p.n) < 0) continue; Status = "recording " + p.n + " at frame " + frames; yield return StartCoroutine(p.f()); rec = false; Time.timeScale = 1; keys.Clear(); }
            yield return null; Close(); Status = "done " + frames + " frames " + file; Destroy(gameObject);
        }
        /// Runs at the end, and also when Play is stopped half way.
        void Close()
        {
            if (enc != null) { enc.Dispose(); enc = null; } if (!open) return; open = false; Game.Level = level; Save(true); Time.captureFramerate = 0; Time.timeScale = 1; InputSystem.settings.backgroundBehavior = oldA; InputSystem.settings.editorInputBehaviorInPlayMode = oldB;
            if (bot.added) InputSystem.RemoveDevice(bot); foreach (var d in off) { if (!d.enabled) InputSystem.EnableDevice(d); d.MakeCurrent(); }
        }
        void OnDestroy() { Close(); }
        void Update() { if (bot != null && bot.added) { bot.MakeCurrent(); InputSystem.QueueStateEvent(bot, new KeyboardState(keys.ToArray())); } }
        void LateUpdate() { foreach (var t in FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None)) if (t.text == "Click to take control") t.text = ""; }
        IEnumerator Film() { var eof = new WaitForEndOfFrame(); while (true) { yield return eof; if (!rec || enc == null) continue; var a = ScreenCapture.CaptureScreenshotAsTexture(); var b = new Texture2D(a.width, a.height, TextureFormat.RGBA32, false); b.SetPixels32(a.GetPixels32()); b.Apply(); enc.AddFrame(b); frames++; Destroy(a); Destroy(b); } }

        IEnumerator Chapter(int c) { rec = false; M.Load(c); for (int i = 0; i < 40; i++) yield return null; }
        IEnumerator For(float s, Action a = null) { for (int i = 0; i < s * 30; i++) { a?.Invoke(); yield return null; } }
        IEnumerator Until(Func<bool> f, float max, Action a = null) { for (int i = 0; i < max * 30 && !f(); i++) { a?.Invoke(); yield return null; } }
        void Keys(params Key[] k) { keys.Clear(); keys.AddRange(k); }

        /// Clean stills without the screen texts.
        IEnumerator Hero()
        {
            yield return Chapter(6); var e = M.GetComponent<Eva>(); foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) c.enabled = false; e.body.enabled = false; e.body.transform.position += new Vector3(6, -6, -4); int n = 0;
            foreach (var (yaw, pitch, turn) in new[] { (60f, 20f, 28f), (60f, 32f, -25f), (240f, 24f, 25f), (330f, 26f, -28f), (150f, 26f, 28f) })
            {
                e.yaw = yaw; e.pitch = pitch; e.enabled = false; var q = Quaternion.Euler(pitch, yaw, 0); e.figure.transform.rotation = Quaternion.LookRotation(-(q * Vector3.forward) + Vector3.up * .3f) * Quaternion.Euler(0, turn, 0); e.figure.transform.position = e.body.transform.position + q * new Vector3(.45f, -.95f, -1.2f); yield return For(1); yield return new WaitForEndOfFrame(); Shot("eva" + n++);
            }
            yield return Chapter(9); foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) c.enabled = false; var m = M.GetComponent<Moon>(); m.pos = new Vector3(0, .5f, 0); m.vel = Vector3.down; yield return Until(() => m.step == 2, 6); m.planted = true; m.flag.position = m.pos + new Vector3(-1.6f, 0, 1.2f); m.flag.position = new Vector3(m.flag.position.x, MoonMap.H(m.flag.position.x, m.flag.position.z), m.flag.position.z); m.flag.rotation = Quaternion.Euler(0, 205, 0); m.flag.gameObject.SetActive(true);
            n = 0; foreach (var yaw in new[] { 0f, 20f, 340f, 200f }) { m.yaw = yaw; m.pitch = 2; typeof(Moon).GetField("face", BF).SetValue(m, yaw + 155); yield return For(1.6f); yield return new WaitForEndOfFrame(); Shot("moon" + n++); }
        }
        static void Shot(string n) { var t = ScreenCapture.CaptureScreenshotAsTexture(2); System.IO.File.WriteAllBytes("Recordings/" + n + ".png", t.EncodeToPNG()); Destroy(t); }
        IEnumerator Menu() { yield return Chapter(0); rec = true; yield return For(2.6f); }
        IEnumerator Walk() { yield return Chapter(1); var w = M.GetComponent<Walker>(); w.pos = new Vector3(20, .6f, 24); w.yaw = 215; w.pitch = 4; Keys(Key.W, Key.LeftShift); yield return For(1); rec = true; yield return For(3); }
        IEnumerator Launch()
        {
            yield return Chapter(2); for (int i = 0; i < 6; i++) if (!M.armed[i]) M.ToggleSwitch(i); M.Launch(); M.met = -3; Rig.SetMode(2); Rig.dist = 120; rec = true; yield return For(8.5f); rec = false; Time.timeScale = 2;
            M.autopilot = true; yield return Until(() => M.met > 19, 60); Time.timeScale = 1; M.autopilot = false; yield return For(.4f); rec = true;
            yield return For(6, () => { var g = M.gates; Vector2 d = g.has ? new Vector2(g.aimY, g.aimP) - M.steer : Vector2.zero; keys.Clear(); if (d.x > 1) keys.Add(Key.D); if (d.x < -1) keys.Add(Key.A); if (d.y > 1) keys.Add(Key.S); if (d.y < -1) keys.Add(Key.W); });
        }
        IEnumerator Zero()
        {
            yield return Chapter(3); var z = M.GetComponent<ZeroG>(); z.Begin(); Rig.SetMode(1); yield return For(1); rec = true; z.vel = new Vector3(.25f, .15f, .3f); Keys(Key.D); yield return For(1.2f); Keys(); yield return For(2.4f);
        }
        IEnumerator Dock()
        {
            yield return Chapter(4); var d = M.GetComponent<Docking>(); d.att = Quaternion.identity; typeof(Docking).GetField("p", BF).SetValue(d, new Vector3(.05f, -.04f, 3.02f + 1.15f)); d.vel = new Vector3(0, 0, -.28f); Rig.SetMode(2); Rig.dist = 24; Rig.orbitYaw = 128; Rig.orbitPitch = 14; yield return For(.5f); rec = true; yield return For(5.2f, () => Rig.orbitYaw -= .12f);
        }
        IEnumerator Race()
        {
            yield return Chapter(8); var e = M.GetComponent<Eva>(); e.go = .01f; Keys(Key.W, Key.LeftShift); yield return For(.6f, () => Aim(e)); rec = true; yield return For(8, () => Aim(e));
        }
        static void Aim(Eva e) { if (e.raceDone) return; Vector3 to = Eva.Track[e.ring] - e.Local, v = to.normalized * 13 - e.vel * .45f; var q = Quaternion.LookRotation(v).eulerAngles; e.yaw = Mathf.LerpAngle(e.yaw, q.y, .22f); e.pitch = Mathf.LerpAngle(Mathf.DeltaAngle(0, e.pitch), Mathf.DeltaAngle(0, q.x), .22f); }
        IEnumerator Entry_()
        {
            yield return Chapter(7); var e = M.GetComponent<Entry>(); Keys(Key.Space); yield return For(.2f); Keys(); M.autopilot = true; Time.timeScale = 3; yield return Until(() => e.step == 1 && e.heat > .55f, 90); Time.timeScale = 1; Rig.SetMode(2); Rig.dist = 20; Rig.orbitYaw = 140; Rig.orbitPitch = 12; yield return For(.4f); M.autopilot = false; rec = true; yield return For(3.4f); rec = false;
            M.autopilot = true; Time.timeScale = 3; yield return Until(() => M.alt < 7800, 120); Keys(Key.Space); yield return For(.1f); Keys(); yield return Until(() => M.alt < 2400, 60); Keys(Key.Space); yield return For(.1f); Keys(); yield return Until(() => M.alt < 75 || M.phase != Mission.Phase.Entry, 60); Time.timeScale = 1; M.autopilot = false; yield return For(.2f); rec = true;
            yield return Until(() => M.phase == Mission.Phase.Splash, 9, () => Steer(e)); Keys(); yield return For(2.4f);
        }
        void Steer(Entry e) { keys.Clear(); if (e.aim.x > 3) keys.Add(Key.D); if (e.aim.x < -3) keys.Add(Key.A); if (e.aim.y > 3) keys.Add(Key.W); if (e.aim.y < -3) keys.Add(Key.S); }
        IEnumerator Moon_()
        {
            yield return Chapter(9); var m = M.GetComponent<Moon>(); m.pos = new Vector3(-9, 46, -12); m.vel = new Vector3(1.4f, -6, 1.9f); m.yaw = 30; m.pitch = 14; yield return For(.3f); rec = true;
            yield return Until(() => m.step > 0 || M.phase != Mission.Phase.Moon, 25, () => { float h = m.pos.y - MoonMap.H(m.pos.x, m.pos.z); keys.Clear(); if (-m.vel.y > 1.1f + h * .11f) keys.Add(Key.Space); }); Keys(); yield return For(1.2f); rec = false; yield return Until(() => m.step == 2, 4);
            m.pos = new Vector3(m.pos.x - 13, 0, m.pos.z + 5); m.pos.y = MoonMap.H(m.pos.x, m.pos.z); yield return For(.5f); Keys(Key.E); yield return For(.1f); Keys(); yield return For(1.4f); m.yaw = 200; m.pitch = 6; rec = true; yield return For(.7f); Keys(Key.S, Key.Space); yield return For(.4f); Keys(Key.S); yield return For(2.6f); rec = false;
            Keys(); m.pos = m.rp + new Vector3(1.8f, 0, 0); yield return For(.3f); Keys(Key.E); yield return For(.1f); Keys(Key.W, Key.LeftShift); m.heading = m.yaw = 60; yield return For(1.6f); rec = true; yield return For(6);
        }
    }
}
#endif
