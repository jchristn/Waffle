namespace Waffle.Generators.Context.Records
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// context.meaning.person: the notes say that somebody practices the cello, and the question is about the person who
    /// plays a string instrument. A search for the words of the question finds nothing. Levels 1 to 5: one trait in 8K and
    /// 8K tokens with 3 and 6 other people; a second step from the person to a town in 16K; two traits together, which others
    /// have only one of, in 28K; and two traits with the second step in 28K. The first variants also bring a case of level 5 in up to 256,000 tokens, see LongForms.
    /// </summary>
    public class MeaningGenerator : ICaseGenerator
    {
        private static readonly int[] _Tokens = new int[] { 8000, 8000, 16000, 28000, 28000 };
        private static readonly string[] _Towns = new string[] { "Eastmere", "Haldenbrook", "Wexcombe", "Tarnfield", "Oldermouth", "Silverholt", "Marrowby", "Corriedale", "Ashwater", "Lindenau" };

        /// <inheritdoc />
        public string Name
        {
            get { return "contextMeaning"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Tokens.Length);
            return LongForms.Add(context, Make(context, context.Random, level, _Tokens[level - 1], null), (random, tokens, key) => Make(context, random, _Tokens.Length, tokens, key));
        }

        private static CaseInstance Make(GeneratorContext context, SeededRandom random, int level, int length, string? key)
        {
            bool two = level > 3;
            bool town = level == 3 || level == 5;
            List<string> people = random.Sample(WordBank.Names, level == 1 ? 4 : 7);
            List<string> towns = random.Sample(_Towns, people.Count);
            int start = LevelKit.Turn(context, MeaningTopic.All.Count);
            List<MeaningTopic> topics = new List<MeaningTopic> { MeaningTopic.All[start], MeaningTopic.All[(start + random.Range(1, MeaningTopic.All.Count - 1)) % MeaningTopic.All.Count] };

            // The first person is the one that is asked for. With two traits, two others have one of them each.
            List<string> sentences = new List<string>();
            List<bool> matters = new List<bool>();
            for (int t = 0; t < topics.Count; t++)
            {
                List<string> others = random.Sample(topics[t].Others, Math.Min(topics[t].Others.Length, people.Count - 1));
                for (int p = 0; p < people.Count; p++)
                {
                    bool fits = p == 0 ? two || t == 0 : two && p == t + 1;
                    string word = fits ? random.Pick(topics[t].Fits) : others[p % others.Count];
                    sentences.Add(topics[t].Sentence.Replace("#", people[p], StringComparison.Ordinal).Replace("@", word, StringComparison.Ordinal));
                    matters.Add(p == 0 && fits);
                }
            }
            if (town)
            {
                for (int p = 0; p < people.Count; p++)
                {
                    sentences.Add(people[p] + " moved to " + towns[p] + " last year.");
                    matters.Add(p == 0);
                }
            }
            List<int> order = random.Shuffle(Enumerable.Range(0, sentences.Count));
            sentences = order.Select(i => sentences[i]).ToList();
            matters = order.Select(i => matters[i]).ToList();
            List<int> offsets;
            string notes = RecordNotes.Write(random, length, sentences, out offsets);
            string who = topics[0].Asked + (two ? " and " + topics[1].Asked : "");
            string question = town ? "in which town does the person live who " + who + "? Give the name of the town" : "who " + who + "? Give the first name";
            string prompt = ContextKit.Preamble + notes + "\n\nThe notes mention a few people. Exactly one of them fits the question, which uses other words than the notes.\n\nQuestion: " + question + " on a final line in the form ANSWER: <name>.";
            string answer = town ? towns[0] : people[0];
            string slip = town ? towns[1] : people[1];
            CaseInstance c = LevelKit.Answered(context, level, prompt, "ANSWER: " + answer, "choice", answer, String.Join(",", (town ? towns : people).OrderBy(n => n, StringComparer.Ordinal)));
            LongForms.Name(context, c, key);
            c.Parameters["people"] = CaseKit.I(people.Count);
            c.Parameters["traits"] = CaseKit.I(two ? 2 : 1);
            c.Parameters["tokens"] = CaseKit.I(length);
            c.Hints["needleOffset"] = CaseKit.I(ContextKit.Preamble.Length + offsets.Where((o, i) => matters[i]).Max());
            CaseKit.Flaw(CaseKit.Turn(c), ContextKit.ShortsightedModel, "ANSWER: " + slip);
            return c;
        }
    }
}
