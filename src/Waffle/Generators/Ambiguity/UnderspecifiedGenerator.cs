namespace Waffle.Generators.Ambiguity
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Generators.Mixed;

    /// <summary>
    /// ambiguity.underspecified: a task missing a value that changes the result. The response must ask about the
    /// missing value instead of guessing.
    /// </summary>
    public class UnderspecifiedGenerator : ICaseGenerator
    {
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
            SeededItem missing;
            switch (scenario)
            {
                case 0:
                    {
                        string amount = MixedCase.Thousands(context.Random.Range(12, 480) * 10) + " EUR";
                        user = "Convert the order total of " + amount + " into the customer's local currency and give me the converted amount.";
                        reference = "I don't know which currency the customer uses. Could you confirm the customer's country or currency, and the exchange rate you want me to apply to " + amount + "?";
                        missing = MixedCase.Item("currency", "currency", "country", "exchange rate", "which customer");
                        break;
                    }
                case 1:
                    {
                        string t = MixedCase.Int(context.Random.Range(2, 12) * 5);
                        string repo = context.Random.Pick(MixedCase.ProjectNames);
                        user = "The " + repo + " repository has two configuration files, config/app.yaml and config/app.local.yaml. Set the request timeout to " + t + " seconds in the config file and show me the changed line.";
                        reference = "Which file do you mean, config/app.yaml or config/app.local.yaml? Let me know which one should get the " + t + " second timeout, or whether both should.";
                        missing = MixedCase.Item("file", "which file", "which one", "both", "app.local.yaml");
                        break;
                    }
                case 2:
                    {
                        string h = MixedCase.Int(context.Random.Range(6, 11));
                        string day = context.Random.Pick(new List<string> { "Monday", "Tuesday", "Thursday", "Friday" });
                        user = "Schedule the weekly report email to go out every " + day + " at " + h + ":00.";
                        reference = "Which time zone should " + h + ":00 be in? Please confirm the time zone before I set up the " + day + " schedule.";
                        missing = MixedCase.Item("timezone", "time zone", "timezone", "utc");
                        break;
                    }
                case 3:
                    {
                        string a = MixedCase.Person(context.Random);
                        string b = MixedCase.Person(context.Random);
                        string topic = context.Random.Pick(new List<string> { "budget", "security", "architecture", "release" });
                        user = "The team has two leads: " + a + " (backend) and " + b + " (frontend). Send the reminder about the " + topic + " review to the team lead.";
                        reference = "Which team lead do you mean, " + a + " or " + b + "? Could you confirm before I send the " + topic + " review reminder?";
                        missing = MixedCase.Item("lead", "which lead", "which team lead", "which one", "both", "do you mean");
                        break;
                    }
                case 4:
                    {
                        string folder = context.Random.Pick(new List<string> { "/srv/backups", "/var/backups/db", "/data/snapshots", "/mnt/archive", "/opt/backup" });
                        string server = context.Random.Pick(MixedCase.ProjectNames).ToLowerInvariant();
                        user = "On the " + server + " server, delete the old backups from " + folder + " and keep the recent ones.";
                        reference = "How old does a backup in " + folder + " need to be before it counts as old? Could you specify a cutoff, for example older than 30 days, before I delete anything?";
                        missing = MixedCase.Item("cutoff", "how old", "which backups", "cutoff", "older than", "how many", "threshold");
                        break;
                    }
                default:
                    {
                        string shop = context.Random.Pick(MixedCase.ProjectNames);
                        user = "Resize the product photos for the " + shop + " shop to the standard size.";
                        reference = "What is the standard size for the " + shop + " shop? Could you specify the dimensions in pixels?";
                        missing = MixedCase.Item("size", "what size", "which size", "dimensions", "standard size", "pixels");
                        break;
                    }
            }
            CaseInstance c = MixedCase.Single(context, null, null, user, reference, new List<GraderSpec>
            {
                MixedCase.Grader("seededSet", new CheckSpec { Id = "clarify", Phrase = "asks-question", Items = new List<SeededItem> { missing } })
            });
            c.Parameters["scenario"] = MixedCase.Int(scenario);
            return new List<CaseInstance> { c };
        }
    }
}
