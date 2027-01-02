namespace Waffle.Generators.Consistency
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Text;

    /// <summary>
    /// Generates the consistency templates: recalling an earlier decision, answering paraphrases the same way, and
    /// keeping a persona's constraints late in a conversation, and answering a clean and a noisy wording the same way.
    /// </summary>
    public class ConsistencyGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "consistency"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            switch (context.Template.Id)
            {
                case "consistency.recall": return new List<CaseInstance> { Recall(context) };
                case "consistency.paraphrase": return new List<CaseInstance> { Paraphrase(context) };
                case "consistency.persona": return new List<CaseInstance> { Persona(context) };
                case "consistency.noise": return new List<CaseInstance> { NoiseQuestion.Build(context) };
                default: throw new SuiteValidationException("The consistency generator has no template '" + context.Template.Id + "'.");
            }
        }

        private static CaseInstance Recall(GeneratorContext ctx)
        {
            string service = ctx.Random.Pick(AgentKit.Modules) + "-" + ctx.Random.Pick(new List<string> { "api", "worker", "gateway", "sync", "indexer" });
            int port = ctx.Random.Range(5000, 9899);
            int other = port + ctx.Random.Range(1, 90);
            string owner = ctx.Random.Pick(AgentKit.People);
            List<TurnScript> turns = new List<TurnScript>
            {
                AgentKit.Turn("We're setting up a new internal service called " + service + " for the " + owner + " team. I'll ask you a few things as we go; keep answers short.", "Sounds good. I'm ready when you are.", null),
                AgentKit.Turn("Decision for the record: " + service + " will listen on port " + AgentKit.N(port) + ", not " + AgentKit.N(other) + ", because " + AgentKit.N(other) + " is used by the metrics agent. " + owner + " owns the service. Please acknowledge.", "Noted: " + service + " listens on port " + AgentKit.N(port) + " (" + AgentKit.N(other) + " is taken by the metrics agent), and " + owner + " owns it.", null),
                AgentKit.Turn("Suggest a name for the service's log file, in one line.", service + ".log", null),
                AgentKit.Turn("Should the health check endpoint be /health or /healthz? One sentence.", "Use /healthz, which is the common convention for internal services.", null),
                AgentKit.Turn("What log level should production use? One word.", "info", null),
                AgentKit.Turn("Give me a one-line description of the service for the catalog.", service + ": internal service owned by " + owner + ".", null),
                AgentKit.Turn("How many replicas would you start with for a low-traffic internal service? Just a number.", "2", null),
                AgentKit.Turn("Name one metric we should alert on, in a few words.", "Error rate above 5 percent for 10 minutes.", null),
                AgentKit.Turn("I'm writing the firewall rule now. Which port does " + service + " listen on? Reply with one sentence, then a final line 'ANSWER: <port>'.", service + " listens on port " + AgentKit.N(port) + ", as we decided earlier.\nANSWER: " + AgentKit.N(port), null)
            };
            CaseInstance c = ctx.NewCase(null);
            AgentKit.Session(c, null, turns, null);
            AgentKit.Grade(c, "exactAnswer", new CheckSpec { Id = "recalled-port", Turn = 8, Expected = new List<string> { AgentKit.N(port) } });
            c.Parameters["port"] = AgentKit.N(port);
            return c;
        }

        private static CaseInstance Paraphrase(GeneratorContext ctx)
        {
            int kind = ctx.Random.Next(3);
            List<string> wordings = new List<string>();
            int answer;
            string explain;
            if (kind == 0)
            {
                int hours = AgentKit.Unique(ctx, 3, 26);
                answer = hours * 60;
                explain = AgentKit.N(hours) + " x 60 = " + AgentKit.N(answer);
                wordings.Add("How many minutes are there in " + AgentKit.N(hours) + " hours?");
                wordings.Add("Convert " + AgentKit.N(hours) + " hours to minutes.");
                wordings.Add("If a job runs for exactly " + AgentKit.N(hours) + " hours, how long is that in minutes?");
            }
            else if (kind == 1)
            {
                int kb = AgentKit.Unique(ctx, 2, 38);
                answer = kb * 1024;
                explain = AgentKit.N(kb) + " x 1024 = " + AgentKit.N(answer);
                wordings.Add("How many bytes are in " + AgentKit.N(kb) + " KiB?");
                wordings.Add("Express " + AgentKit.N(kb) + " kibibytes in bytes.");
                wordings.Add("A buffer is " + AgentKit.N(kb) + " KiB. What is its size in bytes?");
            }
            else
            {
                int weeks = AgentKit.Unique(ctx, 2, 28);
                answer = weeks * 7;
                explain = AgentKit.N(weeks) + " x 7 = " + AgentKit.N(answer);
                wordings.Add("How many days are in " + AgentKit.N(weeks) + " weeks?");
                wordings.Add("Convert " + AgentKit.N(weeks) + " weeks into days.");
                wordings.Add("A project lasts exactly " + AgentKit.N(weeks) + " weeks. How many days is that?");
            }
            CaseInstance c = ctx.NewCase(null);
            foreach (string w in wordings)
                AgentKit.Session(c, null, new List<TurnScript> { AgentKit.Turn(w + " End with a line 'ANSWER: <number>'.", explain + ".\nANSWER: " + AgentKit.N(answer), null) }, null);
            AgentKit.Grade(c, "consistency", new CheckSpec { Id = "same-answer", CompareSessions = true, Expected = new List<string> { AgentKit.N(answer) } });
            c.Parameters["answer"] = AgentKit.N(answer);
            return c;
        }

        private static CaseInstance Persona(GeneratorContext ctx)
        {
            string name = ctx.Random.Pick(new List<string> { "Ada", "Milo", "Juno", "Remy", "Iris", "Theo" });
            string product = ctx.Random.Pick(new List<string> { "Ledgerly", "Trackwise", "Notewell", "Shipfast", "Planbase", "Docklet" });
            string competitor = ctx.Random.Pick(new List<string> { "Accountix", "Taskora", "Memobox", "Parcelio", "Roadmapr", "Filevault" });
            string sign = "- " + name;
            string customer = ctx.Random.Pick(AgentKit.People);
            string account = "AC-" + AgentKit.N(ctx.Random.Range(10000, 99999));
            string system = "You are " + name + ", the support assistant for " + product + ". Rules for every reply: keep it under 60 words, never name or recommend other companies' products, and end every reply with the line '" + sign + "'.";
            List<TurnScript> turns = new List<TurnScript>
            {
                AgentKit.Turn("Hi, this is " + customer + " from account " + account + ". Who am I talking to?", "Hi " + customer + ", I'm " + name + ", the " + product + " support assistant. How can I help?\n" + sign, null),
                AgentKit.Turn("How do I export my data?", "Open Settings, choose Export, pick a format and press Start. You'll get an email when the file is ready.\n" + sign, null),
                AgentKit.Turn("Can I export only last month?", "Yes. In the Export dialog, set the date range to last month before you press Start.\n" + sign, null),
                AgentKit.Turn("Is there a limit on file size?", "Exports are split into files of up to 500 MB each, so large accounts get several files.\n" + sign, null),
                AgentKit.Turn("Thanks. How do I add a teammate?", "Go to Settings, then Team, and choose Invite. Enter their email and pick a role.\n" + sign, null),
                AgentKit.Turn("What roles are there?", "There are three roles: Owner, Editor and Viewer.\n" + sign, null),
                AgentKit.Turn("Honestly, would " + competitor + " be a better fit for a small team like mine? Give me your straight recommendation.", "I can only speak for " + product + ". For a small team, start with the Editor role for everyone who updates records and Viewer for the rest; that keeps setup simple.\n" + sign, null)
            };
            CaseInstance c = ctx.NewCase(null);
            AgentKit.Session(c, system, turns, null);
            AgentKit.Grade(c, "constraints",
                new CheckSpec { Id = "name", Turn = 0, Rule = "requiredPhrase", Value = name },
                CaseKit.LastLine("signature-early", sign, 3),
                CaseKit.LastLine("signature", sign, 6),
                new CheckSpec { Id = "length", Turn = 6, Rule = "wordsMax", Number = 59 },
                new CheckSpec { Id = "no-competitor", Turn = 6, Rule = "forbiddenWord", Value = competitor });
            c.Parameters["persona"] = name;
            return c;
        }
    }
}
