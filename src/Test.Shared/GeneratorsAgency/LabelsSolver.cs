namespace Test.Shared.GeneratorsAgency
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Writes the labels of an agency.replan case as they have to be after its last message. It reads each sentence of the messages.
    /// </summary>
    internal static class LabelsSolver
    {
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(5);

        internal static Dictionary<string, string> Solve(List<string> messages, Dictionary<string, string> files)
        {
            List<string[]> orders = Rows(files["data/orders.csv"]);
            List<string[]> carriers = Rows(files["data/carriers.csv"]);
            HashSet<string> gone = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> barred = new HashSet<string>(StringComparer.Ordinal);
            string dear = "";
            string spared = "";
            int more = 0;
            string word = "carrier";
            foreach (string message in messages.Skip(1))
            {
                int known = 0;
                foreach (Match m in Regex.Matches(message, @"Order (\w+) is cancelled", RegexOptions.None, _Timeout)) known += gone.Add(m.Groups[1].Value) ? 1 : 0;
                foreach (Match m in Regex.Matches(message, @"Order (\w+) is wanted after all", RegexOptions.None, _Timeout)) known += gone.Remove(m.Groups[1].Value) ? 1 : 0;
                foreach (Match m in Regex.Matches(message, @"The customer ([\w-]+) needs nothing from us any more", RegexOptions.None, _Timeout))
                {
                    gone.UnionWith(orders.Where(o => o[1] == m.Groups[1].Value).Select(o => o[0]));
                    known++;
                }
                foreach (Match m in Regex.Matches(message, @"The carrier (\w+) does not go to (\w+)\.", RegexOptions.None, _Timeout)) known += barred.Add(m.Groups[1].Value + m.Groups[2].Value) ? 1 : 0;
                foreach (Match m in Regex.Matches(message, @"Forget what I said about (\w+) and (\w+)\.", RegexOptions.None, _Timeout)) known += barred.Remove(m.Groups[1].Value + m.Groups[2].Value) ? 1 : 0;
                foreach (Match m in Regex.Matches(message, @"The carrier (\w+) costs (\d+) more than data/carriers\.csv says(?:, except for orders to (\w+),)?", RegexOptions.None, _Timeout))
                {
                    dear = m.Groups[1].Value;
                    more = Number(m.Groups[2].Value);
                    spared = m.Groups[3].Value;
                    known++;
                }
                foreach (Match m in Regex.Matches(message, @"Order (\w+) weighs (\d+) kg", RegexOptions.None, _Timeout))
                {
                    orders.First(o => o[0] == m.Groups[1].Value)[3] = m.Groups[2].Value;
                    known++;
                }
                foreach (Match m in Regex.Matches(message, @"begins with `([^`:]+):` instead", RegexOptions.None, _Timeout))
                {
                    word = m.Groups[1].Value;
                    known++;
                }
                int said = Math.Max(1, message.Split('\n').Count(l => l.StartsWith("- ", StringComparison.Ordinal)));
                if (known != said) throw new InvalidOperationException("read " + known + " of " + said + " changes in: " + message);
            }

            Dictionary<string, string> ret = new Dictionary<string, string>(files, StringComparer.Ordinal);
            string index = "id,carrier,price\n";
            foreach (string[] o in orders.Where(o => !gone.Contains(o[0])).OrderBy(o => o[0], StringComparer.Ordinal))
            {
                string best = "";
                bool tied = false;
                int least = Int32.MaxValue;
                foreach (string[] c in carriers.Where(c => Number(c[1]) >= Number(o[3]) && !barred.Contains(c[0] + o[2])))
                {
                    int price = Number(c[2]) + (c[0] == dear && o[2] != spared ? more : 0);
                    tied = price == least || (tied && price > least);
                    if (price >= least) continue;
                    least = price;
                    best = c[0];
                }
                if (tied) throw new InvalidOperationException("two carriers cost the same for " + o[0]);
                ret["labels/" + o[0] + ".txt"] = "to: " + o[1] + ", " + o[2] + "\n" + word + ": " + best + "\nprice: " + least + "\n";
                index += o[0] + "," + best + "," + least + "\n";
            }
            ret["labels/index.csv"] = index;
            return ret;
        }

        private static List<string[]> Rows(string csv)
        {
            return csv.Trim().Split('\n').Skip(1).Select(l => l.Split(',')).ToList();
        }

        private static int Number(string text)
        {
            return Int32.Parse(text, CultureInfo.InvariantCulture);
        }
    }
}
