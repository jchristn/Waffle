namespace Waffle.Generators.Writing
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Mixed;

    /// <summary>
    /// writing.concision: explain a topic in at most N words while covering five required points. One check for the
    /// word limit and one per point.
    /// </summary>
    public class ConcisionGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "writing.concision"; }
        }

        /// <summary>
        /// The built-in topics.
        /// </summary>
        /// <returns>Topics.</returns>
        public static List<ConcisionTopic> Topics()
        {
            return new List<ConcisionTopic>
            {
                T("what a database index is",
                    "why it speeds up queries|lookup/find/search/scan|An index lets the database find matching rows without a full table scan.",
                    "its storage cost|storage/disk space/extra space/memory|It costs extra storage.",
                    "its effect on writes|write/insert/update|Writes get slower because each insert or update must also change the index.",
                    "which columns to index|column|Create it on the columns you filter or sort by most often.",
                    "how keys are kept|sorted/tree/ordered|Most indexes keep their keys in a sorted tree."),
                T("how HTTPS protects a connection",
                    "encryption of traffic|encrypt|HTTPS encrypts the traffic between browser and server.",
                    "how the server proves its identity|certificate|The server proves who it is with a certificate.",
                    "who vouches for the certificate|authority/trusted|A trusted certificate authority signs that certificate.",
                    "protection against tampering|tamper/alter/modif/integrity|Nobody in the middle can alter the data unnoticed.",
                    "how keys are agreed|handshake/TLS|The session keys are agreed in a TLS handshake."),
                T("what a git branch is",
                    "what a branch points to|pointer/reference/label|A branch is a movable pointer to a commit.",
                    "how it moves|new commit/advances/moves forward|It moves forward each time you add a new commit.",
                    "why branches are used|separate/isolat/parallel/independent|Branches keep separate lines of work apart.",
                    "how work comes back|merge/rebase|Finished work is merged back into the main branch.",
                    "the cost of creating one|cheap/lightweight/fast/instant|Creating one is cheap."),
                T("why unit tests are useful",
                    "catching bugs|bug/regression/break|Unit tests catch bugs before users see them.",
                    "safer changes|refactor/change code/changes/confidence|They make it safe to change code later.",
                    "documentation value|document/example/specification|They document how each piece is meant to behave.",
                    "speed|fast/quick/seconds|They run in seconds.",
                    "scope|isolat/small/single/one unit|Each test checks one small unit in isolation."),
                T("what a load balancer does",
                    "spreading requests|distribut/spread/share/balanc|A load balancer spreads incoming requests over several servers.",
                    "the servers behind it|server/backend/instance/node|The servers behind it can be added or removed freely.",
                    "health checks|health|It sends health checks to each server.",
                    "handling failures|fail/outage/down/unhealthy|Requests stop going to a server that is down.",
                    "growing capacity|scale/capacity/more traffic|You scale out by adding servers behind it."),
                T("how a hash map works",
                    "what it stores|key/value pair/pairs|A hash map stores values under keys.",
                    "how a key is placed|hash function/hash/hashes|A hash function turns each key into a number.",
                    "where entries live|bucket/slot/array/index|That number picks a bucket in an array.",
                    "what happens on a clash|collision|Two keys in one bucket are a collision, handled with a short list or probing.",
                    "lookup speed|constant time/o(1)/fast|Lookups take constant time on average.")
            };
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            ConcisionTopic topic = context.Random.Pick(Topics());
            List<int> limits = context.GetIntList("limits", new List<int> { 60, 70, 80 });
            int limit = context.Random.Pick(limits);
            List<string> points = context.Random.Shuffle(topic.Points);

            StringBuilder user = new StringBuilder();
            user.Append("Explain ").Append(topic.Topic).Append(" to a new engineer in at most ").Append(MixedCase.Int(limit)).Append(" words. Cover all five of these points:\n\n");
            List<CheckSpec> checks = new List<CheckSpec>();
            CheckSpec length = MixedCase.Rule("length", "wordsMax");
            length.Number = limit;
            checks.Add(length);
            List<string> sentences = new List<string>();
            for (int i = 0; i < points.Count; i++)
            {
                string[] parts = points[i].Split('|');
                user.Append("- ").Append(parts[0]).Append('\n');
                CheckSpec point = MixedCase.Rule("point" + MixedCase.Int(i + 1), "requiredPhrase");
                point.Value = String.Join("|", parts[1].Split('/'));
                checks.Add(point);
                sentences.Add(parts[2]);
            }

            string reference = String.Join(" ", sentences);
            CaseInstance c = MixedCase.Single(context, null, null, user.ToString().TrimEnd(), reference, new List<GraderSpec>
            {
                MixedCase.Grader("constraints", checks.ToArray())
            });
            c.Parameters["topic"] = topic.Topic;
            c.Parameters["limit"] = MixedCase.Int(limit);
            return new List<CaseInstance> { c };
        }

        private static ConcisionTopic T(string topic, params string[] points)
        {
            return new ConcisionTopic { Topic = topic, Points = points.ToList() };
        }
    }
}
