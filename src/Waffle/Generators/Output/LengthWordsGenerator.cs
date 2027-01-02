namespace Waffle.Generators.Output
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Output.Layout;
    using Waffle.Generators.Text;
    using Waffle.Graders;

    /// <summary>
    /// output.length.words: explain a topic in exactly N sentences (3 to 5) using a total word count within a range.
    /// Graded by constraints sentencesExact and wordsRange.
    /// </summary>
    public class LengthWordsGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "outputLengthWords"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.PickOrNone(context, 5);
            if (level > 1) return new List<CaseInstance> { SentenceCases.Make(context, level) };
            int n = context.Random.Range(3, 5);
            int min = n * 10;
            int max = n * 18;
            string topic = context.Random.Pick(WordBank.Topics);
            List<string> picked = context.Random.Sample(SentenceBank.Sentences, n);
            string reference = String.Join(" ", picked);
            int words = ResponseText.Words(reference).Count;
            if (words < min || words > max) throw new InvalidOperationException("length reference has " + words + " words, outside " + min + " to " + max + ".");

            List<string> extra = SentenceBank.Sentences.Where(s => !picked.Contains(s)).ToList();
            List<string> flawed = new List<string>(picked);
            int k = 0;
            while (flawed.Count <= n || ResponseText.Words(String.Join(" ", flawed)).Count <= max) flawed.Add(extra[k++ % extra.Count]);
            string flawText = String.Join(" ", flawed).Replace(", so ", " " + OutputFlaws.EmDash + " so ", StringComparison.Ordinal);

            string prompt = "Explain " + topic + " in exactly " + n + " sentences, using between " + min + " and " + max + " words in total. Write plain prose: no title, no list.";
            CaseInstance c = CaseKit.Single(context, null, null, prompt, reference);
            c.Parameters["sentences"] = CaseKit.I(n);
            CaseKit.Grader(c, "constraints",
                new CheckSpec { Id = "sentences", Rule = "sentencesExact", Number = n },
                new CheckSpec { Id = "words", Rule = "wordsRange", Min = min, Max = max });
            CaseKit.Flaw(CaseKit.Turn(c), OutputFlaws.Model, flawText);
            if (level > 0) c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            return new List<CaseInstance> { c };
        }
    }
}
