namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Hashing;
    using Waffle.Subjects;

    /// <summary>
    /// Finds the case, session and turn a request belongs to, and builds the reference reply. Used by the suite
    /// self-test and by stub models in tests; never by a real run. Thread safe after construction.
    /// </summary>
    public class ReferenceOracle
    {
        private readonly Dictionary<ulong, List<KeyValuePair<CaseInstance, int>>> _Index = new Dictionary<ulong, List<KeyValuePair<CaseInstance, int>>>();

        /// <summary>
        /// Instantiate over a set of cases.
        /// </summary>
        /// <param name="cases">Cases. Not null.</param>
        /// <exception cref="ArgumentNullException">Cases is null.</exception>
        public ReferenceOracle(IEnumerable<CaseInstance> cases)
        {
            cases = Guard.NoNulls(cases, nameof(cases));
            foreach (CaseInstance c in cases)
            {
                for (int s = 0; s < c.Sessions.Count; s++)
                {
                    SessionScript session = c.Sessions[s];
                    if (session.Turns.Count < 1) continue;
                    ulong key = Key(session.System, session.Turns[0].User);
                    List<KeyValuePair<CaseInstance, int>>? list;
                    if (!_Index.TryGetValue(key, out list))
                    {
                        list = new List<KeyValuePair<CaseInstance, int>>();
                        _Index[key] = list;
                    }
                    list.Add(new KeyValuePair<CaseInstance, int>(c, s));
                }
            }
        }

        /// <summary>
        /// Locate a request.
        /// </summary>
        /// <param name="request">Request. Not null.</param>
        /// <returns>Lookup, or null when the request matches no known case.</returns>
        public ReferenceLookup? Find(SubjectRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            ChatMessage? firstUser = request.Messages.FirstOrDefault(m => m.Role == MessageRoleEnum.User);
            if (firstUser == null) return null;
            List<KeyValuePair<CaseInstance, int>>? list;
            if (!_Index.TryGetValue(Key(request.System, firstUser.Content), out list) || list.Count < 1) return null;

            int userCount = request.Messages.Count(m => m.Role == MessageRoleEnum.User);
            int lastUser = request.Messages.FindLastIndex(m => m.Role == MessageRoleEnum.User);
            int step = request.Messages.Skip(lastUser + 1).Count(m => m.Role == MessageRoleEnum.Assistant);

            foreach (KeyValuePair<CaseInstance, int> kvp in list)
            {
                SessionScript session = kvp.Key.Sessions[kvp.Value];
                int turnIndex = userCount - 1;
                if (turnIndex < 0 || turnIndex >= session.Turns.Count) continue;
                bool same = true;
                TurnScript turn = session.Turns[turnIndex];
                int u = 0;
                foreach (ChatMessage m in request.Messages)
                {
                    if (m.Role != MessageRoleEnum.User) continue;
                    TurnScript? form = u >= session.Turns.Count ? null : TurnPicker.Forms(session.Turns[u]).FirstOrDefault(t => String.Equals(m.Content, t.User, StringComparison.Ordinal));
                    if (form == null)
                    {
                        same = false;
                        break;
                    }
                    turn = form;
                    u++;
                }
                if (!same) continue;
                return new ReferenceLookup { Case = kvp.Key, SessionIndex = kvp.Value, TurnIndex = turnIndex, Step = step, Turn = turn };
            }
            return null;
        }

        /// <summary>
        /// The reference reply for a lookup: the tool calls of the current step, or the final text once every step
        /// has been issued.
        /// </summary>
        /// <param name="lookup">Lookup. Not null.</param>
        /// <returns>Reply.</returns>
        public static SubjectResponse Reply(ReferenceLookup lookup)
        {
            ArgumentNullException.ThrowIfNull(lookup);
            List<int> steps = lookup.Turn.Reference.ToolCalls.Select(c => c.Step).Distinct().OrderBy(s => s).ToList();
            SubjectResponse response = new SubjectResponse { Usage = new TokenUsage { InputTokens = 10, OutputTokens = 10 }, ServedModel = "reference" };
            if (lookup.Step < steps.Count)
            {
                int stepValue = steps[lookup.Step];
                int i = 0;
                foreach (ToolCallPlan plan in lookup.Turn.Reference.ToolCalls.Where(c => c.Step == stepValue))
                {
                    response.ToolCalls.Add(new ToolCall
                    {
                        Id = "ref_" + lookup.TurnIndex.ToString(CultureInfo.InvariantCulture) + "_" + lookup.Step.ToString(CultureInfo.InvariantCulture) + "_" + (i++).ToString(CultureInfo.InvariantCulture),
                        Name = plan.Name,
                        ArgumentsJson = String.IsNullOrWhiteSpace(plan.ArgumentsJson) ? "{}" : plan.ArgumentsJson
                    });
                }
                return response;
            }
            response.Content = lookup.Turn.Reference.Text ?? "";
            return response;
        }

        private static ulong Key(string? system, string firstUser)
        {
            return Fnv1a.Hash64((system ?? "") + "\u001f" + (firstUser ?? ""));
        }
    }
}
