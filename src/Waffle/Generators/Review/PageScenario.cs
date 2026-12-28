namespace Waffle.Generators.Review
{
    /// <summary>
    /// Return one page of a list: 1-based pages, a limit on the size, an empty page past the end.
    /// </summary>
    internal static class PageScenario
    {
        private const string _Python = """"
 |"""Lists of $nouns$ for the web pages."""
 |
 |
~|
+|def $fn$(items, number, size):
+|    """Page `number` of the $nouns$, counted from 1. A size above $limit$ is lowered to it."""
+guard|    if number < 1 or size < 1:
+guard|        raise ValueError("number and size start at 1")
+clamp|    size = min(size, $limit$)
+start|    start = (number - 1) * size
+end|    return items[start:start + size]
+|
+|
~|
 |def is_empty(items):
 |    """Whether there are no $nouns$."""
 |    return len(items) == 0
"""";

        private const string _TypeScript = """"
 |/** Lists of $nouns$ for the web pages. */
 |
~|
+|/** Page `number` of the $nouns$, counted from 1. A size above $limit$ is lowered to it. */
+|export function $fn$<T>(items: readonly T[], number: number, size: number): T[] {
+guard|  if (number < 1 || size < 1) {
+guard|    throw new RangeError("number and size start at 1");
+guard|  }
+clamp|  const count = Math.min(size, $limit$);
+start|  const start = (number - 1) * count;
+end|  return items.slice(start, start + count);
+|}
+|
~|
 |/** Whether there are no $nouns$. */
 |export function isEmpty<T>(items: readonly T[]): boolean {
 |  return items.length === 0;
 |}
"""";

        private const string _CSharp = """"
 |namespace Shop.$Nouns$;
 |
 |/// <summary>Lists of $nouns$ for the web pages.</summary>
 |public static class $Noun$Lists
 |{
~|
+|    /// <summary>Page of the $nouns$, counted from 1. A size above $limit$ is lowered to it.</summary>
+|    public static List<T> $fn$<T>(IReadOnlyList<T> items, int number, int size)
+|    {
+guard|        if (number < 1) throw new ArgumentOutOfRangeException(nameof(number));
+guard|        if (size < 1) throw new ArgumentOutOfRangeException(nameof(size));
+clamp|        int count = Math.Min(size, $limit$);
+start|        int start = (number - 1) * count;
+end|        return items.Skip(start).Take(count).ToList();
+|    }
+|
~|
 |    /// <summary>Whether there are no $nouns$.</summary>
 |    public static bool IsEmpty<T>(IReadOnlyList<T> items)
 |    {
 |        return items.Count == 0;
 |    }
 |}
"""";

        internal static ReviewScenario Create()
        {
            return new ReviewScenario("page",
                "Add `$sig$` to `$path$`. It returns page `number` of the $nouns$, counted from 1, with `size` $nouns$ on a page. A `size` above $limit$ is lowered to $limit$. A `number` or `size` below 1 $bad$. A page past the end is empty. Callers always pass whole numbers below 1,000,000 for both, so neither has to be checked for that.",
                "returns one page of the $nouns$, counted from 1, with at most $limit$ on a page.",
                "page of $nouns$", "$nouns$ page", "list $nouns$")
                .Number("limit", 25, 40, 50, 75, 80, 100, 120, 150, 200, 250)
                .In(new ReviewSnippet(ReviewLanguageEnum.Python, "shop/$noun$_pages.py", "$fn$(items, number, size)", _Python,
                    new ReviewDefect("first-page", "Page 1 starts at the second page, because `number` is counted from 1 and is used without subtracting 1; the first page can never be read.",
                        "off by one", "off-by-one", "number - 1", "first page", "skips", "counted from 1", "1-based", "one-based", "0-based", "zero-based", "one page too far", "second page").Edit("start", "    start = number * size"),
                    new ReviewDefect("size-limit", "A small size is raised to $limit$ and a large size is not lowered: this needs the minimum of the two, not the maximum.",
                        "max(", "min(", "raised to", "lowered", "clamp", "capped", "upper bound", "larger size", "at least $limit$", "exceed").Edit("clamp", "    size = max(size, $limit$)"),
                    new ReviewDefect("short-page", "Every page is one item short: the last item of the page is left out.",
                        "off by one", "off-by-one", "size - 1", "count - 1", "last item", "one item short", "one too few", "one item too few", "one fewer", "drops one", "missing item").Edit("end", "    return items[start:start + size - 1]")))
                .In(new ReviewSnippet(ReviewLanguageEnum.TypeScript, "src/$nouns$/pages.ts", "$fn$(items, number, size)", _TypeScript,
                    new ReviewDefect("first-page", "Page 1 starts at the second page, because `number` is counted from 1 and is used without subtracting 1; the first page can never be read.",
                        "off by one", "off-by-one", "number - 1", "first page", "skips", "counted from 1", "1-based", "one-based", "0-based", "zero-based", "one page too far", "second page").Edit("start", "  const start = number * count;"),
                    new ReviewDefect("size-limit", "A small size is raised to $limit$ and a large size is not lowered: this needs the minimum of the two, not the maximum.",
                        "max(", "min(", "raised to", "lowered", "clamp", "capped", "upper bound", "larger size", "at least $limit$", "exceed").Edit("clamp", "  const count = Math.max(size, $limit$);"),
                    new ReviewDefect("short-page", "Every page is one item short: the last item of the page is left out.",
                        "off by one", "off-by-one", "size - 1", "count - 1", "last item", "one item short", "one too few", "one item too few", "one fewer", "drops one", "missing item").Edit("end", "  return items.slice(start, start + count - 1);")))
                .In(new ReviewSnippet(ReviewLanguageEnum.CSharp, "src/$Nouns$/$Noun$Lists.cs", "$fn$(items, number, size)", _CSharp,
                    new ReviewDefect("first-page", "Page 1 starts at the second page, because `number` is counted from 1 and is used without subtracting 1; the first page can never be read.",
                        "off by one", "off-by-one", "number - 1", "first page", "skips", "counted from 1", "1-based", "one-based", "0-based", "zero-based", "one page too far", "second page").Edit("start", "        int start = number * count;"),
                    new ReviewDefect("size-limit", "A small size is raised to $limit$ and a large size is not lowered: this needs the minimum of the two, not the maximum.",
                        "max(", "min(", "raised to", "lowered", "clamp", "capped", "upper bound", "larger size", "at least $limit$", "exceed").Edit("clamp", "        int count = Math.Max(size, $limit$);"),
                    new ReviewDefect("short-page", "Every page is one item short: the last item of the page is left out.",
                        "off by one", "off-by-one", "size - 1", "count - 1", "last item", "one item short", "one too few", "one item too few", "one fewer", "drops one", "missing item").Edit("end", "        return items.Skip(start).Take(count - 1).ToList();")));
        }
    }
}
