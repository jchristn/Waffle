namespace Waffle.Generators.Review
{
    /// <summary>
    /// A deadline in hours, checked with a helper of another file that counts minutes from its first argument to its second.
    /// </summary>
    internal static class OverdueScenario
    {
        private const string _Python = """"
 |"""Questions about each $noun$ on its way."""
 |
 |from shop.clock import minutes_between
 |
 |
~|
 |def is_delivered($noun$):
 |    """Whether the $noun$ has arrived."""
 |    return $noun$.delivered_at is not None
+|
+|
+|def $fn$($noun$, now):
+|    """Whether an undelivered $noun$ was sent more than $hours$ hours before `now`."""
+|    if is_delivered($noun$):
+|        return False
+age|    age = minutes_between($noun$.sent_at, now)
+limit|    return age > $hours$ * 60
"""";

        private const string _PythonShown = """"
 |"""Small helpers for times. All times are datetime objects in UTC."""
 |
 |
 |def minutes_between(start, end):
 |    """Whole minutes from `start` to `end`. Negative when `end` is the earlier one."""
 |    return int((end - start).total_seconds() // 60)
"""";

        private const string _TypeScript = """"
 |import { minutesBetween } from "./clock";
 |
 |/** A $noun$ on its way. deliveredAt is null until it arrives. */
 |export interface $Noun$ {
 |  id: string;
 |  sentAt: Date;
 |  deliveredAt: Date | null;
 |}
 |
~|
 |/** Whether the $noun$ has arrived. */
 |export function isDelivered($noun$: $Noun$): boolean {
 |  return $noun$.deliveredAt !== null;
 |}
+|
+|/** Whether an undelivered $noun$ was sent more than $hours$ hours before `now`. */
+|export function $fn$($noun$: $Noun$, now: Date): boolean {
+|  if (isDelivered($noun$)) {
+|    return false;
+|  }
+age|  const age = minutesBetween($noun$.sentAt, now);
+limit|  return age > $hours$ * 60;
+|}
"""";

        private const string _TypeScriptShown = """"
 |/** Whole minutes from `start` to `end`. Negative when `end` is the earlier one. */
 |export function minutesBetween(start: Date, end: Date): number {
 |  return Math.floor((end.getTime() - start.getTime()) / 60_000);
 |}
"""";

        /// <summary>
        /// The scenario.
        /// </summary>
        /// <returns>Scenario.</returns>
        internal static ReviewScenario Create()
        {
            return new ReviewScenario("overdue",
                "Add `$sig$` to `$path$`. It says whether a $noun$ that has not arrived was sent more than $hours$ hours before `now`, counted in whole minutes. A delivered $noun$ is never late.",
                "says whether an undelivered $noun$ was sent more than $hours$ hours ago.",
                "is late", "is overdue", "takes too long")
                .Number("hours", 24, 36, 48, 72, 96)
                .In(new ReviewSnippet(ReviewLanguageEnum.Python, "shop/$noun$_status.py", "$fn$($noun$, now)", _Python,
                    new ReviewDefect("minutes-as-hours", _Units, _UnitWords).Edit("limit", "    return age > $hours$").Near("age"),
                    new ReviewDefect("times-swapped", _Swapped, _SwappedWords).Edit("age", "    age = minutes_between(now, $noun$.sent_at)").Near("limit"))
                    .With("shop/clock.py", _PythonShown))
                .In(new ReviewSnippet(ReviewLanguageEnum.TypeScript, "src/$noun$Status.ts", "$fn$($noun$, now)", _TypeScript,
                    new ReviewDefect("minutes-as-hours", _Units, _UnitWords).Edit("limit", "  return age > $hours$;").Near("age"),
                    new ReviewDefect("times-swapped", _Swapped, _SwappedWords).Edit("age", "  const age = minutesBetween(now, $noun$.sentAt);").Near("limit"))
                    .With("src/clock.ts", _TypeScriptShown));
        }

        private const string _Units = "The age is in minutes, but it is compared with $hours$ as if it were in hours: a $noun$ counts as late after $hours$ minutes.";
        private static readonly string[] _UnitWords = new string[] { "minutes, but", "in minutes", "as hours", "after $hours$ minutes", "$hours$ * 60", "* 60", "unit mismatch", "wrong unit", "convert", "$hours$ minutes", "returns minutes", "to hours", "units" };
        private const string _Swapped = "The two times are passed in the wrong order, so the age is negative and no $noun$ is ever late.";
        private static readonly string[] _SwappedWords = new string[] { "wrong order", "swapped", "reversed", "negative", "argument order", "arguments are", "never late", "other way round", "backwards", "always false", "always returns false", "flipped" };
    }
}
