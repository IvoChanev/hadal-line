using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HadalLine.EditorTools
{
    public static class HadalTools
    {
        public const string ScenePath = "Assets/HadalLine/HadalLine.unity";

        [MenuItem("Hadal Line/Open Game Scene")]
        public static void OpenScene() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) { EnsureScene(); EditorSceneManager.OpenScene(ScenePath); } }

        /// <summary>The scene holds one object. Everything else is built in code when you press Play.</summary>
        static void EnsureScene()
        {
            if (System.IO.File.Exists(ScenePath)) return;
            var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); new GameObject("Hadal Line").AddComponent<Game>(); RenderSettings.skybox = null; EditorSceneManager.SaveScene(s, ScenePath);
        }

        [MenuItem("Hadal Line/Build Windows Player")]
        public static void BuildMenu()
        {
            var path = EditorUtility.SaveFolderPanel("Build Hadal Line into", "", "HadalLine Build"); if (!string.IsNullOrEmpty(path)) Build(path + "/HadalLine.exe");
        }
        static BuildReport Build(string exe)
        {
            EnsureScene(); SetIcon(); var r = BuildPipeline.BuildPlayer(new[] { ScenePath }, exe, BuildTarget.StandaloneWindows64, BuildOptions.None);
            Debug.Log($"HADAL BUILD {r.summary.result} errors={r.summary.totalErrors} size={r.summary.totalSize / 1048576}MB -> {exe}"); return r;
        }
        /// <summary>Each size is its own drawing in Assets/HadalLine/Icon, so the small ones stay readable.</summary>
        [MenuItem("Hadal Line/Apply Game Icon")]
        public static void SetIcon()
        {
            var target = UnityEditor.Build.NamedBuildTarget.Standalone; var sizes = PlayerSettings.GetIconSizes(target, IconKind.Any); var have = new[] { 16, 32, 48, 64, 128, 256 };
            foreach (int n in have)
            {
                var im = (TextureImporter)AssetImporter.GetAtPath(IconPath(n)); if (im.textureCompression == TextureImporterCompression.Uncompressed && im.filterMode == FilterMode.Point && !im.mipmapEnabled) continue;
                im.textureCompression = TextureImporterCompression.Uncompressed; im.filterMode = FilterMode.Point; im.mipmapEnabled = false; im.alphaIsTransparency = true; im.SaveAndReimport();
            }
            PlayerSettings.SetIcons(target, sizes.Select(s => AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath(have.Where(n => n >= s).DefaultIfEmpty(256).First()))).ToArray(), IconKind.Any); AssetDatabase.SaveAssets();
        }
        static string IconPath(int size) => $"Assets/HadalLine/Icon/icon_{size}.png";

        /// <summary>Batch mode entry: Unity -batchmode -executeMethod HadalLine.EditorTools.HadalTools.BatchBuild -hadal-exe PATH</summary>
        public static void BatchBuild()
        {
            var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-hadal-exe"); EnsureScene(); Simulate(); var r = Build(a[i + 1]); EditorApplication.Exit(r.summary.result == BuildResult.Succeeded ? 0 : 2);
        }

        /// <summary>Bots play full dives with no graphics. Use it after changing any number in Sim.cs.</summary>
        [MenuItem("Hadal Line/Simulate Dives (balance check)")]
        public static void Simulate()
        {
            int per = 60; var sb = new StringBuilder("HADAL_SIM\n");
            foreach (var cfg in new[] { (.6f, 1f, "first/good"), (1f, 1f, "normal/good"), (1.35f, 1f, "brutal/good"), (.6f, .5f, "first/slow"), (1f, .5f, "normal/slow") })
            {
                var res = new string[per]; var time = new float[per]; var hull = new float[per]; var tally = new int[per][];
                Parallel.For(0, per, i =>
                {
                    var sim = new Sim(1000 + i, cfg.Item1); var bots = new Bots(sim, cfg.Item2); var ev = new int[64];
                    for (int k = 0; k < 50 * 60 * 40 && sim.S.Phase != Phase.Ended; k++)
                    {
                        sim.P = bots.Pilot(Sim.Dt); sim.O = bots.Engineer(Sim.Dt); sim.Step();
                        foreach (var e in sim.Events) ev[(int)e.Type]++; sim.Events.Clear();
                    }
                    res[i] = sim.S.End + (sim.S.Phase != Phase.Ended ? "TIMEOUT@" + sim.S.DoneCount : ""); time[i] = sim.S.Time; hull[i] = sim.S.Hull; tally[i] = ev;
                });
                sb.AppendLine($"{cfg.Item3}: " + string.Join(", ", res.GroupBy(r => r).OrderByDescending(g => g.Count()).Select(g => g.Key + "=" + g.Count())) + $" | avg {time.Average() / 60f:0.0} min (max {time.Max() / 60f:0.0}), hull left {hull.Average():0}");
                var show = new[] { Ev.Collide, Ev.LeakBurst, Ev.LeakSealed, Ev.HatchOpen, Ev.DiverHurt, Ev.DiverDown, Ev.SharkSeen, Ev.SharkCharge, Ev.SharkHurt, Ev.SharkBite, Ev.SquidSeen, Ev.SquidGrab, Ev.SuitSeen, Ev.SuitCling, Ev.SuitIn, Ev.SuitGrab, Ev.FuseBlown, Ev.DrillJam, Ev.Wrong };
                sb.AppendLine("   per dive: " + string.Join(" ", show.Select(e => $"{e}:{tally.Average(t => t[(int)e]):0.0}")));
            }
            Debug.Log(sb.ToString());
        }
    }
}
