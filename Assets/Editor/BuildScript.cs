using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AnimalHomes.EditorTools
{
    /// <summary>Player settings for a small build (design doc: Built-in RP, IL2CPP optimise size, high stripping).</summary>
    public static class ProjectSetup
    {
        [MenuItem("Animal Homes/Apply Project Settings")]
        public static void Apply()
        {
            // company name, product name and app id belong to the user: set them in Player Settings, never here
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.High);
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.Android, ManagedStrippingLevel.High);
            PlayerSettings.SetIl2CppCodeGeneration(UnityEditor.Build.NamedBuildTarget.WebGL, UnityEditor.Build.Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.SetIl2CppCodeGeneration(UnityEditor.Build.NamedBuildTarget.Android, UnityEditor.Build.Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;     // runs from any static server, YouTube's included
            PlayerSettings.WebGL.dataCaching = false;               // YouTube Playables: no browser storage besides the SDK cloud save
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            // portrait web / playable: our template keeps a 9:16 stage (fills portrait phones, centred column elsewhere)
            PlayerSettings.WebGL.template = "PROJECT:Portrait";
            PlayerSettings.defaultWebScreenWidth = 540; PlayerSettings.defaultWebScreenHeight = 960;
            PlayerSettings.runInBackground = true;   // YouTube Playables: pause only on ytgame onPause, never on focus/visibility
            PlayerSettings.SplashScreen.showUnityLogo = false;
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/AppIcon/app_icon.png");
            if (icon && PlayerSettings.GetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, IconKind.Any).All(t => t == null))   // only fills an empty icon
                PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            QualitySettings.vSyncCount = 0;
            AssetDatabase.SaveAssets();
        }
    }

    public static class BuildScript
    {
        const long HardLimit = 20L * 1024 * 1024;
        const long PhaseOneLimit = 16L * 1024 * 1024;

        [MenuItem("Animal Homes/Build WebGL")]
        public static void BuildWebGL() => Build(BuildTarget.WebGL, "Builds/WebGL", "Builds/WebGL");

        [MenuItem("Animal Homes/Build Android (AAB)")]
        public static void BuildAndroid()
        {
            EditorUserBuildSettings.buildAppBundle = true;
            Build(BuildTarget.Android, "Builds/Android/AnimalHomes.aab", "Builds/Android");
        }

        static void Build(BuildTarget target, string path, string sizeDir)
        {
            ProjectSetup.Apply();
            var opts = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = path,
                target = target,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[Build] {target} failed: {report.summary.result}");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            long total = SizeReport(sizeDir);
            // biggest assets in the build (review these first when the budget is passed)
            var sb = new System.Text.StringBuilder("[Build] largest packed assets:\n");
            foreach (var a in report.packedAssets.SelectMany(p => p.contents).OrderByDescending(c => c.packedSize).Take(15))
                sb.AppendLine($"  {a.packedSize / 1024f,8:0.0} KB  {a.sourceAssetPath}");
            Debug.Log(sb.ToString());
            if (total > HardLimit)
            {   // hard stop: never leave an over-budget build where it could be shipped
                Debug.LogError($"[Build] FAILED: {total / 1048576f:0.00} MB is over the 20 MB hard limit. Build moved to {sizeDir}_OVER_LIMIT");
                if (Directory.Exists(sizeDir + "_OVER_LIMIT")) Directory.Delete(sizeDir + "_OVER_LIMIT", true);
                Directory.Move(sizeDir, sizeDir + "_OVER_LIMIT");
                if (Application.isBatchMode) EditorApplication.Exit(3);
                return;
            }
            if (total > PhaseOneLimit)
            {
                Debug.LogError($"[Build] {total / 1048576f:0.00} MB is over the 16 MB phase 1 budget");
                if (Application.isBatchMode) EditorApplication.Exit(2);
            }
        }

        static long SizeReport(string dir)
        {
            long total = 0;
            var sb = new System.Text.StringBuilder($"[Build] size report for {dir}:\n");
            foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories).OrderByDescending(f => new FileInfo(f).Length))
            {
                long len = new FileInfo(f).Length; total += len;
                sb.AppendLine($"  {len / 1024f,9:0.0} KB  {f.Replace('\\', '/')}");
            }
            sb.AppendLine($"  TOTAL {total / 1048576f:0.00} MB (phase 1 target 16 MB, hard limit 20 MB)");
            // YouTube Playables bundle rules (stability 3.1, 9.1, 10.1)
            var files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories);
            if (files.Length > 8000) Debug.LogError($"[Build] Playables: {files.Length} files, limit is 8000");
            foreach (var f in files)
            {
                if (new FileInfo(f).Length >= 30L * 1024 * 1024) Debug.LogError($"[Build] Playables: {f} is 30 MiB or more");
                if (!System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(f), "^[A-Za-z0-9_.-]+$")) Debug.LogError($"[Build] Playables: bad file name {f}");
            }
            sb.AppendLine($"  {files.Length} files");
            Debug.Log(sb.ToString());
            File.WriteAllText(Path.Combine(dir, "..", Path.GetFileName(dir) + "_size.txt"), sb.ToString());
            return total;
        }
    }
}
