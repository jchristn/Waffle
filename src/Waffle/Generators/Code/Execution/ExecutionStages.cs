namespace Waffle.Generators.Code.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// Functions from a list of whole numbers to another one, with seeded numbers in them. A program calls several in a
    /// row. They use only what Python and the script interpreter do alike.
    /// </summary>
    internal static class ExecutionStages
    {
        // A capital letter between bars stands for a number, drawn from the range behind the source.
        private static readonly string[][] _Stages = new string[][]
        {
            new string[]
            {
                "state = |A|\nout = []\nfor x in xs:\n    if (x + state) % |B| == 0:\n        state = state * 2 % |C|\n        out.append(state)\n    elif x > state:\n        out.append(x - state)\n        state += 1\n    else:\n        out.append(x)\n        state = (state + x) % |C|\nreturn out", "2-9", "3-5", "11-19"
            },
            new string[]
            {
                "stack = []\nfor x in xs:\n    while stack and stack[-1] > x:\n        x = (x + stack.pop()) % |A|\n    stack.append(x)\nreturn stack + [len(stack)]", "17-31"
            },
            new string[]
            {
                "ys = xs[:]\ni = 0\nwhile i + |A| < len(ys):\n    if ys[i] < ys[i + |A|]:\n        ys[i], ys[i + |A|] = ys[i + |A|], ys[i] + |B|\n        i += 1\n    else:\n        i += 2\nreturn ys", "1-2", "1-4"
            },
            new string[]
            {
                "groups = {}\nfor i, x in enumerate(xs):\n    groups.setdefault(x % |A|, []).append(x + i)\nout = []\nfor key in sorted(groups, reverse=True):\n    out.extend(groups[key][::-1])\n    if len(groups[key]) > 1:\n        out.append(key)\nreturn out", "3-4"
            },
            new string[]
            {
                "ys = list(xs)\nfor step in range(|A|):\n    x = ys.pop(step * |B| % len(ys))\n    ys.insert((x + step) % (len(ys) + 1), (x * |C| + step) % |D|)\nreturn ys", "3-5", "2-3", "2-4", "19-37"
            },
            new string[]
            {
                "def go(lo, hi):\n    if hi - lo < 2:\n        return xs[lo:hi]\n    mid = (lo + hi) // 2\n    left = go(lo, mid)\n    right = go(mid, hi)\n    if sum(left) % |A| > sum(right) % |A|:\n        return right + left\n    return left + [x + |B| for x in right]\nreturn go(0, len(xs))", "3-7", "1-3"
            },
            new string[]
            {
                "queue = xs[:]\nout = []\nwhile queue:\n    x = queue.pop(0)\n    if x % |A| == 0 and x > 0:\n        queue.append(x // |A|)\n        queue.append(x - 1)\n    else:\n        out.append(x)\nreturn out", "3-5"
            },
            new string[]
            {
                "out = [xs[0]]\nfor a, b in zip(xs, xs[1:]):\n    if a < b:\n        out.append(b - a)\n    elif a == b:\n        out[-1] += |A|\n    else:\n        out.append((out[-1] + a) % (b + 1))\nreturn out", "2-9"
            },
            new string[]
            {
                "seen = {}\nfor x in xs:\n    x = x % |A|\n    while x in seen:\n        seen[x] += 1\n        x = (x + seen[x]) % |A|\n    seen[x] = 1\nreturn [k * |B| + v for k, v in seen.items()]", "17-29", "2-3"
            }
        };

        internal static int Count
        {
            get { return _Stages.Length; }
        }

        internal static string Source(SeededRandom random, int index, string name)
        {
            string[] stage = _Stages[index];
            string body = stage[0];
            for (int i = 1; i < stage.Length; i++)
            {
                int[] range = stage[i].Split('-').Select(n => Int32.Parse(n, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                body = body.Replace("|" + "ABCD"[i - 1] + "|", CaseKit.I(random.Range(range[0], range[1])), StringComparison.Ordinal);
            }
            return "def " + name + "(xs):\n" + String.Join("\n", body.Split('\n').Select(l => "    " + l));
        }
    }
}
