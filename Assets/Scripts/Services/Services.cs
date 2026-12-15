using System;
using System.Collections.Generic;
using UnityEngine;

namespace AnimalHomes
{
    /// <summary>Worlds and species. Species id = world * 8 + index. Shape first, colour second.</summary>
    public static class Species
    {
        public const int Count = 24, PerWorld = 8, Worlds = 3;
        public static readonly string[] WorldName = { "Forest", "Ocean", "Space" };
        public static readonly string[] Key =
        {
            "fox", "bunny", "bear", "raccoon", "deer", "owl", "squirrel", "hedgehog",
            "clownfish", "octopus", "sea_turtle", "dolphin", "crab", "jellyfish", "seahorse", "pufferfish",
            "green_alien", "purple_alien", "cat", "dog", "panda", "penguin", "frog", "koala",
        };
        public static readonly string[] Name =
        {
            "Fox", "Bunny", "Bear", "Raccoon", "Deer", "Owl", "Squirrel", "Hedgehog",
            "Clownfish", "Octopus", "Sea turtle", "Dolphin", "Crab", "Jellyfish", "Seahorse", "Pufferfish",
            "Green alien", "Purple alien", "Cat", "Dog", "Panda", "Penguin", "Frog", "Koala",
        };
        /// <summary>Main colour tag: two species with the same tag never share a level.</summary>
        public static readonly string[] Tone =
        {
            "orange", "white", "brown", "grey", "brown", "purple", "orange", "brown",   // fox & squirrel both read orange
            "orange", "pink", "green", "blue", "red", "purple", "yellow", "teal",
            "green", "purple", "orange", "white", "blackwhite", "navy", "green", "grey",
        };
        public static readonly string[] Fact =
        {
            "Foxes curl their bushy tails around themselves like a warm blanket.",
            "Rabbits can turn their long ears to listen in different directions.",
            "Bears have a sense of smell even stronger than a dog's.",
            "Raccoons have very sensitive front paws and feel their food before eating.",
            "Most deer grow a brand new set of antlers every year.",
            "Owls can turn their heads about 270 degrees.",
            "Squirrels forget some of the nuts they bury, and those nuts can grow into trees.",
            "A hedgehog has thousands of spines on its back.",
            "Clownfish live safely among the stinging tentacles of sea anemones.",
            "An octopus has three hearts.",
            "Sea turtles often return to the beach where they hatched to lay their eggs.",
            "Dolphins call each other with signature whistles, a bit like names.",
            "Most crabs walk sideways.",
            "Jellyfish have no brain, no heart and no bones.",
            "Seahorse dads carry the babies until they hatch.",
            "Pufferfish puff up by gulping water.",
            "No one has met a real alien yet, but scientists keep listening for signals from space.",
            "Mars looks red because its dust contains rusty iron.",
            "Cats spend around two thirds of their day sleeping.",
            "Every dog's nose print is unique, like a fingerprint.",
            "Giant pandas spend more than half of their day eating bamboo.",
            "Penguins cannot fly, but they are superb swimmers.",
            "Many frogs drink water through their skin.",
            "Koalas sleep for up to 20 hours a day.",
        };
        public static int WorldOf(int id) => id / PerWorld;
    }

