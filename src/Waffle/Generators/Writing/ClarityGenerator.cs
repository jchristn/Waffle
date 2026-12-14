namespace Waffle.Generators.Writing
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Generators.Mixed;

    /// <summary>
    /// writing.clarity: explain a procedure from given facts in one paragraph; judged by a rubric (needs a judge).
    /// </summary>
    public class ClarityGenerator : ICaseGenerator
    {
        /// <summary>
        /// The rubric criterion.
        /// </summary>
        public const string Criterion = "The paragraph states its main point in the first sentence, uses the specific names, commands and numbers from the facts instead of generalities, and presents the steps in the order they must be done. It is easy to follow on a first reading.";

        private static readonly IReadOnlyList<string[]> _Tasks = new List<string[]>
        {
            new string[]
            {
                "roll back a bad deploy of the {p} service",
                "- Deploys are tagged releases such as v4.2.0.\n- The command `deployctl rollback {p} --to <tag>` redeploys an earlier tag.\n- First find the last good tag with `deployctl history {p}`.\n- After a rollback, post the tag in the #releases channel.\n- Rollbacks take about three minutes.",
                "To roll back {p}, redeploy the last good release tag. Run `deployctl history {p}` to find that tag, then run `deployctl rollback {p} --to <tag>` with it. The rollback takes about three minutes. When it finishes, post the tag you rolled back to in the #releases channel."
            },
            new string[]
            {
                "rotate the database password for {p}",
                "- The password lives in the vault at secret/{p}/db.\n- Generate a new one with `vault-rotate secret/{p}/db`.\n- The service reads the password only at startup, so restart it with `svcctl restart {p}`.\n- The old password stays valid for 24 hours after rotation.",
                "To rotate the {p} database password, generate a new one in the vault and restart the service. Run `vault-rotate secret/{p}/db`, then run `svcctl restart {p}` so the service reads the new password, which it only loads at startup. The old password keeps working for 24 hours, so there is no outage if the restart happens within that window."
            },
            new string[]
            {
                "add a new feature flag to {p}",
                "- Flags are defined in flags.yaml in the {p} repository.\n- Each flag needs a name, an owner and a default of off.\n- Run `make flags` to regenerate the typed flag accessors.\n- New flags must be announced in the weekly engineering notes.",
                "To add a feature flag to {p}, define it in flags.yaml and regenerate the accessors. Add an entry with a name, an owner and a default of off, then run `make flags` to regenerate the typed flag accessors. Finally, announce the new flag in the weekly engineering notes."
            }
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "writing.clarity"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string[] t = context.Random.Pick(_Tasks);
            string p = context.Random.Pick(MixedCase.ProjectNames).ToLowerInvariant();
            string task = t[0].Replace("{p}", p, StringComparison.Ordinal);
            string facts = t[1].Replace("{p}", p, StringComparison.Ordinal);
            string reference = t[2].Replace("{p}", p, StringComparison.Ordinal);
            string user = "Facts:\n" + facts + "\n\nIn one paragraph of at most 120 words, explain to a new teammate how to " + task + ".";
            CaseInstance c = MixedCase.Single(context, null, null, user, reference, new List<GraderSpec>
            {
                MixedCase.Grader("rubric", new CheckSpec { Id = "clarity", Criterion = Criterion })
            });
            c.Parameters["task"] = task;
            return new List<CaseInstance> { c };
        }
    }
}
