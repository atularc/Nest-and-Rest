using System.Collections.Generic;

namespace AnimalHomes
{
    public struct LevelSpec
    {
        public int species, capacity, empty;
        public float sleeping;  // share of non-bottom animals that are asleep (hidden)
        public int tangled;     // tangled animals in the level
        public int world;       // 0 forest, 1 ocean, 2 space, 3 = mixed (76+)
        public int extra;       // queued families beyond the visible ropes (refill, as in the reference video)
        public bool hard;
    }

    /// <summary>Seeded level generator; every level is checked by the solver before it is used.</summary>
    public static class LevelGenerator
    {
        public const int LevelsPerWorld = 25;

        public static bool IsHard(int n) => n >= 5 && n % 5 == 0;
        static bool IsBreather(int n) => n > 5 && (n - 1) % 5 == 0;

        /// <summary>World shown for level n: 1-25 forest, 26-50 ocean, 51-75 space, then the three in turn.</summary>
        public static int WorldFor(int n) => n <= 75 ? (System.Math.Max(1, n) - 1) / LevelsPerWorld : (n - 76) / 5 % 3;

        /// <summary>Difficulty table from the design doc ("Levels, difficulty and solver").</summary>
        public static LevelSpec SpecFor(int n)
        {
            var s = new LevelSpec { capacity = 4, empty = 2, world = n <= 75 ? WorldFor(n) : 3 };
            if (n <= 2) s.species = 3;
            else if (n <= 10) { s.species = 4; s.sleeping = 0.3f; }
            else if (n <= 25) { s.species = 5; s.capacity = 5; s.sleeping = 0.3f; }
            else if (n <= 50) { s.species = n <= 37 ? 5 : 6; s.capacity = 5; s.sleeping = 0.3f; }
            else if (n <= 75) { s.species = n <= 62 ? 6 : 7; s.capacity = 5; s.empty = 1; s.sleeping = 0.3f; }
            else { s.species = 7; s.capacity = 5; s.empty = 1; s.sleeping = 0.35f; }
            s.hard = IsHard(n);
            if (n >= 11 && n <= 50) s.empty = s.hard ? 1 : 2;
            if (n >= 15) s.tangled = s.hard ? 2 : 1;
            if (s.hard) s.sleeping = 0.4f;
            if (IsBreather(n)) { s.species = System.Math.Max(3, s.species - 1); s.sleeping *= 0.5f; s.tangled = 0; s.empty = System.Math.Max(s.empty, 2); }
            if (n <= 2) s.sleeping = 0;
            // goal shelf: families to bring home = visible + queued (reference: level 30 shows 0/10)
            s.extra = n <= 5 ? 0 : n <= 10 ? 1 : n <= 25 ? 2 : n <= 50 ? 3 : 4;
            if (s.hard) s.extra += 1;
            if (IsBreather(n)) s.extra = System.Math.Max(0, s.extra - 2);
            s.extra = System.Math.Min(s.extra, 10 - s.species);
            return s;
        }

        /// <summary>Picks species from the world so no two share a main colour (doc: species rule).</summary>
        static List<int> PickSpecies(int world, int count, System.Random rng)
        {
            var pool = new List<int>();
            if (world >= 3) for (int i = 0; i < Species.Count; i++) pool.Add(i);
            else for (int i = 0; i < Species.PerWorld; i++) pool.Add(world * Species.PerWorld + i);
            Shuffle(pool, rng);
            var tones = new HashSet<string>();
            var picked = new List<int>();
            foreach (var id in pool)
            {
                if (picked.Count == count) break;
                if (tones.Add(Species.Tone[id])) picked.Add(id);
            }
            return picked.Count == count ? picked : null;
        }

