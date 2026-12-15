using System;
using System.Collections.Generic;
using System.Text;

namespace AnimalHomes
{
    [Serializable]
    public struct Bead
    {
        public int color;       // species id (Species.Key index)
        public bool hidden;     // sleeping animal: species unknown until it is the bottom animal
        public int lockNeed;    // tangled animal: families home needed to free it (0 = not tangled)

        public Bead(int c, bool h = false, int l = 0) { color = c; hidden = h; lockNeed = l; }
    }

    public struct Move
    {
        public int from, index, to;
        public Move(int f, int k, int t) { from = f; index = k; to = t; }
        public bool Valid => from >= 0;
        public static readonly Move None = new Move(-1, -1, -1);
    }

    /// <summary>
    /// Pure puzzle state. Each string is a list; index 0 is the top bead (next to the rack),
    /// the last element is the bottom (free end). Rules follow the design doc exactly.
    /// </summary>
    public class Board
    {
        public int capacity;
        public List<List<Bead>> strings = new List<List<Bead>>();
        public int setsMade;
        /// <summary>Hidden queue of full chains (reference video): when a rope's family goes home, the next
        /// chain slides down onto that now-empty rope. Shared and never mutated; queuePos says how many were used.</summary>
        public List<List<Bead>> queue = new List<List<Bead>>();
        public int queuePos;

        public Board(int cap) { capacity = cap; }
        public int QueueLeft => queue.Count - queuePos;

        public int Count => strings.Count;

        public Board Clone()
        {
            var b = new Board(capacity) { setsMade = setsMade, queue = queue, queuePos = queuePos };
            foreach (var s in strings) b.strings.Add(new List<Bead>(s));
            return b;
        }

        public bool IsLocked(Bead b) => b.lockNeed > 0 && setsMade < b.lockNeed;

        /// <summary>Rule 1: a visible bead lifts with every bead below it. Hidden or locked beads cannot be lifted.</summary>
        public bool CanGrab(int s, int k)
        {
            var str = strings[s];
            if (k < 0 || k >= str.Count) return false;
            for (int i = k; i < str.Count; i++)
                if (str[i].hidden || IsLocked(str[i])) return false;
            return true;
        }

        public int GroupSize(int s, int k) => strings[s].Count - k;

        /// <summary>Rules 2-4: empty string, or bottom bead matches grabbed bead; whole group must fit.</summary>
        public bool CanDrop(int s, int k, int t)
        {
            if (s == t || !CanGrab(s, k)) return false;
            var target = strings[t];
            if (target.Count + GroupSize(s, k) > capacity) return false;
            if (target.Count == 0) return true;
            var bottom = target[target.Count - 1];
            return !bottom.hidden && bottom.color == strings[s][k].color;
        }

        public bool IsComplete(int s)
        {
            var str = strings[s];
            if (str.Count != capacity) return false;
            for (int i = 1; i < str.Count; i++) if (str[i].color != str[0].color) return false;
            return true;
        }

        /// <summary>Applies a legal move. Returns the indices of strings completed and beads revealed.</summary>
        public MoveResult Apply(Move m)
        {
            var res = new MoveResult { completedString = -1, completedColor = -1, revealedString = -1 };
            var src = strings[m.from];
            var group = src.GetRange(m.index, src.Count - m.index);
            src.RemoveRange(m.index, group.Count);
            strings[m.to].AddRange(group);
            res.revealedString = RevealBottom(m.from) ? m.from : -1;
            if (IsComplete(m.to))
            {
                res.completedColor = strings[m.to][0].color;
                res.completedString = m.to;
                strings[m.to].Clear();
                setsMade++;
                if (queuePos < queue.Count)
                {
                    strings[m.to].AddRange(queue[queuePos++]);
                    RevealBottom(m.to);
                    res.refilled = true;
                }
            }
            return res;
        }

        public bool RevealBottom(int s)
        {
            var str = strings[s];
            if (str.Count == 0) return false;
            var b = str[str.Count - 1];
            if (!b.hidden) return false;
            b.hidden = false; str[str.Count - 1] = b;
            return true;
        }

        public bool IsWon()
        {
            foreach (var s in strings) if (s.Count > 0) return false;
            return true;
        }

        public bool HasAnyMove()
        {
            for (int s = 0; s < Count; s++)
                for (int k = 0; k < strings[s].Count; k++)
                {
                    if (!CanGrab(s, k)) continue;
                    for (int t = 0; t < Count; t++) if (CanDrop(s, k, t)) return true;
                }
            return false;
        }

        public string Key()
        {
            // canonical: strings sorted so permutations collapse to one state
            var parts = new List<string>(Count);
            var sb = new StringBuilder();
            foreach (var s in strings)
            {
                sb.Clear();
                foreach (var b in s) { sb.Append((char)('a' + b.color)); if (b.hidden) sb.Append('?'); if (b.lockNeed > 0) sb.Append('#'); }
                parts.Add(sb.ToString());
            }
            parts.Sort(string.CompareOrdinal);
            return setsMade + "|" + string.Join(",", parts);
        }

        // ---- serialisation ----
        public LevelData ToData()
        {
            var d = new LevelData { capacity = capacity, strings = new List<StringData>(), queue = new List<StringData>() };
            foreach (var s in strings) d.strings.Add(new StringData { beads = new List<Bead>(s) });
            foreach (var q in queue) d.queue.Add(new StringData { beads = new List<Bead>(q) });
            return d;
        }

        public static Board FromData(LevelData d)
        {
            var b = new Board(d.capacity);
            foreach (var s in d.strings) b.strings.Add(new List<Bead>(s.beads));
            if (d.queue != null) foreach (var q in d.queue) b.queue.Add(new List<Bead>(q.beads));
            return b;
        }
    }

    public struct MoveResult
    {
        public int completedString, completedColor, revealedString;
        public bool refilled;   // a queued chain slid onto the completed rope
    }

    [Serializable] public class StringData { public List<Bead> beads = new List<Bead>(); }

    [Serializable]
    public class LevelData
    {
        public int number;
        public bool hard;
        public int capacity;
        public int seed;
        public int par;
        public int difficulty;
        public int world;       // 0 forest, 1 ocean, 2 space (background, homes, rack, rope)
        public int families;    // goal shelf target: families that must go home
        public List<StringData> strings = new List<StringData>();
        public List<StringData> queue = new List<StringData>();   // chains that refill emptied ropes, in order
    }

    [Serializable] public class LevelPack { public List<LevelData> levels = new List<LevelData>(); }
}
