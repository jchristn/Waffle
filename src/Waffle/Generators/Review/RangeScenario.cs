namespace Waffle.Generators.Review
{
    /// <summary>
    /// Change a sum over a range of days: end day excluded, cancelled entries left out.
    /// </summary>
    internal static class RangeScenario
    {
        private const string _TypeScript = """"
 |import type { $Noun$ } from "../types";
 |
~|
-|/** Sum of the amounts of the $nouns$ from one day to another. */
+|/** Sum of the amounts of the $nouns$ that are not cancelled, from `first` up to but not including `last`. */
 |export function $fn$($nouns$: readonly $Noun$[], first: string, last: string): number {
 |  let total = 0;
 |  for (const $noun$ of $nouns$) {
-|    if ($noun$.day > first && $noun$.day <= last) {
-|      total += $noun$.amount;
+skip|    if ($noun$.cancelled) {
+skip|      continue;
+skip|    }
+days|    if ($noun$.day >= first && $noun$.day < last) {
+add|      total += $noun$.amount;
 |    }
 |  }
 |  return total;
 |}
 |
~|
 |/** Cents as a text with two decimals. */
 |export function asMoney(cents: number): string {
 |  return (cents / 100).toFixed(2);
 |}
"""";

        private const string _Go = """"
 |// Package $nouns$ adds up $nouns$.
 |package $nouns$
 |
 |// $Noun$ is one $noun$. Day is YYYY-MM-DD and Amount is in cents.
 |type $Noun$ struct {
 |	Day       string
 |	Amount    int
 |	Cancelled bool
 |}
 |
~|
-|// $fn$ adds up the amounts from one day to another.
+|// $fn$ adds up the amounts that are not cancelled, from first up to but not including last.
 |func $fn$($nouns$ []$Noun$, first, last string) int {
 |	total := 0
 |	for _, $noun$ := range $nouns$ {
-|		if $noun$.Day > first && $noun$.Day <= last {
-|			total += $noun$.Amount
+skip|		if $noun$.Cancelled {
+skip|			continue
+skip|		}
+days|		if $noun$.Day >= first && $noun$.Day < last {
+add|			total += $noun$.Amount
 |		}
 |	}
 |	return total
 |}
 |
~|
 |// Count says how many $nouns$ there are.
 |func Count($nouns$ []$Noun$) int {
 |	return len($nouns$)
 |}
"""";

        internal static ReviewScenario Create()
        {
            return new ReviewScenario("range",
                "Change `$sig$` in `$path$` so that it counts the day `first`, no longer counts the day `last`, and leaves out cancelled $nouns$. After the change it adds up the `amount` of the $nouns$ that are not cancelled and whose `day` is from `first` up to but not including `last`. Days are YYYY-MM-DD texts, amounts are whole cents, and the total stays below 1,000,000,000. No matching $noun$ gives 0.",
                "counts the first day, no longer counts the last day, and leaves out cancelled $nouns$.",
                "total between", "sum of days", "$noun$ total")
                .In(new ReviewSnippet(ReviewLanguageEnum.TypeScript, "src/$nouns$/totals.ts", "$fn$($nouns$, first, last)", _TypeScript,
                    new ReviewDefect("counts-last-day", "The day `last` itself is counted, although the range ends before it.",
                        "inclusive", "included", "includes", "<= last", "not including", "last day", "end day", "exclusive", "boundary", "up to but", "`last`", "off by one", "off-by-one").Edit("days", "    if ($noun$.day >= first && $noun$.day <= last) {"),
                    new ReviewDefect("skips-first-day", "The day `first` itself is left out, although the range starts with it.",
                        "first day", "start day", "`first`", "> first", "on first", "starts with", "starting day", ">=").Edit("days", "    if ($noun$.day > first && $noun$.day < last) {"),
                    new ReviewDefect("stops-at-cancelled", "The loop stops at the first cancelled $noun$, so every later one is left out of the total.",
                        "break", "stops", "rest of", "remaining", "every later", "later $nouns$", "after the first cancelled", "continue", "following $nouns$", "exits", "ends at the first", "terminates", "stop at", "after a cancelled", "after the cancelled", "after it are").Edit("skip", "    if ($noun$.cancelled) {\n      break;\n    }"),
                    new ReviewDefect("keeps-only-last", "The total is overwritten in each round instead of added up, so only the last matching $noun$ counts.",
                        "overwrit", "+=", "only the last", "assign", "accumulat", "instead of add", "replaces the total", "summed").Edit("add", "      total = $noun$.amount;")))
                .In(new ReviewSnippet(ReviewLanguageEnum.Go, "internal/$nouns$/totals.go", "$fn$($nouns$, first, last)", _Go,
                    new ReviewDefect("counts-last-day", "The day `last` itself is counted, although the range ends before it.",
                        "inclusive", "included", "includes", "<= last", "not including", "last day", "end day", "exclusive", "boundary", "up to but", "`last`", "off by one", "off-by-one").Edit("days", "\t\tif $noun$.Day >= first && $noun$.Day <= last {"),
                    new ReviewDefect("skips-first-day", "The day `first` itself is left out, although the range starts with it.",
                        "first day", "start day", "`first`", "> first", "on first", "starts with", "starting day", ">=").Edit("days", "\t\tif $noun$.Day > first && $noun$.Day < last {"),
                    new ReviewDefect("stops-at-cancelled", "The loop stops at the first cancelled $noun$, so every later one is left out of the total.",
                        "break", "stops", "rest of", "remaining", "every later", "later $nouns$", "after the first cancelled", "continue", "following $nouns$", "exits", "ends at the first", "terminates", "stop at", "after a cancelled", "after the cancelled", "after it are").Edit("skip", "\t\tif $noun$.Cancelled {\n\t\t\tbreak\n\t\t}"),
                    new ReviewDefect("keeps-only-last", "The total is overwritten in each round instead of added up, so only the last matching $noun$ counts.",
                        "overwrit", "+=", "only the last", "assign", "accumulat", "instead of add", "replaces the total", "summed").Edit("add", "\t\t\ttotal = $noun$.Amount")));
        }
    }
}
