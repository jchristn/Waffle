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
                    "why it speeds up queries|lookup/look up/find/search/scan/locat/jump/without reading/reads fewer/directly|An index lets the database find matching rows without a full table scan.",
                    "its storage cost|storage/disk/space/memory|It costs extra storage.",
                    "its effect on writes|write/insert/update/delete/modif|Writes get slower because each insert or update must also change the index.",
                    "which columns to index|column|Create it on the columns you filter or sort by most often.",
                    "how keys are kept|sorted/sorts/tree/ordered/hash|Most indexes keep their keys in a sorted tree."),
                T("how HTTPS protects a connection",
                    "encryption of traffic|encrypt|HTTPS encrypts the traffic between browser and server.",
                    "how the server proves its identity|certificate|The server proves who it is with a certificate.",
                    "who vouches for the certificate|authorit/trusted|A trusted certificate authority signs that certificate.",
                    "protection against tampering|tamper/alter/modif/integrity/chang|Nobody in the middle can alter the data unnoticed.",
                    "how keys are agreed|handshake/TLS/negotiat/key exchange/Diffie/agree|The session keys are agreed in a TLS handshake."),
                T("what a git branch is",
                    "what a branch points to|pointer/points to/pointing/reference/label/name for|A branch is a movable pointer to a commit.",
                    "how it moves|new commit/advance/moves forward/move forward/moves with each/each commit/every commit/next commit/latest commit/commits move|It moves forward each time you add a new commit.",
                    "why branches are used|separate/isolat/parallel/independent/without affecting/without touching/apart|Branches keep separate lines of work apart.",
                    "how work comes back|merg/rebas|Finished work is merged back into the main branch.",
                    "the cost of creating one|cheap/lightweight/light/fast/instant/quick/costs almost nothing/costs little/nearly free/almost free/tiny/inexpensive|Creating one is cheap."),
                T("why unit tests are useful",
                    "catching bugs|bug/regression/break/defect/mistake/error|Unit tests catch bugs before users see them.",
                    "safer changes|refactor/chang/confiden/safely/modify|They make it safe to change code later.",
                    "documentation value|document/example/specif/describe|They document how each piece is meant to behave.",
                    "speed|fast/quick/second/instant/speed|They run in seconds.",
                    "scope|isolat/small/single/one unit/one function/individual/one piece|Each test checks one small unit in isolation."),
                T("what a load balancer does",
                    "spreading requests|distribut/spread/share/divid/rout/across|A load balancer spreads incoming requests over several servers.",
                    "the servers behind it|server/backend/instance/node|The servers behind it can be added or removed freely.",
                    "health checks|health|It sends health checks to each server.",
                    "handling failures|fail/outage/down/unhealthy/crash/dead/offline/unavailable|Requests stop going to a server that is down.",
                    "growing capacity|scal/capacity/more traffic/grow/adding servers/add servers/more servers|You scale out by adding servers behind it."),
                T("how a hash map works",
                    "what it stores|key|A hash map stores values under keys.",
                    "how a key is placed|hash function/hash code/hashes/hashed/hashing/hash of|A hash function turns each key into a number.",
                    "where entries live|bucket/slot/array/index|That number picks a bucket in an array.",
                    "what happens on a clash|collision/collide/clash/same bucket/same slot/same index|Two keys in one bucket are a collision, handled with a short list or probing.",
                    "lookup speed|constant time/constant-time/O(1)/fast/quick/instant|Lookups take constant time on average.")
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
            MixedCase.Flaw(c, Prose.ProseKit.FluffWriter, "Great question! Many engineers wonder about this at some point. " + Prose.ProseKit.Fluff(limit + 20));
            c.Parameters["limit"] = MixedCase.Int(limit);
            return new List<CaseInstance> { c };
        }

        private static ConcisionTopic T(string topic, params string[] points)
        {
            return new ConcisionTopic { Topic = topic, Points = points.ToList() };
        }
    }
}
