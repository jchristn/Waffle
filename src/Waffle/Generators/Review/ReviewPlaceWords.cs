namespace Waffle.Generators.Review
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Words about the topic of each defect. Reviewers word a defect in many ways; at the lines that have it, one such word
    /// is enough. They are too common to count anywhere else. Thread safe (immutable).
    /// </summary>
    public static class ReviewPlaceWords
    {
        private static readonly Dictionary<string, string[]> _Words = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["changes-any-record"] = new string[] { "owner", "user", "somebody", "someone", "anyone", "authoriz", "idor", "belong" },
            ["deletes-any-record"] = new string[] { "owner", "user", "somebody", "someone", "anyone", "authoriz", "idor", "belong", "delet" },
            ["no-not-found"] = new string[] { "changed", "affected", "raise", "throw", "exist", "silent", "success", "row", "ignored", "result" },
            ["text-in-sql"] = new string[] { "inject", "concat", "parameter", "placeholder", "escap", "bind", "quote", "interpolat" },
            ["order-in-sql"] = new string[] { "inject", "sort", "order", "column", "default", "title", "concat", "arbitrary" },
            ["other-shops"] = new string[] { "shop", "tenant", "leak" },
            ["logs-password"] = new string[] { "password", "credential", "secret", "sensitive" },
            ["logs-token"] = new string[] { "token", "credential", "secret", "sensitive", "session" },
            ["unknown-name-passes"] = new string[] { "none", "null", "undefined", "exist", "missing", "crash", "inverted" },
            ["prices-lost"] = new string[] { "copy", "copied", "lost", "lose", "price", "0", "update", "data" },
            ["required-without-default"] = new string[] { "default", "null", "fail", "existing" },
            ["cents-cut-off"] = new string[] { "round", "cent", "cast", "integer", "precision", "lose", "lost" },
            ["known-key"] = new string[] { "key", "secret", "default", "start" },
            ["certificates-unchecked"] = new string[] { "default", "off", "disabled", "insecure", "check", "verif" },
            ["details-shown"] = new string[] { "default", "details", "enabled", "visitor", "leak", "expos" },
            ["accepts-zero"] = new string[] { "zero", "0", "positive", "below 1", "less than 1", "< 1", "<= 0", "at least 1", "no-op" },
            ["auditor-writes"] = new string[] { "auditor", "write", "permission", "right" },
            ["blank-lines"] = new string[] { "blank", "empty", "whitespace", "skip", "trim", "strip" },
            ["constant-pause"] = new string[] { "pause", "delay", "wait", "sleep", "interval", "* 2", "multipl", "doubl" },
            ["counts-last-day"] = new string[] { "last", "end", "upper", "inclusive", "exclusive", "<", "half-open" },
            ["cuts-value"] = new string[] { "split", "equals", "truncat", "`=`", "cut", "first", "maxsplit", "partition", "indexof" },
            ["every-role"] = new string[] { "every", "all", "any", "one", "single", "quantifier" },
            ["first-page"] = new string[] { "first", "offset", "index", "start", "skip", "subtract", "- 1", "begin" },
            ["first-role-only"] = new string[] { "first", "later", "remaining", "loop", "never reach", "return" },
            ["first-wins"] = new string[] { "first", "last", "later", "earlier", "duplicate name", "duplicate key", "repeated", "overrid", "overwrit", "replac", "discard", "again" },
            ["ignores-case"] = new string[] { "ignores case", "case-", "lower case", "upper case", "same word", "ordinal" },
            ["keeps-only-last"] = new string[] { "added", "adding", "sum", "accumulat", "reassign", "replace", "overwrit", "+=", "accumulator", "each" },
            ["last-error-lost"] = new string[] { "last", "final", "raise", "lost", "none", "unreachable", "dead code", "never", "range" },
            ["lock-never-released"] = new string[] { "lock", "mutex", "unlock", "defer", "hang" },
            ["missing-await"] = new string[] { "await", "promise", "catch", "async", "return" },
            ["never-closed"] = new string[] { "close", "leak", "dispos", "file handle", "descriptor", "resource", "cleanup", "defer", "using" },
            ["never-counted"] = new string[] { "store", "save", "write", "written", "persist", "updat", "count", "lost", "increment", "assign" },
            ["never-stored"] = new string[] { "store", "save", "write", "cache", "put", "populat", "set" },
            ["no-limit"] = new string[] { "limit", "unbounded", "every row", "all rows", "memory", "too many", "cap" },
            ["no-lock"] = new string[] { "lock", "thread", "synchron", "concurren", "race", "simultan", "atomic", "parallel" },
            ["no-stock-check"] = new string[] { "negative", "enough", "insufficient", "available", "more than", "check", "below" },
            ["one-attempt-too-many"] = new string[] { "one more", "extra!", "once more", "too many", "attempts + 1", ">=", "off by one", "additional", "attempts" },
            ["one-too-many"] = new string[] { "once more", "extra!", "more than", ">=", "boundary", "too many", "additional", "threshold" },
            ["only-prefix"] = new string[] { "prefix", "start", "begin", "anywhere", "middle", "contain", "inside" },
            ["other-accounts"] = new string[] { "account", "customer", "owner" },
            ["overwrites-target"] = new string[] { "replace", "overwrit", "+=", "increment", "added", "adding", "lose", "lost", "previous", "existing" },
            ["read-error-lost"] = new string[] { "error", ".err()", "fail", "partial", "silent" },
            ["refuses-all"] = new string[] { "<=", "equal", "exact", "all", "entire", "complete", "strict!", "empty", "<", "full" },
            ["retries-everything"] = new string[] { "except", "catch", "every error", "any error", "transient", "broad", "only", "specific", "permanent" },
            ["reversed-age"] = new string[] { "revers", "invert", "backward", "expired", "stale", "fresh", ">=", "wrong way", "flip", "opposite", "comparison" },
            ["short-page"] = new string[] { "last", "- 1", "short", "fewer", "too few", "end index", "missing", "one less", "drop" },
            ["size-limit"] = new string[] { "max", "min", "cap", "clamp", "larger", "upper", "at most" },
            ["skips-first-day"] = new string[] { "first", "start", ">=", "lower", "exclusive", "inclusive", "excluded", "opening" },
            ["sql-injection"] = new string[] { "inject", "parameter", "concat", "interpolat", "placeholder", "escap", "string format", "f-string", "bind", "attacker", "untrusted", "user input" },
            ["stops-at-cancelled"] = new string[] { "break", "continue", "stop", "exit", "cancelled", "skip", "follow", "after", "rest" },
            ["stops-at-empty-line"] = new string[] { "empty", "blank", "stop", "end of", "early", "end", "null" },
            ["swapped-entry"] = new string[] { "swap", "order", "mixed", "revers", "tuple", "wrong way", "sequence", "position", "unpack" },
            ["unknown-role-throws"] = new string[] { "throw", "exception", "crash", "trygetvalue", "keynotfound", "unknown", "missing", "default", "not in" },
            ["wrong-key"] = new string[] { "key!", "literal", "quot", "string!" },
            ["wrong-order"] = new string[] { "order", "sort", "desc", "asc", "newest", "oldest", "revers" },
            ["minutes-as-hours"] = new string[] { "minute", "hour", "* 60", "convert" },
            ["times-swapped"] = new string[] { "order", "swap", "revers", "negative", "argument", "never" },
            ["partial-as-full"] = new string[] { "partial", "fewer", "less", "full", "truthy", "zero", "enough", "line.count" },
            ["releases-too-much"] = new string[] { "taken", "reserved", "amount", "asked", "requested", "more than", "more pieces", "too much", "too many", "inflat" },
            ["euros-as-cents"] = new string[] { "euro", "cent", "100", "convert" },
            ["taxed-twice"] = new string[] { "tax", "twice", "already", "doubl" },
            ["skips-page-zero"] = new string[] { "first", "0", "zero", "skip", "miss", "start" },
            ["ends-at-gap"] = new string[] { "has_more", "hasmore", "early", "short", "empty", "hidden", "stop", "ends", "more pages", "later pages" },
            ["deposit-before-withdraw"] = new string[] { "before", "first", "atomic", "order", "already", "fails", "insufficient", "created", "cannot" },
            ["off-by-one"] = new string[] { "one more", "multiple", "extra!", "empty", "off by one", "ceil", "round", "- 1", "exact", "remainder" },
            ["size-not-lowered"] = new string[] { "max_page_size", "maximum", "cap", "clamp", "lower", "limit", "min", "page()" },
            ["all-instead-of-any"] = new string[] { "all", "any", "every", "one", "single", "quantifier" },
            ["auditor-may-withdraw"] = new string[] { "auditor", "withdraw", "permission", "right" },
            ["missing-tenant"] = new string[] { "tenant", "customer", "other" },
            ["missing-lock"] = new string[] { "lock", "thread", "synchron", "concurren", "guard", "race" },
            ["check-then-delete"] = new string[] { "race", "between", "atomic", "two statements", "two steps", "concurren", "lock", "after", "single statement", "arriv" },
            ["retries-rejected"] = new string[] { "reject", "permanent", "except", "transient", "broad", "only", "specific" },
            ["swallows-last-error"] = new string[] { "none", "raise", "last", "final", "swallow", "lost", "caller", "silent", "never" },
            ["wrong-month-match"] = new string[] { "year", "month", "day", "substring", "startswith", "prefix" },
            ["float-cents"] = new string[] { "float", "integer", "int", "precision", "round", "exact", "drift", "decimal" },
            ["empty-entries"] = new string[] { "empty", "indexerror", "no entries", "none", "crash", "check", "guard" },
            ["entry-lost"] = new string[] { "before", "removed", "popped", "lost", "refused", "fails", "restore", "put back", "mutat", "modif", "append", "after", "history" }
        };

        /// <summary>
        /// The place keywords of a defect. Words of up to three letters match whole words only, longer ones match from the
        /// start of a word, so "all" is not found in "call", while "truncat" is found in "truncated". A word that ends in "!"
        /// matches as a whole, so "extra!" is not found in "extract".
        /// </summary>
        /// <param name="defect">Defect id. Not null.</param>
        /// <returns>A new list, or null when the defect has none.</returns>
        /// <exception cref="ArgumentNullException">Defect is null.</exception>
        public static List<string>? For(string defect)
        {
            ArgumentNullException.ThrowIfNull(defect);
            string[]? words;
            return _Words.TryGetValue(defect, out words) ? words.Select(Pattern).ToList() : null;
        }

        private static string Pattern(string word)
        {
            string bare = word.TrimEnd('!');
            if (!bare.All(Char.IsLetterOrDigit)) return word;
            return "re:\\b" + Regex.Escape(bare) + (bare.Length <= 3 || bare.Length < word.Length ? "\\b" : "");
        }
    }
}
