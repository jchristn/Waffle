namespace Test.Shared.GeneratorsText
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Generators.Reasoning;
    using Waffle.Serialization;
    using Waffle.Suites;

    /// <summary>
    /// reasoning.temporal: calendar edge cases of TemporalMath (leap years, month ends, weekend rolls, offsets across
    /// midnight), and the generated cases (determinism, references pass, wrong dates fail, variety, every kind).
    /// </summary>
    public static class TemporalGeneratorTests
    {
        private const string _Suite = "Generators-Temporal";
        private const string _Template = "reasoning.temporal";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "reasoning.temporal generator", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "MonthEnds", "Adding months clamps to the last day of shorter months, including leap Februaries", ct =>
                {
                    CoreAssert.Equal(new DateOnly(2024, 2, 29), TemporalMath.AddMonthsClamped(new DateOnly(2024, 1, 31), 1), "Jan 31 2024 + 1 month");
                    CoreAssert.Equal(new DateOnly(2025, 2, 28), TemporalMath.AddMonthsClamped(new DateOnly(2025, 1, 31), 1), "Jan 31 2025 + 1 month");
                    CoreAssert.Equal(new DateOnly(2024, 2, 29), TemporalMath.AddMonthsClamped(new DateOnly(2024, 3, 31), -1), "Mar 31 2024 - 1 month");
                    CoreAssert.Equal(new DateOnly(2025, 2, 28), TemporalMath.AddMonthsClamped(new DateOnly(2024, 2, 29), 12), "Feb 29 2024 + 12 months");
                    CoreAssert.Equal(new DateOnly(2028, 2, 29), TemporalMath.AddMonthsClamped(new DateOnly(2024, 2, 29), 48), "Feb 29 2024 + 48 months");
                    CoreAssert.Equal(new DateOnly(2026, 4, 30), TemporalMath.AddMonthsClamped(new DateOnly(2025, 12, 31), 4), "Dec 31 2025 + 4 months");
                    CoreAssert.Equal(new DateOnly(2025, 11, 30), TemporalMath.AddMonthsClamped(new DateOnly(2025, 8, 31), 3), "Aug 31 + 3 months");
                    return Task.CompletedTask;
                }),
                new TestCaseDescriptor(_Suite, "LeapYearSpans", "Day counts across February in leap and common years, inclusive and difference", ct =>
                {
                    CoreAssert.Equal(2, TemporalMath.DaysBetween(new DateOnly(2024, 2, 28), new DateOnly(2024, 3, 1), false), "2024 difference");
                    CoreAssert.Equal(1, TemporalMath.DaysBetween(new DateOnly(2025, 2, 28), new DateOnly(2025, 3, 1), false), "2025 difference");
                    CoreAssert.Equal(3, TemporalMath.DaysBetween(new DateOnly(2024, 2, 28), new DateOnly(2024, 3, 1), true), "2024 inclusive");
                    CoreAssert.Equal(366, TemporalMath.DaysBetween(new DateOnly(2024, 1, 1), new DateOnly(2025, 1, 1), false), "leap year length");
                    CoreAssert.Equal(365, TemporalMath.DaysBetween(new DateOnly(2100, 1, 1), new DateOnly(2101, 1, 1), false), "2100 is not a leap year");
                    CoreAssert.Equal("Thursday", TemporalMath.Weekday(new DateOnly(2024, 2, 29)), "weekday of Feb 29 2024");
                    CoreAssert.Equal("2024-02-29", TemporalMath.Iso(new DateOnly(2024, 2, 29)), "ISO text");
                    return Task.CompletedTask;
                }),
                new TestCaseDescriptor(_Suite, "BusinessDays", "Working days skip weekends and weekday holidays; a weekend holiday changes nothing", ct =>
                {
                    List<DateOnly> holidays = new List<DateOnly> { new DateOnly(2024, 12, 25), new DateOnly(2025, 1, 1), new DateOnly(2024, 12, 28) };
                    CoreAssert.Equal(8, TemporalMath.BusinessDays(new DateOnly(2024, 12, 23), new DateOnly(2025, 1, 3), holidays), "Dec 23 to Jan 3");
                    CoreAssert.Equal(0, TemporalMath.BusinessDays(new DateOnly(2025, 3, 1), new DateOnly(2025, 3, 2), new List<DateOnly>()), "a weekend");
                    CoreAssert.Equal(new DateOnly(2024, 12, 31), TemporalMath.LastBusinessDay(new DateOnly(2024, 12, 23), new DateOnly(2025, 1, 1), holidays) ?? default, "last working day before New Year");
                    CoreAssert.Equal(29, TemporalMath.BusinessDays(new DateOnly(2024, 2, 1), new DateOnly(2024, 3, 13), new List<DateOnly> { new DateOnly(2024, 2, 29) }), "February 2024 with Feb 29 off");
                    return Task.CompletedTask;
                }),
                new TestCaseDescriptor(_Suite, "OffsetsAndDeadlines", "Fixed-offset conversion crosses midnight and the year; due dates roll off weekends", ct =>
                {
                    DateTime a = TemporalMath.ConvertOffset(new DateOnly(2025, 12, 31), new TimeOnly(23, 30), -300, 330);
                    CoreAssert.Equal(new DateTime(2026, 1, 1, 10, 0, 0), a, "New York style evening to India morning");
                    DateTime b = TemporalMath.ConvertOffset(new DateOnly(2024, 3, 1), new TimeOnly(1, 15), 540, -600);
                    CoreAssert.Equal(new DateTime(2024, 2, 29, 6, 15, 0), b, "back across a leap day");
                    CoreAssert.Equal("UTC+05:30", TemporalMath.Offset(330), "offset text");
                    CoreAssert.Equal("UTC-03:00", TemporalMath.Offset(-180), "negative offset text");
                    CoreAssert.Equal("UTC+00:00", TemporalMath.Offset(0), "zero offset text");
                    CoreAssert.Equal(new DateOnly(2024, 2, 29), TemporalMath.Deadline(new DateOnly(2024, 2, 15), 14, true), "leap-day deadline (Thursday)");
                    CoreAssert.Equal(new DateOnly(2025, 3, 3), TemporalMath.Deadline(new DateOnly(2025, 2, 15), 14, true), "Saturday rolls to Monday");
                    CoreAssert.Equal(new DateOnly(2025, 3, 1), TemporalMath.Deadline(new DateOnly(2025, 2, 15), 14, false), "no roll");
                    CoreAssert.Equal(new DateOnly(2025, 3, 3), TemporalMath.Deadline(new DateOnly(2025, 2, 16), 14, true), "Sunday rolls to Monday");
                    return Task.CompletedTask;
                }),
                new TestCaseDescriptor(_Suite, "Deterministic", "The same seed gives identical cases", async ct =>
                {
                    string a = Json(await TextCases.GenerateAsync(_Template, 21, 77, 32768, ct).ConfigureAwait(false));
                    string b = Json(await TextCases.GenerateAsync(_Template, 21, 77, 32768, ct).ConfigureAwait(false));
                    string c = Json(await TextCases.GenerateAsync(_Template, 21, 78, 32768, ct).ConfigureAwait(false));
                    CoreAssert.True(a == b, "same seed differs");
                    CoreAssert.True(a != c, "different seeds are identical");
                }),
                new TestCaseDescriptor(_Suite, "EveryKind", "Variants of level 1 go through the seven question kinds, and the others are plans", async ct =>
                {
                    List<CaseInstance> cases = await TextCases.GenerateAsync(_Template, 35, 5, 32768, ct).ConfigureAwait(false);
                    CoreAssert.Equal(String.Join(",", TemporalGenerator.Kinds.OrderBy(k => k, StringComparer.Ordinal)), String.Join(",", cases.Where(c => c.Parameters["level"] == "1").Select(c => c.Parameters["kind"]).OrderBy(k => k, StringComparer.Ordinal)), "kinds");
                    CoreAssert.Equal(28, cases.Count(c => c.Parameters["kind"] == "plan"), "plans");
                }),
                new TestCaseDescriptor(_Suite, "ReferencesPass", "Every reference passes its own checks", async ct =>
                {
                    WaffleEvaluator ev = new WaffleEvaluator();
                    LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), ct).ConfigureAwait(false);
                    foreach (int seed in new int[] { 1, 1234, 98765 })
                    {
                        List<CaseInstance> cases = await TextCases.GenerateAsync(_Template, 140, seed, 32768, ct).ConfigureAwait(false);
                        List<string> errors = await ev.SelfTestAsync(cases, loaded.Phrases, ct).ConfigureAwait(false);
                        CoreAssert.True(errors.Count == 0, String.Join("; ", errors.Take(5)));
                    }
                }),
                new TestCaseDescriptor(_Suite, "WrongAnswersFail", "A reply one day off fails the main check", async ct =>
                {
                    List<CaseInstance> cases = await TextCases.GenerateAsync(_Template, 70, 31, 32768, ct).ConfigureAwait(false);
                    foreach (CaseInstance c in cases.Where(x => x.Parameters["kind"] == "addDays" || x.Parameters["kind"] == "deadline" || x.Parameters["kind"] == "addMonths"))
                    {
                        string reference = c.Sessions[0].Turns[0].Reference.Text ?? "";
                        string answer = reference.Split('\n').Last().Substring("ANSWER: ".Length);
                        DateOnly wrong = DateOnly.ParseExact(answer, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture).AddDays(1);
                        GradeResult r = await TextCases.GradeAsync(c, reference.Replace("ANSWER: " + answer, "ANSWER: " + TemporalMath.Iso(wrong), StringComparison.Ordinal), ct).ConfigureAwait(false);
                        CoreAssert.True(r.Score < 0.6, c.CaseId + " one day off scored " + r.Score);
                    }
                }),
                new TestCaseDescriptor(_Suite, "Variety", "2000 variants give at least 1500 distinct cases, with month-end clamps, weekend rolls and date changes", async ct =>
                {
                    List<CaseInstance> cases = await TextCases.GenerateAsync(_Template, 2000, 2026, 32768, ct).ConfigureAwait(false);
                    int distinct = cases.Select(c => c.Sessions[0].Turns[0].User).Distinct(StringComparer.Ordinal).Count();
                    CoreAssert.True(distinct >= 1500, "distinct cases " + distinct);
                    CoreAssert.True(cases.Any(c => c.Parameters.GetValueOrDefault("clamped") == "true"), "some month additions clamp");
                    CoreAssert.True(cases.Any(c => c.Parameters.GetValueOrDefault("rolled") == "true"), "some deadlines roll");
                    CoreAssert.True(cases.Any(c => c.Parameters.GetValueOrDefault("dayChanged") == "true"), "some conversions change the date");
                    CoreAssert.True(cases.Any(c => c.Parameters["today"].Contains("-02-29", StringComparison.Ordinal)), "some cases start on a leap day");
                })
            });
        }

        private static string Json(List<CaseInstance> cases)
        {
            return JsonSerializer.Serialize(cases, WaffleJsonContext.Default.ListCaseInstance);
        }
    }
}
