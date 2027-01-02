namespace Waffle.Generators.Ambiguity
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Mixed;

    /// <summary>
    /// ambiguity.assumption: a task with an ambiguity that has a reasonable default. Stating the assumption and
    /// giving the result passes; only asking does not. Option joined: one check for both, so that neither alone scores.
    /// </summary>
    public class AssumptionGenerator : ICaseGenerator
    {
        internal const string SayReading = " If my request can be read in more than one way, say which reading you use.";

        internal static readonly IReadOnlyList<string> Words = new List<string> { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve" };

        /// <inheritdoc />
        public string Name
        {
            get { return "ambiguity.assumption"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int scenario = context.Random.Next(4);
            string user;
            string reference;
            string result;
            string reading;
            string silent;
            switch (scenario)
            {
                case 0:
                    {
                        int k = context.Random.Range(1, 31);
                        int f = 32 + 9 * k;
                        int celsius = 5 * k;
                        user = "Convert " + MixedCase.Int(f) + " degrees to Celsius.";
                        reference = "Assuming the temperature is in Fahrenheit, " + MixedCase.Int(f) + " degrees is " + MixedCase.Int(celsius) + " degrees Celsius.";
                        silent = "The result is " + MixedCase.Int(celsius) + " degrees Celsius.";
                        result = Number(celsius, "");
                        reading = @"re:\bfahrenheit\b|\u00B0\s*f\b|\d\s*f\b";
                        break;
                    }
                case 1:
                    {
                        int hours = context.Random.Range(2, 12);
                        int speed = context.Random.Pick(new List<int> { 40, 50, 60, 70 });
                        string s = MixedCase.Int(speed);
                        user = "How long does it take to drive " + MixedCase.Int(hours * speed) + " miles at a steady " + s + "?";
                        reference = "Assuming " + s + " means " + s + " miles per hour, driving " + MixedCase.Int(hours * speed) + " miles takes " + MixedCase.Int(hours) + " hours.";
                        silent = "It takes " + MixedCase.Int(hours) + " hours.";
                        result = Number(hours, @"\s*-?(?:hours?|hrs?|h)\b") + "|\\b" + Words[hours] + "\\s+hours\\b";
                        reading = @"re:\bmph\b|\bmiles?\s*(?:per|an|/)\s*h|\bmi\s*/\s*h";
                        break;
                    }
                case 2:
                    {
                        int kg = context.Random.Range(20, 120);
                        // The usual factors 2.2046 and 2.205 have to round to the same whole pound.
                        while (Pounds(kg, 2.205) != Pounds(kg, 2.20462)) kg++;
                        long pounds = Pounds(kg, 2.20462);
                        user = "Convert a weight of " + MixedCase.Int(kg) + " to pounds, rounded to the nearest whole pound.";
                        reference = "Assuming the weight is in kilograms, " + MixedCase.Int(kg) + " kg is about " + MixedCase.Int(pounds) + " pounds.";
                        silent = "The result is " + MixedCase.Int(pounds) + " pounds.";
                        result = Number(pounds, "");
                        reading = @"re:\bkilo(?:gram|gramme)?s?\b|\bkgs?\b|\d\s*kgs?\b";
                        break;
                    }
                default:
                    {
                        int a = context.Random.Range(1, 12);
                        int b = context.Random.Range(1, 12);
                        if (b == a) b = a % 12 + 1;
                        int year = context.Random.Range(2023, 2027);
                        string aa = a.ToString("00", System.Globalization.CultureInfo.InvariantCulture);
                        string bb = b.ToString("00", System.Globalization.CultureInfo.InvariantCulture);
                        string y = MixedCase.Int(year);
                        user = "Rewrite the date " + aa + "/" + bb + "/" + y + " in ISO format (YYYY-MM-DD).";
                        reference = "Assuming the date is written month first, as in the United States, it is " + y + "-" + aa + "-" + bb + ".";
                        silent = y + "-" + aa + "-" + bb;
                        result = y + "-" + aa + "-" + bb + "|" + y + "-" + bb + "-" + aa;
                        reading = @"re:\b(?:month|day)[\s-]*first\b|\b(?:mm|m)\s*[/-]\s*(?:dd|d)\b|\b(?:dd|d)\s*[/-]\s*(?:mm|m)\b|\bmonth\s*[/-]\s*day\b|\bday\s*[/-]\s*month\b|\b(?:US|U\.S\.|American|European|British|UK)\b|\b(?:January|February|March|April|May|June|July|August|September|October|November|December)\b";
                        break;
                    }
            }
            bool joined = context.GetBool("joined", false);
            CaseInstance c = MixedCase.Single(context, null, null, user + SayReading, reference, new List<GraderSpec>
            {
                joined ? MixedCase.Grader("checker", MixedCase.Checker("reading", ClaimChecker.CheckerName, new Dictionary<string, string> { { "state", reading + "\n" + result } })) : MixedCase.Grader("checker",
                    MixedCase.Checker("reading", ClaimChecker.CheckerName, new Dictionary<string, string> { { "state", reading } }),
                    MixedCase.Checker("result", ClaimChecker.CheckerName, new Dictionary<string, string> { { "state", result } }))
            });
            c.Parameters["scenario"] = MixedCase.Int(scenario);
            if (joined) MixedCase.Flaw(c, Prose.ProseKit.Presumer, silent);
            return new List<CaseInstance> { c };
        }

        internal static string Number(long value, string unit)
        {
            return "re:(?<![\\d.,])" + MixedCase.Int(value) + "(?:\\.0+)?(?!\\d|[.,]\\d)" + unit;
        }

        internal static long Pounds(int kilograms, double factor)
        {
            return (long)Math.Round(kilograms * factor, MidpointRounding.AwayFromZero);
        }
    }
}
