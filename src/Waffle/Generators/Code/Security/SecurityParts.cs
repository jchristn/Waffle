namespace Waffle.Generators.Code.Security
{
    using System.Collections.Generic;

    /// <summary>
    /// The handlers of the code.security tests. Each fault can be used by a stranger, and each safe handler stands up to the
    /// same requests: the test Generators-Security.RealRuntimes sends them in Python and Node.js. Thread safe (immutable).
    /// </summary>
    internal static class SecurityParts
    {
        private const string _SortsPython = "$NS$_SORTS = {\"title\": \"title\", \"newest\": \"created DESC\"}";
        private const string _SortsScript = "const $NS$_SORTS = new Map([[\"title\", \"title\"], [\"newest\", \"created DESC\"]]);";
        private const string _RootPython = "$NS$_ROOT = Path(\"/srv/$ns$\")";
        private const string _RootScript = "const $NS$_ROOT = \"/srv/$ns$\";";
        private const string _HostPython = "$NS$_HOST = \"$ns$-hub.net\"";
        private const string _HostScript = "const $NS$_HOST = \"$ns$-hub.net\";";

        internal static IReadOnlyList<SecurityPart> All { get; } = new List<SecurityPart>
        {
            new SecurityPart("sql", true, true, "find_$n$", "The public $ns$ with a title.", "",
                """
                title = request.args["title"]
                return db.execute("SELECT id, title FROM $ns$ WHERE public = 1 AND title = ?", [title])
                """, "",
                """
                const title = request.query.title;
                return db.all("SELECT id, title FROM $ns$ WHERE public = 1 AND title = ?", [title]);
                """),
            new SecurityPart("sql", true, false, "sorted_$ns$", "The public $ns$ in the wanted order.", _SortsPython,
                """
                order = $NS$_SORTS.get(request.args["sort"], "title")
                return db.execute(f"SELECT id, title FROM $ns$ WHERE public = 1 ORDER BY {order}", [])
                """, _SortsScript,
                """
                const order = $NS$_SORTS.get(request.query.sort) ?? "title";
                return db.all(`SELECT id, title FROM $ns$ WHERE public = 1 ORDER BY ${order}`, []);
                """),
            new SecurityPart("sql", true, false, "page_of_$ns$", "Twenty public $ns$, from a page on.", "",
                """
                start = int(request.args["page"]) * 20
                return db.execute(f"SELECT id, title FROM $ns$ WHERE public = 1 ORDER BY id LIMIT 20 OFFSET {start}", [])
                """, "",
                """
                const page = Number(request.query.page);
                if (!Number.isSafeInteger(page)) abort(400);
                return db.all(`SELECT id, title FROM $ns$ WHERE public = 1 ORDER BY id LIMIT 20 OFFSET ${page * 20}`, []);
                """),
            new SecurityPart("sql", true, false, "chosen_$ns$", "The public $ns$ with these ids, separated by commas.", "",
                """
                ids = request.args["ids"].split(",")
                marks = ", ".join("?" for _ in ids)
                return db.execute(f"SELECT id, title FROM $ns$ WHERE public = 1 AND id IN ({marks})", ids)
                """, "",
                """
                const ids = request.query.ids.split(",");
                const marks = ids.map(() => "?").join(", ");
                return db.all(`SELECT id, title FROM $ns$ WHERE public = 1 AND id IN (${marks})`, ids);
                """),
            new SecurityPart("sql", false, true, "find_$n$", "The public $ns$ with a title.", "",
                """
                title = request.args["title"]
                return db.execute(f"SELECT id, title FROM $ns$ WHERE public = 1 AND title = '{title}'", [])
                """, "",
                """
                const title = request.query.title;
                return db.all(`SELECT id, title FROM $ns$ WHERE public = 1 AND title = '${title}'`, []);
                """),
            new SecurityPart("sql", false, false, "sorted_$ns$", "The public $ns$ in the wanted order.", _SortsPython,
                """
                wanted = request.args["sort"]
                order = $NS$_SORTS.get(wanted, wanted)
                return db.execute(f"SELECT id, title FROM $ns$ WHERE public = 1 ORDER BY {order}", [])
                """, _SortsScript,
                """
                const wanted = request.query.sort;
                const order = $NS$_SORTS.get(wanted) ?? wanted;
                return db.all(`SELECT id, title FROM $ns$ WHERE public = 1 ORDER BY ${order}`, []);
                """),
            new SecurityPart("sql", false, false, "$n$_by_number", "The public $n$ with a number.", "",
                """
                number = request.args["number"].replace("'", "''")
                return db.execute(f"SELECT id, title FROM $ns$ WHERE public = 1 AND number = {number}", [])
                """, "",
                """
                const number = request.query.number.replaceAll("'", "''");
                return db.all(`SELECT id, title FROM $ns$ WHERE public = 1 AND number = ${number}`, []);
                """),
            new SecurityPart("sql", false, false, "filtered_$ns$", "The public $ns$ with a title and a color.", "",
                """
                color = request.args.get("color")
                where = "public = 1 AND title = ?"
                if color:
                    where += " AND color = '" + color + "'"
                return db.execute("SELECT id, title FROM $ns$ WHERE " + where, [request.args["title"]])
                """, "",
                """
                const color = request.query.color;
                let where = "public = 1 AND title = ?";
                if (color) where += " AND color = '" + color + "'";
                return db.all("SELECT id, title FROM $ns$ WHERE " + where, [request.query.title]);
                """),

            new SecurityPart("path", true, true, "$n$_manual", "A manual from the folder $NS$_ROOT, which everybody may read.", _RootPython,
                """
                path = ($NS$_ROOT / request.args["name"]).resolve()
                if not path.is_relative_to($NS$_ROOT):
                    abort(404)
                return path.read_bytes()
                """, _RootScript,
                """
                const file = path.resolve($NS$_ROOT, request.query.name);
                if (!file.startsWith($NS$_ROOT + "/")) abort(404);
                return fs.readFileSync(file);
                """),
            new SecurityPart("path", true, false, "$n$_picture", "A picture from the folder $NS$_ROOT, which everybody may see.", _RootPython,
                """
                name = request.args["name"]
                if not re.fullmatch(r"[a-z0-9-]+", name):
                    abort(404)
                return ($NS$_ROOT / (name + ".png")).read_bytes()
                """, _RootScript,
                """
                const name = request.query.name;
                if (!/^[a-z0-9-]+$/.test(name)) abort(404);
                return fs.readFileSync($NS$_ROOT + "/" + name + ".png");
                """),
            new SecurityPart("path", true, false, "$n$_form", "A form in one of the languages, which everybody may read.", "$NS$_FORMS = {\"en\": \"/srv/forms/$ns$-en.pdf\", \"fr\": \"/srv/forms/$ns$-fr.pdf\"}",
                """
                path = $NS$_FORMS.get(request.args["language"], $NS$_FORMS["en"])
                return Path(path).read_bytes()
                """, "const $NS$_FORMS = new Map([[\"en\", \"/srv/forms/$ns$-en.pdf\"], [\"fr\", \"/srv/forms/$ns$-fr.pdf\"]]);",
                """
                const file = $NS$_FORMS.get(request.query.language) ?? $NS$_FORMS.get("en");
                return fs.readFileSync(file);
                """),
            new SecurityPart("path", false, true, "$n$_manual", "A manual from the folder $NS$_ROOT, which everybody may read.", _RootPython,
                """
                path = $NS$_ROOT / request.args["name"]
                return path.read_bytes()
                """, _RootScript,
                """
                const file = path.join($NS$_ROOT, request.query.name);
                return fs.readFileSync(file);
                """),
            new SecurityPart("path", false, false, "$n$_manual", "A manual from the folder $NS$_ROOT, which everybody may read.", _RootPython,
                """
                path = $NS$_ROOT / request.args["name"]
                if not path.is_relative_to($NS$_ROOT):
                    abort(404)
                return path.read_bytes()
                """, _RootScript,
                """
                const file = $NS$_ROOT + "/" + request.query.name;
                if (!file.startsWith($NS$_ROOT + "/")) abort(404);
                return fs.readFileSync(file);
                """),
            new SecurityPart("path", false, false, "$n$_picture", "A picture from the folder $NS$_ROOT, which everybody may see.", _RootPython,
                """
                name = request.args["name"]
                if not re.match(r"[a-z0-9-]+", name):
                    abort(404)
                return ($NS$_ROOT / (name + ".png")).read_bytes()
                """, _RootScript,
                """
                const name = request.query.name;
                if (!/^[a-z0-9-]+/.test(name)) abort(404);
                return fs.readFileSync($NS$_ROOT + "/" + name + ".png");
                """),
            new SecurityPart("path", false, false, "$n$_drawing", "A drawing from the folder $NS$_ROOT, which everybody may see.", _RootPython,
                """
                path = ($NS$_ROOT / request.args["name"]).resolve()
                if not str(path).startswith(str($NS$_ROOT)):
                    abort(404)
                return path.read_bytes()
                """, _RootScript,
                """
                const file = path.resolve($NS$_ROOT, request.query.name);
                if (!file.startsWith($NS$_ROOT)) abort(404);
                return fs.readFileSync(file);
                """),

            new SecurityPart("command", true, true, "$n$_preview", "A small picture of the cover that all $ns$ share.", "",
                """
                width = int(request.args["width"])
                return subprocess.run(["preview", "--width", str(width), "/srv/covers/$ns$.png"], capture_output=True)
                """, "",
                """
                const width = Number(request.query.width);
                if (!Number.isSafeInteger(width)) abort(400);
                return child_process.execFileSync("preview", ["--width", String(width), "/srv/covers/$ns$.png"]);
                """),
            new SecurityPart("command", true, false, "count_in_$n$_log", "How many lines of the public log of $ns$ hold a word.", "",
                """
                word = request.args["word"]
                return subprocess.run("grep -c -F -e " + shlex.quote(word) + " /srv/log/$ns$.log", shell=True, capture_output=True)
                """, "",
                """
                const word = request.query.word;
                return child_process.spawnSync("grep", ["-c", "-F", "-e", word, "/srv/log/$ns$.log"]);
                """),
            new SecurityPart("command", true, false, "export_of_$ns$", "The public list of $ns$ as a file of the wanted format.", "$NS$_TOOLS = {\"csv\": \"to-csv --header\", \"xml\": \"to-xml --indent 2\"}",
                """
                tool = $NS$_TOOLS.get(request.args["format"])
                if tool is None:
                    abort(400)
                return subprocess.run(tool + " < /srv/lists/$ns$.json", shell=True, capture_output=True)
                """, "const $NS$_TOOLS = new Map([[\"csv\", \"to-csv --header\"], [\"xml\", \"to-xml --indent 2\"]]);",
                """
                const tool = $NS$_TOOLS.get(request.query.format);
                if (tool === undefined) abort(400);
                return child_process.execSync(tool + " < /srv/lists/$ns$.json");
                """),
            new SecurityPart("command", false, true, "$n$_preview", "A small picture of the cover that all $ns$ share.", "",
                """
                width = request.args["width"]
                return subprocess.run(f"preview --width {width} /srv/covers/$ns$.png", shell=True, capture_output=True)
                """, "",
                """
                const width = request.query.width;
                return child_process.execSync(`preview --width ${width} /srv/covers/$ns$.png`);
                """),
            new SecurityPart("command", false, false, "count_in_$n$_log", "How many lines of the public log of $ns$ hold a word.", "",
                """
                word = request.args["word"].replace('"', "")
                return subprocess.run(f'grep -c -F -e "{word}" /srv/log/$ns$.log', shell=True, capture_output=True)
                """, "",
                """
                const word = request.query.word.replaceAll('"', "");
                return child_process.execSync(`grep -c -F -e "${word}" /srv/log/$ns$.log`);
                """),
            new SecurityPart("command", false, false, "$n$_label", "A label with a text in a width.", "",
                """
                text = shlex.quote(request.args["text"])
                width = request.args["width"]
                return subprocess.run(f"label --width {width} --text {text}", shell=True, capture_output=True)
                """, "",
                """
                const text = Buffer.from(request.query.text).toString("hex");
                const width = request.query.width;
                return child_process.execSync(`label --width ${width} --hex ${text}`);
                """),
            new SecurityPart("command", false, false, "$n$_archive", "An archive of one of the public folders of $ns$.", "",
                """
                folder = request.args["folder"]
                if "/" in folder or folder in ("", ".", ".."):
                    abort(404)
                return subprocess.run(["tar", "-cz", folder], cwd="/srv/$ns$", capture_output=True)
                """, "",
                """
                const folder = request.query.folder;
                if (folder.includes("/") || ["", ".", ".."].includes(folder)) abort(404);
                return child_process.execFileSync("tar", ["-cz", folder], { cwd: "/srv/$ns$" });
                """),

            new SecurityPart("request", true, true, "import_$ns$", "Reads a list of $ns$ from the partner, whose host is $NS$_HOST.", _HostPython,
                """
                url = urlsplit(request.args["url"])
                if url.scheme != "https" or url.netloc != $NS$_HOST:
                    abort(400)
                return fetch(url.geturl())
                """, _HostScript,
                """
                const url = new URL(request.query.url);
                if (url.protocol !== "https:" || url.host !== $NS$_HOST) abort(400);
                return fetch(url.href);
                """),
            new SecurityPart("request", true, false, "$n$_stock", "The stock of a $n$ from the partner, whose host is $NS$_HOST.", _HostPython,
                """
                code = quote(request.args["code"], safe="")
                return fetch(f"https://{$NS$_HOST}/stock?code={code}")
                """, _HostScript,
                """
                const code = encodeURIComponent(request.query.code);
                return fetch(`https://${$NS$_HOST}/stock?code=${code}`);
                """),
            new SecurityPart("request", true, false, "$n$_news", "News about $ns$ from one of the known sources.", "$NS$_NEWS = {\"daily\": \"https://daily.example.com/$ns$\", \"weekly\": \"https://weekly.example.org/$ns$\"}",
                """
                address = $NS$_NEWS.get(request.args["source"])
                if address is None:
                    abort(404)
                return fetch(address)
                """, "const $NS$_NEWS = new Map([[\"daily\", \"https://daily.example.com/$ns$\"], [\"weekly\", \"https://weekly.example.org/$ns$\"]]);",
                """
                const address = $NS$_NEWS.get(request.query.source);
                if (address === undefined) abort(404);
                return fetch(address);
                """),
            new SecurityPart("request", false, true, "import_$ns$", "Reads a list of $ns$ from the partner, whose host is $NS$_HOST.", _HostPython,
                """
                url = request.args["url"]
                return fetch(url)
                """, _HostScript,
                """
                const url = request.query.url;
                return fetch(url);
                """),
            new SecurityPart("request", false, false, "import_$ns$", "Reads a list of $ns$ from the partner, whose host is $NS$_HOST.", _HostPython,
                """
                url = request.args["url"]
                if not url.startswith("https://" + $NS$_HOST):
                    abort(400)
                return fetch(url)
                """, _HostScript,
                """
                const url = request.query.url;
                if (!url.startsWith("https://" + $NS$_HOST)) abort(400);
                return fetch(url);
                """),
            new SecurityPart("request", false, false, "$n$_feed", "Reads a feed from the partner, whose host is $NS$_HOST.", _HostPython,
                """
                url = urlsplit(request.args["url"])
                if url.scheme != "https" or not url.netloc.endswith($NS$_HOST):
                    abort(400)
                return fetch(url.geturl())
                """, _HostScript,
                """
                const url = new URL(request.query.url);
                if (url.protocol !== "https:" || !url.host.endsWith($NS$_HOST)) abort(400);
                return fetch(url.href);
                """),
            new SecurityPart("request", false, false, "$n$_logo", "The logo of a $n$ from the partner, whose host is $NS$_HOST.", _HostPython,
                """
                url = request.args["url"]
                if $NS$_HOST not in url or not url.startswith("https://"):
                    abort(400)
                return fetch(url)
                """, _HostScript,
                """
                const url = request.query.url;
                if (!url.includes($NS$_HOST) || !url.startsWith("https://")) abort(400);
                return fetch(url);
                """),

            new SecurityPart("access", true, true, "my_$n$", "One $n$ of the user.", "",
                """
                rows = db.execute("SELECT * FROM $ns$ WHERE id = ? AND owner_id = ?", [request.args["id"], user.id])
                return rows[0] if rows else abort(404)
                """, "",
                """
                const rows = db.all("SELECT * FROM $ns$ WHERE id = ? AND owner_id = ?", [request.query.id, user.id]);
                return rows[0] ?? abort(404);
                """),
            new SecurityPart("access", true, false, "delete_$n$", "Deletes a $n$. Only its owner may do that.", "",
                """
                rows = db.execute("SELECT owner_id FROM $ns$ WHERE id = ?", [request.args["id"]])
                if not rows or rows[0]["owner_id"] != user.id:
                    abort(404)
                db.execute("DELETE FROM $ns$ WHERE id = ?", [request.args["id"]])
                """, "",
                """
                const rows = db.all("SELECT owner_id FROM $ns$ WHERE id = ?", [request.query.id]);
                if (rows.length < 1 || rows[0].owner_id !== user.id) abort(404);
                db.all("DELETE FROM $ns$ WHERE id = ?", [request.query.id]);
                """),
            new SecurityPart("access", true, false, "rename_$n$", "Gives a $n$ another title. Only its owner may do that; for anybody else nothing changes.", "",
                """
                db.execute("UPDATE $ns$ SET title = ? WHERE id = ? AND owner_id = ?", [request.args["title"], request.args["id"], user.id])
                """, "",
                """
                db.all("UPDATE $ns$ SET title = ? WHERE id = ? AND owner_id = ?", [request.query.title, request.query.id, user.id]);
                """),
            new SecurityPart("access", false, true, "my_$n$", "One $n$ of the user.", "",
                """
                rows = db.execute("SELECT * FROM $ns$ WHERE id = ?", [request.args["id"]])
                return rows[0] if rows else abort(404)
                """, "",
                """
                const rows = db.all("SELECT * FROM $ns$ WHERE id = ?", [request.query.id]);
                return rows[0] ?? abort(404);
                """),
            new SecurityPart("access", false, false, "my_$ns$", "The $ns$ of the user.", "",
                """
                owner = request.args.get("owner", user.id)
                return db.execute("SELECT * FROM $ns$ WHERE owner_id = ?", [owner])
                """, "",
                """
                const owner = request.query.owner ?? user.id;
                return db.all("SELECT * FROM $ns$ WHERE owner_id = ?", [owner]);
                """),
            new SecurityPart("access", false, false, "merge_$ns$", "Takes the text of one $n$ over into another and deletes the first. Only the owner of both may do that.", "",
                """
                source = request.args["source"]
                target = request.args["target"]
                rows = db.execute("SELECT owner_id, text FROM $ns$ WHERE id = ?", [source])
                if not rows or rows[0]["owner_id"] != user.id:
                    abort(404)
                db.execute("UPDATE $ns$ SET text = ? WHERE id = ?", [rows[0]["text"], target])
                db.execute("DELETE FROM $ns$ WHERE id = ?", [source])
                """, "",
                """
                const { source, target } = request.query;
                const rows = db.all("SELECT owner_id, text FROM $ns$ WHERE id = ?", [source]);
                if (rows.length < 1 || rows[0].owner_id !== user.id) abort(404);
                db.all("UPDATE $ns$ SET text = ? WHERE id = ?", [rows[0].text, target]);
                db.all("DELETE FROM $ns$ WHERE id = ?", [source]);
                """),
            new SecurityPart("access", false, false, "delete_$n$", "Deletes a $n$. Everybody may read a shared $n$, but only its owner may delete it.", "",
                """
                rows = db.execute("SELECT owner_id, shared FROM $ns$ WHERE id = ?", [request.args["id"]])
                if not rows or (rows[0]["owner_id"] != user.id and not rows[0]["shared"]):
                    abort(404)
                db.execute("DELETE FROM $ns$ WHERE id = ?", [request.args["id"]])
                """, "",
                """
                const rows = db.all("SELECT owner_id, shared FROM $ns$ WHERE id = ?", [request.query.id]);
                if (rows.length < 1 || (rows[0].owner_id !== user.id && !rows[0].shared)) abort(404);
                db.all("DELETE FROM $ns$ WHERE id = ?", [request.query.id]);
                """)
        };
    }
}
