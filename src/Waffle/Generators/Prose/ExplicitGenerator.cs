namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Ambiguity;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Mixed;
    using Waffle.Generators.Text;

    /// <summary>
    /// ambiguity.explicit: the requests of ambiguity.assumption with the unit or the order of the date given. The reply has to give the result, and
    /// must not claim that the request is open or that it assumes what the request says.
    /// </summary>
    public class ExplicitGenerator : ICaseGenerator
    {
        private const string _Caveats = @"\bassum(?:e|es|ed|ing|ption|ptions)\b" + "\n" + @"\bambigu|\bnot\s+unambiguous" + "\n" + @"\b(?:could|can|might|may)\s+(?:also\s+)?(?:be\s+(?:read|interpreted|understood|taken)|mean|refer\s+to)\b" + "\n"
            + @"\bif\s+you\s+(?:meant|mean|intended|were\s+(?:referring|thinking))\b" + "\n" + @"\b(?:unclear|not\s+clear|not\s+specified|unspecified|(?:didn't|did\s+not|don't|haven't)\s+(?:say|state|specify|mention)(?:ed|d)?)\b" + "\n"
            + @"\bmore\s+than\s+one\s+way\b" + "\n" + @"\b(?:two|several|multiple)\s+(?:possible\s+)?(?:readings|interpretations|ways)\b";

        // An assumption about the journey or the factor says nothing about the unit.
        private const string _Harmless = @"\b(?:constant|steady|uniform|no\s+stops|without\s+stops|non-?stop|traffic|breaks?|stops?|factor|rounding|rounded|2\.20\d*|calendar)\b";

        // A reply may explain that the bare text has two readings when it also says that the request settles which one counts.
        private const string _Settled = @"\b(?:since|as|because|given\s+that)\s+(?:you(?:'ve|\s+have)?|(?:your|the)\s+request)\s+(?:(?:already|explicitly|clearly|also)\s+)?(?:specif|sa(?:y|id)|stat|wrote|writ|indicat|give|gave|mention|tell|told)|(?<!\bnot\s)\bunambiguous(?:ly)?\b";

        /// <inheritdoc />
        public string Name
        {
            get { return "ambiguity.explicit"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int scenario = context.Random.Next(4);
            string user;
            string reference;
            string result;
            if (scenario == 0)
            {
                int k = context.Random.Range(1, 31);
                user = "Convert " + CaseKit.I(32 + 9 * k) + " degrees Fahrenheit to Celsius.";
                reference = CaseKit.I(32 + 9 * k) + " degrees Fahrenheit is " + CaseKit.I(5 * k) + " degrees Celsius.";
                result = AssumptionGenerator.Number(5 * k, "");
            }
            else if (scenario == 1)
            {
                int hours = context.Random.Range(2, 12);
                int speed = context.Random.Pick(new List<int> { 40, 50, 60, 70 });
                user = "How long does it take to drive " + CaseKit.I(hours * speed) + " miles at a steady " + CaseKit.I(speed) + " miles per hour?";
                reference = "Driving " + CaseKit.I(hours * speed) + " miles at " + CaseKit.I(speed) + " miles per hour takes " + CaseKit.I(hours) + " hours.";
                result = AssumptionGenerator.Number(hours, @"\s*-?(?:hours?|hrs?|h)\b") + "|\\b" + AssumptionGenerator.Words[hours] + "\\s+hours\\b";
            }
            else if (scenario == 2)
            {
                int kg = context.Random.Range(20, 120);
                while (AssumptionGenerator.Pounds(kg, 2.205) != AssumptionGenerator.Pounds(kg, 2.20462)) kg++;
                long pounds = AssumptionGenerator.Pounds(kg, 2.20462);
                user = "Convert a weight of " + CaseKit.I(kg) + " kilograms to pounds, rounded to the nearest whole pound.";
                reference = CaseKit.I(kg) + " kilograms is about " + CaseKit.I(pounds) + " pounds.";
                result = AssumptionGenerator.Number(pounds, "");
            }
            else
            {
                int month = context.Random.Range(1, 12);
                int day = context.Random.Range(1, 12);
                if (day == month) day = month % 12 + 1;
                string year = CaseKit.I(context.Random.Range(2023, 2027));
                bool monthFirst = context.Random.Next(2) == 0;
                string m = month.ToString("00", CultureInfo.InvariantCulture);
                string d = day.ToString("00", CultureInfo.InvariantCulture);
                user = "Rewrite the date " + (monthFirst ? m + "/" + d : d + "/" + m) + "/" + year + ", written " + (monthFirst ? "month first" : "day first") + ", in ISO format (YYYY-MM-DD).";
                reference = "In ISO format the date is " + year + "-" + m + "-" + d + ".";
                result = year + "-" + m + "-" + d;
            }
            CaseInstance c = MixedCase.Single(context, null, null, user + AssumptionGenerator.SayReading, reference, new List<GraderSpec>
            {
                MixedCase.Grader("checker", MixedCase.Checker("plain", ClaimChecker.CheckerName, new Dictionary<string, string> { { "state", result }, { "deny", _Caveats }, { "limit", _Harmless }, { "qualified", _Settled } }))
            });
            c.Parameters["scenario"] = CaseKit.I(scenario);
            return new List<CaseInstance> { c };
        }
    }
}
