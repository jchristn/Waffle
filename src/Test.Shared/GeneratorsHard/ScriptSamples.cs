namespace Test.Shared.GeneratorsHard
{
    using System.Collections.Generic;

    /// <summary>
    /// Functions, their arguments as JSON, and what CPython 3.14 returns for them.
    /// </summary>
    internal static class ScriptSamples
    {
        internal static readonly IReadOnlyList<string[]> All = new List<string[]>
        {
            new string[] { "def f():\n    return [7//2,-7//2,7//-2,-7%3,7%-3,7%3,2**10,-2**2,5-3-1,2**3**2]", "[]", "[3, -4, -4, 2, -2, 1, 1024, -4, 1, 512]" },
            new string[] { "def f():\n    return [7/2, 6/3, 1.5*2, 0.1+0.2, 7.5//2, -7.5%2, 1e3, float('inf'), round(2.5), round(3.5), round(2.675,2)]", "[]", "[3.5, 2.0, 3.0, 0.30000000000000004, 3.0, 0.5, 1000.0, inf, 2, 4, 2.67]" },
            new string[] { "def f():\n    return [True+1, True==1, 1==1.0, not [], bool(''), bool([0]), 1<2<3, 1<3<2, None is None, 3 and 0, 0 or 'a']", "[]", "[2, True, True, True, False, True, True, False, True, 0, 'a']" },
            new string[] { "def f():\n    return [x for x in range(10,0,-3)], list(range(3)), len(range(0,10,3)), 6 in range(0,10,3), 7 in range(0,10,3)", "[]", "([10, 7, 4, 1], [0, 1, 2], 4, True, False)" },
            new string[] { "def f(x):\n    return [x[::-1], x[1:4], x[-2:], x[:-2], x[::2], x[5:2:-1], x[-1], x[10:], x[-100:2], x[::-2]]", "[[1, 2, 3, 4, 5, 6]]", "[[6, 5, 4, 3, 2, 1], [2, 3, 4], [5, 6], [1, 2, 3, 4], [1, 3, 5], [6, 5, 4], 6, [], [1, 2], [6, 4, 2]]" },
            new string[] { "def f(x):\n    x[1:3] = [9]\n    x[len(x):] = [7,8]\n    del x[0]\n    x.insert(-1, 5)\n    x.insert(100, 6)\n    return x", "[[1, 2, 3, 4]]", "[9, 4, 7, 5, 8, 6]" },
            new string[] { "def f(x):\n    return [x.upper(), x.split(), x.split('b'), x.replace('a','--'), x.find('b'), x.count('a'), x.strip('a '), x[::-1], x.title() if False else x.capitalize(), x.partition('b')]", "[\"a b ab a\"]", "['A B AB A', ['a', 'b', 'ab', 'a'], ['a ', ' a', ' a'], '-- b --b --', 2, 3, 'b ab', 'a ba b a', 'A b ab a', ('a ', 'b', ' ab a')]" },
            new string[] { "def f(x):\n    return ['-'.join(sorted(x)), sorted(x, reverse=True), sorted(x, key=lambda c: (-ord(c), c)), max(x), min(x), x.isalpha(), x.swapcase()]", "[\"hello\"]", "['e-h-l-l-o', ['o', 'l', 'l', 'h', 'e'], ['o', 'l', 'l', 'h', 'e'], 'o', 'e', True, 'HELLO']" },
            new string[] { "def f(x):\n    d = {}\n    for c in x:\n        d[c] = d.get(c, 0) + 1\n    return [d, sorted(d.items(), key=lambda p: (-p[1], p[0])), max(d, key=d.get), list(d), d.pop('l'), 'l' in d, len(d)]", "[\"hello\"]", "[{'h': 1, 'e': 1, 'o': 1}, [('l', 2), ('e', 1), ('h', 1), ('o', 1)], 'l', ['h', 'e', 'l', 'o'], 2, False, 3]" },
            new string[] { "def f(x):\n    a, *b = x\n    *c, d = x\n    e, *f, g = x\n    return [a,b,c,d,e,f,g,[*b,*c],(*b,1)]", "[[1, 2, 3, 4]]", "[1, [2, 3, 4], [1, 2, 3], 4, 1, [2, 3], 4, [2, 3, 4, 1, 2, 3], (2, 3, 4, 1)]" },
            new string[] { "def f(x):\n    return [list(zip(*x)), [list(r) for r in zip(*x)], sum(x, []), max(*x[0]), [sum(r) for r in x], [a for r in x for a in r if a % 2]]", "[[[1, 2, 3], [4, 5, 6]]]", "[[(1, 4), (2, 5), (3, 6)], [[1, 4], [2, 5], [3, 6]], [1, 2, 3, 4, 5, 6], 3, [6, 15], [1, 3, 5]]" },
            new string[] { "def f(x):\n    n = 0\n    while (n := n + 1) < 5:\n        if n == 3:\n            continue\n        x.append(n)\n    else:\n        x.append('done')\n    return x", "[[]]", "[1, 2, 4, 'done']" },
            new string[] { "def f(x):\n    for i in x:\n        if i > 2:\n            break\n    else:\n        i = -1\n    return i", "[[1, 2]]", "-1" },
            new string[] { "def f(x):\n    def g(n, memo={}):\n        if n < 2: return n\n        if n in memo: return memo[n]\n        memo[n] = g(n-1) + g(n-2)\n        return memo[n]\n    return g(x)", "[50]", "12586269025" },
            new string[] { "def f():\n    c = 0\n    def g():\n        nonlocal c\n        c += 1\n        return c\n    g(); g()\n    return [c, g()]", "[]", "[2, 3]" },
            new string[] { "def f():\n    s = {3,1,2}\n    s.add(2); s.discard(9); s |= {5}\n    return [sorted(s), sorted(s & {1,5}), sorted(s - {1}), sorted(s ^ {1,9}), {1} <= s, s.issuperset({1,2}), s == {1,2,3,5}]", "[]", "[[1, 2, 3, 5], [1, 5], [2, 3, 5], [2, 3, 5, 9], True, True, True]" },
            new string[] { "def f(x):\n    return [next((i for i in x if i > 1), None), next((i for i in x if i > 5), None), isinstance(x, list), isinstance(1, (int, str)), isinstance('a', int), sorted(['b','A'], key=str.lower), list(map(str, x)), list(filter(None, [0,1,2]))]", "[[1, 2, 3]]", "[2, None, True, True, False, ['A', 'b'], ['1', '2', '3'], [1, 2]]" },
            new string[] { "def f(x):\n    return [str(x), repr('a'), str(1.0), str(None), str((1,)), int('12'), int(' -7 '), int('ff',16), int(3.9), int(-3.9), bin(5), '7'.zfill(3), '-7'.zfill(4), ord('a'), chr(98)]", "[[1, \"a\", true, null, {\"k\": 1.5}]]", "[\"[1, 'a', True, None, {'k': 1.5}]\", \"'a'\", '1.0', 'None', '(1,)', 12, -7, 255, 3, -3, '0b101', '007', '-007', 97, 'b']" },
            new string[] { "def f():\n    return [divmod(-7,2), pow(3,100,7), abs(-3), abs(-2.5), sum([1,2.5]), any([0,1]), all([]), (5).bit_length(), 5 & 3, 5 | 3, 5 ^ 3, ~5, 1 << 4, 17 >> 2]", "[]", "[(-4, 1), 4, 3, 2.5, 3.5, True, True, 3, 1, 7, 6, -6, 16, 4]" },
            new string[] { "def f():\n    return [(1,2)<(1,3), [1,2]<[1,2,0], 'a'<'b', (1,2)==(1,2), [1]==[1], [1]!=(1,), (1,2)+(3,), [0]*3, 'ab'*2, 'b' in 'abc', 2 not in [1,3]]", "[]", "[True, True, True, True, True, True, (1, 2, 3), [0, 0, 0], 'abab', True, True]" },
            new string[] { "def f():\n    a = b = [1]\n    a += [2]\n    c = a + [3]\n    a = a + [4]\n    return [a, b, c]", "[]", "[[1, 2, 4], [1, 2], [1, 2, 3]]" },
            new string[] { "def f():\n    g = [[0]*2 for _ in range(2)]\n    g[1][0] = 5\n    g[0][1] += 2\n    h = [r[:] for r in g]\n    h[0][0] = 9\n    g[0], g[1] = g[1], g[0]\n    return [g, h]", "[]", "[[[5, 0], [0, 2]], [[9, 2], [5, 0]]]" },
            new string[] { "def f(x):\n    return {k: v for k, v in sorted(x.items())}, {}, dict([(1,2)]), dict.fromkeys('ab', 0), list(reversed([1,2])), list(enumerate('ab', 1))", "[{\"b\": 1, \"a\": 2}]", "({'a': 2, 'b': 1}, {}, {1: 2}, {'a': 0, 'b': 0}, [2, 1], [(1, 'a'), (2, 'b')])" },
            new string[] { "def f(x):\n    x.sort(key=lambda p: p[1], reverse=True)\n    return x", "[[[\"a\", 1], [\"b\", 2], [\"c\", 1], [\"d\", 2]]]", "[['b', 2], ['d', 2], ['a', 1], ['c', 1]]" },
            new string[] { "def f(x):\n    best = float('inf')\n    for v in x: best = min(best, v)\n    return best", "[[3, 2]]", "2" },
            new string[] { "def f(x):\n    \"\"\"doc\"\"\"\n    r: list[int] = []\n    if x == 1: r.append(1)\n    elif x == 2:\n        r.append(2)  # two\n    else: pass\n    return r if r else [0]", "[2]", "[2]" },
            new string[] { "def f(x):\n    i = 0\n    r = ''\n    while i < len(x):\n        j = i\n        while j < len(x) and x[j].isdigit(): j += 1\n        if j > i:\n            r += str(int(x[i:j]) * 2)\n            i = j\n        else:\n            r += x[i]\n            i += 1\n    return r", "[\"a12b3\"]", "'a24b6'" },
            new string[] { "def f(x):\n    return [round(x), round(x, 1), x // 1, int(x), str(x), x.is_integer(), min(x, 3), max([x], default=0), max([], default=-1)]", "[2.25]", "[2, 2.2, 2.0, 2, '2.25', False, 2.25, 2.25, -1]" }
        };
    }
}