        /// <summary>Builds one candidate; returns null if the solver cannot clear it within limits.</summary>
        public static LevelData TryBuild(int number, LevelSpec spec, int seed, out int score)
        {
            score = 0;
            var rng = new System.Random(seed);
            var cols = PickSpecies(spec.world, spec.species, rng);
            if (cols == null) return null;

            // every family is `capacity` animals of one species; queued families reuse the level's species
            var pool = new List<int>();
            int families = cols.Count + spec.extra;
            for (int f = 0; f < families; f++) for (int i = 0; i < spec.capacity; i++) pool.Add(cols[f % cols.Count]);
            Shuffle(pool, rng);

            var b = new Board(spec.capacity);
            int idx = 0;
            for (int s = 0; s < cols.Count; s++)
            {
                var str = new List<Bead>();
                for (int i = 0; i < spec.capacity; i++) str.Add(new Bead(pool[idx++]));
                b.strings.Add(str);
            }
            for (int e = 0; e < spec.empty; e++) b.strings.Add(new List<Bead>());
            for (int q = 0; q < spec.extra; q++)
            {
                var chain = new List<Bead>();
                for (int i = 0; i < spec.capacity; i++) chain.Add(new Bead(pool[idx++]));
                b.queue.Add(chain);
            }

            for (int s = 0; s < cols.Count; s++) if (b.IsComplete(s)) return null;
            foreach (var chain in b.queue)                       // a refill must never arrive already sorted
            {
                bool same = true;
                for (int i = 1; i < chain.Count; i++) if (chain[i].color != chain[0].color) same = false;
                if (same) return null;
            }

            int sleepCount = 0;
            if (spec.sleeping > 0)
                for (int s = 0; s < cols.Count; s++)
                    for (int i = 0; i < spec.capacity - 1; i++)
                        if (rng.NextDouble() < spec.sleeping)
                        {
                            var bd = b.strings[s][i]; bd.hidden = true; b.strings[s][i] = bd; sleepCount++;
                        }
            if (spec.sleeping > 0)
                foreach (var chain in b.queue)
                    for (int i = 0; i < chain.Count - 1; i++)
                        if (rng.NextDouble() < spec.sleeping * 0.6f) { var bd = chain[i]; bd.hidden = true; chain[i] = bd; sleepCount++; }
            for (int l = 0; l < spec.tangled; l++)
            {
                int s = rng.Next(cols.Count), i = rng.Next(spec.capacity - 1);
                var bd = b.strings[s][i];
                if (bd.hidden || bd.lockNeed > 0) continue;
                bd.lockNeed = 1 + rng.Next(System.Math.Max(1, cols.Count / 2));
                b.strings[s][i] = bd;
            }

            var solver = new Solver();
            var sol = solver.Solve(b);
            if (sol == null || sol.Count > 40 || sol.Count < families) return null;

            score = sol.Count + 3 * solver.deadEnds + 2 * sleepCount;
            var d = b.ToData();
            d.number = number; d.hard = spec.hard; d.seed = seed; d.par = sol.Count; d.difficulty = score;
            d.world = spec.world >= 3 ? WorldFor(number) : spec.world;
            d.families = families;
            return d;
        }

        /// <summary>Deterministic level N for every player: tries seeds N*1000+k in order.</summary>
        public static LevelData Generate(int number, int baseSeed = 0, LevelSpec? overrideSpec = null)
        {
            var spec = overrideSpec ?? SpecFor(number);
            for (int k = 0; k < 400; k++)
            {
                var d = TryBuild(number, spec, baseSeed + number * 1000 + k, out _);
                if (d != null) return d;
            }
            for (int k = 0; k < 300 && spec.extra > 0; k++)          // too long at par: fewer queued families
            {
                if (k % 100 == 99) spec.extra--;
                var d = TryBuild(number, spec, baseSeed + number * 1000 + 400 + k, out _);
                if (d != null) return d;
            }
            spec.sleeping = 0; spec.tangled = 0; spec.empty += 1; spec.extra = 0;
            for (int k = 0; ; k++)
            {
                var d = TryBuild(number, spec, baseSeed + number * 1000 + 500 + k, out _);
                if (d != null) return d;
            }
        }

        /// <summary>One fixed-seed hard level per day, same for everyone.</summary>
        public static LevelData Daily(System.DateTime date)
        {
            int seed = date.Year * 10000 + date.Month * 100 + date.Day;
            var spec = SpecFor(20); spec.hard = true; spec.empty = 1; spec.sleeping = 0.35f;
            spec.world = seed % 3;
            var d = Generate(0, seed * 7, spec);
            d.hard = true;
            return d;
        }

        static void Shuffle<T>(List<T> l, System.Random r)
        {
            for (int i = l.Count - 1; i > 0; i--) { int j = r.Next(i + 1); (l[i], l[j]) = (l[j], l[i]); }
        }
    }
}
