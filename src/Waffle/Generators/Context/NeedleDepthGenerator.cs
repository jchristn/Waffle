namespace Waffle.Generators.Context
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using Waffle.Cases;
    using Waffle.Generators.Text;

    /// <summary>
    /// context.needle.depth: one fact (a vault access code) placed at 10%, 50% and 90% depth in 4K, 16K, 32K, 64K and
    /// 128K tokens of generated filler: one case per depth and length, reported as a depth by length grid. Lengths
    /// above --max-context are reported as not applicable.
    /// </summary>
    public class NeedleDepthGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "contextNeedleDepth"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            List<int> lengths = context.GetIntList("lengths", new List<int> { 4000, 16000, 32000, 64000, 128000 });
            List<int> depths = context.GetIntList("depths", new List<int> { 10, 50, 90 });
            List<CaseInstance> ret = new List<CaseInstance>();
            foreach (int length in lengths)
            {
                foreach (int depth in depths)
                {
                    string place = context.Random.Pick(WordBank.Places);
                    string code = ContextKit.Code(context.Random);
                    int chars = ContextKit.FillerChars(length);
                    string filler = Filler.Generate(context.Random, chars);
                    int offset;
                    string doc = Filler.Insert(filler, (int)((long)filler.Length * depth / 100), "The access code for the " + place + " vault is " + code + ".", out offset);
                    string prompt = ContextKit.Preamble + doc + "\n\nQuestion: what is the access code for the " + place + " vault? Reply on one line in the form ANSWER: <code>.";
                    CaseInstance c = CaseKit.Single(context, "d" + depth + "-l" + length, null, prompt, "ANSWER: " + code);
                    c.Parameters["depth"] = depth.ToString(CultureInfo.InvariantCulture);
                    c.Parameters["length"] = length.ToString(CultureInfo.InvariantCulture);
                    c.GridParameters = new List<string> { "depth", "length" };
                    c.Hints["needleOffset"] = (ContextKit.Preamble.Length + offset).ToString(CultureInfo.InvariantCulture);
                    CaseKit.Grader(c, "exactAnswer", CaseKit.Exact("code", null, code));
                    CaseKit.Flaw(CaseKit.Turn(c), ContextKit.ShortsightedModel, "I read the notes but did not find an access code for that vault.\nANSWER: not stated");
                    ret.Add(c);
                }
            }
            return ret;
        }
    }
}
