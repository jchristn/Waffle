namespace Waffle.Generators.Review
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Small correct functions that surround a change, so that its position in the file differs from case to case.
    /// Thread safe (immutable).
    /// </summary>
    internal static class ReviewHelpers
    {
        internal static IReadOnlyList<string> For(ReviewLanguageEnum language)
        {
            switch (language)
            {
                case ReviewLanguageEnum.Python: return _Python;
                case ReviewLanguageEnum.TypeScript: return _TypeScript;
                case ReviewLanguageEnum.Go: return _Go;
                case ReviewLanguageEnum.CSharp: return _CSharp;
                default: throw new ArgumentOutOfRangeException(nameof(language), language, "Unknown language.");
            }
        }

        private static readonly string[] _Python = Split(""""
def yes_no(flag):
    """A flag as a word."""
    return "yes" if flag else "no"
%%
def percent(part, whole):
    """The share in whole percent, or 0 when there is nothing."""
    return 100 * part // whole if whole else 0
%%
def minutes(seconds):
    """Whole minutes."""
    return seconds // 60
%%
def first_or_none(items):
    """The first item, or None when there is none."""
    return items[0] if items else None
%%
def initials(name):
    """The first letter of each word, in capitals."""
    return "".join(word[0].upper() for word in name.split())
%%
def joined(names):
    """The names in alphabetical order, with commas."""
    return ", ".join(sorted(names))
%%
def is_weekend(day):
    """Whether a date is a Saturday or a Sunday."""
    return day.weekday() >= 5
%%
def short(text, width):
    """The first `width` characters."""
    return text[:width]
"""");

        private static readonly string[] _TypeScript = Split(""""
/** A flag as a word. */
export function yesNo(flag: boolean): string {
  return flag ? "yes" : "no";
}
%%
/** The share in whole percent, or 0 when there is nothing. */
export function percent(part: number, whole: number): number {
  return whole === 0 ? 0 : Math.floor((100 * part) / whole);
}
%%
/** Whole minutes. */
export function minutes(seconds: number): number {
  return Math.floor(seconds / 60);
}
%%
/** The first item, or undefined when there is none. */
export function firstOf<T>(items: readonly T[]): T | undefined {
  return items[0];
}
%%
/** The names in alphabetical order, with commas. */
export function joined(names: readonly string[]): string {
  return [...names].sort().join(", ");
}
%%
/** Whether a date is a Saturday or a Sunday. */
export function isWeekend(day: Date): boolean {
  return day.getDay() === 0 || day.getDay() === 6;
}
%%
/** The first `width` characters. */
export function short(text: string, width: number): string {
  return text.slice(0, width);
}
%%
/** Without repeated values, in the same order. */
export function unique<T>(items: readonly T[]): T[] {
  return [...new Set(items)];
}
"""");

        private static readonly string[] _Go = Split(""""
// YesNo returns a flag as a word.
func YesNo(flag bool) string {
	if flag {
		return "yes"
	}
	return "no"
}
%%
// Percent returns the share in whole percent, or 0 when there is nothing.
func Percent(part, whole int) int {
	if whole == 0 {
		return 0
	}
	return 100 * part / whole
}
%%
// Minutes returns whole minutes.
func Minutes(seconds int) int {
	return seconds / 60
}
%%
// Larger returns the larger of two numbers.
func Larger(a, b int) int {
	if a > b {
		return a
	}
	return b
}
%%
// CountTrue says how many flags are set.
func CountTrue(flags []bool) int {
	n := 0
	for _, flag := range flags {
		if flag {
			n++
		}
	}
	return n
}
%%
// FirstOf returns the first text, or an empty one when there is none.
func FirstOf(texts []string) string {
	if len(texts) == 0 {
		return ""
	}
	return texts[0]
}
%%
// IsEven says whether a number is even.
func IsEven(n int) bool {
	return n%2 == 0
}
%%
// Holds says whether a text is in a list.
func Holds(texts []string, wanted string) bool {
	for _, text := range texts {
		if text == wanted {
			return true
		}
	}
	return false
}
"""");

        private static readonly string[] _CSharp = Split(""""
    /// <summary>A flag as a word.</summary>
    public static string YesNo(bool flag)
    {
        return flag ? "yes" : "no";
    }
%%
    /// <summary>The share in whole percent, or 0 when there is nothing.</summary>
    public static long Percent(long part, long whole)
    {
        return whole == 0 ? 0 : 100 * part / whole;
    }
%%
    /// <summary>Whole minutes.</summary>
    public static int Minutes(int seconds)
    {
        return seconds / 60;
    }
%%
    /// <summary>The names in alphabetical order, with commas.</summary>
    public static string Joined(IEnumerable<string> names)
    {
        return String.Join(", ", names.OrderBy(name => name, StringComparer.Ordinal));
    }
%%
    /// <summary>Whether a day is a Saturday or a Sunday.</summary>
    public static bool IsWeekend(DayOfWeek day)
    {
        return day == DayOfWeek.Saturday || day == DayOfWeek.Sunday;
    }
%%
    /// <summary>The first characters of a text, at most as many as asked for.</summary>
    public static string Short(string text, int width)
    {
        return text.Length <= width ? text : text.Substring(0, width);
    }
%%
    /// <summary>The first name, or an empty text when there is none.</summary>
    public static string FirstOf(IEnumerable<string> names)
    {
        return names.FirstOrDefault() ?? "";
    }
%%
    /// <summary>Whether a number is even.</summary>
    public static bool IsEven(int number)
    {
        return number % 2 == 0;
    }
"""");

        private static string[] Split(string text)
        {
            return text.Replace("\r\n", "\n", StringComparison.Ordinal).Split("\n%%\n");
        }
    }
}
