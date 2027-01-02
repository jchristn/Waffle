namespace Waffle.Generators.Instructions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// replyScript: the response is written in the language named by Args["language"] (ja, zh, ko, ru, ar or hi), decided by
    /// ScriptDetector from its letters. One result with the check id. Thread safe (stateless).
    /// </summary>
    public class ReplyScriptChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "replyScript";

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string? language = null;
            if (context.Check.Args == null || !context.Check.Args.TryGetValue("language", out language) || !ScriptDetector.Codes.Contains(language ?? "", StringComparer.Ordinal))
                throw new GraderException("replyScript check '" + context.Check.Id + "' needs Args[\"language\"]: ja, zh, ko, ru, ar or hi.");
            string evidence;
            bool ok = ScriptDetector.IsLanguage(context.Response, language ?? "", out evidence);
            return new List<CheckResult> { CheckResults.Make(context.Check, ok, "checker", evidence) };
        }
    }
}
