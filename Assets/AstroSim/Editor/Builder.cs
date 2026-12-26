using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace AstroSim.EditorTools
{
    public static partial class Builder
    {
        const string Dir = "Assets/AstroSim/Generated/", ScenePath = "Assets/AstroSim/Launch.unity";
        static readonly Dictionary<string, Material> M = new Dictionary<string, Material>();
        static Transform ship, cabin, world;

        // ---------- helpers ----------
        static T Save<T>(T o, string file) where T : UnityEngine.Object { AssetDatabase.DeleteAsset(Dir + file); AssetDatabase.CreateAsset(o, Dir + file); return o; }
        static GameObject Obj(string name, Transform parent, Mesh m, string mat, bool shadow = true)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = Save(m, "M_" + name.Replace(' ', '_') + ".asset");
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = M[mat]; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; return g;
        }
        static GameObject Obj(string name, Transform parent, MB b, string mat, bool shadow = true) => Obj(name, parent, b.Build(name), mat, shadow);
        static float Fbm(float x, float y, int oct) { float s = 0, a = .5f; for (int i = 0; i < oct; i++) { s += a * Mathf.PerlinNoise(x + i * 17.3f, y + i * 9.1f); x *= 2.03f; y *= 2.03f; a *= .5f; } return s; }
        static float Hash(int x, int y) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ h >> 13) * 1274126177; return (h ^ h >> 16) / 4294967295f; } }

        static Texture2D Tex(string name, int size, Func<float, float, Color> f, bool srgb = true, bool clamp = false)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true, !srgb) { name = name, anisoLevel = 8, wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat };
            var c = new Color[size * size]; for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) c[y * size + x] = f((x + .5f) / size, (y + .5f) / size);
            t.SetPixels(c); t.Apply(true); return Save(t, "T_" + name + ".asset");
        }
        static Texture2D Normal(string name, int size, float strength, Func<float, float, float> h)
        {
            float e = 1f / size; return Tex(name, size, (u, v) => { float dx = (h(Mathf.Repeat(u + e, 1), v) - h(Mathf.Repeat(u - e, 1), v)) * strength, dy = (h(u, Mathf.Repeat(v + e, 1)) - h(u, Mathf.Repeat(v - e, 1))) * strength; var n = new Vector3(-dx, -dy, 1).normalized; return new Color(n.x * .5f + .5f, n.y * .5f + .5f, n.z * .5f + .5f, 1); }, false);
        }
        static Material Mat(string name, Color c, float metal, float smooth, Texture2D normal = null, float tile = 1, float nScale = 1, Texture2D albedo = null, Texture2D mask = null, float coat = 0)
        {
            var m = new Material(Shader.Find("HDRP/Lit")); m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth); m.enableInstancing = true;
            if (albedo) m.SetTexture("_BaseColorMap", albedo);
            if (normal) { m.SetTexture("_NormalMap", normal); m.SetFloat("_NormalScale", nScale); }
            if (mask) { m.SetTexture("_MaskMap", mask); m.SetFloat("_MetallicRemapMax", metal); m.SetFloat("_SmoothnessRemapMin", smooth * .55f); m.SetFloat("_SmoothnessRemapMax", smooth * 1.15f); }
            m.SetTextureScale("_BaseColorMap", Vector2.one * tile); if (coat > 0) m.SetFloat("_CoatMask", coat);
            HDMaterial.ValidateMaterial(m); M[name] = Save(m, "Mat_" + name + ".mat"); return m;
        }
        static Material Emis(string name, Color c, float nits) { var m = Mat(name, Color.black, 0, .5f); m.SetColor("_EmissiveColor", c * nits); HDMaterial.ValidateMaterial(m); return m; }
        static Material Transp(string name, Color c, float smooth, float metal = 0) { var m = Mat(name, c, metal, smooth); HDMaterial.SetSurfaceType(m, true); m.SetFloat("_EnableBlendModePreserveSpecularLighting", 1); HDMaterial.ValidateMaterial(m); return m; }

        // ---------- hull surface ----------
        static float Sp(float x, float e) => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), e);
        static float SS(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
        /// Hull cross-section. u in radians, z along the nose, off = distance outwards.
        static Vector3 H(float u, float z, float off = 0)
        {
            float a = Mathf.Lerp(1.45f, .78f, Mathf.Pow(Mathf.Clamp01((z - .3f) / 1.6f), 1.5f)), b = Mathf.Lerp(1.25f, .42f, Mathf.Pow(Mathf.Clamp01((z - .25f) / 1.65f), 1.15f));
            if (z > 1.9f) { float k = Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow((z - 1.9f) / 1.0f, 2))); a *= k; b *= k; }
            Vector3 P(float uu, float zz, float aa, float bb) => new Vector3(aa * Sp(Mathf.Cos(uu), .77f), bb * Sp(Mathf.Sin(uu), .77f), zz);
            Vector3 p = P(u, z, a, b); if (off == 0) return p;
            Vector3 d = (P(u + .01f, z, a, b) - P(u - .01f, z, a, b)).normalized; return p + new Vector3(d.y, -d.x, 0) * off;
        }
        static Vector3 HN(float u, float z) { Vector3 du = H(u + .008f, z) - H(u - .008f, z), dz = H(u, z + .008f) - H(u, z - .008f); return Vector3.Cross(du, dz).normalized; } // outwards
        struct Win { public float u, z, hu, hz; }
        static readonly Win[] Wins = {
            new Win{u=66*Mathf.Deg2Rad,z=.95f,hu=18*Mathf.Deg2Rad,hz=.36f}, new Win{u=114*Mathf.Deg2Rad,z=.95f,hu=18*Mathf.Deg2Rad,hz=.36f},
            new Win{u=9*Mathf.Deg2Rad,z=.2f,hu=19*Mathf.Deg2Rad,hz=.3f}, new Win{u=171*Mathf.Deg2Rad,z=.2f,hu=19*Mathf.Deg2Rad,hz=.3f} };
        static float WinD(float u, float z, float grow = 1) { float m = 99; foreach (var w in Wins) { float du = Mathf.DeltaAngle(w.u * Mathf.Rad2Deg, u * Mathf.Rad2Deg) * Mathf.Deg2Rad / (w.hu * grow), dz = (z - w.z) / (w.hz * grow); m = Mathf.Min(m, Mathf.Pow(du * du * du * du + dz * dz * dz * dz, .25f)); } return m; }
        static Vector2 WinEdge(Win w, float t, float g = 1) => new Vector2(w.u + w.hu * g * Sp(Mathf.Cos(t), .5f), w.z + w.hz * g * Sp(Mathf.Sin(t), .5f));

        static MB Hull(float z0, float z1, int nu, int nz, float off, bool inward, Func<float, float, bool> keep)
        {
            var b = new MB(); var arc = new float[nu + 1]; for (int i = 1; i <= nu; i++) arc[i] = arc[i - 1] + (H(i * 2 * Mathf.PI / nu, 0) - H((i - 1) * 2 * Mathf.PI / nu, 0)).magnitude;
            for (int j = 0; j <= nz; j++) for (int i = 0; i <= nu; i++) { float u = i * 2 * Mathf.PI / nu, z = Mathf.Lerp(z0, z1, j / (float)nz); Vector3 n = HN(u, Mathf.Min(z, 2.87f)); b.V(H(u, z, off), inward ? -n : n, new Vector2(arc[i], z)); }
            for (int j = 0; j < nz; j++) for (int i = 0; i < nu; i++) if (keep((i + .5f) * 2 * Mathf.PI / nu, Mathf.Lerp(z0, z1, (j + .5f) / nz))) { int k = j * (nu + 1) + i; b.Q(k, k + 1, k + nu + 2, k + nu + 1); }
            return b;
        }

        // ---------- entry ----------
        [MenuItem("AstroSim/Build Launch Scene")]
        public static void Build()
        {
            var sc = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); M.Clear();
            Materials();
            world = new GameObject("World").transform; ship = new GameObject("Ship").transform; ship.rotation = Quaternion.Euler(-90, 0, 0); cabin = new GameObject("Cabin").transform; cabin.SetParent(ship, false);
            var vol = Environment_();
            Cabin(); Door(); var helmet = Astronaut(); var sw = Controls(out var disp); Rocket(out var s1, out var f1, out var f2); Pad();

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" }; var cam = camGo.AddComponent<Camera>(); camGo.AddComponent<AudioListener>(); var hd = camGo.AddComponent<HDAdditionalCameraData>(); hd.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing; hd.TAAQuality = HDAdditionalCameraData.TAAQualityLevel.High; cam.fieldOfView = 66;
            var rig = camGo.AddComponent<CameraRig>(); rig.ship = ship; rig.volume = vol; rig.helmet = helmet; var au = new GameObject("Rocket audio"); au.transform.SetParent(camGo.transform, false); au.AddComponent<AudioSource>(); au.AddComponent<RocketAudio>();
            camGo.transform.position = ship.TransformPoint(rig.eye); camGo.transform.rotation = ship.rotation; cam.nearClipPlane = .03f;

            var mi = new GameObject("Mission").AddComponent<Mission>(); mi.ship = ship; mi.world = world; mi.stage1 = s1; mi.volume = vol; mi.flames1 = f1; mi.flames2 = f2;
            Game(mi, rig, vol); Game2(mi, rig); Game3(mi, rig); Moonscape(mi, rig);
            mi.padSmoke = Smoke("Pad smoke", world, new Vector3(0, 3, 0), Quaternion.Euler(-90, 0, 0), 260, 9, new Vector2(18, 55), new Vector2(9, 26), ParticleSystemShapeType.Cone, 88, 6);
            mi.trail = Smoke("Trail", s1, new Vector3(0, 0, -68), Quaternion.Euler(0, 180, 0), 150, 5, new Vector2(20, 60), new Vector2(6, 16), ParticleSystemShapeType.Cone, 6, 2);
            var el = new GameObject("Engine light").AddComponent<Light>(); el.transform.SetParent(ship, false); el.transform.localPosition = new Vector3(0, 0, -72); el.type = LightType.Point; el.range = 400; el.color = new Color(1, .6f, .3f); el.gameObject.AddComponent<HDAdditionalLightData>(); el.intensity = 0; mi.engineLight = el;
            world.position = new Vector3(0, -66, 0);
            EditorSceneManager.SaveScene(sc, ScenePath); EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }; AssetDatabase.SaveAssets();
            Debug.Log("AstroSim: launch scene built");
        }

        static void Materials()
        {
            float Seam(float x, float n, float w) { float d = Mathf.Abs(Mathf.Repeat(x * n + .5f, 1) - .5f) / n; return Mathf.Clamp01(d / w); }
            var quilt = Normal("quilt", 1024, 5, (u, v) => { float a = Seam(u, 4, .012f) * Seam(v, 4, .012f); float px = Mathf.Repeat(u * 4, 1) - .5f, py = Mathf.Repeat(v * 4, 1) - .5f; return a * .55f + (1 - (px * px + py * py) * 1.6f) * .9f + Mathf.Sin(u * 1609) * Mathf.Sin(v * 1609) * .012f + (Seam(u, 4, .035f) * Seam(v, 4, .035f) < .55f && Mathf.Sin(u * 400) * Mathf.Sin(v * 400) > .5f ? -.05f : 0); });
            var panel = Normal("panel", 1024, 6, (u, v) => { float s = Seam(u, 2, .004f) * Seam(v, 2, .004f); float ru = Mathf.Repeat(u * 16, 1) - .5f, rv = Mathf.Repeat(v * 16, 1) - .5f; bool rim = Seam(u, 2, .035f) < 1 != Seam(v, 2, .035f) < 1; float d = Mathf.Sqrt(ru * ru + rv * rv); return s * .5f + (rim && d < .16f ? .18f * (1 - d / .16f) : 0); });
            var weave = Normal("weave", 512, 2.2f, (u, v) => Mathf.Abs(Mathf.Sin(u * 201.06f)) * .5f + Mathf.Abs(Mathf.Sin(v * 201.06f)) * .5f + Fbm(u * 8, v * 8, 3) * .9f);
            var grain = Normal("grain", 512, 1.2f, (u, v) => Hash((int)(u * 256), (int)(v * 256)) * .6f + Fbm(u * 60, v * 60, 2));
            var wear = Tex("wear", 1024, (u, v) => { float f = Fbm(u * 6, v * 6, 5), g = Fbm(u * 40, v * 3, 4); return new Color(1, 1, 0, Mathf.Clamp01(f * .7f + g * .45f)); }, false);
            var hullAlb = Tex("hull", 1024, (u, v) => { float s = Seam(u, 4, .003f) * Seam(v, 4, .003f); float d = Fbm(u * 30, v * 2.5f, 5) * .16f + Fbm(u * 5, v * 5, 4) * .08f; float c = (1 - d) * Mathf.Lerp(.5f, 1, s) * (.97f + .03f * Hash((int)(u * 4), (int)(v * 4))); return new Color(c, c, c * .985f, 1); });
            var conc = Tex("concrete", 1024, (u, v) => { float s = Seam(u, 8, .0015f) * Seam(v, 8, .0015f); float c = Mathf.Lerp(.62f, 1, Fbm(u * 9, v * 9, 6)) * Mathf.Lerp(.6f, 1, s); return new Color(c, c * .98f, c * .94f, 1); });

            Mat("wall", new Color(.78f, .78f, .76f), 0, .32f, quilt, 1.15f, 1f, null, wear); Mat("panel", new Color(.62f, .64f, .66f), 0, .5f, panel, 1.6f, .8f, null, wear);
            Mat("dark", new Color(.035f, .037f, .042f), .1f, .48f, grain, 5, .35f, null, wear); Mat("frame", new Color(.5f, .51f, .53f), 1, .66f, grain, 6, .15f, null, wear);
            Mat("rubber", new Color(.02f, .02f, .022f), 0, .3f, grain, 6, .5f); Mat("orange", new Color(.85f, .22f, .03f), 0, .45f, grain, 6, .3f); Mat("strap", new Color(.02f, .05f, .12f), 0, .25f, weave, 9, 1.4f);
            Mat("suit", new Color(.8f, .8f, .78f), 0, .22f, weave, 2.2f, .45f); Mat("suitgrey", new Color(.13f, .14f, .16f), 0, .35f, weave, 3, .5f); Mat("helmet", new Color(.85f, .85f, .84f), 0, .85f, null, 1, 1, null, null, 1);
            Transp("visor", new Color(.95f, .6f, .2f, 1f), .97f, 1f); Transp("glass", new Color(.55f, .72f, .78f, .05f), .97f); Mat("screen", new Color(.004f, .004f, .005f), 0, .9f); Mat("red", new Color(.6f, .01f, .01f), 0, .6f); Mat("skin", new Color(.55f, .36f, .26f), 0, .45f, grain, 4, .3f);
            Emis("led", Color.black, 0); Emis("strip", new Color(.86f, .93f, 1f), 42000); Emis("warm", new Color(1f, .5f, .15f), 9000);
            Mat("rwhite", new Color(.82f, .82f, .81f), 0, .5f, panel, .22f, .5f, hullAlb); Mat("rblack", new Color(.025f, .025f, .028f), 0, .45f, panel, .3f, .5f); Mat("nozzle", new Color(.22f, .19f, .17f), 1, .55f, grain, 2, .3f, null, wear);
            Mat("concrete", new Color(.5f, .49f, .46f), 0, .25f, Normal("rough", 512, 1.6f, (u, v) => Fbm(u * 24, v * 24, 5) + Hash((int)(u * 512), (int)(v * 512)) * .12f), .09f, .8f, conc); Mat("steel", new Color(.4f, .42f, .44f), .7f, .45f, grain, 1, .4f, null, wear); Mat("tank", new Color(.8f, .8f, .8f), 0, .5f);

            var gr = Tex("ground", 2048, (u, v) =>
            {
                float x = (u - .5f) * 2, y = (v - .5f) * 2, r = Mathf.Sqrt(x * x + y * y); float coast = x * .9f + (Fbm(u * 5 + 3, v * 5, 6) - .5f) * .9f; // sea on the east side
                float land = 1 - SS(.16f, .19f, coast), lagoon = SS(.6f, .63f, Fbm(u * 9 + 7, v * 9 + 2, 5)) * (r > .03f ? 1 : 0); float f = Fbm(u * 60, v * 60, 5), f2 = Fbm(u * 14, v * 14, 5);
                Color g = Color.Lerp(new Color(.13f, .19f, .06f), new Color(.34f, .32f, .17f), Mathf.Clamp01(f * 1.3f + f2 - .75f)), sea = Color.Lerp(new Color(.02f, .075f, .1f), new Color(.012f, .035f, .065f), SS(.17f, .5f, coast)), sand = new Color(.5f, .45f, .34f);
                Color c = Color.Lerp(sea, Color.Lerp(g, sea, lagoon), land); c = Color.Lerp(c, sand, SS(.145f, .162f, coast) * (1 - SS(.172f, .185f, coast)));
                if (land > .5f && (Mathf.Abs(y) < .0012f && x < .01f || Mathf.Abs(x + .06f) < .0012f)) c = new Color(.17f, .17f, .17f); c.a = 1 - SS(.22f, .97f, r); return c;
            }, true, true);
            var gm = Mat("ground", Color.white, 0, .15f, null, 1, 1, gr); gm.SetTexture("_DetailMap", Tex("grassdetail", 512, (u, v) => { float a = Fbm(u * 40, v * 40, 4), b = Hash((int)(u * 512), (int)(v * 512)); return new Color(Mathf.Clamp01(a * .7f + b * .35f), .5f, .5f, .5f); }, false)); gm.SetTextureScale("_DetailMap", Vector2.one * 9000); gm.SetFloat("_DetailAlbedoScale", 1.4f); HDMaterial.SetSurfaceType(gm, true); gm.SetFloat("_EnableFogOnTransparent", 1); HDMaterial.ValidateMaterial(gm);

            Shader F = Shader.Find("AstroSim/Flame"); var fl = new Material(F); fl.SetColor("_ColorA", new Color(9, 7, 4.5f)); fl.SetColor("_ColorB", new Color(4, 1.3f, .25f)); fl.SetFloat("_Soft", 1.6f); M["flame"] = Save(fl, "Mat_flame.mat");
            var fv = new Material(F); fv.SetColor("_ColorA", new Color(1.2f, 1.6f, 2.6f)); fv.SetColor("_ColorB", new Color(.15f, .25f, .6f)); fv.SetFloat("_Soft", 2.4f); M["flamevac"] = Save(fv, "Mat_flamevac.mat");
            var puff = Tex("puff", 256, (u, v) => { float x = u * 2 - 1, y = v * 2 - 1, r = Mathf.Sqrt(x * x + y * y), n = Fbm(u * 5 + 2, v * 5 + 4, 5); float a = SS(1, .15f, r + (n - .5f) * .9f) * SS(1f, .8f, r); float l = Mathf.Lerp(.55f, 1.05f, Mathf.Clamp01(v * .7f + n * .5f)); return new Color(l, l, l, a); }, true, true);
            var sm = new Material(Shader.Find("AstroSim/Smoke")); sm.SetTexture("_MainTex", puff); sm.SetFloat("_Bright", 1.0f); M["smoke"] = Save(sm, "Mat_smoke.mat");
        }

        static Cubemap Cube(string name, int size, TextureFormat f, Func<Vector3, Color> fn)
        {
            var c = new Cubemap(size, f, true) { name = name }; var px = new Color[size * size];
            for (int k = 0; k < 6; k++)
            {
                for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
                {
                    float a = (x + .5f) / size * 2 - 1, b = -((y + .5f) / size * 2 - 1); Vector3 d = k switch { 0 => new Vector3(1, b, -a), 1 => new Vector3(-1, b, a), 2 => new Vector3(a, 1, -b), 3 => new Vector3(a, -1, b), 4 => new Vector3(a, b, 1), _ => new Vector3(-a, b, -1) };
                    px[y * size + x] = fn(d.normalized);
                }
                c.SetPixels(px, (CubemapFace)k);
            }
            c.Apply(true); return Save(c, "T_" + name + ".asset");
        }
        static float F3(Vector3 p, int o) { float s = 0, a = .5f; for (int i = 0; i < o; i++) { s += a * (Mathf.PerlinNoise(p.x + 50 + i * 7, p.y + 50) + Mathf.PerlinNoise(p.y + 90, p.z + 70 + i * 5) + Mathf.PerlinNoise(p.z + 30, p.x + 110 + i * 3)) / 3; p *= 2.07f; a *= .5f; } return s; }

        static Volume Environment_()
        {
            var earth = EarthCube();
            var rnd = new System.Random(7); var stars = Cube("stars", 1024, TextureFormat.RGBAHalf, d =>
            {
                float band = Mathf.Exp(-Mathf.Pow(Vector3.Dot(d, new Vector3(.5f, .6f, .62f).normalized) * 4.2f, 2)), dust = F3(d * 7, 6); float mw = band * Mathf.Pow(dust * 1.7f, 3) * .018f; Color c = new Color(mw, mw * .92f, mw * 1.05f, 1);
                double r = rnd.NextDouble(); if (r < .0011 + band * .0022) { float b = .06f * Mathf.Pow((float)rnd.NextDouble(), 7) * 40 + .05f, h = (float)rnd.NextDouble(); c += new Color(b * Mathf.Lerp(.75f, 1.1f, h), b * .95f, b * Mathf.Lerp(1.2f, .75f, h)); }
                return c;
            });

            var pr = Save(ScriptableObject.CreateInstance<VolumeProfile>(), "Launch_Profile.asset"); T Add<T>() where T : VolumeComponent { var c = pr.Add<T>(true); foreach (var p in c.parameters) p.overrideState = false; AssetDatabase.AddObjectToAsset(c, pr); return c; }
            var ve = Add<VisualEnvironment>(); ve.skyType.Override((int)SkyType.PhysicallyBased); ve.cloudType.Override(0); ve.skyAmbientMode.Override(SkyAmbientMode.Dynamic); ve.centerMode.Override(VisualEnvironment.PlanetMode.Manual); ve.planetCenter.Override(new Vector3(0, -6378.166f, 0)); ve.windSpeed.Override(20);
            var sky = Add<PhysicallyBasedSky>(); sky.groundTint.Override(Color.white); sky.groundColorTexture.Override(earth); sky.spaceEmissionTexture.Override(stars); sky.spaceEmissionMultiplier.Override(9000);
            var fog = Add<Fog>(); fog.enabled.Override(false);
            var cl = Add<VolumetricClouds>(); cl.enable.Override(true); cl.cloudControl.Override(VolumetricClouds.CloudControl.Simple); cl.bottomAltitude.Override(1800); cl.altitudeRange.Override(1600); cl.densityMultiplier.Override(.35f); cl.shapeFactor.Override(.93f); cl.numPrimarySteps.Override(40); cl.numLightSteps.Override(4); cl.temporalAccumulationFactor.Override(.9f);
            var ex = Add<Exposure>(); ex.mode.Override(ExposureMode.Fixed); ex.fixedExposure.Override(12.6f);
            var tm = Add<Tonemapping>(); tm.mode.Override(TonemappingMode.ACES); var bl = Add<Bloom>(); bl.intensity.Override(.18f); bl.scatter.Override(.65f); var vg = Add<Vignette>(); vg.intensity.Override(.24f); vg.smoothness.Override(.5f);
            var ao = Add<ScreenSpaceAmbientOcclusion>(); ao.intensity.Override(1.6f); ao.radius.Override(.6f); var il = Add<IndirectLightingController>(); il.indirectDiffuseLightingMultiplier.Override(.22f); var hs = Add<HDShadowSettings>(); hs.maxShadowDistance.Override(40); hs.cascadeShadowSplitCount.Override(4); hs.cascadeShadowSplit0.Override(.08f); hs.cascadeShadowSplit1.Override(.2f); hs.cascadeShadowSplit2.Override(.45f);
            EditorUtility.SetDirty(pr);
            var v = new GameObject("Volume").AddComponent<Volume>(); v.isGlobal = true; v.sharedProfile = pr;

            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.transform.rotation = Quaternion.Euler(34, 118, 0); var hd = sun.gameObject.AddComponent<HDAdditionalLightData>(); sun.lightUnit = LightUnit.Lux; sun.intensity = 110000; sun.shadows = LightShadows.Soft; hd.SetShadowResolutionOverride(true); hd.SetShadowResolution(2048); hd.angularDiameter = .53f; hd.surfaceTint = new Color(.025f, .025f, .024f); hd.flareTint = new Color(.03f, .03f, .03f); hd.flareMultiplier = .03f; RenderSettings.sun = sun;
            return v;
        }

        static Light Lamp(string n, Vector3 p, Color c, float cd, float range, Transform parent) { var l = new GameObject(n).AddComponent<Light>(); l.transform.SetParent(parent, false); l.transform.localPosition = p; l.type = LightType.Point; l.gameObject.AddComponent<HDAdditionalLightData>(); l.shapeRadius = .12f; l.range = range; l.color = c; l.intensity = cd; l.shadows = LightShadows.None; return l; }

        static void Cabin()
        {
            Obj("Inner hull", cabin, Hull(-1.3f, 1.9f, 360, 200, 0, true, (u, z) => WinD(u, z) > 1 && DoorD(u, z) > 1), "wall");
            Obj("Outer hull", cabin, Hull(-1.3f, 2.9f, 360, 240, .11f, false, (u, z) => WinD(u, z) > 1 && DoorD(u, z) > 1), "rwhite");
            var frame = new MB(); var gasket = new MB(); var glass = new MB(); var bolts = new MB(); var reveal = new MB();
            foreach (var w in Wins)
            {
                const int N = 96; var a = new List<Vector3>(); var g = new List<Vector3>(); var o = new List<Vector3>(); int b0 = reveal.v.Count, c0 = glass.v.Count;
                for (int i = 0; i < N; i++)
                {
                    float t = (i + .5f) * 2 * Mathf.PI / N; var e = WinEdge(w, t); var e2 = WinEdge(w, t, .94f); a.Add(H(e.x, e.y) - HN(e.x, e.y) * .005f); g.Add(H(e2.x, e2.y) + HN(e2.x, e2.y) * .03f); o.Add(H(e.x, e.y, .11f));
                    if (i % 6 == 0) { var e3 = WinEdge(w, t, 1.0f); Vector3 n = -HN(e3.x, e3.y), p = H(e3.x, e3.y) + n * .03f; bolts.Cyl(p, p + n * .009f, .0085f, 6); }
                }
                frame.Tube(a, .036f, 12, true); gasket.Tube(g, .02f, 10, true); frame.Tube(o, .03f, 10, true);
                Vector3 mid = H(w.u, w.z);
                for (int i = 0; i <= N; i++) { float t = (i + .5f) * 2 * Mathf.PI / N; var e = WinEdge(w, t); Vector3 p = H(e.x, e.y), q = H(e.x, e.y, .11f), n = (mid - p).normalized; reveal.V(p, n, new Vector2(i * .03f, 0)); reveal.V(q, n, new Vector2(i * .03f, .11f)); }
                for (int i = 0; i < N; i++) reveal.Q(b0 + i * 2, b0 + i * 2 + 1, b0 + i * 2 + 3, b0 + i * 2 + 2);
                const int G = 14; for (int r = 0; r <= G; r++) for (int i = 0; i <= N; i++) { var e = WinEdge(w, i * 2 * Mathf.PI / N, r / (float)G); glass.V(H(e.x, e.y) + HN(e.x, e.y) * .045f, -HN(e.x, e.y), Vector2.zero); }
                for (int r = 0; r < G; r++) for (int i = 0; i < N; i++) { int k = c0 + r * (N + 1) + i; glass.Q(k, k + 1, k + N + 2, k + N + 1); }
            }
            Obj("Window frames", cabin, frame, "frame"); Obj("Gaskets", cabin, gasket, "rubber"); Obj("Window bolts", cabin, bolts, "frame"); Obj("Window reveals", cabin, reveal, "dark"); Obj("Window glass", cabin, glass, "glass", false);

            // Structural ribs, cable runs, handrails, light strips
            var ribs = new MB(); var cable = new MB(); var cableO = new MB(); var strip = new MB(); var rail = new MB(); var hold = new MB();
            foreach (float z in new[] { -.95f, -.42f, 1.62f }) { var p = new List<Vector3>(); bool full = z > 0; for (int i = 0; i < 160; i++) { float u = full ? i * 2 * Mathf.PI / 160 : Mathf.Lerp(27, 333, i / 159f) * Mathf.Deg2Rad; p.Add(H(u, z) - HN(u, z) * .008f); } ribs.Tube(p, .026f, 10, full); }
            Vector3 I(float deg, float z, float d) { float u = deg * Mathf.Deg2Rad; return H(u, z) - HN(u, z) * d; }
            foreach (float s in new[] { 1f, -1f })
            {
                float A(float d) => s > 0 ? d : 180 - d;
                var p = new List<Vector3>(); for (int i = 0; i <= 24; i++) p.Add(I(A(47), Mathf.Lerp(-1.25f, .48f, i / 24f), .02f)); strip.Tube(p, .014f, 8); 
                for (int c = 0; c < 4; c++) { var q = new List<Vector3>(); for (int i = 0; i <= 40; i++) { float t = i / 40f; q.Add(I(A(-24 - c * 2.6f + Mathf.Sin(t * 9 + c) * .7f), Mathf.Lerp(-1.25f, 1.25f, t), .02f)); } (c == 1 ? cableO : cable).Tube(q, .0085f, 8); }
                for (int i = 0; i < 7; i++) hold.Box(I(A(-28), -1.05f + i * .36f, .022f), new Vector3(.05f, .13f, .035f), Quaternion.LookRotation(Vector3.forward, HN(A(-28) * Mathf.Deg2Rad, 0)) * Quaternion.Euler(0, 0, 90), .006f);
                var r = new List<Vector3>(); for (int i = 0; i <= 20; i++) { float t = i / 20f, d = .07f * SS(0, .14f, t) * SS(1, .86f, t); r.Add(I(A(36), Mathf.Lerp(-.36f, .52f, t), d)); } rail.Tube(r, .013f, 12);
            }
            Obj("Ribs", cabin, ribs, "panel"); Obj("Cables", cabin, cable, "rubber"); Obj("Cables orange", cabin, cableO, "orange"); Obj("Light strips", cabin, strip, "strip", false); Obj("Handrails", cabin, rail, "frame"); Obj("Cable clamps", cabin, hold, "dark");

            var nose = new MB(); int n0 = nose.V(new Vector3(0, 0, 1.88f), Vector3.back, Vector2.zero); for (int i = 0; i <= 120; i++) { var q = H(i * 2 * Mathf.PI / 120, 1.88f, .02f); nose.V(q, Vector3.back, new Vector2(q.x, q.y)); } for (int i = 0; i < 120; i++) nose.T(n0, n0 + 1 + i, n0 + 2 + i); Obj("Nose bulkhead", cabin, nose, "dark");
            // Rear bulkhead, hatch, lockers
            var bulk = new MB(); int c1 = bulk.V(new Vector3(0, 0, -1.29f), Vector3.forward, Vector2.zero); for (int i = 0; i <= 120; i++) { var q = H(i * 2 * Mathf.PI / 120, -1.29f); bulk.V(q, Vector3.forward, new Vector2(q.x, q.y)); }
            for (int i = 0; i < 120; i++) bulk.T(c1, c1 + 1 + i, c1 + 2 + i); Obj("Rear bulkhead", cabin, bulk, "panel");
            Obj("Hatch", cabin, new MB().Lathe(new Vector3(0, 0, -1.29f), new[] { new Vector2(.5f, 0), new Vector2(.5f, .05f), new Vector2(.44f, .07f), new Vector2(.42f, .035f), new Vector2(.1f, .06f), new Vector2(.001f, .06f) }, 64), "frame");
            var lock_ = new MB(); var latch = new MB(); foreach (float s in new[] { -1f }) for (int i = 0; i < 3; i++) { Vector3 p = new Vector3(s * .92f, -.72f + i * .5f, -1.13f); lock_.Box(p, new Vector3(.52f, .46f, .3f), Quaternion.identity, .025f, 3); latch.Box(p + new Vector3(0, .12f, .155f), new Vector3(.12f, .022f, .02f), .006f); latch.Box(p + new Vector3(-s * .18f, -.14f, .152f), new Vector3(.07f, .04f, .006f), .002f); }
            Obj("Lockers", cabin, lock_, "wall"); Obj("Locker latches", cabin, latch, "orange");
            Obj("Floor", cabin, new MB().Box(new Vector3(0, -1.1f, 0), new Vector3(2.1f, .06f, 2.5f), .02f), "dark"); var ftile = new MB(); for (int i = 0; i < 4; i++) for (int j = 0; j < 5; j++) ftile.Box(new Vector3(-.75f + i * .5f, -1.075f, -.98f + j * .49f), new Vector3(.48f, .05f, .47f), .014f); Obj("Floor tiles", cabin, ftile, "panel"); var fline = new MB(); foreach (float s in new[] { 1f, -1f }) fline.Box(new Vector3(s * .5f, -1.047f, 0), new Vector3(.03f, .01f, 2.3f), .003f); Obj("Floor lines", cabin, fline, "orange");

            // Seat
            var seat = new MB(); seat.Box(new Vector3(0, -.12f, -.42f), new Vector3(.56f, .84f, .12f), Quaternion.Euler(-4, 0, 0), .05f, 4).Box(new Vector3(0, .42f, -.40f), new Vector3(.36f, .3f, .1f), Quaternion.identity, .045f, 4).Box(new Vector3(0, -.63f, -.08f), new Vector3(.54f, .1f, .68f), Quaternion.Euler(-14, 0, 0), .045f, 4);
            foreach (float s in new[] { 1f, -1f }) seat.Box(new Vector3(s * .28f, -.06f, -.33f), new Vector3(.09f, .7f, .2f), Quaternion.Euler(-4, s * 14, 0), .04f, 4).Box(new Vector3(s * .19f, .42f, -.34f), new Vector3(.06f, .26f, .2f), Quaternion.Euler(0, s * 14, 0), .028f, 3);
            Obj("Seat pads", cabin, seat, "dark"); var sf = new MB(); foreach (float s in new[] { 1f, -1f }) { sf.Box(new Vector3(s * .37f, -.32f, .02f), new Vector3(.085f, .05f, .5f), .02f); sf.Cyl(new Vector3(s * .37f, -.34f, -.1f), new Vector3(s * .33f, -1.06f, -.25f), .022f); sf.Cyl(new Vector3(s * .37f, -.34f, .12f), new Vector3(s * .33f, -1.06f, .2f), .018f); }
            sf.Box(new Vector3(0, -.12f, -.52f), new Vector3(.5f, 1.1f, .06f), Quaternion.Euler(-4, 0, 0), .02f); Obj("Seat frame", cabin, sf, "frame");
            var stick = new MB().Cyl(new Vector3(.37f, -.3f, .24f), new Vector3(.36f, -.17f, .25f), .018f).Box(new Vector3(.36f, -.15f, .25f), new Vector3(.036f, .09f, .042f), .015f).Cyl(new Vector3(-.37f, -.3f, .24f), new Vector3(-.36f, -.18f, .25f), .018f).Box(new Vector3(-.36f, -.17f, .25f), new Vector3(.05f, .045f, .05f), .018f); Obj("Hand controllers", cabin, stick, "rubber");

            Lamp("Cabin light L", new Vector3(-.7f, .72f, -.3f), new Color(.9f, .95f, 1), 9000, 5, cabin); Lamp("Cabin light R", new Vector3(.7f, .72f, -.3f), new Color(.9f, .95f, 1), 9000, 5, cabin); Lamp("Dash glow", new Vector3(0, .1f, .72f), new Color(.4f, .75f, 1), 500, 2, cabin); Lamp("Foot light", new Vector3(0, -.75f, .55f), new Color(1, .62f, .3f), 700, 2, cabin);
            var rp = new GameObject("Cabin reflections"); rp.transform.SetParent(cabin, false); rp.transform.localPosition = new Vector3(0, .5f, .35f); var probe = rp.AddComponent<ReflectionProbe>(); probe.size = new Vector3(3, 2.7f, 3.4f); var hp = rp.AddComponent<HDAdditionalReflectionData>(); hp.mode = ProbeSettings.Mode.Realtime; hp.realtimeMode = ProbeSettings.RealtimeMode.OnEnable; hp.influenceVolume.shape = InfluenceShape.Box; hp.influenceVolume.boxSize = new Vector3(3, 2.7f, 3.6f);
        }

        static CockpitSwitch[] Controls(out Displays disp)
        {
            var dash = new GameObject("Dash").transform; dash.SetParent(cabin, false);
            var body = new MB(); body.Box(new Vector3(0, .02f, 1.12f), new Vector3(1.86f, .54f, .22f), Quaternion.Euler(10, 0, 0), .05f, 4).Box(new Vector3(0, .31f, 1.13f), new Vector3(1.8f, .05f, .34f), Quaternion.Euler(6, 0, 0), .022f, 3).Box(new Vector3(0, -.62f, 1.15f), new Vector3(.4f, .8f, .22f), Quaternion.identity, .05f, 3); Obj("Dash body", dash, body, "dark");
            var bez = new MB(); var glass = new MB(); var knobs = new MB(); var mounts = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                float s = i - 1; Quaternion r = Quaternion.Euler(10, s * 16, 0); Vector3 p = new Vector3(s * .585f, .05f, .985f - Mathf.Abs(s) * .075f); bez.Box(p, new Vector3(.565f, .385f, .035f), r, .016f, 3); glass.Box(p - r * Vector3.forward * .0165f, new Vector3(.525f, .345f, .006f), r, .002f, 2);
                mounts[i] = new GameObject("Screen " + i).transform; mounts[i].SetParent(dash, false); mounts[i].localPosition = p - r * Vector3.forward * .0215f; mounts[i].localRotation = r;
                for (int k = 0; k < 8; k++) knobs.Box(p + r * new Vector3(-.21f + k * .06f, -.181f, -.019f), new Vector3(.034f, .008f, .006f), r, .002f);
            }
            Obj("Bezels", dash, bez, "frame"); Obj("Screen glass", dash, glass, "screen"); Obj("Bezel keys", dash, knobs, "rubber");

            var pan = new GameObject("Switch panel").transform; pan.SetParent(cabin, false); pan.localPosition = new Vector3(0, -.245f, .86f); pan.localRotation = Quaternion.Euler(38, 0, 0);
            Obj("Switch plate", pan, new MB().Box(Vector3.zero, new Vector3(1.14f, .21f, .05f), Quaternion.identity, .014f, 3), "panel"); Obj("Panel struts", pan, new MB().Box(new Vector3(0, .04f, .1f), new Vector3(1.0f, .1f, .2f), .02f), "dark");
            var guards = new MB(); var list = new List<CockpitSwitch>(); var lb = new GameObject("Labels").transform; lb.SetParent(pan, false); lb.localPosition = new Vector3(0, 0, -.0265f);
            for (int i = 0; i < 7; i++)
            {
                float x = -.45f + i * .15f; var g = new GameObject(i < 6 ? "Switch " + Mission.SwitchNames[i] : "LAUNCH button").transform; g.SetParent(pan, false); g.localPosition = new Vector3(x, .012f, -.025f); var cs = g.gameObject.AddComponent<CockpitSwitch>(); cs.index = i; var bc = g.gameObject.AddComponent<BoxCollider>(); bc.size = new Vector3(.13f, .17f, .09f); bc.center = new Vector3(0, 0, -.03f);
                if (i < 6)
                {
                    foreach (float s in new[] { 1f, -1f }) guards.Box(new Vector3(x + s * .03f, .012f, -.045f), new Vector3(.007f, .062f, .05f), .003f); guards.Lathe(new Vector3(x, .012f, -.036f), new[] { new Vector2(.017f, .012f), new Vector2(.017f, 0), new Vector2(.009f, -.004f), new Vector2(.009f, 0) }, 20);
                    cs.lever = Obj("Lever" + i, g, new MB().Tube(new[] { Vector3.zero, new Vector3(0, 0, -.02f), new Vector3(0, 0, -.042f) }, .0052f, 14).Lathe(new Vector3(0, 0, -.046f), new[] { new Vector2(.001f, -.009f), new Vector2(.006f, -.007f), new Vector2(.0085f, 0), new Vector2(.006f, .007f), new Vector2(.001f, .009f) }, 18), "frame").transform;
                    cs.led = Obj("Led" + i, g, new MB().Box(new Vector3(0, .058f, -.003f), new Vector3(.034f, .011f, .008f), .003f), "led", false).GetComponent<Renderer>();
                }
                else
                {
                    guards.Lathe(new Vector3(x, .012f, -.04f), new[] { new Vector2(.052f, .016f), new Vector2(.052f, -.012f), new Vector2(.045f, -.012f), new Vector2(.043f, .012f) }, 40); var b = Obj("Launch cap", g, new MB().Lathe(new Vector3(0, 0, -.022f), new[] { new Vector2(.001f, -.014f), new Vector2(.024f, -.012f), new Vector2(.036f, -.006f), new Vector2(.039f, 0), new Vector2(.039f, .02f) }, 40), "red"); cs.lever = b.transform;
                    cs.led = b.GetComponent<Renderer>();
                }
                list.Add(cs);
            }
            Obj("Switch guards", pan, guards, "frame");
            // Overhead and side breaker panels for density
            var bp = new MB(); var br = new MB(); var bo = new MB(); var rnd = new System.Random(3);
            foreach (float s in new[] { 1f, -1f }) { Quaternion r = Quaternion.Euler(0, s * 62, 0) * Quaternion.Euler(14, 0, 0); Vector3 c = new Vector3(s * 1.0f, -.16f, .62f); bp.Box(c, new Vector3(.44f, .3f, .05f), r, .014f, 3); for (int y = 0; y < 5; y++) for (int x = 0; x < 9; x++) { Vector3 p = c + r * new Vector3(-.18f + x * .045f, -.1f + y * .05f, -.025f), d = r * Vector3.back; (rnd.Next(7) == 0 ? bo : br).Cyl(p, p + d * (rnd.Next(5) == 0 ? .022f : .013f), .0085f, 12); } }
            Obj("Breaker panels", cabin, bp, "panel"); Obj("Breakers", cabin, br, "rubber"); Obj("Breakers lit", cabin, bo, "warm", false);

            disp = new GameObject("Displays").AddComponent<Displays>(); disp.left = mounts[0]; disp.center = mounts[1]; disp.right = mounts[2]; disp.labels = lb;
            // Zero-G indicator
            var an = new GameObject("Tether anchor").transform; an.SetParent(cabin, false); an.localPosition = new Vector3(.27f, .52f, .74f);
            var toy = Obj("Zero G toy", cabin, new MB().Lathe(Vector3.zero, new[] { new Vector2(.001f, -.03f), new Vector2(.015f, -.026f), new Vector2(.026f, -.015f), new Vector2(.03f, 0), new Vector2(.026f, .015f), new Vector2(.015f, .026f), new Vector2(.001f, .03f) }, 28).Lathe(Vector3.zero, new[] { new Vector2(.036f, -.002f), new Vector2(.052f, 0), new Vector2(.036f, .002f) }, 36), "orange");
            var te = toy.AddComponent<Tether>(); te.anchor = an; var lr = toy.AddComponent<LineRenderer>(); lr.positionCount = 2; lr.widthMultiplier = .0025f; lr.sharedMaterial = M["rubber"]; te.line = lr;
            return list.ToArray();
        }

        static Renderer[] Astronaut()
        {
            var root = new GameObject("Astronaut").transform; root.SetParent(cabin, false);
            Vector3 S(Vector3 v, float s) => new Vector3(v.x * s, v.y, v.z);
            Vector3 sh = new Vector3(.2f, .1f, -.23f), el = new Vector3(.335f, -.17f, -.1f), wr = new Vector3(.35f, -.2f, .15f), hip = new Vector3(.1f, -.47f, -.16f), kn = new Vector3(.15f, -.4f, .3f), an = new Vector3(.15f, -.82f, .44f);
            Func<Vector3, float> suit = p =>
            {
                float d = Sd.Ell(p, new Vector3(0, -.03f, -.23f), new Vector3(.215f, .24f, .15f)); d = Sd.U(d, Sd.Ell(p, new Vector3(0, -.32f, -.22f), new Vector3(.18f, .2f, .145f)), .07f); d = Sd.U(d, Sd.Cap(p, new Vector3(0, .1f, -.22f), new Vector3(0, .17f, -.2f), .11f, .1f), .05f);
                foreach (float s in new[] { 1f, -1f }) { d = Sd.U(d, Sd.Limb(p, S(sh, s), S(el, s), .085f, .068f), .05f); d = Sd.U(d, Sd.Limb(p, S(el, s), S(wr, s), .068f, .05f), .022f); d = Sd.U(d, Sd.Limb(p, S(hip, s), S(kn, s), .108f, .085f, .005f), .05f); d = Sd.U(d, Sd.Limb(p, S(kn, s), S(an, s), .085f, .066f, .005f), .025f); d = Sd.U(d, Sd.Box(p, S(new Vector3(.17f, -.37f, .1f), s), new Vector3(.06f, .02f, .07f), .015f), .012f); }
                return d + .0035f * Mathf.Sin(p.y * 95 + 3 * Mathf.Sin(p.x * 14)) * Mathf.Clamp01(1 - Mathf.Abs(p.y + .3f) * 5);
            };
            Obj("Suit", root, MB.Sdf("Suit", suit, new Bounds(new Vector3(0, -.32f, .02f), new Vector3(.94f, 1.16f, 1.04f)), .0085f), "suit");
            var grey = MB.Sdf("Gloves and boots", p =>
            {
                float d = 9; foreach (float s in new[] { 1f, -1f })
                {
                    Vector3 h = S(new Vector3(.355f, -.17f, .215f), s); d = Mathf.Min(d, Sd.Cap(p, S(new Vector3(.352f, -.197f, .13f), s), S(new Vector3(.354f, -.19f, .175f), s), .053f, .047f)); float g = Sd.Box(p, h, new Vector3(.026f, .046f, .045f), .02f);
                    for (int f = 0; f < 4; f++) { Vector3 k = h + new Vector3(-s * -.01f, .032f - f * .022f, .04f); g = Sd.U(g, Sd.Cap(p, k, k + new Vector3(-s * .018f, 0, .036f), .0125f, .0115f), .007f); g = Sd.U(g, Sd.Cap(p, k + new Vector3(-s * .018f, 0, .036f), k + new Vector3(-s * .046f, 0, .018f), .0115f, .0105f), .004f); }
                    g = Sd.U(g, Sd.Cap(p, h + new Vector3(-s * .02f, .03f, -.01f), h + new Vector3(-s * .035f, .066f, .03f), .0145f, .012f), .012f); d = Sd.U(d, g, .012f);
                    float b = Sd.Cap(p, S(new Vector3(.15f, -.74f, .42f), s), S(new Vector3(.15f, -.9f, .46f), s), .077f, .068f); b = Sd.U(b, Sd.Box(p, S(new Vector3(.155f, -.95f, .54f), s), new Vector3(.056f, .05f, .145f), .045f), .05f); b = Sd.U(b, Sd.Box(p, S(new Vector3(.155f, -1f, .535f), s), new Vector3(.062f, .018f, .155f), .012f), .006f); d = Mathf.Min(d, b);
                }
                return d;
            }, new Bounds(new Vector3(0, -.55f, .41f), new Vector3(.94f, 1.02f, .66f)), .0065f); Obj("Gloves and boots", root, grey, "suitgrey");

            // Neck ring, chest hardware, harness
            var ring = new MB(); void Ring(Vector3 c, Vector3 n, float R, float r) { var q = Quaternion.LookRotation(n); var l = new List<Vector3>(); for (int i = 0; i < 48; i++) l.Add(c + q * new Vector3(Mathf.Cos(i * Mathf.PI / 24), Mathf.Sin(i * Mathf.PI / 24)) * R); ring.Tube(l, r, 10, true); }
            Ring(new Vector3(0, .165f, -.19f), new Vector3(0, 1, .22f), .128f, .014f); Ring(new Vector3(0, .185f, -.186f), new Vector3(0, 1, .22f), .13f, .008f);
            foreach (float s in new[] { 1f, -1f }) { Ring(S(new Vector3(.351f, -.199f, .125f), s), new Vector3(0, 0, 1), .056f, .008f); ring.Cyl(new Vector3(s * .075f, -.1f, -.09f), new Vector3(s * .078f, -.103f, -.055f), .021f, 20); }
            ring.Box(new Vector3(0, -.25f, -.068f), new Vector3(.075f, .075f, .022f), Quaternion.Euler(6, 0, 45), .01f); Obj("Suit hardware", root, ring, "frame");
            var belt = new MB(); void Strap(Vector3 a, Vector3 m, Vector3 b) { Vector3 pv = a; for (int i = 1; i <= 14; i++) { float t = i / 14f; Vector3 c = Vector3.Lerp(Vector3.Lerp(a, m, t), Vector3.Lerp(m, b, t), t); belt.Box((pv + c) / 2, new Vector3(.046f, .005f, (c - pv).magnitude * 1.15f), Quaternion.LookRotation(c - pv, new Vector3(0, .35f, 1)), .002f, 1); pv = c; } }
            if (belt == null) foreach (float s in new[] { 1f, -1f }) { Strap(new Vector3(s * .12f, .2f, -.36f), new Vector3(s * .15f, .24f, -.02f), new Vector3(s * .02f, -.23f, -.07f)); Strap(new Vector3(s * .2f, -.44f, -.2f), new Vector3(s * .18f, -.33f, -.02f), new Vector3(s * .02f, -.27f, -.07f)); } 
            var hose = new MB(); foreach (float s in new[] { 1f, -1f }) { var l = new List<Vector3>(); for (int i = 0; i <= 26; i++) { float t = i / 26f; Vector3 a = new Vector3(s * .078f, -.104f, -.06f), b = new Vector3(s * .16f, -.16f, .1f), c = new Vector3(s * .28f, -.45f, .02f), d = new Vector3(s * .3f, -.62f, -.35f); l.Add(Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(a, b, t), Vector3.Lerp(b, c, t), t), Vector3.Lerp(Vector3.Lerp(b, c, t), Vector3.Lerp(c, d, t), t), t)); } hose.Tube(l, .0145f, 14); } Obj("Hoses", root, hose, "rubber");
            // Shoulder flash
            var patch = new MB(); foreach (float s in new[] { 1f, -1f }) { Ring2(patch, Vector3.Lerp(S(sh, s), S(el, s), .32f), S(el, s) - S(sh, s), .083f); } Obj("Arm bands", root, patch, "orange");

            // Helmet: a shell with an opening, a gold visor, and a head inside
            Vector3 hc = new Vector3(0, .335f, -.19f); Vector3 fwd = new Vector3(0, .02f, 1).normalized; Vector3 hr = new Vector3(.155f, .172f, .172f);
            float Open(Vector3 d) { return Mathf.Pow(Mathf.Pow(Mathf.Abs(d.x) / .8f, 4) + Mathf.Pow(Mathf.Abs(d.y - .06f) / .56f, 4), .25f) + (d.z < 0 ? 9 : 0); }
            var shell = new MB(); var vis = new MB(); const int NU = 200, NV = 120; for (int j = 0; j <= NV; j++) for (int i = 0; i <= NU; i++) { float a = i * 2 * Mathf.PI / NU, b = j * Mathf.PI / NV; Vector3 d = new Vector3(Mathf.Cos(a) * Mathf.Sin(b), Mathf.Cos(b), Mathf.Sin(a) * Mathf.Sin(b)), n = new Vector3(d.x / hr.x, d.y / hr.y, d.z / hr.z).normalized; shell.V(hc + Vector3.Scale(d, hr), n, new Vector2(i, j) * .01f); vis.V(hc + Vector3.Scale(d, hr) * .985f, n, Vector2.zero); }
            for (int j = 0; j < NV; j++) for (int i = 0; i < NU; i++) { float a = (i + .5f) * 2 * Mathf.PI / NU, b = (j + .5f) * Mathf.PI / NV; Vector3 d = new Vector3(Mathf.Cos(a) * Mathf.Sin(b), Mathf.Cos(b), Mathf.Sin(a) * Mathf.Sin(b)); int k = j * (NU + 1) + i; if (d.y < -.86f) continue; float o = Open(d); if (o > 1) shell.Q(k, k + 1, k + NU + 2, k + NU + 1); if (o < 1.06f) vis.Q(k, k + 1, k + NU + 2, k + NU + 1); }
            var rim = new List<Vector3>(); for (int i = 0; i < 96; i++) { float t = i * 2 * Mathf.PI / 96, x = .8f * Sp(Mathf.Cos(t), .5f), y = .06f + .56f * Sp(Mathf.Sin(t), .5f); float z = Mathf.Sqrt(Mathf.Max(.02f, 1 - x * x - y * y)); rim.Add(hc + Vector3.Scale(new Vector3(x, y, z).normalized, hr)); }
            var hs = Obj("Helmet shell", root, shell, "helmet"); var hv = Obj("Visor", root, vis, "visor", false); var hrim = Obj("Visor rim", root, new MB().Tube(rim, .0085f, 10, true), "rubber");
            var ears = new MB(); foreach (float s in new[] { 1f, -1f }) ears.Cyl(hc + new Vector3(s * .145f, 0, -.01f), hc + new Vector3(s * .168f, 0, -.01f), .04f, 28); var he = Obj("Visor hinges", root, ears, "suitgrey");
            var head = Obj("Head", root, MB.Sdf("Head", p => { p -= hc + new Vector3(0, -.01f, .0f); float d = Sd.Ell(p, new Vector3(0, .025f, 0), new Vector3(.078f, .098f, .098f)); d = Sd.U(d, Sd.Ell(p, new Vector3(0, -.055f, .035f), new Vector3(.056f, .06f, .062f)), .04f); d = Sd.U(d, Sd.Cap(p, new Vector3(0, .012f, .095f), new Vector3(0, -.02f, .112f), .009f, .015f), .016f); d = Sd.U(d, Sd.Cap(p, new Vector3(-.03f, .026f, .083f), new Vector3(.03f, .026f, .083f), .012f, .012f), .015f); foreach (float s in new[] { 1f, -1f }) d = Mathf.Max(d, -(Sd.Ell(p, new Vector3(s * .032f, .006f, .103f), new Vector3(.018f, .01f, .014f)) - .002f)); d = Sd.U(d, Sd.Cap(p, new Vector3(-.02f, -.054f, .096f), new Vector3(.02f, -.054f, .096f), .0065f, .0065f), .008f); return Sd.U(d, Sd.Cap(p, new Vector3(0, -.05f, -.01f), new Vector3(0, -.15f, -.01f), .052f, .056f), .03f); }, new Bounds(hc, new Vector3(.24f, .36f, .28f)), .005f), "skin");
            var R2 = new List<Renderer>(); foreach (var g in new[] { hs, hv, hrim, he, head }) R2.Add(g.GetComponent<Renderer>()); return R2.ToArray();
        }
        static void Ring2(MB m, Vector3 c, Vector3 n, float R) { var q = Quaternion.LookRotation(n); var l = new List<Vector3>(); for (int i = 0; i < 40; i++) l.Add(c + q * new Vector3(Mathf.Cos(i * Mathf.PI / 20), Mathf.Sin(i * Mathf.PI / 20)) * R); m.Tube(l, .009f, 8, true); }

        static MB Bell(Vector3 o, float r, float len) { var p = new List<Vector2>(); for (int i = 0; i <= 18; i++) { float t = i / 18f; p.Add(new Vector2(r * (.28f + .72f * Mathf.Pow(t, .6f)), -len * t)); } var m = new MB().Lathe(o, p, 40); m.Lathe(o, p.ConvertAll(q => q * new Vector2(.95f, 1)), 40, true); return m; }
        static Mesh Plume(string n, float r, float spread, float len) { var b = new MB(); const int S = 32, L = 24; for (int j = 0; j <= L; j++) for (int i = 0; i <= S; i++) { float t = j / (float)L, a = i * 2 * Mathf.PI / S, R = r * (1 + spread * Mathf.Pow(t, .7f)) * (1 - .35f * t * t); Vector3 d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); b.V(d * R - Vector3.forward * len * t, d, new Vector2(i / (float)S, t)); } for (int j = 0; j < L; j++) for (int i = 0; i < S; i++) { int k = j * (S + 1) + i; b.Q(k, k + 1, k + S + 2, k + S + 1); } return b.Build(n); }

        static void Rocket(out Transform s1, out Renderer[] f1, out Renderer[] f2)
        {
            var ext = new GameObject("Rocket").transform; ext.SetParent(ship, false);
            // Adapter blends the cabin outline into the round body
            var ad = new MB(); const int N = 96; for (int j = 0; j <= 10; j++) for (int i = 0; i <= N; i++) { float t = j / 10f, u = i * 2 * Mathf.PI / N; Vector3 a = H(u, -1.3f, .11f), b = new Vector3(a.x, a.y, 0).normalized * 1.85f; b.z = -3.2f; Vector3 p = Vector3.Lerp(a, b, t); float e = SS(0, 1, t); p.x = Mathf.Lerp(a.x, b.x, e); p.y = Mathf.Lerp(a.y, b.y, e); ad.V(p, new Vector3(p.x, p.y, .15f).normalized, new Vector2(i * .12f, t * 2)); }
            for (int j = 0; j < 10; j++) for (int i = 0; i < N; i++) { int k = j * (N + 1) + i; ad.Q(k, k + 1, k + N + 2, k + N + 1); } Obj("Adapter", ext, ad, "rblack");
            stage2 = new GameObject("Stage 2").transform; stage2.SetParent(ship, false); Obj("Capsule base", ext, new MB().Lathe(Vector3.zero, new[] { new Vector2(1.84f, -3.2f), new Vector2(.01f, -3.32f) }, 64), "rblack"); Obj("Stage 2 body", stage2, new MB().Lathe(Vector3.zero, new[] { new Vector2(1.85f, -3.2f), new Vector2(1.85f, -13) }, 96), "rwhite");
            var band = new MB(); foreach (float z in new[] { -3.25f, -7.9f, -12.9f }) band.Lathe(Vector3.zero, new[] { new Vector2(1.87f, z), new Vector2(1.87f, z - .18f) }, 96); Obj("Stage 2 bands", stage2, band, "rblack"); var aft = new MB().Lathe(Vector3.zero, new[] { new Vector2(1.86f, -12.95f), new Vector2(1.84f, -13.08f), new Vector2(1.2f, -13.2f), new Vector2(.01f, -13.36f) }, 96); Obj("Stage 2 bulkhead", stage2, aft, "rblack");
            var mount = new MB(); for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4, b = a + .28f; mount.Cyl(new Vector3(Mathf.Cos(a) * 1.55f, Mathf.Sin(a) * 1.55f, -13.08f), new Vector3(Mathf.Cos(b) * .72f, Mathf.Sin(b) * .72f, -13.75f), .035f, 8); } for (int i = 0; i < 4; i++) { float a = i * Mathf.PI / 2 + .55f; Vector3 q = new Vector3(Mathf.Cos(a) * 1.32f, Mathf.Sin(a) * 1.32f, 0); mount.Cyl(q + Vector3.back * 13.1f, q + Vector3.back * 13.62f, .19f, 20); mount.Tube(new[] { q + Vector3.back * 13.62f, q * .9f + Vector3.back * 13.8f, q * .62f + Vector3.back * 13.8f }, .04f, 8); } Obj("Stage 2 engine mount", stage2, mount, "steel"); Obj("Stage 2 nozzle", stage2, Bell(new Vector3(0, 0, -13), 1.25f, 2.7f), "nozzle");
            var st = new GameObject("Stage 1").transform; st.SetParent(ship, false); s1 = st;
            Obj("Interstage", st, new MB().Lathe(Vector3.zero, new[] { new Vector2(1.85f, -13), new Vector2(1.85f, -18.5f) }, 96).Lathe(Vector3.zero, new[] { new Vector2(1.8f, -13), new Vector2(1.8f, -18), new Vector2(.01f, -18.25f) }, 96, true), "rblack");
            Obj("Stage 1 body", st, new MB().Lathe(Vector3.zero, new[] { new Vector2(1.85f, -18.5f), new Vector2(1.85f, -58) }, 96), "rwhite"); Obj("Engine bay", st, new MB().Lathe(Vector3.zero, new[] { new Vector2(1.86f, -58), new Vector2(1.95f, -61.5f), new Vector2(.01f, -61.75f) }, 96), "rblack");
            var fins = new MB(); var legs = new MB(); for (int i = 0; i < 4; i++) { Quaternion r = Quaternion.Euler(0, 0, 45 + i * 90); fins.Box(r * new Vector3(2.35f, 0, -17.2f), new Vector3(.95f, 1.15f, .12f), r, .03f); for (int k = -2; k <= 2; k++) fins.Box(r * new Vector3(2.35f, k * .22f, -17.2f), new Vector3(.95f, .03f, .3f), r, .01f); legs.Box(r * new Vector3(1.98f, 0, -54.5f), new Vector3(.3f, 1.25f, 9), r, .14f, 3); } fins.Box(new Vector3(0, 1.9f, -38), new Vector3(.32f, .22f, 39), .08f); Obj("Grid fins", st, fins, "steel"); Obj("Landing legs", st, legs, "rblack");
            var bells = new MB(); var fl = new List<Renderer>(); var pl = Save(Plume("Plume", .5f, 1.1f, 24), "M_Plume.asset"); var plo = Save(Plume("PlumeOuter", 1.7f, 1.0f, 46), "M_PlumeO.asset");
            void Flame(string n, Mesh m, Vector3 p, Transform par, string mat, List<Renderer> l) { var g = new GameObject(n); g.transform.SetParent(par, false); g.transform.localPosition = p; g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = M[mat]; r.shadowCastingMode = ShadowCastingMode.Off; l.Add(r); }
            for (int i = 0; i < 9; i++) { float a = i * Mathf.PI / 4; Vector3 p = i == 8 ? new Vector3(0, 0, -61.5f) : new Vector3(Mathf.Cos(a) * 1.28f, Mathf.Sin(a) * 1.28f, -61.5f); var b = Bell(p, .46f, 1.25f); int k = bells.v.Count; bells.v.AddRange(b.v); bells.n.AddRange(b.n); bells.uv.AddRange(b.uv); foreach (int q in b.t) bells.t.Add(q + k); Flame("Flame " + i, pl, p - Vector3.forward * 1.2f, st, "flame", fl); }
            Obj("Engine bells", st, bells, "nozzle"); Flame("Flame outer", plo, new Vector3(0, 0, -62.5f), st, "flame", fl); f1 = fl.ToArray();
            var l2 = new List<Renderer>(); var pv = Save(Plume("PlumeVac", 1.2f, 4.5f, 22), "M_PlumeV.asset"); Flame("Vacuum flame", pv, new Vector3(0, 0, -15.6f), stage2, "flamevac", l2); f2 = l2.ToArray();
        }

        static ParticleSystem Smoke(string n, Transform parent, Vector3 p, Quaternion r, float rate, float life, Vector2 speed, Vector2 size, ParticleSystemShapeType shape, float angle, float radius)
        {
            var g = new GameObject(n); g.transform.SetParent(parent, false); g.transform.localPosition = p; g.transform.localRotation = r; var ps = g.AddComponent<ParticleSystem>();
            var m = ps.main; m.simulationSpace = ParticleSystemSimulationSpace.Custom; m.customSimulationSpace = world; m.startLifetime = new ParticleSystem.MinMaxCurve(life * .6f, life); m.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y); m.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y); m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); m.maxParticles = 3500; m.startColor = new ParticleSystem.MinMaxGradient(new Color(.95f, .93f, .9f, .75f), new Color(.72f, .7f, .68f, .75f));
            var e = ps.emission; e.rateOverTime = rate; e.enabled = false; var s = ps.shape; s.shapeType = shape; s.angle = Mathf.Min(angle, 89); s.radius = radius;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, .35f, 1, 2.4f)); var d = ps.limitVelocityOverLifetime; d.enabled = true; d.dampen = .06f; d.limit = 4;
            var c = ps.colorOverLifetime; c.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(new Color(1, .72f, .42f), 0), new GradientColorKey(Color.white, .12f), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.85f, .06f), new GradientAlphaKey(.45f, .5f), new GradientAlphaKey(0, 1) }); c.color = gr;
            var rt = ps.rotationOverLifetime; rt.enabled = true; rt.z = new ParticleSystem.MinMaxCurve(-.35f, .35f); var rn = g.GetComponent<ParticleSystemRenderer>(); rn.sharedMaterial = M["smoke"]; rn.shadowCastingMode = ShadowCastingMode.Off; rn.sortMode = ParticleSystemSortMode.Distance; rn.maxParticleSize = 4; return ps;
        }

        static void Pad()
        {
            // Terrain disc follows the curvature of the planet
            var g = new MB(); const float R = 40000; const int S = 96; g.V(Vector3.zero, Vector3.up, Vector2.one * .5f); int rings = 40; for (int j = 1; j <= rings; j++) for (int i = 0; i <= S; i++) { float r = R * Mathf.Pow(j / (float)rings, 2.2f), a = i * 2 * Mathf.PI / S; g.V(new Vector3(Mathf.Cos(a) * r, -r * r / (2 * 6378100f), Mathf.Sin(a) * r), Vector3.up, new Vector2(.5f + Mathf.Cos(a) * r / R * .5f, .5f + Mathf.Sin(a) * r / R * .5f)); }
            for (int i = 0; i < S; i++) g.T(0, 1 + i, 2 + i); for (int j = 0; j < rings - 1; j++) for (int i = 0; i < S; i++) { int k = 1 + j * (S + 1) + i; g.Q(k, k + 1, k + S + 2, k + S + 1); } Obj("Terrain", world, g, "ground", false);
            var c = new MB(); c.Box(new Vector3(0, .1f, 0), new Vector3(170, 1, 170), Quaternion.identity, .1f); foreach (float a in new[] { 1f, -1f }) foreach (float b in new[] { 1f, -1f }) c.Box(new Vector3(a * 3.3f, 1.7f, b * 3.3f), new Vector3(2.2f, 3.2f, 2.2f), Quaternion.identity, .15f); c.Box(new Vector3(-120, .06f, 0), new Vector3(200, .6f, 14), Quaternion.identity, .1f); Obj("Pad", world, c, "concrete");
            // Lattice service tower on the +x side
            var t = new MB(); Vector3 o = new Vector3(13.5f, 0, -1); const float H_ = 84, w = 4.2f, st = 6; for (int k = 0; k < 4; k++) { Vector3 q = o + new Vector3((k & 1) == 0 ? -w : w, 0, k < 2 ? -w : w); t.Box(q + Vector3.up * H_ / 2, new Vector3(.55f, H_, .55f), .04f); }
            for (int f = 0; f < 14; f++) { float y = f * st + 2; for (int k = 0; k < 4; k++) { if (f == 0 && k == 0 || f == 10 && k == 3) continue; Quaternion r = Quaternion.Euler(0, k * 90, 0); Vector3 a = o + r * new Vector3(-w, 0, w) + Vector3.up * y, b = o + r * new Vector3(w, 0, w) + Vector3.up * y; t.Cyl(a, b, .16f, 6); t.Cyl(a, b + Vector3.up * (f < 13 ? st : 0), .1f, 6); t.Cyl(b, a + Vector3.up * (f < 13 ? st : 0), .1f, 6); } if (f != 10 && f != 0) Deck(t, o + Vector3.up * y, w, 1.6f); }
            t.Cyl(o + Vector3.up * H_, o + Vector3.up * (H_ + 22), .22f, 8); Deck(t, o + Vector3.up * 64.54f, w, 1.6f); t.Box(new Vector3(6.6f, 45, -1), new Vector3(9, .5f, .8f), .05f); t.Box(new Vector3(6.6f, 22, -1), new Vector3(9, .5f, .8f), .05f);
            foreach (var q in new[] { new Vector3(-62, 0, -62), new Vector3(62, 0, -62), new Vector3(62, 0, 62), new Vector3(-62, 0, 62) }) { for (int k = 0; k < 3; k++) { Vector3 d = Quaternion.Euler(0, k * 120, 0) * Vector3.forward; t.Cyl(q + d * 5, q + d * .6f + Vector3.up * 95, .2f, 6); for (int i = 0; i < 9; i++) { float y = i * 10.5f, e = Mathf.Lerp(5, .6f, y / 95), e2 = Mathf.Lerp(5, .6f, (y + 10.5f) / 95); Vector3 d2 = Quaternion.Euler(0, 120, 0) * d; t.Cyl(q + d * e + Vector3.up * y, q + d2 * e2 + Vector3.up * (y + 10.5f), .08f, 5); } } t.Cyl(q + Vector3.up * 95, q + Vector3.up * 118, .12f, 6); }
            Obj("Tower", world, t, "steel");
            var tk = new MB(); foreach (var q in new[] { new Vector3(-135, 9, 60), new Vector3(-165, 9, 60), new Vector3(-135, 9, -70) }) { var pr = new List<Vector2>(); for (int i = 0; i <= 24; i++) { float a = i * Mathf.PI / 24; pr.Add(new Vector2(Mathf.Sin(a) * 8.5f + .01f, -Mathf.Cos(a) * 8.5f)); } tk.Lathe(q, pr, 48); for (int i = 0; i < 6; i++) { Vector3 d = Quaternion.Euler(0, i * 60, 0) * Vector3.forward * 7; tk.Cyl(q + d + Vector3.down * 9, q + d, .3f, 8); } } tk.Box(new Vector3(-190, 14, -20), new Vector3(46, 28, 60), .4f); Obj("Tanks and hangar", world, tk, "tank");
        }
    }
}
