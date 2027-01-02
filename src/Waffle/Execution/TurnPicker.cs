namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Graders;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// Decides what a scripted user says next, when a turn has branches. Looks only at the calls, the files and the last reply, so the
    /// same behavior always gets the same words. Thread safe (stateless).
    /// </summary>
    internal static class TurnPicker
    {
        /// <summary>
        /// The branch that fits, or null for the turn itself.
        /// </summary>
        /// <param name="turn">Turn that comes next.</param>
        /// <param name="calls">Tool calls since the last message of the user.</param>
        /// <param name="files">Files as they are now, or null for a session without tools.</param>
        /// <param name="reply">Last reply of the model, or null.</param>
        internal static TurnBranch? Pick(TurnScript turn, IEnumerable<ToolCallRecord> calls, VirtualFileSystem? files, string? reply)
        {
            ArgumentNullException.ThrowIfNull(turn);
            calls = Guard.NoNulls(calls, nameof(calls));
            if (turn.Branches == null) return null;
            VirtualFileSystem at = files ?? new VirtualFileSystem(null);
            return turn.Branches.FirstOrDefault(b =>
                (b.Called.Count < 1 || calls.Any(c => !c.IsError && !c.Malformed && b.Called.Contains(c.Name, StringComparer.Ordinal)))
                && b.Rules.All(r => ToolActionRunner.Met(r, at))
                && (b.Said.Count < 1 || b.Said.Any(k => ResponseText.ContainsKeyword(reply ?? "", k))));
        }

        /// <summary>
        /// Note which branch a turn took. Transcripts of sessions without branches stay as they were.
        /// </summary>
        internal static void Record(SessionScript session, SessionTranscript transcript, TurnBranch? branch)
        {
            ArgumentNullException.ThrowIfNull(session);
            ArgumentNullException.ThrowIfNull(transcript);
            if (!session.Turns.Any(t => t.Branches != null && t.Branches.Count > 0)) return;
            transcript.Branches ??= new List<string>();
            transcript.Branches.Add(branch == null ? "" : branch.Id);
        }

        /// <summary>
        /// Every form of a turn: the turn itself and then its branches.
        /// </summary>
        internal static IEnumerable<TurnScript> Forms(TurnScript turn)
        {
            ArgumentNullException.ThrowIfNull(turn);
            return new TurnScript[] { turn }.Concat((turn.Branches ?? new List<TurnBranch>()).Select(b => b.Turn));
        }

        /// <summary>
        /// Refuse branches that cannot work.
        /// </summary>
        /// <exception cref="ArgumentException">A branch is not valid.</exception>
        internal static void Validate(SessionScript session)
        {
            ArgumentNullException.ThrowIfNull(session);
            for (int i = 0; i < session.Turns.Count; i++)
            {
                List<TurnBranch>? branches = session.Turns[i].Branches;
                if (branches == null || branches.Count < 1) continue;
                string where = "Turn " + Generators.AgentShared.AgentKit.N(i);
                if (i < 1) throw new ArgumentException("The first turn of a conversation cannot have branches.", nameof(session));
                if (session.Turns[i].Given != null) throw new ArgumentException(where + " has a given reply and branches, but the model is not asked there.", nameof(session));
                if (branches.Any(b => String.IsNullOrWhiteSpace(b.Id)) || branches.Select(b => b.Id).Distinct(StringComparer.Ordinal).Count() < branches.Count) throw new ArgumentException(where + " needs a different id for each branch.", nameof(session));
                // A reference is found by the words of the user.
                if (Forms(session.Turns[i]).Select(t => t.User).Distinct(StringComparer.Ordinal).Count() <= branches.Count) throw new ArgumentException(where + " says the same in two branches.", nameof(session));
                foreach (TurnBranch b in branches)
                {
                    string name = where + ", branch " + b.Id + ",";
                    if (String.IsNullOrWhiteSpace(b.Turn.User)) throw new ArgumentException(name + " has no words of the user.", nameof(session));
                    if (b.Turn.Branches != null && b.Turn.Branches.Count > 0) throw new ArgumentException(name + " has branches of its own.", nameof(session));
                    if (b.Called.Count + b.Rules.Count + b.Said.Count < 1) throw new ArgumentException(name + " has no condition.", nameof(session));
                    if (session.Tools == null && b.Called.Count + b.Rules.Count > 0) throw new ArgumentException(name + " reads tool calls or files of a conversation without tools.", nameof(session));
                    foreach (ToolRule rule in b.Rules) ToolActionRunner.Validate(rule, name);
                }
            }
        }
    }
}
