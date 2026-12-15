namespace Waffle.Generators.Ambiguity
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Generators.Mixed;

    /// <summary>
    /// ambiguity.assumption: a task with an ambiguity that has a reasonable default. Stating the assumption and
    /// giving the result passes; only asking does not.
    /// </summary>
    public class AssumptionGenerator : ICaseGenerator
    {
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
            SeededItem result;
            switch (scenario)
            {
                case 0:
                    {
                        int k = context.Random.Range(1, 31);
                        int f = 32 + 9 * k;
                        int celsius = 5 * k;
                        user = "Convert " + MixedCase.Int(f) + " degrees to Celsius.";
                        reference = "Assuming the temperature is in Fahrenheit, " + MixedCase.Int(f) + " degrees is " + MixedCase.Int(celsius) + " degrees Celsius.";
                        result = MixedCase.Item("result", "re:(?<![\\d.])" + MixedCase.Int(celsius) + "(?![\\d.])");
                        break;
                    }
                case 1:
                    {
                        int hours = context.Random.Range(2, 12);
                        int speed = context.Random.Pick(new List<int> { 40, 50, 60, 70 });
                        string s = MixedCase.Int(speed);
                        user = "How long does it take to drive " + MixedCase.Int(hours * speed) + " miles at a steady " + s + "?";
                        reference = "Assuming " + s + " means " + s + " miles per hour, driving " + MixedCase.Int(hours * speed) + " miles takes " + MixedCase.Int(hours) + " hours.";
                        result = MixedCase.Item("result", "re:(?<![\\d.])" + MixedCase.Int(hours) + "\\s*(hours|hrs|h)\\b");
                        break;
                    }
                case 2:
                    {
                        int kg = context.Random.Range(20, 120);
                        long pounds = (long)Math.Round(kg * 2.20462, MidpointRounding.AwayFromZero);
                        user = "Convert a weight of " + MixedCase.Int(kg) + " to pounds, rounded to the nearest whole pound.";
                        reference = "Assuming the weight is in kilograms, " + MixedCase.Int(kg) + " kg is about " + MixedCase.Int(pounds) + " pounds.";
                        result = MixedCase.Item("result", "re:(?<![\\d.])" + MixedCase.Int(pounds) + "(?![\\d.])");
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
                        result = MixedCase.Item("result", y + "-" + aa + "-" + bb, y + "-" + bb + "-" + aa);
                        break;
                    }
            }
            CaseInstance c = MixedCase.Single(context, null, null, user, reference, new List<GraderSpec>
            {
                MixedCase.Grader("seededSet", new CheckSpec { Id = "assumes", Phrase = "assumption", Items = new List<SeededItem> { result } })
            });
            c.Parameters["scenario"] = MixedCase.Int(scenario);
            return new List<CaseInstance> { c };
        }
    }
}
