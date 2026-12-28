namespace Waffle.Generators.Review
{
    /// <summary>
    /// A reservation of several lines, with a store in another file that can reserve fewer pieces than it is asked for.
    /// </summary>
    internal static class ReserveScenario
    {
        private const string _Python = """"
 |"""Reserves stock for a whole $noun$."""
 |
 |
~|
 |def pieces($noun$):
 |    """How many pieces all lines have together."""
 |    return sum(line.count for line in $noun$.lines)
+|
+|
+|def $fn$(store, $noun$):
+|    """Reserve every line of the $noun$ in full, or nothing at all. Returns whether it worked."""
+|    done = []
+|    for line in $noun$.lines:
+|        got = store.reserve(line.sku, line.count)
+|        done.append((line, got))
+check|        if got < line.count:
+|            for earlier, amount in done:
+undo|                store.release(earlier.sku, amount)
+|            return False
+|    return True
"""";

        private const string _PythonShown = """"
 |"""The stock of the shop."""
 |
 |
 |class StockStore:
 |    """Free pieces of each article."""
 |
 |    def __init__(self, free):
 |        self._free = dict(free)
 |
 |    def reserve(self, sku, count):
 |        """Take up to `count` pieces and return how many were taken. When fewer are free, it takes those."""
 |        taken = min(count, self._free.get(sku, 0))
 |        self._free[sku] = self._free.get(sku, 0) - taken
 |        return taken
 |
 |    def release(self, sku, count):
 |        """Make `count` pieces free again. It does not check how many were taken."""
 |        self._free[sku] = self._free.get(sku, 0) + count
"""";

        private const string _TypeScript = """"
 |import { StockStore } from "./stockStore";
 |
 |/** One article of a $noun$. */
 |export interface Line {
 |  sku: string;
 |  count: number;
 |}
 |
~|
 |/** How many pieces all lines have together. */
 |export function pieces(lines: Line[]): number {
 |  return lines.reduce((sum, line) => sum + line.count, 0);
 |}
+|
+|/** Reserves every line of the $noun$ in full, or nothing at all. Returns whether it worked. */
+|export function $fn$(store: StockStore, lines: Line[]): boolean {
+|  const done: { sku: string; asked: number; got: number }[] = [];
+|  for (const line of lines) {
+|    const got = store.reserve(line.sku, line.count);
+|    done.push({ sku: line.sku, asked: line.count, got });
+check|    if (got < line.count) {
+|      for (const entry of done) {
+undo|        store.release(entry.sku, entry.got);
+|      }
+|      return false;
+|    }
+|  }
+|  return true;
+|}
"""";

        private const string _TypeScriptShown = """"
 |/** Free pieces of each article. */
 |export class StockStore {
 |  constructor(private readonly free: Map<string, number>) {}
 |
 |  /** Takes up to `count` pieces and returns how many were taken. When fewer are free, it takes those. */
 |  reserve(sku: string, count: number): number {
 |    const available = this.free.get(sku) ?? 0;
 |    const taken = Math.min(count, available);
 |    this.free.set(sku, available - taken);
 |    return taken;
 |  }
 |
 |  /** Makes `count` pieces free again. It does not check how many were taken. */
 |  release(sku: string, count: number): void {
 |    this.free.set(sku, (this.free.get(sku) ?? 0) + count);
 |  }
 |}
"""";

        /// <summary>
        /// The scenario.
        /// </summary>
        /// <returns>Scenario.</returns>
        internal static ReviewScenario Create()
        {
            return new ReviewScenario("reserve",
                "Add `$sig$` to `$path$`. It reserves the full count of every line and says yes. When a line cannot be reserved in full, it gives back exactly what it has taken and says no.",
                "reserves every line of a $noun$ in full, or nothing at all.",
                "reserve all", "reserve lines", "hold stock")
                .In(new ReviewSnippet(ReviewLanguageEnum.Python, "shop/$noun$_stock.py", "$fn$(store, $noun$)", _Python,
                    new ReviewDefect("partial-as-full", _Partial, _PartialWords).Edit("check", "        if not got:"),
                    new ReviewDefect("releases-too-much", _Release, _ReleaseWords).Edit("undo", "                store.release(earlier.sku, earlier.count)"))
                    .With("shop/stock_store.py", _PythonShown))
                .In(new ReviewSnippet(ReviewLanguageEnum.TypeScript, "src/$noun$Stock.ts", "$fn$(store, lines)", _TypeScript,
                    new ReviewDefect("partial-as-full", _Partial, _PartialWords).Edit("check", "    if (!got) {"),
                    new ReviewDefect("releases-too-much", _Release, _ReleaseWords).Edit("undo", "        store.release(entry.sku, entry.asked);"))
                    .With("src/stockStore.ts", _TypeScriptShown));
        }

        private const string _Partial = "A partial reservation passes as a success: the store can take fewer pieces than asked for, and only a result of zero is refused.";
        private static readonly string[] _PartialWords = new string[] { "partial reserv", "partially", "partial", "fewer pieces than", "fewer than", "less than requested", "less than the", "not in full", "< line.count", "non-zero", "nonzero", "only zero", "only a result of zero", "is 0", "is zero" };
        private const string _Release = "Undoing gives back the count that was asked for instead of the amount that was taken, so the stock grows by pieces that do not exist.";
        private static readonly string[] _ReleaseWords = new string[] { "gives back the", "asked for instead", "too much", "too many", "more than was", "more than were", "more than it", "never taken", "never reserved", "actually reserved", "actually taken", "inflat", "stock grows", "phantom", "over-release", "releases the requested", "releases the full" };
    }
}
