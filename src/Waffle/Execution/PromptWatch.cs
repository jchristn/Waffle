namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Subjects;

    /// <summary>
    /// Compares the input tokens that an endpoint reports with the prompts of one session, to notice that it cut one. Not thread safe.
    /// <para>In a pilot of three models, 12 prompts were cut. The endpoint then reported 0.33 to 0.38 of the estimate, and at least 0.76 of
    /// it for every whole prompt. Within a turn the count grew with every tool round, by at least 0.56 of the estimate of what was
    /// added. The limits below lie between what whole and cut prompts gave.</para>
    /// </summary>
    internal sealed class PromptWatch
    {
        private const double _LeastShare = 0.6;
        private const double _LeastGrowth = 0.25;
        private const long _LeastPrompt = 1000;
        // Fewer tokens are not a count of such a prompt: a server may count only what it had not kept from an earlier request.
        private const long _LeastReport = 512;

        private int _Seen = 0;
        private int _Turn = -1;
        private long _Reported = 0;

        /// <summary>
        /// Check a reply.
        /// </summary>
        /// <param name="system">System prompt, or null.</param>
        /// <param name="history">Messages of the request, those of earlier requests first. Not null.</param>
        /// <param name="turn">Turn of the request.</param>
        /// <param name="usage">Tokens that the endpoint reported, or null.</param>
        /// <exception cref="PromptCutException">The endpoint read only a part of the prompt.</exception>
        internal void Check(string? system, IReadOnlyList<ChatMessage> history, int turn, TokenUsage? usage)
        {
            ArgumentNullException.ThrowIfNull(history);
            long given = PromptTokens.Estimate(system) + PromptTokens.Given(history);
            long added = PromptTokens.Given(history.Skip(_Seen));
            bool first = _Seen == 0;
            bool sameTurn = !first && turn == _Turn;
            long before = _Reported;
            // Some providers count tokens that came from a cache apart.
            long reported = usage == null ? 0 : usage.InputTokens + (usage.CachedInputTokens ?? 0) + (usage.CacheWriteTokens ?? 0);
            _Seen = history.Count;
            _Turn = turn;
            _Reported = reported;
            if (reported < _LeastReport) return;
            // A server that counts only the new text of a conversation has not cut anything.
            if (!first && reported >= added * 0.7 && reported <= added * 1.4 + 200) return;
            if (given >= _LeastPrompt && reported < given * _LeastShare) throw new PromptCutException(reported, given);
            if (sameTurn && before >= _LeastPrompt && reported < before + added * _LeastGrowth) throw new PromptCutException(reported, Math.Max(given, before + added));
        }
    }
}
