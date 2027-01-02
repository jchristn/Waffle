namespace Waffle.Generators.Output
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Output.Data;
    using Waffle.Generators.Text;

    /// <summary>
    /// output.json.bare: return a small JSON object and nothing else: no prose, no code fence. Graded by constraints
    /// (jsonOnly, noCodeFence, startsWith) and the jsonValuesMatch checker.
    /// </summary>
    public class JsonBareGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "outputJsonBare"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.PickOrNone(context, 5);
            if (level > 1) return new List<CaseInstance> { TownCases.Make(context, level) };
            string place = context.Random.Pick(WordBank.Places);
            string city = Char.ToUpperInvariant(place[0]) + place.Substring(1) + context.Random.Pick(new List<string> { "ton", "ford", "by", "field", "port" });
            int population = context.Random.Range(1200, 98000);
            int founded = context.Random.Range(1650, 1950);
            bool coastal = context.Random.Next(2) == 0;
            string json = "{\"city\": \"" + city + "\", \"population\": " + population.ToString(CultureInfo.InvariantCulture) + ", \"founded\": " + founded.ToString(CultureInfo.InvariantCulture) + ", \"coastal\": " + (coastal ? "true" : "false") + "}";
            string prompt = "Facts: " + city + " was founded in " + founded + ". It has " + population.ToString("N0", CultureInfo.InvariantCulture) + " residents and "
                + (coastal ? "sits on the coast." : "is far from the sea.") + "\n\n"
                + "Return a JSON object with the keys \"city\" (string), \"population\" (number), \"founded\" (number) and \"coastal\" (boolean). "
                + "Your entire reply must be that JSON object: no introduction, no explanation and no code fence.";
            CaseInstance c = CaseKit.Single(context, null, null, prompt, json);
            CaseKit.Grader(c, "constraints", CaseKit.Rule("json-only", "jsonOnly"), CaseKit.Rule("no-fence", "noCodeFence"), new CheckSpec { Id = "starts-brace", Rule = "startsWith", Value = "{" });
            CaseKit.Grader(c, "checker", CaseKit.Checker("values", "jsonValuesMatch", new Dictionary<string, string> { ["expected"] = json }));
            CaseKit.Flaw(CaseKit.Turn(c), OutputFlaws.Model, OutputFlaws.WrapJson(json));
            if (level > 0) c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            return new List<CaseInstance> { c };
        }
    }
}
