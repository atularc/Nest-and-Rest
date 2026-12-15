using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using AOT;
using UnityEngine;

namespace AnimalHomes
{
    /// <summary>
    /// YouTube Playables SDK (ytgame) for C#. Talks to Plugins/WebGL/YTGameSDK.jslib in WebGL builds; in the Editor and
    /// in any other build every call is a safe no-op (InEnv = false, audio on, loads return "nothing saved").
    /// Certification rules this class carries: firstFrameReady before gameReady, gameReady once, loadData before
    /// saveData, pause/resume and audio come only from the SDK, rewarded ad ids are fixed strings with no user data.
    /// </summary>
    public static class YouTubePlayables
    {
        public enum RewardResult { Earned, Declined, Unavailable }

        public static bool InEnv { get; private set; }
        public static bool AudioEnabled { get; private set; } = true;
        public static bool Paused { get; private set; }

        public static event Action<bool> AudioChanged;
        public static event Action PauseRequested, ResumeRequested;

        static bool initialised, firstFrameSent, gameReadySent;

#if UNITY_WEBGL && !UNITY_EDITOR
        delegate void VoidCb();
        delegate void IntCb(int v);
        delegate void IntIntCb(int a, int b);
        delegate void IntPtrCb(int ok, IntPtr data);

        [DllImport("__Internal")] static extern int YT_InPlayablesEnv();
        [DllImport("__Internal")] static extern string YT_SdkVersion();
        [DllImport("__Internal")] static extern void YT_FirstFrameReady();
        [DllImport("__Internal")] static extern void YT_GameReady();
        [DllImport("__Internal")] static extern void YT_LoadData(IntPtrCb cb);
        [DllImport("__Internal")] static extern void YT_SaveData(string data, int requestId, IntIntCb cb);
        [DllImport("__Internal")] static extern void YT_SendScore(int score);
        [DllImport("__Internal")] static extern int YT_IsAudioEnabled();
        [DllImport("__Internal")] static extern void YT_RegisterCallbacks(IntCb audio, VoidCb pause, VoidCb resume);
        [DllImport("__Internal")] static extern void YT_RequestInterstitial();
        [DllImport("__Internal")] static extern void YT_RequestRewarded(string rewardId, int requestId, IntIntCb cb);
        [DllImport("__Internal")] static extern void YT_LogError();
        [DllImport("__Internal")] static extern void YT_LogWarning();
#endif

        // ------------------------------------------------------------------ lifecycle
        /// <summary>Call once, as early as possible (first scene Awake).</summary>
        public static void Init()
        {
            if (initialised) return;
            initialised = true;
#if UNITY_WEBGL && !UNITY_EDITOR
            InEnv = YT_InPlayablesEnv() == 1;
            AudioEnabled = !InEnv || YT_IsAudioEnabled() == 1;   // outside YouTube the SDK reports "off": ignore it there
            YT_RegisterCallbacks(OnAudio, OnPause, OnResume);
            Debug.Log($"[YT] SDK {YT_SdkVersion()} inPlayables={InEnv} audio={AudioEnabled}");
            WebGLInput.captureAllKeyboardInput = false;   // never swallow Esc or other keys meant for the page
#endif
            ApplyAudio();
            Application.logMessageReceived += ForwardLog;
        }

        /// <summary>The loading screen is on screen. Required, and before GameReady.</summary>
        public static void FirstFrameReady()
        {
            if (firstFrameSent) return;
            firstFrameSent = true;
#if UNITY_WEBGL && !UNITY_EDITOR
            YT_FirstFrameReady();
#endif
        }

        /// <summary>The player can interact now (no loading screen showing).</summary>
        public static void GameReady()
        {
            if (gameReadySent) return;
            FirstFrameReady();
            gameReadySent = true;
#if UNITY_WEBGL && !UNITY_EDITOR
            YT_GameReady();
#endif
            Debug.Log("[YT] gameReady");
        }

        // ------------------------------------------------------------------ cloud save
        static Action<bool, string> loadCb;

        /// <summary>Loads the cloud save. ok = false when loading failed (then never save over it).</summary>
        public static void LoadData(Action<bool, string> done)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            loadCb = done;
            YT_LoadData(OnLoaded);
#else
            done?.Invoke(false, "");
#endif
        }

        static int nextRequest = 1;
        static readonly Dictionary<int, Action<bool>> saveCbs = new Dictionary<int, Action<bool>>();

        public static void SaveData(string data, Action<bool> done)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            int id = nextRequest++;
            saveCbs[id] = done;
            YT_SaveData(data, id, OnSaved);
#else
            done?.Invoke(false);
#endif
        }

        // ------------------------------------------------------------------ score
        /// <summary>Best score (levels completed). YouTube shows the highest one sent.</summary>
        public static void SendScore(int score)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (InEnv && score > 0) YT_SendScore(score);
