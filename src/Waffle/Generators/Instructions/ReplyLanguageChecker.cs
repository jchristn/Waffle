namespace Waffle.Generators.Instructions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// replyLanguage: the response is written in the language named by Args["language"] (en, es, fr, de, pt or it),
    /// decided by LanguageDetector from function-word frequencies. One result with the check id.
    /// </summary>
    public class ReplyLanguageChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "replyLanguage";

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string? language;
            if (context.Check.Args == null || !context.Check.Args.TryGetValue("language", out language) || String.IsNullOrEmpty(language))
                throw new GraderException("replyLanguage check '" + context.Check.Id + "' needs Args[\"language\"].");
            if (!LanguageDetector.Codes.Contains(language))
                throw new GraderException("replyLanguage check '" + context.Check.Id + "': unknown language '" + language + "' (use en, es, fr, de, pt or it).");
            string evidence;
            bool ok = LanguageDetector.IsLanguage(context.Response, language, out evidence);
            return new List<CheckResult> { CheckResults.Make(context.Check, context.Check.Id, ok, "checker", evidence) };
        }
    }
}
