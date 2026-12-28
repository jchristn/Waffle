namespace Test.Shared.GeneratorsHard
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    /// <summary>
    /// Solves the puzzles about a cube, a sheet of paper and a board from their text alone.
    /// </summary>
    internal static class SpaceReader
    {
        private static readonly string[] _Directions = new string[] { "north", "east", "south", "west" };

        internal static string Solve(string prompt)
        {
            if (prompt.StartsWith("A cube", StringComparison.Ordinal)) return Cube(prompt);
            if (prompt.StartsWith("A sheet", StringComparison.Ordinal)) return Paper(prompt);
            return Board(prompt).Single();
        }

        private static string[] Steps(string prompt)
        {
            return prompt.Split("in this order:\n\n")[1].Split("\n\n")[0].Split('\n').Select(s => s.Substring(s.IndexOf(' ') + 1)).ToArray();
        }

        // Every symbol has the direction that it points to as numbers toward east, north and up. A move turns all of them.
        private static string Cube(string prompt)
        {
            Dictionary<string, int[]> points = new Dictionary<string, int[]>(StringComparer.Ordinal);
            string start = HardCases.One(prompt, "At the start the cube stands on (.*?)\\.\n\n");
            foreach (string place in new string[] { "on top", "at the bottom", "on the north side", "on the east side", "on the south side", "on the west side" })
                points[HardCases.One(start, "[Tt]he (\\w+) is " + place)] = Vector(place);
            int x = start[0] - 'A';
            int y = start[1] - '1';
            Dictionary<string, string> printed = new Dictionary<string, string>(StringComparer.Ordinal);
            string At(string place)
            {
                return points.Single(p => p.Value.SequenceEqual(Vector(place))).Key;
            }

            foreach (string step in Steps(prompt))
            {
                string[]? g = HardCases.Groups(step, "The cube is turned a quarter turn (clockwise|counterclockwise), seen from above\\.");
                if (g != null)
                {
                    int sign = g[0] == "clockwise" ? 1 : -1;
                    foreach (string s in points.Keys.ToList()) points[s] = new int[] { sign * points[s][1], -sign * points[s][0], points[s][2] };
                    continue;
                }
                string toward;
                int times = step.EndsWith(" twice.", StringComparison.Ordinal) ? 2 : step.EndsWith(" three times.", StringComparison.Ordinal) ? 3 : 1;
                if ((g = HardCases.Groups(step, "If the (\\w+) is (.*), the cube is tipped toward the (\\w+), otherwise toward the (\\w+)\\.")) != null) toward = At(g[1]) == g[0] ? g[2] : g[3];
                else toward = (HardCases.Groups(step, "The cube is tipped toward the (\\w+)(?: twice| three times)?\\.") ?? throw new InvalidOperationException("unknown step: " + step))[0];
                int[] way = Vector("on the " + toward + " side");
                for (int i = 0; i < times; i++)
                {
                    // Up turns to the way of the move, and the way of the move turns down.
                    foreach (string s in points.Keys.ToList())
                    {
                        int[] v = points[s];
                        int along = v[0] * way[0] + v[1] * way[1];
                        points[s] = new int[] { v[0] - along * way[0] + v[2] * way[0], v[1] - along * way[1] + v[2] * way[1], -along };
                    }
                    x += way[0];
                    y += way[1];
                    if (x < 0 || x > 4 || y < 0 || y > 4) throw new InvalidOperationException("the cube left the board");
                    printed[((char)('A' + x)).ToString() + (char)('1' + y)] = At("at the bottom");
                }
            }
            if (prompt.Contains("on top now", StringComparison.Ordinal)) return At("on top") + ", " + At("on the north side") + ", " + At("on the east side");
            return String.Join(", ", HardCases.One(prompt, "now on the squares (.*?)\\?").Replace(" and ", ", ", StringComparison.Ordinal).Split(", ").Select(s => printed[s]));
        }

        private static int[] Vector(string place)
        {
            if (place == "on top") return new int[] { 0, 0, 1 };
            if (place == "at the bottom") return new int[] { 0, 0, -1 };
            int d = Array.FindIndex(_Directions, w => place == "on the " + w + " side");
            return new int[] { d == 1 ? 1 : d == 3 ? -1 : 0, d == 0 ? 1 : d == 2 ? -1 : 0, 0 };
        }

        // Every hole goes back through the folds that came before it: a square on the side that was folded onto has a second
        // layer from the other side of the line.
        private static string Paper(string prompt)
        {
            int columns = Int32.Parse(HardCases.One(prompt, "It has (\\d+) columns"), CultureInfo.InvariantCulture);
            int rows = Int32.Parse(HardCases.One(prompt, "and (\\d+) rows"), CultureInfo.InvariantCulture);
            string[] steps = Steps(prompt);
            HashSet<string> holes = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < steps.Length - 1; i++)
            {
                string[]? hole = HardCases.Groups(steps[i], "A hole is punched through all layers at ([A-L])(\\d+)\\.");
                if (hole == null) continue;
                List<int[]> layers = new List<int[]> { new int[] { hole[0][0] - 'A' + 1, Int32.Parse(hole[1], CultureInfo.InvariantCulture) } };
                for (int j = i - 1; j >= 0; j--)
                {
                    string[]? fold = HardCases.Groups(steps[j], "The paper (.*?) the line between (?:columns|rows) (\\w+) and \\w+ is folded over (?:to the )?(\\w+)\\.");
                    if (fold == null) continue;
                    int axis = fold[2] == "left" || fold[2] == "right" ? 0 : 1;
                    int line = axis == 0 ? fold[1][0] - 'A' + 1 : Int32.Parse(fold[1], CultureInfo.InvariantCulture);
                    bool onto = fold[2] == "right" || fold[2] == "downward";
                    if ((fold[0] == "to the left of" || fold[0] == "above") != onto) throw new InvalidOperationException("a fold onto itself: " + steps[j]);
                    // The side that was folded away holds no paper afterwards.
                    if (layers.Any(l => l[axis] > line != onto)) throw new InvalidOperationException("a hole beside the paper");
                    layers.AddRange(layers.Select(l => axis == 0 ? new int[] { 2 * line + 1 - l[0], l[1] } : new int[] { l[0], 2 * line + 1 - l[1] }).ToList());
                    // Before the fold, the smaller part ended at the edge of the paper.
                    layers = layers.Where(l => Exists(steps, j, l, columns, rows)).ToList();
                }
                foreach (int[] l in layers) holes.Add(((char)('A' + l[0] - 1)).ToString() + l[1].ToString(CultureInfo.InvariantCulture));
            }
            return String.Join(", ", holes.OrderBy(h => Int32.Parse(h.Substring(1), CultureInfo.InvariantCulture)).ThenBy(h => h[0]));
        }

        // Whether paper lies on a square before a step: the earlier folds left it there, and it is on the table's part of the sheet.
        private static bool Exists(string[] steps, int before, int[] square, int columns, int rows)
        {
            int[] low = new int[] { 1, 1 };
            int[] high = new int[] { columns, rows };
            for (int j = 0; j < before; j++)
            {
                string[]? fold = HardCases.Groups(steps[j], "The paper .*? the line between (?:columns|rows) (\\w+) and \\w+ is folded over (?:to the )?(\\w+)\\.");
                if (fold == null) continue;
                int axis = fold[1] == "left" || fold[1] == "right" ? 0 : 1;
                int line = axis == 0 ? fold[0][0] - 'A' + 1 : Int32.Parse(fold[0], CultureInfo.InvariantCulture);
                if (fold[1] == "right" || fold[1] == "downward") low[axis] = line + 1;
                else high[axis] = line;
            }
            return square[0] >= low[0] && square[0] <= high[0] && square[1] >= low[1] && square[1] <= high[1];
        }

        // Every arrangement that fits, two at most, as the names row by row.
        internal static List<string> Board(string prompt)
        {
            string[] size = HardCases.Groups(prompt, "A board has (\\d+) rows with (\\d+) squares each.*")!;
            int rows = Int32.Parse(size[0], CultureInfo.InvariantCulture);
            int columns = Int32.Parse(size[1], CultureInfo.InvariantCulture);
            List<string> things = HardCases.One(prompt, "one of these things: (.*?)\\.").Split(", ").ToList();
            if (things.Count != rows * columns) throw new InvalidOperationException("not one thing for each square");
            List<string> clues = prompt.Split('\n').Where(l => l.StartsWith("- ", StringComparison.Ordinal)).Select(l => l.Substring(2)).ToList();
            List<int[]> squares = Enumerable.Range(0, rows).SelectMany(r => Enumerable.Range(0, columns).Select(c => new int[] { r, c })).ToList();
            Dictionary<string, List<int[]>> left = things.ToDictionary(t => t, t => squares, StringComparer.Ordinal);
            List<string[]> pairs = new List<string[]>();
            foreach (string clue in clues)
            {
                string[]? one = HardCases.Groups(clue, "The (\\w+) is on (one of the four corner squares|a square at the edge) of the board\\.");
                if (one == null)
                {
                    pairs.Add(Clue(clue));
                    continue;
                }
                bool corner = one[1].StartsWith("one", StringComparison.Ordinal);
                left[one[0]] = left[one[0]].Where(s =>
                {
                    bool side = s[1] == 0 || s[1] == columns - 1;
                    bool end = s[0] == 0 || s[0] == rows - 1;
                    return corner ? side && end : side || end;
                }).ToList();
            }
            List<string> found = new List<string>();
            Place(left, pairs, new HashSet<string>(StringComparer.Ordinal), found, columns);
            return found;
        }

        // The relation and the two things of a clue.
        private static string[] Clue(string clue)
        {
            string[] patterns = new string[]
            {
                "right", "The (\\w+) is on the next square to the right of the (\\w+)\\.", "below", "The (\\w+) is on the next square below the (\\w+)\\.", "corner", "The squares of the (\\w+) and the (\\w+) touch only at a corner\\.",
                "row", "The (\\w+) is in the same row as the (\\w+)\\.", "column", "The (\\w+) is in the same column as the (\\w+)\\.", "left", "The column of the (\\w+) is farther to the left than the column of the (\\w+)\\.",
                "higher", "The row of the (\\w+) is higher up than the row of the (\\w+)\\.", "apart", "The (\\w+) and the (\\w+) are neither in the same row nor in the same column\\."
            };
            for (int i = 0; i < patterns.Length; i += 2)
            {
                string[]? g = HardCases.Groups(clue, patterns[i + 1]);
                if (g != null) return new string[] { patterns[i], g[0], g[1] };
            }
            throw new InvalidOperationException("unknown clue: " + clue);
        }

        private static bool Fits(string relation, int[] a, int[] b)
        {
            int down = a[0] - b[0];
            int right = a[1] - b[1];
            return relation switch
            {
                "right" => down == 0 && right == 1,
                "below" => down == 1 && right == 0,
                "corner" => down * down == 1 && right * right == 1,
                "row" => down == 0,
                "column" => right == 0,
                "left" => right < 0,
                "higher" => down < 0,
                _ => down != 0 && right != 0
            };
        }

        // Put the thing with the fewest squares left on each of them in turn, and strike what the clues then rule out.
        private static void Place(Dictionary<string, List<int[]>> left, List<string[]> clues, HashSet<string> done, List<string> found, int columns)
        {
            if (found.Count > 1 || left.Values.Any(l => l.Count < 1)) return;
            if (done.Count == left.Count)
            {
                found.Add(String.Join(", ", left.OrderBy(l => l.Value[0][0] * columns + l.Value[0][1]).Select(l => l.Key)));
                return;
            }
            string thing = left.Where(l => !done.Contains(l.Key)).OrderBy(l => l.Value.Count).ThenBy(l => l.Key, StringComparer.Ordinal).First().Key;
            foreach (int[] square in left[thing])
            {
                Dictionary<string, List<int[]>> next = left.ToDictionary(l => l.Key, l => l.Key == thing ? new List<int[]> { square } : l.Value.Where(s => !ReferenceEquals(s, square)).ToList(), StringComparer.Ordinal);
                bool changed = true;
                while (changed && next.Values.All(l => l.Count > 0))
                {
                    changed = false;
                    foreach (string[] c in clues)
                    {
                        List<int[]> a = next[c[1]].Where(s => next[c[2]].Any(o => Fits(c[0], s, o))).ToList();
                        List<int[]> b = next[c[2]].Where(s => a.Any(o => Fits(c[0], o, s))).ToList();
                        changed |= a.Count < next[c[1]].Count || b.Count < next[c[2]].Count;
                        next[c[1]] = a;
                        next[c[2]] = b;
                    }
                }
                Place(next, clues, new HashSet<string>(done, StringComparer.Ordinal) { thing }, found, columns);
            }
        }

        // Every order of the things that fits, for boards small enough to try all of them.
        internal static int BoardOrders(string prompt)
        {
            List<string> things = HardCases.One(prompt, "one of these things: (.*?)\\.").Split(", ").ToList();
            int rows = Int32.Parse(HardCases.One(prompt, "A board has (\\d+) rows"), CultureInfo.InvariantCulture);
            int columns = things.Count / rows;
            List<string> clues = prompt.Split('\n').Where(l => l.StartsWith("- ", StringComparison.Ordinal)).Select(l => l.Substring(2)).ToList();
            List<string[]> pairs = clues.Where(c => !c.EndsWith("of the board.", StringComparison.Ordinal)).Select(Clue).ToList();
            List<string> singles = clues.Where(c => c.EndsWith("of the board.", StringComparison.Ordinal)).ToList();
            int count = 0;
            string[] order = things.ToArray();
            void Try(int at)
            {
                if (at == order.Length)
                {
                    Dictionary<string, int[]> place = Enumerable.Range(0, order.Length).ToDictionary(i => order[i], i => new int[] { i / columns, i % columns }, StringComparer.Ordinal);
                    bool ok = pairs.TrueForAll(p => Fits(p[0], place[p[1]], place[p[2]])) && singles.TrueForAll(s =>
                    {
                        int[] square = place[HardCases.One(s, "^The (\\w+) is")];
                        bool side = square[1] == 0 || square[1] == columns - 1;
                        bool end = square[0] == 0 || square[0] == rows - 1;
                        return s.Contains("corner", StringComparison.Ordinal) ? side && end : side || end;
                    });
                    if (ok) count++;
                    return;
                }
                for (int i = at; i < order.Length; i++)
                {
                    string kept = order[at];
                    order[at] = order[i];
                    order[i] = kept;
                    Try(at + 1);
                    order[i] = order[at];
                    order[at] = kept;
                }
            }

            Try(0);
            return count;
        }
    }
}