    public static class Palette
    {
        public static readonly Color Cream = Hex("F6EEDF"), Walnut = Hex("6B4A33");
        // Function (UI): coral = main action, green = valid / done, amber = free or rewarded, grey = disabled
        public static readonly Color Action = Hex("E8735A"), Valid = Hex("5FAF7A"), Reward = Hex("E2A93B"), Disabled = Hex("A79E92");
        public static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }
    }

    // ------------------------------------------------------------------ save
    [Serializable]
    public class SaveData
    {
        public int level = 1;
        public int coins;
        public int[] familiesHome = new int[Species.Count];   // album: > 0 means discovered
        public bool sound = true, music = true, vibration = true, relaxed;
        public int dailyStreak;
        public string lastDailyDate = "";
        
        public bool removeAds;
        public int winsSinceInterstitial;
        public List<string> unlockedCosmetics = new List<string>();
    }

    /// <summary>
    /// Progress save. On YouTube Playables the only store is the SDK cloud save (rules 4.1-4.3: load before any save,
    /// no other mechanism). Outside Playables (Editor, local web test) PlayerPrefs stands in so testing keeps progress.
    /// </summary>
    public static class SaveService
    {
        const string Key = "ah_save_v1";
        const int MaxBytes = 3 * 1024 * 1024;
        static SaveData data;
        static bool cloud, cloudLoaded, saving, pending;
        static string lastSaved;

        /// <summary>True once Load has finished (successfully or not). The game waits for this before showing a level.</summary>
        public static bool Ready { get; private set; }

        public static SaveData Data => data ??= Fresh();

        static SaveData Fresh() => new SaveData();

        static SaveData Parse(string json)
        {
            SaveData d = null;
            if (!string.IsNullOrEmpty(json))
            {
                try { d = JsonUtility.FromJson<SaveData>(json); }
                catch (Exception e) { Debug.LogWarning("[Save] unreadable save, starting fresh: " + e.Message); YouTubePlayables.LogWarning(); }
            }
            d ??= Fresh();
            // older or partial saves: fill anything missing so every version reads cleanly (rule 4.4)
            if (d.familiesHome == null || d.familiesHome.Length != Species.Count)
            {
                var f = new int[Species.Count];
                if (d.familiesHome != null) Array.Copy(d.familiesHome, f, Mathf.Min(f.Length, d.familiesHome.Length));
                d.familiesHome = f;
            }
            if (d.level < 1) d.level = 1;
            d.unlockedCosmetics ??= new List<string>();
            d.lastDailyDate ??= "";
            return d;
        }

        public static void Load(Action done)
        {
            cloud = YouTubePlayables.InEnv;
            if (!cloud)
            {
                data = Parse(PlayerPrefs.GetString(Key, ""));
                Ready = true; done?.Invoke();
                return;
            }
            bool answered = false;
            YouTubePlayables.LoadData((ok, json) =>
            {
                if (answered) return; answered = true;
                bool late = Ready;   // the game already started on a fresh save
                if (late)
                {
                    if (!ok) return;
                    var cloudData = Parse(json);
                    if (cloudData.level >= data.level) data = cloudData;   // keep whichever got further
                    cloudLoaded = true; lastSaved = json;
                    Debug.Log("[Save] cloud save arrived late, saving is on now");
                    Save();
                    return;
                }
                cloudLoaded = ok;
                data = Parse(ok ? json : "");
                lastSaved = ok ? json : null;
                if (!ok) Debug.LogError("[Save] cloud load failed: progress this session will not be saved");
                Ready = true; done?.Invoke();
            });
            // Host never answers (e.g. a site preview that frames the game but is not YouTube): don't hang on the loading screen.
            Timer.After(LoadTimeout, () =>
            {
                if (Ready || answered) return;
                Debug.LogWarning("[Save] no answer from YouTube loadData in " + LoadTimeout + " s, starting on a fresh save");
                data = Parse(""); cloudLoaded = false;
                Ready = true; done?.Invoke();
            });
        }

        const float LoadTimeout = 8f;

        /// <summary>Real-time one-shot timer that does not need a scene object.</summary>
        class Timer : MonoBehaviour
        {
            public static void After(float sec, Action a)
            {
                var go = new GameObject("Save Timer"); DontDestroyOnLoad(go);
                go.AddComponent<Timer>().StartCoroutine(Run(go, sec, a));
            }
            static System.Collections.IEnumerator Run(GameObject go, float sec, Action a)
            {
                yield return new WaitForSecondsRealtime(sec);
                a(); Destroy(go);
            }
        }

        public static void Save()
        {
            if (!Ready) return;
            var json = JsonUtility.ToJson(Data);
            if (!cloud) { PlayerPrefs.SetString(Key, json); PlayerPrefs.Save(); return; }
            if (!cloudLoaded) return;   // never write over a save we could not read
            if (json == lastSaved) return;
            if (json.Length * 2 > MaxBytes) { Debug.LogError("[Save] save too large, skipped"); return; }
            if (saving) { pending = true; return; }   // one request at a time; the newest state goes next
            saving = true;
            YouTubePlayables.SaveData(json, ok =>
            {
                saving = false;
                if (ok) lastSaved = json;
                if (pending) { pending = false; Save(); }
            });
        }
    }

    // ------------------------------------------------------------------ ads (YouTube Playables ads only)
    /// <summary>
    /// Rewarded ads are opt-in from buttons with an ad badge; the reward is given only when YouTube reports it earned.
    /// When no ad can be shown at all (desktop web, ad cap, ads off in the portal) the reward is given anyway so a
    /// button never does nothing. Interstitials only at a transition (win screen -> next level), never mid-play.
    /// </summary>
    public static class AdService
    {
        static bool busy;
        static bool interstitialDue;

        public static void RequestRewarded(string placement, Action onReward, Action onFail = null)
        {
            if (busy) return;
            busy = true;
            YouTubePlayables.RequestRewarded(placement, r =>
            {
                busy = false;
                Debug.Log($"[AdService] rewarded '{placement}': {r}");
                if (r == YouTubePlayables.RewardResult.Declined) onFail?.Invoke();
                else onReward?.Invoke();
            });
        }

        /// <summary>After every 3rd win, never before level 4. Shown when the player leaves the win screen.</summary>
        public static void OnLevelWon(int level)
        {
            var d = SaveService.Data;
            if (level < 4) return;
            if (++d.winsSinceInterstitial >= 3)
            {
                d.winsSinceInterstitial = 0;
                interstitialDue = true;
            }
        }

        public static void ShowInterstitialIfDue()
        {
            if (!interstitialDue) return;
            interstitialDue = false;
            YouTubePlayables.RequestInterstitial();
        }
    }

    // ------------------------------------------------------------------ haptics
    public static class Haptics
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject vibrator;
        static AndroidJavaObject Vib
        {
            get
            {
                if (vibrator == null)
                {
                    using var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    var act = up.GetStatic<AndroidJavaObject>("currentActivity");
                    vibrator = act.Call<AndroidJavaObject>("getSystemService", "vibrator");
                }
                return vibrator;
            }
        }