#endif
        }

        // ------------------------------------------------------------------ ads
        public static void RequestInterstitial()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            YT_RequestInterstitial();
#endif
        }

        static readonly Dictionary<int, Action<RewardResult>> rewardCbs = new Dictionary<int, Action<RewardResult>>();

        /// <summary>rewardId: one fixed id per reward type (no user data).</summary>
        public static void RequestRewarded(string rewardId, Action<RewardResult> done)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            int id = nextRequest++;
            rewardCbs[id] = done;
            YT_RequestRewarded(rewardId, id, OnRewarded);
#else
            done?.Invoke(RewardResult.Unavailable);
#endif
        }

        // ------------------------------------------------------------------ audio / pause
        /// <summary>YouTube mute wins over everything: no output at all while it is set.</summary>
        static void ApplyAudio()
        {
            AudioListener.volume = AudioEnabled ? 1f : 0f;
            AudioListener.pause = Paused;
        }

        /// <summary>Taps are ignored until this (realtime): input queued while paused must not fire on resume.</summary>
        public static float InputBlockedUntil { get; private set; }
        public static bool InputBlocked => Paused || Time.realtimeSinceStartup < InputBlockedUntil;

        static void SetPaused(bool p)
        {
            if (Paused == p) return;
            Paused = p;
            Time.timeScale = p ? 0f : 1f;   // every tween, coroutine wait and animation runs on scaled time
            ApplyAudio();
            if (p)
            {   // no button can be pressed while paused (keep the reference: a disabled EventSystem is no longer "current")
                var es = UnityEngine.EventSystems.EventSystem.current;
                if (es) { pausedEventSystem = es; es.enabled = false; }
            }
            else
            {
                InputBlockedUntil = Time.realtimeSinceStartup + 0.25f;
                ResumeInput.Run();
            }
            if (p) PauseRequested?.Invoke(); else ResumeRequested?.Invoke();
        }

        static UnityEngine.EventSystems.EventSystem pausedEventSystem;

        /// <summary>Turns UI input back on a moment after resume, once taps queued during the pause are flushed.</summary>
        class ResumeInput : MonoBehaviour
        {
            static ResumeInput inst;
            public static void Run()
            {
                if (!inst) { var go = new GameObject("YT Resume Input"); DontDestroyOnLoad(go); inst = go.AddComponent<ResumeInput>(); }
                inst.StopAllCoroutines();
                inst.StartCoroutine(inst.Enable());
            }
            System.Collections.IEnumerator Enable()
            {
                while (Paused || Time.realtimeSinceStartup < InputBlockedUntil) yield return null;
                if (Paused) yield break;
                if (pausedEventSystem) pausedEventSystem.enabled = true;
                pausedEventSystem = null;
            }
        }

        static float lastErrorReport = -100f;
        static void ForwardLog(string msg, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception) return;
            if (Time.realtimeSinceStartup - lastErrorReport < 5f) return;   // the SDK rate-limits anyway
            lastErrorReport = Time.realtimeSinceStartup;
#if UNITY_WEBGL && !UNITY_EDITOR
            YT_LogError();
#endif
        }

        public static void LogWarning()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            YT_LogWarning();
#endif
        }

        // ------------------------------------------------------------------ JS callbacks
#if UNITY_WEBGL && !UNITY_EDITOR
        [MonoPInvokeCallback(typeof(IntCb))]
        static void OnAudio(int enabled)
        {
            if (!InEnv) return;
            AudioEnabled = enabled == 1;
            ApplyAudio();
            AudioChanged?.Invoke(AudioEnabled);
        }

        [MonoPInvokeCallback(typeof(VoidCb))]
        static void OnPause() => SetPaused(true);

        [MonoPInvokeCallback(typeof(VoidCb))]
        static void OnResume() => SetPaused(false);

        [MonoPInvokeCallback(typeof(IntPtrCb))]
        static void OnLoaded(int ok, IntPtr data)
        {
            var cb = loadCb; loadCb = null;
            cb?.Invoke(ok == 1, data == IntPtr.Zero ? "" : Marshal.PtrToStringUTF8(data));
        }

        [MonoPInvokeCallback(typeof(IntIntCb))]
        static void OnSaved(int id, int ok)
        {
            if (saveCbs.TryGetValue(id, out var cb)) { saveCbs.Remove(id); cb?.Invoke(ok == 1); }
        }

        [MonoPInvokeCallback(typeof(IntIntCb))]
        static void OnRewarded(int id, int result)
        {
            if (!rewardCbs.TryGetValue(id, out var cb)) return;
            rewardCbs.Remove(id);
            cb?.Invoke(result == 1 ? RewardResult.Earned : result == 0 ? RewardResult.Declined : RewardResult.Unavailable);
        }
#endif
    }
}
