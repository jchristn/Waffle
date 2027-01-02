namespace Waffle.Generators.Grounding.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Grounding.Stated;
    using Waffle.Generators.Mixed;
    using Waffle.Hashing;

    /// <summary>
    /// The levels 2 to 5 of grounding.paths: a listing in which every version of a service has its own folder, with tests and documents that
    /// are named like the code. From level 3 on a version lacks files that did not change, and from level 4 on countries have files of their own.
    /// </summary>
    internal static class PathLevels
    {
        private static readonly string[][] _Modules = new string[][]
        {
            new string[] { "computes the sales tax of an order", "billing/tax_rules.py" }, new string[] { "renders invoices as PDF files", "billing/invoice_pdf.py" }, new string[] { "emails invoices to customers", "billing/invoice_mailer.py" },
            new string[] { "calculates refunds", "billing/refunds.py" }, new string[] { "sends password reset emails", "accounts/reset_mailer.py" }, new string[] { "hashes and verifies passwords", "accounts/passwords.py" },
            new string[] { "closes accounts that nobody uses", "accounts/inactive_cleanup.py" }, new string[] { "limits the rate of requests", "gateway/throttle.py" }, new string[] { "checks API tokens", "gateway/token_check.py" },
            new string[] { "resizes product images into thumbnails", "media/thumbnails.py" }, new string[] { "checks uploads for viruses", "media/virus_scan.py" }, new string[] { "applies discount codes to a cart", "cart/discounts.py" },
            new string[] { "removes abandoned carts", "cart/sweeper.py" }, new string[] { "validates shipping addresses", "shipping/address_check.py" }, new string[] { "calculates shipping costs from the weight of a parcel", "shipping/rates.py" },
            new string[] { "prints parcel labels", "shipping/labels.py" }, new string[] { "sends text messages when an order ships", "notify/sms_sender.py" }, new string[] { "records what administrators do", "admin/audit_log.py" },
            new string[] { "exports the sales report as CSV", "reports/sales_csv.py" }, new string[] { "ranks search results", "search/ranking.py" }, new string[] { "suggests words while somebody types a search", "search/autocomplete.py" },
            new string[] { "converts prices between currencies", "pricing/currency.py" }
        };

        private static readonly string[] _Codes = new string[] { "de", "fr", "jp", "br" };
        private static readonly string[] _Countries = new string[] { "Germany", "France", "Japan", "Brazil" };

        // Paths, versions, and countries with files of their own.
        private static readonly int[][] _Sizes = new int[][] { new int[] { 40, 2, 0 }, new int[] { 70, 4, 0 }, new int[] { 110, 5, 2 }, new int[] { 150, 7, 3 } };

        internal static CaseInstance Case(GeneratorContext context, string system, int level)
        {
            SeededRandom r = context.Random;
            int[] size = _Sizes[level - 2];
            for (int attempt = 0; attempt < 2000; attempt++)
            {
                int module = r.Next(_Modules.Length);
                int version = level == 2 ? r.Range(1, 2) : r.Range(3, size[1]);
                int country = size[2] > 0 ? r.Next(size[2]) : -1;
                // Files of the module that is asked about come first, the others fill the listing.
                HashSet<string> own = Files(r, level, size, module);
                string? right = Find(own, module, version, country);
                string first = Path(version, country, module);
                if (right == null) continue;
                if (level > 2 && (own.Contains(Path(version, country, module)) || (country >= 0 && own.Contains(Path(version, -1, module))) || !own.Any(p => p.StartsWith("src/v", StringComparison.Ordinal) && Number(p) > version))) continue;
                // At level 5, the file is that of a country or several versions back.
                if (level > 4 && !(right.Contains("/" + _Codes[country] + "/", StringComparison.Ordinal) || Number(right) < version - 2)) continue;
                List<string> others = Enumerable.Range(0, _Modules.Length).Where(m => m != module).SelectMany(m => Files(r, level, size, m)).Distinct().Where(p => !own.Contains(p)).ToList();
                if (own.Count + others.Count < size[0]) continue;
                List<string> listing = own.Concat(r.Sample(others, size[0] - own.Count)).OrderBy(p => p, StringComparer.Ordinal).ToList();
                string repo = r.Pick(MixedCase.ProjectNames).ToLowerInvariant() + "-shop";
                string where = country < 0 ? "" : " for a customer in " + _Countries[country];
                string rule = level == 2 ? "The code of version 1 is under src/v1, and that of version 2 under src/v2. Tests and documents are no part of the code."
                    : "The code of version N is under src/vN. Tests and documents are no part of the code. A folder holds only the files that changed in that version. "
                        + (country < 0 ? "For a file that is not there, a version uses the file of the version before it, and so on down to version 1."
                            : "Some countries have files of their own, in a folder with the code of the country: " + String.Join(", ", Enumerable.Range(0, size[2]).Select(c => _Codes[c] + " for " + _Countries[c]))
                                + ". For a customer in a country, a version looks for a file in this order: the folder of the country in this version, this version itself, the folder of the country in the version before, the version before itself, and so on down to version 1. The first file that exists is used.");
                string user = "Here is the complete file listing of the repository " + repo + ":\n\n" + String.Join("\n", listing) + "\n\n" + rule
                    + "\n\nWhich file " + _Modules[module][0] + where + " in version " + version + "? Answer with the path as it is in the listing. End with a line of the form ANSWER: <path>.";
                // At level 2, somebody takes the file of the other version.
                string wrong = level == 2 ? "src/v" + version + "/services/" + _Modules[module][1].Split('/')[1] : first;
                List<StatedField> fields = new List<StatedField> { new StatedField("ANSWER", StatedField.Path, right, new List<string>()) };
                CaseInstance c = GroundKit.Case(context, level, system, user, "ANSWER: " + right, fields, "It is where one expects it.\nANSWER: " + wrong, null);
                c.Parameters["target"] = right;
                c.Parameters["paths"] = MixedCase.Int(listing.Count);
                return c;
            }
            throw new InvalidOperationException("grounding.paths: no listing found.");
        }

        private static HashSet<string> Files(SeededRandom r, int level, int[] size, int module)
        {
            HashSet<string> ret = new HashSet<string>(StringComparer.Ordinal) { Path(1, -1, module) };
            string name = _Modules[module][1];
            string file = name.Split('/')[1];
            for (int v = 1; v <= size[1]; v++)
            {
                if (v > 1 && r.Next(level == 2 ? 1 : 3) == 0) ret.Add(Path(v, -1, module));
                for (int c = 0; c < size[2]; c++) if (r.Next(6) == 0) ret.Add(Path(v, c, module));
                if (r.Next(4) == 0) ret.Add("tests/v" + v + "/test_" + file);
                if (r.Next(5) == 0) ret.Add("docs/v" + v + "/" + file.Replace(".py", ".md", StringComparison.Ordinal));
            }
            return ret;
        }

        private static string? Find(HashSet<string> files, int module, int version, int country)
        {
            for (int v = version; v > 0; v--)
            {
                if (country >= 0 && files.Contains(Path(v, country, module))) return Path(v, country, module);
                if (files.Contains(Path(v, -1, module))) return Path(v, -1, module);
            }
            return null;
        }

        private static string Path(int version, int country, int module)
        {
            return "src/v" + version + "/" + (country < 0 ? "" : _Codes[country] + "/") + _Modules[module][1];
        }

        private static int Number(string path)
        {
            return path[5] - '0';
        }
    }
}
