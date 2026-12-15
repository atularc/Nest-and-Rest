using System.Collections.Generic;

namespace AnimalHomes
{
    /// <summary>
    /// Depth-first solver from the design doc. Skips hidden beads, never splits a same-colour run,
    /// tries completing moves first, then matching moves, then moves to empty strings; stores visited
    /// states. Limits: depth 90, 40,000 nodes. Uses true colours of hidden beads only once revealed.
    /// </summary>
    public class Solver
    {
        public const int MaxDepth = 90, MaxNodes = 40000;

        public int nodes, deadEnds;
        readonly HashSet<string> visited = new HashSet<string>();
        readonly List<Move> path = new List<Move>();

        public List<Move> Solve(Board start)
        {
            nodes = 0; deadEnds = 0; visited.Clear(); path.Clear();
            return Dfs(start.Clone(), 0) ? new List<Move>(path) : null;
        }

        bool Dfs(Board b, int depth)
        {
            if (b.IsWon()) return true;
            if (depth >= MaxDepth || ++nodes > MaxNodes) return false;
            if (!visited.Add(b.Key())) return false;

            var moves = OrderedMoves(b);
            if (moves.Count == 0) { deadEnds++; return false; }
            foreach (var m in moves)
            {
                var nb = b.Clone();
                nb.Apply(m);
                path.Add(m);
                if (Dfs(nb, depth + 1)) return true;
                path.RemoveAt(path.Count - 1);
                if (nodes > MaxNodes) return false;
            }
            deadEnds++;
            return false;
        }

        public static List<Move> OrderedMoves(Board b)
        {
            var complete = new List<Move>(); var match = new List<Move>(); var empty = new List<Move>();
            for (int s = 0; s < b.Count; s++)
            {
                var str = b.strings[s];
                if (str.Count == 0) continue;
                // run starts only: never split a same-colour run
                for (int k = str.Count - 1; k >= 0; k--)
                {
                    if (k > 0 && str[k - 1].color == str[k].color && !str[k - 1].hidden) continue;
                    if (!b.CanGrab(s, k)) break;
                    bool emptyUsed = false;
                    for (int t = 0; t < b.Count; t++)
                    {
                        if (!b.CanDrop(s, k, t)) continue;
                        var tgt = b.strings[t];
                        var m = new Move(s, k, t);
                        if (tgt.Count == 0)
                        {
                            if (k == 0 || emptyUsed) continue; // moving a whole string to an empty one is pointless
                            emptyUsed = true;
                            empty.Add(m);
                        }
                        else if (tgt.Count + str.Count - k == b.capacity && IsMono(str, k) && tgt[0].color == str[k].color && IsMono(tgt, 0))
                            complete.Add(m);
                        else match.Add(m);
                    }
                }
            }
            complete.AddRange(match); complete.AddRange(empty);
            return complete;
        }

        static bool IsMono(List<Bead> s, int from)
        {
            for (int i = from + 1; i < s.Count; i++) if (s[i].color != s[from].color) return false;
            return true;
        }

        public Move Hint(Board b)
        {
            var sol = Solve(b);
            return sol != null && sol.Count > 0 ? sol[0] : Move.None;
        }
    }
}
