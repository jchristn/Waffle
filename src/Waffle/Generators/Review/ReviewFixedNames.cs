namespace Waffle.Generators.Review
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Hashing;

    /// <summary>
    /// Names, numbers and surroundings that a case draws for one of the ledger changes. The same words replace those of the
    /// written change everywhere: in the file, the request, the defects and their keywords.
    /// </summary>
    internal sealed class ReviewFixedNames
    {
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(2);
        private static readonly Regex _Start = new Regex(@"(?m)^ \|(?:class |def |[A-Z_]+ = )", RegexOptions.CultureInvariant, _Timeout);

        // All start with a consonant apart from the first, and all roles with a vowel, so that the articles fit.
        private static readonly string[] _Nouns = new string[] { "account", "wallet", "purse", "budget", "fund" };
        private static readonly string[] _Folders = new string[] { "ledger", "bank", "treasury", "cashbox", "payroll" };
        private static readonly string[] _Tenants = new string[] { "tenant", "company", "branch", "region", "club" };
        private static readonly string[] _Roles = new string[] { "auditor", "inspector", "observer", "examiner", "assessor" };

        private static readonly string[][] _Functions = new string[][]
        {
            new string[] { "transfer", "move_cents", "send_cents", "shift_money" },
            new string[] { "page_count", "count_pages", "number_of_pages", "pages_needed" },
            new string[] { "allowed_any", "any_allowed", "one_role_allows", "may_any" },
            new string[] { "search", "list_by_owner", "find_owned", "of_owner" },
            new string[] { "close", "delete_empty", "remove_if_empty", "drop_empty" },
            new string[] { "send_with_retry", "send_again", "send_patiently", "retry_send" },
            new string[] { "month_total", "total_of_month", "sum_month", "monthly_cents" },
            new string[] { "undo", "take_back", "revert_last", "undo_last" }
        };

        private readonly string _Noun;
        private readonly string _Folder;
        private readonly string _Tenant;
        private readonly string _Role;
        private readonly string _Most;
        private readonly string _Around;
        private readonly List<KeyValuePair<string, string>> _Names = new List<KeyValuePair<string, string>>();

        internal ReviewFixedNames(SeededRandom random)
        {
            _Noun = random.Pick(_Nouns);
            _Folder = random.Pick(_Folders);
            _Tenant = random.Pick(_Tenants);
            _Role = random.Pick(_Roles);
            _Most = (10 * random.Range(3, 30)).ToString(CultureInfo.InvariantCulture);
            foreach (string[] f in _Functions) _Names.Add(new KeyValuePair<string, string>(f[0], random.Pick(f)));
            _Around = String.Concat(random.Sample(ReviewHelpers.For(ReviewLanguageEnum.Python).ToList(), random.Range(0, 2)).SelectMany(h => h.Split('\n').Append("").Append("")).Select(l => " |" + l + "\n"));
        }

        /// <summary>
        /// The marked source of a file with these names, and with the surrounding functions ahead of its own.
        /// </summary>
        internal string Source(string text)
        {
            return _Start.Replace(Fill(text), m => _Around + m.Value, 1);
        }

        /// <summary>
        /// A text with these names.
        /// </summary>
        internal string Fill(string text)
        {
            string ret = text;
            foreach (KeyValuePair<string, string> n in _Names) ret = Regex.Replace(ret, @"\b" + n.Key + @"(?=\()", n.Value, RegexOptions.CultureInvariant, _Timeout);
            if (_Noun != "account") ret = ret.Replace("an account", "a account", StringComparison.Ordinal).Replace("An account", "A account", StringComparison.Ordinal);
            ret = ret.Replace("MAX_PAGE_SIZE = 100", "MAX_PAGE_SIZE = " + _Most, StringComparison.Ordinal).Replace("limit of 100", "limit of " + _Most, StringComparison.Ordinal).Replace("above 100", "above " + _Most, StringComparison.Ordinal);
            return Word(Word(Word(Word(ret, "account", _Noun), "ledger", _Folder), "tenant", _Tenant), "auditor", _Role);
        }

        private static string Word(string text, string old, string fresh)
        {
            return text.Replace(old, fresh, StringComparison.Ordinal).Replace(Capital(old), Capital(fresh), StringComparison.Ordinal);
        }

        private static string Capital(string word)
        {
            return Char.ToUpperInvariant(word[0]) + word.Substring(1);
        }
    }
}
