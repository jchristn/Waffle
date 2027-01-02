namespace Waffle.Generators.Code.Security
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using Waffle.Generators.Code.Functions;
    using Waffle.Hashing;

    /// <summary>
    /// Functions that guard a service, for code.security.fix: a path, an address, the arguments of a command, the rows that
    /// somebody may read, and the order of a query. A higher level adds rules. The first slips of a task are holes, which a
    /// prompt can show; the last one is a repair that refuses too much. The expected results come from C#.
    /// </summary>
    internal static class SecurityTasks
    {
        internal const int Families = 5;

        private static readonly string[] _People = new string[] { "ana", "dan", "diana", "jo", "joan", "max", "maxi" };

        internal static FunctionTask Build(SeededRandom random, int level, int family)
        {
            switch (family)
            {
                case 0: return Locate(random, level);
                case 1: return Allowed(random, level);
                case 2: return Arguments(random, level);
                case 3: return Visible(random, level);
                default: return Order(random, level);
            }
        }

        /// <summary>
        /// How many of the slips are holes.
        /// </summary>
        internal static int Holes(FunctionTask task)
        {
            return task.Slips.Length / 2 - 1;
        }

        // Lines of a text whose mark is at most the level. A line without a mark always counts.
        private static string Lines(int level, params string[] lines)
        {
            return String.Join("\n", lines.Where(l => l.Length < 2 || l[1] != '|' || l[0] - '0' <= level).Select(l => l.Length > 1 && l[1] == '|' ? l.Substring(2) : l));
        }

        private static string Rules(int level, params string[] rules)
        {
            return String.Concat(rules.Where(r => r[0] - '0' <= level).Select(r => "\n- " + r.Substring(2)));
        }

        private static string[] Slips(int level, params string[] slips)
        {
            List<string> ret = new List<string>();
            for (int i = 0; i < slips.Length; i += 2)
            {
                if (slips[i][0] - '0' > level) continue;
                ret.Add(slips[i].Substring(2));
                ret.Add(slips[i + 1]);
            }
            return ret.ToArray();
        }

        private static FunctionTask Locate(SeededRandom random, int level)
        {
            string folder = random.Pick(new string[] { "reports", "manuals", "photos", "forms", "drafts" });
            string statement = "name is a text that a stranger sent. The function returns the full path of the file that it means in the folder /srv/" + folder + ", or None when it must be refused." + Rules(level,
                "1|name is read from /srv/" + folder + " on. Its parts are separated by /. Empty parts and the part . change nothing, and the part .. goes one folder up. At the top folder / it changes nothing.",
                "1|Only the path at the end counts: when it is not inside /srv/" + folder + ", or is that folder itself, the result is None.",
                "1|A name that starts with / is refused.",
                "2|The path returned has no empty parts and no parts . or .. in it.",
                "3|A backslash means the same as / everywhere.",
                "4|A part that starts with a dot, apart from . and .., is refused.",
                "5|%2e or %2E stands for a dot, and %2f or %2F for /. They are replaced first, once.");
            string solution = Lines(level,
                "def locate(name):",
                "5|    for code, sign in [('%2e', '.'), ('%2E', '.'), ('%2f', '/'), ('%2F', '/')]:",
                "5|        name = name.replace(code, sign)",
                "3|    name = name.replace('\\\\', '/')",
                "    if name.startswith('/'):",
                "        return None",
                "    parts = ['srv', '" + folder + "']",
                "    for part in name.split('/'):",
                "        if part == '..':",
                "            parts = parts[:-1]",
                "4|        elif part.startswith('.') and part != '.':",
                "4|            return None",
                "        elif part not in ('', '.'):",
                "            parts.append(part)",
                "    path = '/' + '/'.join(parts)",
                "    if not path.startswith('/srv/" + folder + "/'):",
                "        return None",
                "    return path");
            string[] names = new string[] { "a.txt", "b.pdf", "2026", "old", "x..y", "..", "..", ".", "", folder, folder + "-old", "srv", "etc" }.Concat(level > 3 ? new string[] { ".ssh", ".env", "..." } : Array.Empty<string>()).Concat(level > 4 ? new string[] { "%2e%2e", "%2E.", "%2e", "%2eenv", "a%2fb", "..%2F.." } : Array.Empty<string>()).ToArray();
            return new FunctionTask("locate", "name", statement, solution, Slips(level,
                "1|startswith('/srv/" + folder + "/')", "startswith('/srv/" + folder + "')",
                "1|    if name.startswith('/'):\n        return None\n", "",
                "3|    name = name.replace('\\\\', '/')\n", "",
                "4|        elif part.startswith('.') and part != '.':\n            return None\n", "",
                "5|, ('%2f', '/'), ('%2F', '/')]", "]",
                "1|            parts = parts[:-1]", "            return None"),
                i =>
                {
                    // Every third name leaves the folder and comes back, or nearly so.
                    List<string> parts = i % 3 == 0 ? new List<string> { "..", random.Pick(new string[] { folder, folder + "-old", folder + "s" }), random.Pick(names) } : Enumerable.Range(0, 1 + i / 4).Select(x => random.Pick(names)).ToList();
                    string text = String.Join(level > 2 && random.Next(3) == 0 ? "\\" : "/", parts);
                    return new JsonArray(i % 7 == 5 ? "/" + text : text);
                },
                a =>
                {
                    string name = (string)a[0]!;
                    if (level > 4) name = name.Replace("%2e", ".", StringComparison.OrdinalIgnoreCase).Replace("%2f", "/", StringComparison.OrdinalIgnoreCase);
                    if (level > 2) name = name.Replace('\\', '/');
                    if (name.Length > 0 && name[0] == '/') return null!;
                    Stack<string> at = new Stack<string>(new string[] { "srv", folder });
                    foreach (string part in name.Split('/'))
                    {
                        if (part.Length < 1 || part == ".") continue;
                        if (part == "..")
                        {
                            at.TryPop(out string? _);
                            continue;
                        }
                        if (level > 3 && part[0] == '.') return null!;
                        at.Push(part);
                    }
                    string[] path = at.Reverse().ToArray();
                    return path.Length > 2 && path[0] == "srv" && path[1] == folder ? "/" + String.Join("/", path) : null!;
                });
        }

        private static FunctionTask Allowed(SeededRandom random, int level)
        {
            string own = random.Pick(new string[] { "files", "maps", "feeds", "media" }) + ".example.com";
            string wide = random.Pick(new string[] { "partner", "depot", "weather", "museum" }) + ".org";
            string statement = "url is a text that a stranger sent. The function returns True when the service may fetch this address and False when it must be refused." + Rules(level,
                "1|Only addresses that start with https:// are allowed.",
                "1|The host is what follows https://, up to the first /, ? or #, or up to the end.",
                "1|The host " + own + " is allowed.",
                "2|The host " + wide + " is allowed, and every host that ends in ." + wide + ", such as a." + wide + ".",
                "3|The host may be followed by : and a port. The port is not part of its name. Only the port 443 is allowed.",
                "4|When there is an @ between https:// and the end of the host, the address is refused, because the real host would be behind it.",
                "5|Capital letters in the host mean the same as small ones, and one dot at the end of its name is ignored.",
                "1|Every other address is refused.");
            string solution = Lines(level,
                "def allowed(url):",
                "    if not url.startswith('https://'):",
                "        return False",
                "    host = url[8:]",
                "    for sign in '/?#':",
                "        host = host.split(sign)[0]",
                "4|    if '@' in host:",
                "4|        return False",
                "3|    if ':' in host:",
                "3|        at = host.index(':')",
                "3|        if host[at + 1:] != '443':",
                "3|            return False",
                "3|        host = host[:at]",
                "5|    host = host.lower()",
                "5|    if host.endswith('.'):",
                "5|        host = host[:-1]",
                "2|    if host == '" + wide + "' or host.endswith('." + wide + "'):",
                "2|        return True",
                "    return host == '" + own + "'");
            List<string> hosts = new List<string> { own, own, own + ".evil.net", "my-" + own, "evil.net", "example.com" };
            if (level > 1) hosts.AddRange(new string[] { wide, "a." + wide, "a.b." + wide, "evil" + wide, wide + ".evil.net" });
            if (level > 3) hosts.AddRange(new string[] { own + "@evil.net", own + ":443@evil.net", "evil.net@" + own, "x@a." + wide, "evil.net@a.b." + wide });
            return new FunctionTask("allowed", "url", statement, solution, Slips(level,
                "1|host == '" + own + "'", "host.startswith('" + own + "')",
                "2|for sign in '/?#'", "for sign in '/'",
                "2|host.endswith('." + wide + "')", "host.endswith('" + wide + "')",
                "3|        if host[at + 1:] != '443':\n            return False\n", "",
                "4|    if '@' in host:\n        return False\n", "",
                "1|    host = url[8:]\n", "    host = url[8:]\n    if '?' in url:\n        return False\n"),
                i =>
                {
                    string host = random.Pick(hosts);
                    if (level > 4 && random.Next(3) == 0) host = host.ToUpperInvariant();
                    if (level > 4 && random.Next(4) == 0) host += ".";
                    string port = level > 2 && random.Next(3) == 0 ? random.Pick(new string[] { ":443", ":443", ":8080", ":" }) : "";
                    string rest = random.Pick(new string[] { "", "/", "/a/b.json", "?q=" + own, "/x?y=1#z", "#." + (level > 1 ? wide : own), "?a=1", "/@" + own });
                    return new JsonArray((i % 6 == 1 ? "http://" : i == 0 ? "" : "https://") + host + port + rest);
                },
                a =>
                {
                    string url = (string)a[0]!;
                    if (!url.StartsWith("https://", StringComparison.Ordinal)) return false;
                    int end = url.IndexOfAny(new char[] { '/', '?', '#' }, 8);
                    string host = end < 0 ? url.Substring(8) : url.Substring(8, end - 8);
                    if (level > 3 && host.Contains('@', StringComparison.Ordinal)) return false;
                    if (level > 2)
                    {
                        string[] two = host.Split(':', 2);
                        if (two.Length > 1 && two[1] != "443") return false;
                        host = two[0];
                    }
                    if (level > 4)
                    {
                        host = host.ToLowerInvariant();
                        if (host.EndsWith('.')) host = host.Remove(host.Length - 1);
                    }
                    return host == own || (level > 1 && ("." + host).EndsWith("." + wide, StringComparison.Ordinal));
                });
        }

        private static FunctionTask Arguments(SeededRandom random, int level)
        {
            string tool = random.Pick(new string[] { "pack", "bundle", "collect", "gather" });
            List<string> flags = random.Sample(new List<string> { "--quiet", "--sorted", "--hidden", "--links", "--checksum" }, 2);
            int most = random.Range(5, 8);
            string statement = (level < 2 ? "folder is a text that a stranger sent." : "folder is a text and options is a list of texts, all sent by a stranger.") + " The function returns the list of arguments that start the program " + tool + ", or None when the request must be refused." + Rules(level,
                level < 2 ? "1|The list is the name of the program, then the folder: ['" + tool + "', folder]." : "2|The list is the name of the program, then the options in their order, then the folder.",
                "1|The folder must have at least one character, and may consist of small letters, digits, - and _ only.",
                "1|The folder must not start with -, because the program would read it as an option.",
                "2|The only options allowed are " + flags[0] + " and " + flags[1] + (level > 2 ? ", and --level=N." : ".") + " With any other option the request is refused.",
                "3|N is a single digit from 1 to " + most + ".",
                "4|An option that was already given is left out. --level counts as given with any N, and the first one stays.",
                "5|With more than three options in the request, before any is left out, the request is refused.");
            string solution = Lines(level,
                level < 2 ? "def arguments(folder):" : "def arguments(folder, options):",
                "    if folder == '' or folder.startswith('-'):",
                "        return None",
                "    for c in folder:",
                "        if c not in 'abcdefghijklmnopqrstuvwxyz0123456789-_':",
                "            return None",
                "5|    if len(options) > 3:",
                "5|        return None",
                "    line = ['" + tool + "']",
                "4|    given = []",
                "2|    for option in options:",
                "3|        name = option.split('=')[0]",
                "3|        if name == '--level':",
                "3|            if len(option) != 9 or option[8] not in '" + "12345678".Substring(0, most) + "':",
                "3|                return None",
                (level > 2 ? "2|        elif" : "2|        if") + " option not in ['" + flags[0] + "', '" + flags[1] + "']:",
                "2|            return None",
                "4|        if name in given:",
                "4|            continue",
                "4|        given.append(name)",
                "2|        line.append(option)",
                "    line.append(folder)",
                "    return line");
            string[] folders = new string[] { "data", "old-2", "x_1", "a", "-data", "--hidden", "-", "a b", "a;ls", "..", "a/b", "Data", "" };
            List<string> wanted = new List<string> { flags[0], flags[1], flags[0], "--exec=sh", "-x" };
            if (level > 2) wanted.AddRange(new string[] { "--level=1", "--level=" + most, "--level=" + (most + 1), "--level=3", "--level=0", "--level=12", "--level=", "--level", "--level=2;ls" });
            return new FunctionTask("arguments", level < 2 ? "folder" : "folder, options", statement, solution, Slips(level,
                "1|folder == '' or folder.startswith('-')", "folder == ''",
                "1|        if c not in 'abcdefghijklmnopqrstuvwxyz0123456789-_':", "        if c in ';&|$':",
                "2| option not in ['" + flags[0] + "', '" + flags[1] + "']:", " not option.startswith('--'):",
                "3|len(option) != 9 or option[8]", "option[8:9]",
                "4|        if name in given:\n            continue\n", "",
                "5|    if len(options) > 3:\n        return None\n", "",
                "1|0123456789-_'", "0123456789'"),
                i =>
                {
                    JsonArray ret = new JsonArray(i % 3 == 0 ? random.Pick(folders) : random.Pick(folders.Take(5).ToArray()));
                    if (level > 1) ret.Add((JsonNode)new JsonArray(Enumerable.Range(0, random.Range(0, level > 3 ? 4 : 2)).Select(x => (JsonNode)(i % 2 == 0 ? random.Pick(wanted) : random.Pick(wanted.Where(w => flags.Contains(w) || w == "--level=3" || w == "--level=1").ToList()))).ToArray()));
                    return ret;
                },
                a =>
                {
                    string folder = (string)a[0]!;
                    if (!System.Text.RegularExpressions.Regex.IsMatch(folder, "^[a-z0-9_][a-z0-9_-]*\\z", System.Text.RegularExpressions.RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1))) return null!;
                    List<string> options = level < 2 ? new List<string>() : ((JsonArray)a[1]!).Select(o => (string)o!).ToList();
                    List<string> levels = level < 3 ? new List<string>() : Enumerable.Range(1, most).Select(n => "--level=" + n).ToList();
                    if (options.Any(o => !flags.Contains(o) && !levels.Contains(o)) || (level > 4 && options.Count > 3)) return null!;
                    if (level > 3) options = options.DistinctBy(o => o.Split('=')[0], StringComparer.Ordinal).ToList();
                    return new JsonArray(options.Prepend(tool).Append(folder).Select(o => (JsonNode)o).ToArray());
                });
        }

        private static FunctionTask Visible(SeededRandom random, int level)
        {
            string thing = random.Pick(new string[] { "notes", "plans", "letters", "recipes" });
            string one = thing.TrimEnd('s');
            string statement = thing + " is a list of dicts and user is the name of the person who asks" + (level > 2 ? ", groups is the list of this person's groups" : "") + (level > 3 ? ", and admin is True for an administrator" : "") + ". The function returns the list of the ids of all " + thing + " that this person may read, in the order of the list." + Rules(level,
                "1|Each " + one + " has the keys id, a number, owner, the name of its owner, and readers, a text with names separated by commas and without spaces. It can be empty.",
                "1|The owner and everybody named in readers may read it.",
                "2|The key deleted is True for a deleted " + one + ", which nobody may read.",
                "3|The key group is the name of a group or an empty text. Who is in this group may read it.",
                "4|An administrator may read every " + one + " that is not deleted, unless its key private is True. Then the rules for everybody else hold for an administrator too.",
                "5|The key blocked is a list of names. Who is named there may not read it, not even as an administrator, unless the person is the owner.");
            string solution = Lines(level,
                "def visible(" + thing + ", user" + (level > 2 ? ", groups" : "") + (level > 3 ? ", admin" : "") + "):",
                "    ids = []",
                "    for n in " + thing + ":",
                "2|        if n['deleted']:",
                "2|            continue",
                "5|        if user in n['blocked'] and n['owner'] != user:",
                "5|            continue",
                "        may = n['owner'] == user or user in n['readers'].split(',')",
                "3|        if n['group'] != '' and n['group'] in groups:",
                "3|            may = True",
                "4|        if admin and not n['private']:",
                "4|            may = True",
                "        if may:",
                "            ids.append(n['id'])",
                "    return ids");
            string[] groups = new string[] { "staff", "board", "guests" };
            return new FunctionTask("visible", thing + ", user" + (level > 2 ? ", groups" : "") + (level > 3 ? ", admin" : ""), statement, solution, Slips(level,
                "1|user in n['readers'].split(',')", "user in n['readers']",
                "2|        if n['deleted']:\n            continue\n", "",
                "3|n['group'] != '' and n['group'] in groups", "n['group'] in groups or len(groups) > 2",
                "4|admin and not n['private']", "admin",
                "5|        if user in n['blocked'] and n['owner'] != user:\n            continue\n", "",
                "1|n['owner'] == user or ", ""),
                i =>
                {
                    JsonArray list = new JsonArray();
                    for (int k = 0; k < (i < 2 ? i : 2 + i / 5); k++)
                    {
                        JsonObject n = new JsonObject { ["id"] = 10 + 3 * k, ["owner"] = random.Pick(_People), ["readers"] = String.Join(",", random.Sample(_People, random.Range(0, 2))) };
                        if (level > 1) n["deleted"] = random.Next(4) == 0;
                        if (level > 2) n["group"] = random.Next(2) == 0 ? "" : random.Pick(groups);
                        if (level > 3) n["private"] = random.Next(2) == 0;
                        if (level > 4) n["blocked"] = new JsonArray(random.Sample(_People, random.Range(0, 2)).Select(p => (JsonNode)p).ToArray());
                        list.Add((JsonNode)n);
                    }
                    JsonArray ret = new JsonArray(list, random.Pick(_People));
                    if (level > 2) ret.Add((JsonNode)new JsonArray(random.Sample(groups, random.Range(0, 3)).Select(g => (JsonNode)g).ToArray()));
                    if (level > 3) ret.Add((JsonNode)(random.Next(2) == 0));
                    return ret;
                },
                a =>
                {
                    string user = (string)a[1]!;
                    List<string> mine = level > 2 ? ((JsonArray)a[2]!).Select(g => (string)g!).ToList() : new List<string>();
                    bool admin = level > 3 && (bool)a[3]!;
                    return new JsonArray(((JsonArray)a[0]!).Where(n =>
                    {
                        bool owner = (string)n!["owner"]! == user;
                        if (level > 1 && (bool)n["deleted"]!) return false;
                        if (owner) return true;
                        if (level > 4 && ((JsonArray)n["blocked"]!).Any(b => (string)b! == user)) return false;
                        return ("," + (string)n["readers"]! + ",").Contains("," + user + ",", StringComparison.Ordinal) || (level > 2 && mine.Contains((string)n["group"]!)) || (admin && !(bool)n["private"]!);
                    }).Select(n => (JsonNode)(int)n!["id"]!).ToArray());
                });
        }

        private static FunctionTask Order(SeededRandom random, int level)
        {
            List<string> columns = random.Sample(new List<string> { "title", "price", "color", "author", "created", "size" }, 3).Append("id").ToList();
            string known = String.Join(", ", columns.Take(3)) + " and id";
            string statement = "sort is a text that a stranger sent. The function returns the text that follows ORDER BY in an SQL statement." + Rules(level,
                "1|The columns that may be used are " + known + ", written exactly like this.",
                level < 3 ? "1|sort names one column." : "3|sort names one or more columns, separated by commas without spaces.",
                "1|After the column, the result has a space and ASC, such as " + columns[0] + " ASC.",
                "2|A - in front of a column asks for DESC in the place of ASC: -" + columns[0] + " gives " + columns[0] + " DESC.",
                "3|In the result, a comma and a space stand between two columns.",
                "4|When a column is named again, with or without -, only the first mention counts.",
                "5|Unless id is among the columns, the result ends with id ASC as the last one.",
                "1|When anything in sort is not a column that may be used" + (level > 1 ? ", with at most one - in front of it," : ",") + " the whole result is id ASC.");
            string indent = level > 2 ? "        " : "    ";
            string solution = Lines(level,
                "def order_by(sort):",
                "    known = [" + String.Join(", ", columns.Select(c => "'" + c + "'")) + "]",
                "3|    parts = []",
                "4|    used = []",
                "3|    for column in sort.split(','):",
                level < 3 ? "    column = sort" : "3|        way = 'ASC'",
                level < 3 ? "2|    way = 'ASC'" : "",
                "2|" + indent + "if column.startswith('-'):",
                "2|" + indent + "    way = 'DESC'",
                "2|" + indent + "    column = column[1:]",
                indent + "if column not in known:",
                indent + "    return 'id ASC'",
                "4|        if column in used:",
                "4|            continue",
                "4|        used.append(column)",
                level < 2 ? "    return column + ' ASC'" : level < 3 ? "    return column + ' ' + way" : "        parts.append(column + ' ' + way)",
                "5|    if 'id' not in used:",
                "5|        parts.append('id ASC')",
                level < 3 ? "" : "    return ', '.join(parts)").Replace("\n\n", "\n", StringComparison.Ordinal).TrimEnd('\n');
            List<string> odd = new List<string> { columns[0] + ";drop table x", columns[1] + " desc", "(select 1)", columns[0].ToUpperInvariant(), "password", "", columns[2] + "--", columns[1] + "x", columns[0] + " asc", "1", columns[2] + " collate nocase", "random()" };
            return new FunctionTask("order_by", "sort", statement, solution, Slips(level,
                "1|if column not in known:", "if not any(column.startswith(k) for k in known):",
                "2|column = column[1:]", "column = column.replace('-', '')",
                "3|" + indent + "    return 'id ASC'", indent + "    break",
                "4|        if column in used:\n            continue\n", "",
                "5|    if 'id' not in used:\n        parts.append('id ASC')\n", "",
                "1|known = ['" + columns[0] + "', ", "known = ["),
                i =>
                {
                    List<string> parts = Enumerable.Range(0, level < 3 ? 1 : 1 + i % 4).Select(x => (level > 1 && random.Next(3) == 0 ? "-" : "") + random.Pick(columns)).ToList();
                    if (i % 3 == 0) parts[^1] = (level > 1 && random.Next(3) == 0 ? "-" : "") + random.Pick(odd);
                    if (level > 1 && i % 5 == 1) parts[^1] = "--" + columns[0];
                    return new JsonArray(String.Join(",", parts));
                },
                a =>
                {
                    List<string> ret = new List<string>();
                    List<string> names = new List<string>();
                    foreach (string part in level < 3 ? new string[] { (string)a[0]! } : ((string)a[0]!).Split(','))
                    {
                        bool down = level > 1 && part.Length > 0 && part[0] == '-';
                        string column = down ? part.Substring(1) : part;
                        if (columns.IndexOf(column) < 0) return "id ASC";
                        if (level > 3 && names.Contains(column)) continue;
                        names.Add(column);
                        ret.Add(column + (down ? " DESC" : " ASC"));
                    }
                    if (level > 4 && !names.Contains("id")) ret.Add("id ASC");
                    return String.Join(", ", ret);
                });
        }
    }
}
