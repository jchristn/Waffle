namespace Waffle.Generators.Review
{
    /// <summary>
    /// Read rows of one account with a status: parameters, account filter, order and limit.
    /// </summary>
    internal static class QueryScenario
    {
        private const string _Python = """"
 |"""Storage of $nouns$ in SQLite."""
 |
 |
~|
 |class $Noun$Store:
 |    """Reads $nouns$. Every query is limited to one account and passes its values as parameters."""
 |
 |    def __init__(self, connection):
 |        self._connection = connection
 |
 |    def count(self, account_id):
 |        """How many $nouns$ an account has."""
 |        return self._connection.execute(
 |            "SELECT COUNT(*) FROM $nouns$ WHERE account_id = ?", (account_id,)).fetchone()[0]
+|
+|    def $fn$(self, account_id, status):
+|        """The $nouns$ of one account with a status, by id, at most $limit$."""
+|        return self._connection.execute(
+|            "SELECT id, status, total FROM $nouns$"
+where|            " WHERE account_id = ? AND status = ?"
+order|            " ORDER BY id"
+limit|            " LIMIT $limit$",
+values|            (account_id, status)).fetchall()
"""";

        private const string _TypeScript = """"
 |import type { Database, Row } from "../database";
 |
~|
 |/** Reads $nouns$. Every query is limited to one account and passes its values as parameters. */
 |export class $Noun$Store {
 |  constructor(private readonly db: Database) {}
 |
 |  /** The ids of the $nouns$ of an account, by id. */
 |  async ids(accountId: string): Promise<Row[]> {
 |    return this.db.all("SELECT id FROM $nouns$ WHERE account_id = ? ORDER BY id", [accountId]);
 |  }
+|
+|  /** The $nouns$ of one account with a status, by id, at most $limit$. */
+|  async $fn$(accountId: string, status: string): Promise<Row[]> {
+|    return this.db.all(
+|      "SELECT id, status, total FROM $nouns$" +
+where|        " WHERE account_id = ? AND status = ?" +
+order|        " ORDER BY id" +
+limit|        " LIMIT $limit$",
+values|      [accountId, status],
+|    );
+|  }
 |}
"""";

        internal static ReviewScenario Create()
        {
            return new ReviewScenario("query",
                "Add `$sig$` to `$Noun$Store` in `$path$`. It returns the id, status and total of the $nouns$ of one account that have the status, by ascending id, at most $limit$ of them. Follow the other method of the class.",
                "returns the $nouns$ of one account that have a status, by ascending id, at most $limit$ of them.",
                "find by status", "list by status", "with status")
                .Number("limit", 20, 25, 50, 60, 75, 100, 150, 200, 250, 500)
                .In(new ReviewSnippet(ReviewLanguageEnum.Python, "shop/$noun$_store.py", "$fn$(account_id, status)", _Python,
                    new ReviewDefect("sql-injection", "`status` is concatenated into the SQL text instead of passed as a parameter, which allows SQL injection.",
                        "injection", "concatenat", "parameteri", "parametri", "placeholder", "unescaped", "escape", "bound param", "bind", "interpolat").Edit("where", "            \" WHERE account_id = ? AND status = '\" + status + \"'\"").Edit("values", "            (account_id,)).fetchall()"),
                    new ReviewDefect("other-accounts", "The query does not filter by account, so it returns the $nouns$ of every account.",
                        "account", "tenant", "other customers").Edit("where", "            \" WHERE status = ?\"").Edit("values", "            (status,)).fetchall()"),
                    new ReviewDefect("wrong-order", "The rows are sorted by id descending, so the newest come first; the request asks for ascending ids.",
                        "order by", "ordered", "descending", " desc", "newest", "sort", "reverse", "ascending", "wrong order").Edit("order", "            \" ORDER BY id DESC\""),
                    new ReviewDefect("no-limit", "There is no limit, so it returns every matching row instead of at most $limit$.",
                        "limit", "at most", "every row", "all rows", "unbounded", "all matching").Edit("order", "            \" ORDER BY id\",").Edit("limit", "")))
                .In(new ReviewSnippet(ReviewLanguageEnum.TypeScript, "src/$nouns$/store.ts", "$fn$(accountId, status)", _TypeScript,
                    new ReviewDefect("sql-injection", "`status` is concatenated into the SQL text instead of passed as a parameter, which allows SQL injection.",
                        "injection", "concatenat", "parameteri", "parametri", "placeholder", "unescaped", "escape", "bound param", "bind", "interpolat").Edit("where", "        \" WHERE account_id = ? AND status = '\" + status + \"'\" +").Edit("values", "      [accountId],"),
                    new ReviewDefect("other-accounts", "The query does not filter by account, so it returns the $nouns$ of every account.",
                        "account", "tenant", "other customers").Edit("where", "        \" WHERE status = ?\" +").Edit("values", "      [status],"),
                    new ReviewDefect("wrong-order", "The rows are sorted by id descending, so the newest come first; the request asks for ascending ids.",
                        "order by", "ordered", "descending", " desc", "newest", "sort", "reverse", "ascending", "wrong order").Edit("order", "        \" ORDER BY id DESC\" +"),
                    new ReviewDefect("no-limit", "There is no limit, so it returns every matching row instead of at most $limit$.",
                        "limit", "at most", "every row", "all rows", "unbounded", "all matching").Edit("order", "        \" ORDER BY id\",").Edit("limit", "")));
        }
    }
}
