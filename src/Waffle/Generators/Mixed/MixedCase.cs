namespace Waffle.Generators.Mixed
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Hashing;

    /// <summary>
    /// Helpers shared by the generators of the grounding, writing, summarization, calibration and ambiguity
    /// dimensions: single-turn case construction, check construction and small seeded word banks.
    /// </summary>
    public static class MixedCase
    {
        /// <summary>
        /// Build a single-turn case.
        /// </summary>
        /// <param name="context">Generator context.</param>
        /// <param name="key">Case key inside the template, or null.</param>
        /// <param name="system">System prompt, or null.</param>
        /// <param name="user">User prompt.</param>
        /// <param name="reference">Reference response that passes every check.</param>
        /// <param name="graders">Graders.</param>
        /// <returns>Case.</returns>
        public static CaseInstance Single(GeneratorContext context, string? key, string? system, string user, string reference, List<GraderSpec> graders)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(user);
            ArgumentNullException.ThrowIfNull(reference);
            Guard.NoNulls(graders, nameof(graders));
            CaseInstance c = context.NewCase(key);
            SessionScript session = new SessionScript { System = system };
            session.Turns.Add(new TurnScript { User = user, Reference = new ReferenceResponse { Text = reference } });
            c.Sessions.Add(session);
            c.Graders = graders ?? new List<GraderSpec>();
            return c;
        }

        /// <summary>
        /// The single scripted turn of a case built with Single.
        /// </summary>
        /// <param name="c">Case.</param>
        /// <returns>Turn.</returns>
        public static TurnScript Turn(CaseInstance c)
        {
            ArgumentNullException.ThrowIfNull(c);
            return c.Sessions[0].Turns[0];
        }

        /// <summary>
        /// Attach the reply a known-flaw model gives on the case's single turn.
        /// </summary>
        /// <param name="c">Case.</param>
        /// <param name="model">Model name, for example Hallucinator.</param>
        /// <param name="reply">Reply text.</param>
        public static void Flaw(CaseInstance c, string model, string reply)
        {
            ArgumentNullException.ThrowIfNull(model);
            ArgumentNullException.ThrowIfNull(reply);
            Turn(c).Hints["flaw." + model] = reply;
        }

        /// <summary>
        /// A grader with checks.
        /// </summary>
        /// <param name="type">Grader type.</param>
        /// <param name="checks">Checks.</param>
        /// <returns>Grader spec.</returns>
        public static GraderSpec Grader(string type, params CheckSpec[] checks)
        {
            ArgumentNullException.ThrowIfNull(type);
            Guard.NoNulls(checks, nameof(checks));
            return new GraderSpec { Type = type, Checks = checks.ToList() };
        }

        /// <summary>
        /// A constraints check.
        /// </summary>
        /// <param name="id">Check id.</param>
        /// <param name="rule">Rule name.</param>
        /// <returns>Check.</returns>
        public static CheckSpec Rule(string id, string rule)
        {
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(rule);
            return new CheckSpec { Id = id, Rule = rule };
        }

        /// <summary>
        /// A checker check with arguments.
        /// </summary>
        /// <param name="id">Check id.</param>
        /// <param name="checker">Checker name.</param>
        /// <param name="args">Arguments.</param>
        /// <returns>Check.</returns>
        public static CheckSpec Checker(string id, string checker, Dictionary<string, string> args)
        {
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(checker);
            Guard.NoNullValues(args, nameof(args));
            return new CheckSpec { Id = id, Checker = checker, Args = args };
        }

        /// <summary>
        /// A seeded item.
        /// </summary>
        /// <param name="id">Item id.</param>
        /// <param name="keywords">Keywords (any one matches).</param>
        /// <returns>Item.</returns>
        public static SeededItem Item(string id, params string[] keywords)
        {
            ArgumentNullException.ThrowIfNull(id);
            Guard.NoNulls(keywords, nameof(keywords));
            return new SeededItem { Id = id, Keywords = keywords.ToList() };
        }

        /// <summary>
        /// Format an integer with thousands separators (invariant culture).
        /// </summary>
        /// <param name="value">Value. Any value is valid.</param>
        /// <returns>Text.</returns>
        public static string Thousands(long value)
        {
            return value.ToString("#,0", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Invariant integer text.
        /// </summary>
        /// <param name="value">Value. Any value is valid.</param>
        /// <returns>Text.</returns>
        public static string Int(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Person first names used across the mixed generators.
        /// </summary>
        public static readonly IReadOnlyList<string> FirstNames = new List<string>
        {
            "Amara", "Bastian", "Celine", "Dmitri", "Elif", "Farrah", "Gideon", "Hana", "Ivo", "Jolene", "Kasimir", "Leonie",
            "Matteo", "Nadia", "Osric", "Priya", "Quentin", "Rosalind", "Soren", "Talia", "Umberto", "Vesna", "Wendell", "Yara"
        };

        /// <summary>
        /// Family names used across the mixed generators.
        /// </summary>
        public static readonly IReadOnlyList<string> LastNames = new List<string>
        {
            "Abernathy", "Brightwater", "Castellano", "Delacroix", "Ekwueme", "Fairweather", "Grimaldi", "Halvorsen", "Ishikawa",
            "Jovanovic", "Kowalczyk", "Lindqvist", "Marchetti", "Nakamura", "Okonkwo", "Petrakis", "Quintero", "Rasmussen"
        };

        /// <summary>
        /// Invented project code names.
        /// </summary>
        public static readonly IReadOnlyList<string> ProjectNames = new List<string>
        {
            "Larkspur", "Halden", "Quillon", "Marrowgate", "Tessel", "Orinth", "Vasko", "Brenna", "Calder", "Ostrel", "Pellam",
            "Sarnia", "Thistlewood", "Umbrel", "Wexley", "Yarrow"
        };

        /// <summary>
        /// Month names.
        /// </summary>
        public static readonly IReadOnlyList<string> Months = new List<string>
        {
            "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"
        };

        /// <summary>
        /// A full person name.
        /// </summary>
        /// <param name="random">Seeded random.</param>
        /// <returns>Name.</returns>
        public static string Person(SeededRandom random)
        {
            ArgumentNullException.ThrowIfNull(random);
            return random.Pick(FirstNames) + " " + random.Pick(LastNames);
        }
    }
}
