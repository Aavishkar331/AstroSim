using System; using System.IO; using System.IO.Compression;
using UnityEditor; using UnityEditor.Build; using UnityEditor.Build.Reporting; using UnityEngine;

namespace AstroSim.EditorTools
{
    /// Makes the zip files that people download. They land in Builds/, which is not in git.
    public static class Release
    {
        public static string Status = "idle";
        [MenuItem("AstroSim/Make Linux Download")] public static void Linux() => Make(BuildTarget.StandaloneLinux64, "AstroSim-Linux", "AstroSim.x86_64");
        [MenuItem("AstroSim/Make Windows Download")] public static void Windows() => Make(BuildTarget.StandaloneWindows64, "AstroSim-Windows", "AstroSim.exe");

        static void Make(BuildTarget target, string name, string exe)
        {
            // Saved stars in the editor are stored under the company name, so the project keeps its old one
            string company = PlayerSettings.companyName, version = PlayerSettings.bundleVersion; Status = "building " + name;
            try
            {
                PlayerSettings.companyName = "Aavishkar Kanani"; PlayerSettings.bundleVersion = "1.0.0"; string dir = "Builds/" + name;
                var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { "Assets/AstroSim/Launch.unity" }, locationPathName = dir + "/" + exe, target = target, targetGroup = BuildTargetGroup.Standalone, options = BuildOptions.CompressWithLz4HC });
                if (r.summary.result != BuildResult.Succeeded) { Status = "failed " + name + ": " + r.summary.totalErrors + " errors"; Debug.LogError(Status); return; }
                File.WriteAllText(dir + "/README.txt", Notes(target, exe)); Zip(dir, name, exe); Status = "done " + name + " " + new FileInfo("Builds/" + name + ".zip").Length / 1000000 + " MB"; Debug.Log(Status);
            }
            catch (Exception e) { Status = "failed " + name + ": " + e.Message; throw; }
            finally { PlayerSettings.companyName = company; PlayerSettings.bundleVersion = version; AssetDatabase.SaveAssets(); }
        }

        static string Notes(BuildTarget t, string exe) => "ASTROSIM 1.0.0\n\n" + (t == BuildTarget.StandaloneWindows64 ? "Unzip everything, then double-click " + exe + ".\nWindows may say the publisher is unknown, because the game is not signed.\n" : "Unzip everything, then run:\n  chmod +x " + exe + "\n  ./" + exe + "\nNeeds a graphics card with Vulkan drivers.\n")
            + "\nKEYS\nW A S D  move or steer\nSPACE    up, engine, parachutes, jump\nE        use\nV        first or third person\nR        retry the chapter\nM        menu\nC        flight report\nQ        quit, from the menu\n\nClick once in the game to take control of the mouse. ESC lets it go.\n\nCREDITS\nMade by Aavishkar Kanani with AI help (Claude through Unity MCP).\nEarth images and spacesuit models: NASA. Walking motion: CMU motion capture database.\n";

        static void Zip(string dir, string name, string exe)
        {
            string file = "Builds/" + name + ".zip"; using (var fs = new FileStream(file, FileMode.Create)) using (var z = new ZipArchive(fs, ZipArchiveMode.Create))
                foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                {
                    string rel = f.Substring(dir.Length + 1).Replace('\\', '/'); if (rel.Contains("DoNotShip") || rel.Contains("BackUpThisFolder")) continue;
                    var e = z.CreateEntry(name + "/" + rel, System.IO.Compression.CompressionLevel.Optimal); e.ExternalAttributes = (rel == exe ? 0x81ED : 0x81A4) << 16; using (var o = e.Open()) using (var i = File.OpenRead(f)) i.CopyTo(o);
                }
        }
    }
}
