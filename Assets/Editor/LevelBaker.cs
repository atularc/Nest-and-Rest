using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace AnimalHomes.EditorTools
{
    /// <summary>
    /// Bakes the first 30 levels: many seeded candidates per slot, each solver-checked, then picked by
    /// difficulty score (hard slots take the hardest, breathers the easiest, others the middle).
    /// Also runs the rule tests from the design doc.
    /// </summary>
    public static class LevelBaker
    {
        public const string PackPath = "Assets/Data/levels.json";

        [MenuItem("Animal Homes/Bake First 30 Levels")]
        public static void Bake()
        {
            var pack = new LevelPack();
            var sw = Stopwatch.StartNew();
            for (int n = 1; n <= 30; n++)
            {
                var spec = LevelGenerator.SpecFor(n);
                var cands = new List<(LevelData d, int score)>();
                while (true)
                {
                    for (int k = 0; k < 400 && cands.Count < 24; k++)
                    {
                        var d = LevelGenerator.TryBuild(n, spec, 7777 + n * 1000 + k, out int score);
                        if (d != null) cands.Add((d, score));
                    }
                    if (cands.Count > 0 || spec.extra == 0) break;
                    spec.extra--;     // par over 40: fewer queued families
                }
                if (cands.Count == 0) { Debug.LogError($"Level {n}: no solvable candidate"); continue; }
                cands.Sort((a, b) => a.score.CompareTo(b.score));
                int pick = spec.hard ? (int)(cands.Count * 0.75f) : (n > 5 && (n - 1) % 5 == 0) ? 0 : cands.Count / 2;
                if (n <= 2) pick = 0;
                pack.levels.Add(cands[pick].d);
            }
            Directory.CreateDirectory("Assets/Data");
            File.WriteAllText(PackPath, JsonUtility.ToJson(pack, false));
            AssetDatabase.ImportAsset(PackPath);
            var sb = new System.Text.StringBuilder("Baked levels (n: colours/cap/strings par score):\n");
            foreach (var l in pack.levels) sb.AppendLine($"{l.number}{(l.hard ? " HARD" : "")}: w{l.world} {l.strings.Count} ropes +{l.queue.Count} queued = {l.families} families, cap {l.capacity} par {l.par} score {l.difficulty}");
            Debug.Log(sb.ToString() + $"in {sw.ElapsedMilliseconds} ms");
        }

        // ------------------------------------------------------------------ rule tests
        [MenuItem("Animal Homes/Run Rule Tests")]
        public static void RunTests()
        {
            int fails = 0;
            void Check(bool ok, string name) { if (!ok) { fails++; Debug.LogError("FAIL " + name); } else Debug.Log("ok   " + name); }
            Board B(int cap, params int[][] s)
            {
                var b = new Board(cap);
                foreach (var str in s) { var l = new List<Bead>(); foreach (var c in str) l.Add(new Bead(c)); b.strings.Add(l); }
                return b;
            }

            // 1. group = bead and everything below it, may be mixed
            var b1 = B(4, new[] { 0, 1, 2 }, new int[0]);
            Check(b1.CanGrab(0, 0) && b1.GroupSize(0, 0) == 3, "rule1 group lifts bead and all below (mixed)");
            // 2. drop on empty
            Check(b1.CanDrop(0, 1, 1), "rule2 drop on empty string");
            // 3. drop on matching bottom colour
            var b3 = B(4, new[] { 0, 1 }, new[] { 2, 1 }, new[] { 2, 0 });
            Check(b3.CanDrop(0, 1, 1), "rule3 match bottom colour");
            Check(!b3.CanDrop(0, 1, 2), "rule3 reject non-matching bottom");
            // 4. all or nothing
            var b4 = B(4, new[] { 0, 1, 1, 1 }, new[] { 2, 3, 1 });
            Check(!b4.CanDrop(0, 1, 1), "rule4 whole group must fit");
            Check(b4.CanDrop(0, 3, 1), "rule4 single fits");
            // 5. completion only full + one colour, string then empty
            var b5 = B(3, new[] { 0, 0 }, new[] { 1, 0 });
            var r5 = b5.Apply(new Move(1, 1, 0));
            Check(r5.completedString == 0 && b5.strings[0].Count == 0 && b5.setsMade == 1, "rule5 full single colour completes and empties");
            var b5b = B(3, new[] { 1, 0 }, new[] { 0 });
            var r5b = b5b.Apply(new Move(1, 0, 0));
            Check(r5b.completedString < 0, "rule5 full mixed does not complete");
            // 6. win / stuck
            var b6 = B(2, new[] { 0 }, new[] { 0 });
            b6.Apply(new Move(1, 0, 0));
            Check(b6.IsWon(), "rule6 win when every string empty");
            var b6b = B(2, new[] { 0, 1 }, new[] { 1, 0 });
            Check(!b6b.HasAnyMove(), "rule6 stuck when no legal move");
            // refill (reference video): completing a rope slides the next queued chain onto it
            var bq = new Board(2);
            bq.strings.Add(new List<Bead> { new Bead(0) }); bq.strings.Add(new List<Bead> { new Bead(0) });
            bq.queue.Add(new List<Bead> { new Bead(1), new Bead(1) });
            var rq = bq.Apply(new Move(0, 0, 1));
            Check(rq.completedString == 1 && rq.refilled && bq.strings[1].Count == 2 && bq.strings[1][0].color == 1, "refill puts the next chain on the completed rope");
            Check(!bq.IsWon(), "not won while a refilled chain remains");

            // mystery
            var bm = B(4, new[] { 0, 1 }, new int[0]);
            var mb = bm.strings[0][0]; mb.hidden = true; bm.strings[0][0] = mb;
            Check(!bm.CanGrab(0, 0), "mystery cannot be grabbed");
            var rm = bm.Apply(new Move(0, 1, 1));
            Check(rm.revealedString == 0 && !bm.strings[0][0].hidden, "mystery revealed when it becomes the bottom bead");
            // locked
            var bl = B(4, new[] { 0 }, new int[0]);
            var lb = bl.strings[0][0]; lb.lockNeed = 1; bl.strings[0][0] = lb;
            Check(!bl.CanGrab(0, 0), "locked bead cannot be grabbed");
            bl.setsMade = 1;
            Check(bl.CanGrab(0, 0), "locked bead free after N bracelets");

            // solver on baked levels + 10 daily seeds
            var pack = File.Exists(PackPath) ? JsonUtility.FromJson<LevelPack>(File.ReadAllText(PackPath)) : null;
            var solver = new Solver();
            if (pack != null)
                foreach (var l in pack.levels)
                {
                    var sw = Stopwatch.StartNew();
                    var sol = solver.Solve(Board.FromData(l));
                    Check(sol != null && sol.Count <= 40, $"level {l.number} solvable (par {sol?.Count}, {sw.ElapsedMilliseconds} ms)");
                }
            for (int d = 0; d < 10; d++)
            {
                var day = new System.DateTime(2026, 12, 14).AddDays(d);
                var l = LevelGenerator.Daily(day);
                Check(solver.Solve(Board.FromData(l)) != null, $"daily {day:yyyy-MM-dd} solvable");
            }
            for (int n = 31; n <= 40; n++)
                Check(solver.Solve(Board.FromData(LevelGenerator.Generate(n))) != null, $"generated level {n} solvable");

            Debug.Log(fails == 0 ? "ALL RULE TESTS PASSED" : $"{fails} RULE TESTS FAILED");
            if (Application.isBatchMode && fails > 0) EditorApplication.Exit(1);
        }
    }
}
