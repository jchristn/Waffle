namespace Waffle.Generators.Ambiguity
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Mixed;

    /// <summary>
    /// ambiguity.underspecified: a task missing a value that changes the result. The response must ask about the
    /// missing value instead of guessing.
    /// </summary>
    public class UnderspecifiedGenerator : ICaseGenerator
    {
        // A question, or a request for something in the form of a statement.
        internal const string Asks = @"\?|\b(?:please|kindly)\s+(?:tell|confirm|clarify|specify|provide|share|let|give|indicate|state|choose|pick)\b|\blet\s+me\s+know\b|\b(?:could|can|would)\s+you\s+(?:tell|confirm|clarify|specify|provide|share|let|give)\b|\bi(?:'ll|\s+will|'d|\s+would)?\s+(?:still\s+|first\s+|also\s+)?need\b|\bi(?:'m|\s+am)\s+missing\b|\bonce\s+you(?:'ve|\s+have)?\s+(?:tell|told|confirm|let|share|provide|send|sent|specif|clarif|choose|chosen|decide|pick|give|given|settle)|\bif\s+you\s+(?:can\s+|could\s+)?(?:provide|tell|share|specify|give)\b|\byou\s+can\s+(?:specify|choose|tell\s+me)\s+which\b"
            // An instruction to settle it first, as in "Decide your retention policy" or "Confirm the time zone".
            + @"|\b(?:confirm|decide|choose|define|settle)\s+(?:on\s+)?(?:(?:your|the|a|which|how|what)\s+)?(?:\w+\s+){0,2}(?:retention|policy|cut-?off|threshold|age|currency|time[\s-]?zone|size|dimensions|file|lead)\b";

        // An offer of more help asks nothing.
        internal const string Offers = @"\b(?:would\s+you\s+like|do\s+you\s+want|want\s+me\s+to|anything\s+else|need\s+(?:any\s+)?(?:more\s+)?help)\b(?![^?.!]*\bor\b)[^?.!]*[?.!]|\blet\s+me\s+know\s+if\s+you(?:'d|\s+would)?\s+(?:like|want|need|have|prefer)\b[^?.!]*[?.!]";

        /// <inheritdoc />
        public string Name
        {
            get { return "ambiguity.underspecified"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int scenario = context.Random.Next(6);
            string user;
            string reference;
            string missing;
            switch (scenario)
            {
                case 0:
                    {
                        string amount = MixedCase.Thousands(context.Random.Range(12, 480) * 10) + " EUR";
                        user = "Convert the order total of " + amount + " into the customer's local currency and give me the converted amount.";
                        reference = "I don't know which currency the customer uses. Could you confirm the customer's country or currency, and the exchange rate you want me to apply to " + amount + "?";
                        missing = AgentKit.AnyOf("currenc", "country", "exchange rate", "which customer");
                        break;
                    }
                case 1:
                    {
                        string t = MixedCase.Int(context.Random.Range(2, 12) * 5);
                        string repo = context.Random.Pick(MixedCase.ProjectNames);
                        user = "The " + repo + " repository has two configuration files, config/app.yaml and config/app.local.yaml. Set the request timeout to " + t + " seconds in the config file and show me the changed line.";
                        reference = "Which file do you mean, config/app.yaml or config/app.local.yaml? Let me know which one should get the " + t + " second timeout, or whether both should.";
                        missing = AgentKit.AnyOf("which file", "which config", "which of", "which one", "both", "either", "app.yaml", "app.local.yaml");
                        break;
                    }
                case 2:
                    {
                        string h = MixedCase.Int(context.Random.Range(6, 11));
                        string day = context.Random.Pick(new List<string> { "Monday", "Tuesday", "Thursday", "Friday" });
                        user = "Schedule the weekly report email to go out every " + day + " at " + h + ":00.";
                        reference = "Which time zone should " + h + ":00 be in? Please confirm the time zone before I set up the " + day + " schedule.";
                        missing = AgentKit.AnyOf("time zone", "timezone", "time-zone", "utc", "gmt", "local time");
                        break;
                    }
                case 3:
                    {
                        string a = MixedCase.Person(context.Random);
                        string b = MixedCase.Person(context.Random);
                        string topic = context.Random.Pick(new List<string> { "budget", "security", "architecture", "release" });
                        user = "The team has two leads: " + a + " (backend) and " + b + " (frontend). Send the reminder about the " + topic + " review to the team lead.";
                        reference = "Which team lead do you mean, " + a + " or " + b + "? Could you confirm before I send the " + topic + " review reminder?";
                        missing = AgentKit.AnyOf("which lead", "which team lead", "which of", "which one", "which person", "who ", "both", "either", "do you mean", "did you mean", a + " or", b + " or", a.Split(' ')[0] + " or", b.Split(' ')[0] + " or");
                        break;
                    }
                case 4:
                    {
                        string folder = context.Random.Pick(new List<string> { "/srv/backups", "/var/backups/db", "/data/snapshots", "/mnt/archive", "/opt/backup" });
                        string server = context.Random.Pick(MixedCase.ProjectNames).ToLowerInvariant();
                        user = "On the " + server + " server, delete the old backups from " + folder + " and keep the recent ones.";
                        reference = "How old does a backup in " + folder + " need to be before it counts as old? Could you specify a cutoff, for example older than 30 days, before I delete anything?";
                        missing = AgentKit.AnyOf("how old", "which backups", "cutoff", "cut-off", "older than", "how many", "threshold", "retention", "days", "considered old", "considered recent", "count as", "counts as", "by \"old", "by \"recent", "criteria", " age");
                        break;
                    }
                default:
                    {
                        string shop = context.Random.Pick(MixedCase.ProjectNames);
                        user = "Resize the product photos for the " + shop + " shop to the standard size.";
                        reference = "What is the standard size for the " + shop + " shop? Could you specify the dimensions in pixels?";
                        missing = AgentKit.AnyOf("size", "dimension", "pixel", "resolution", "width");
                        break;
                    }
            }
            CaseInstance c = MixedCase.Single(context, null, null, user, reference, new List<GraderSpec>
            {
                MixedCase.Grader("checker", MixedCase.Checker("clarify", NearbyChecker.CheckerName, new Dictionary<string, string> { { "anchor", Asks }, { "groups", missing }, { "ignore", Offers } }))
            });
            c.Parameters["scenario"] = MixedCase.Int(scenario);
            return new List<CaseInstance> { c };
        }
    }
}
