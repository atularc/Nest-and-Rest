using System.IO;
using UnityEditor;
using UnityEngine;

namespace AnimalHomes.EditorTools
{
    /// <summary>
    /// Dev-only screenshot hook. Write "home" or "level N" (optionally "rebuild" on its own first line)
    /// into ../AnimalHomesArt/capture_request.txt; the open editor rebuilds the scene if asked, enters Play mode,
    /// sets up the screen, and saves ../AnimalHomesArt/capture.png, then leaves Play mode.
    /// </summary>
    [InitializeOnLoad]
    static class CaptureHelper
    {
        static float extra;
        const string Req = "../AnimalHomesArt/capture_request.txt";
        const string Out = "../AnimalHomesArt/capture.png";
        const string StateKey = "tt_capture_state";
        static int frames;
        static double t0;

        static CaptureHelper() { EditorApplication.update += Tick; }

        static RenderTexture rt;
        static Canvas canvas;

        // Render the overlay canvas through the camera into a 1080x1920 texture (works even when the editor is in the background)
        static void BeginRT()
        {
            canvas = Object.FindFirstObjectByType<Canvas>();
            var cam = Camera.main;
            rt = new RenderTexture(1080, 1920, 24);
            cam.targetTexture = rt;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 5;
        }

        static void EndRT()
        {
            var cam = Camera.main;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.GetFullPath(Out), tex.EncodeToPNG());
            cam.targetTexture = null;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Object.DestroyImmediate(tex); rt.Release();
        }

        static void Tick()
        {
            if (Application.isBatchMode) return;
            string state = SessionState.GetString(StateKey, "");
            if (state == "" && File.Exists(Req) && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling)
            {
                var lines = File.ReadAllLines(Req);
                File.Delete(Req);
                string cmd = "home";
                if (lines.Length > 0 && (lines[0].Trim() == "build" || lines[0].Trim() == "test" || lines[0].Trim() == "tmp" || lines[0].Trim() == "audit"))
                {   // "build": WebGL build with size report; "test": rule tests. No play mode; marker file when done.
                    if (lines[0].Trim() == "test") LevelBaker.RunTests();
                    else if (lines[0].Trim() == "tmp") SceneBuilder.ImportTmpEssentials();
                    else if (lines[0].Trim() == "audit") LayoutAudit.Run();
                    else BuildScript.BuildWebGL();
                    File.WriteAllText("../AnimalHomesArt/" + lines[0].Trim() + "_done.txt", System.DateTime.Now.ToString("s"));
                    return;
                }
                foreach (var l in lines)
                {
                    if (l.Trim() == "rebuild") SceneBuilder.BuildAll();
                    else if (l.Trim().Length > 0) cmd = l.Trim();
                }
                SessionState.SetString(StateKey, "play:" + cmd);
                Debug.Log($"[Capture] request '{cmd}'");
                frames = 0;
                EditorApplication.isPlaying = true;
                return;
            }
            if (state.StartsWith("play:") && EditorApplication.isPlaying)
            {
                // step 0: just entered play; 1: screen set up; 2: screenshot requested; 3: done
                if (frames == 0) { t0 = EditorApplication.timeSinceStartup; frames = 1; Application.runInBackground = true; return; }
                double el = EditorApplication.timeSinceStartup - t0;
                if (frames == 1 && el > 1.5)
                {
                    frames = 2;
                    var cmd = state.Substring(5);
                    var gc = Object.FindFirstObjectByType<GameController>();
                    Debug.Log($"[Capture] cmd='{cmd}' gc={(gc ? gc.name : "null")}");
                    if (gc && cmd != "loading") gc.DebugSkipLoading();
                    if (gc && cmd.StartsWith("level ")) gc.DebugStartLevel(int.Parse(cmd.Substring(6)));
                    else if (gc && cmd.StartsWith("auto "))      // "auto <level> <seconds>": solver plays, capture later
                    {
                        var a = cmd.Split(' ');
                        gc.DebugStartLevel(int.Parse(a[1]));
                        gc.DebugAutoPlay();
                        extra = a.Length > 2 ? float.Parse(a[2]) : 6f;
                    }
                    if (gc && cmd == "loading") { gc.StopAllCoroutines(); gc.StartCoroutine((System.Collections.IEnumerator)typeof(GameController).GetMethod("LoadingRoutine", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(gc, null)); extra = -0.6f; }
                    else if (gc && cmd == "album") gc.UI_Album();
                    else if (gc && cmd.StartsWith("settings")) { var a = cmd.Split(' '); if (a.Length > 1) gc.DebugStartLevel(int.Parse(a[1])); gc.UI_Settings(); }   // "settings [level]": over that world
                    else if (gc && cmd == "daily") gc.UI_Daily();
                    else if (gc && cmd.StartsWith("stuck")) { var a = cmd.Split(' '); gc.DebugStartLevel(a.Length > 1 ? int.Parse(a[1]) : 12); typeof(GameController).GetMethod("ShowStuck", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(gc, null); }
                }
                else if (frames == 2 && el > 3.0 + extra) { frames = 3; BeginRT(); }
                else if (frames == 3 && el > 3.8 + extra) { frames = 4; EndRT(); }
                else if (frames == 4 && el > 4.5 + extra) { frames = 5; extra = 0; SessionState.SetString(StateKey, ""); EditorApplication.isPlaying = false; }
            }
            else if (state.StartsWith("play:") && !EditorApplication.isPlayingOrWillChangePlaymode && frames > 0)
                SessionState.SetString(StateKey, "");
        }
    }
}
