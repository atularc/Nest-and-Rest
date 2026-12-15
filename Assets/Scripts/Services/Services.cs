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

    /// <summary>Local save (PlayerPrefs JSON). One class so cloud save can be plugged in later.</summary>
    public static class SaveService
    {
        const string Key = "ah_save_v1";
        static SaveData data;

        public static SaveData Data
        {
            get
            {
                if (data == null)
                {
                    var json = PlayerPrefs.GetString(Key, "");
                    data = string.IsNullOrEmpty(json) ? new SaveData() : JsonUtility.FromJson<SaveData>(json);
                    if (data.familiesHome == null || data.familiesHome.Length != Species.Count) data.familiesHome = new int[Species.Count];
                }
                return data;
            }
        }

        public static void Save()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(Data));
            PlayerPrefs.Save();
        }

        public static void ResetAll() { data = new SaveData(); Save(); }
    }

    // ------------------------------------------------------------------ ads (phase 1 stub)
    /// <summary>Phase 1: every rewarded request grants immediately; no ad SDK. Phase 2 plugs SDKs in here.</summary>
    public static class AdService
    {
        public static void RequestRewarded(string placement, Action onReward, Action onFail = null)
        {
            Debug.Log($"[AdService] rewarded '{placement}' granted (phase 1 stub)");
            onReward?.Invoke();
        }

        /// <summary>After every 3rd win, never before level 4. Stub only logs.</summary>
        public static void OnLevelWon(int level)
        {
            var d = SaveService.Data;
            if (d.removeAds || level < 4) return;
            if (++d.winsSinceInterstitial >= 3)
            {
                d.winsSinceInterstitial = 0;
                Debug.Log("[AdService] interstitial slot (phase 1 stub, nothing shown)");
            }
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