#endif
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void BB_Vibrate(string pattern);
#endif

        public static void Play(params int[] pattern)
        {
            if (!SaveService.Data.vibration || pattern.Length == 0) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (pattern.Length == 1) Vib.Call("vibrate", (long)pattern[0]);
                else
                {
                    var p = new long[pattern.Length + 1];
                    for (int i = 0; i < pattern.Length; i++) p[i + 1] = pattern[i];
                    Vib.Call("vibrate", p, -1);
                }
            }
            catch { }
#elif UNITY_WEBGL && !UNITY_EDITOR
            BB_Vibrate(string.Join(",", pattern));
#endif
        }

        public static bool ReducedMotion()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return BB_ReducedMotion() == 1;
#else
            return false;
#endif
        }
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern int BB_ReducedMotion();
#endif
    }

    // ------------------------------------------------------------------ localisation
    public static class Loc
    {
        static readonly Dictionary<string, string> en = new Dictionary<string, string>
        {
            { "level", "Level {0}" }, { "hard", "Hard" }, { "daily", "Daily" }, { "album", "Album" },
            { "play", "Play" }, { "next", "Next" }, { "stuck_title", "No moves left" },
            { "stuck_body", "Undo a move, add a rope, or start again." },
            { "win_title", "Level\nComplete!" }, { "title", "Nest & Rest" }, { "new_animal", "New friend: {0}" }, { "coins", "+{0}" }, { "double", "Double coins" },
            { "settings", "Settings" }, { "sound", "Sound" }, { "music", "Music" }, { "vibration", "Vibration" },
            { "relaxed", "Relaxed mode" }, { "restore", "Restore purchases" }, { "privacy", "Privacy" },
            { "streak", "Streak {0}" },
            { "daily_done", "Come back tomorrow" }, { "chapter", "Chapter {0}" }, { "world_done", "{0} complete! A new world opens" }, { "album_hint", "Tap a friend to read a true fact" }, { "album_locked", "Bring this family home to meet them" }, { "families", "Families home" }, { "hard_level", "Hard level" },
            { "made", "{0} of 24 found" }, { "free", "Free" }, { "world", "{0} {1}" }, { "tutorial1", "Drag an animal onto one of its family" },
            { "tutorial2", "Animals below hold on and move together" }, { "on", "On" }, { "off", "Off" },
        };
        public static string T(string key, params object[] args)
        {
            var s = en.TryGetValue(key, out var v) ? v : key;
            return args.Length > 0 ? string.Format(s, args) : s;
        }
    }
}
