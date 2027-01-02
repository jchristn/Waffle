namespace Waffle.Generators.Review.Security
{
    /// <summary>
    /// List records with a text to search for and a column to sort by, both from the address.
    /// </summary>
    internal static class ListingScenario
    {
        private const string _Python = """"
 |"""Lists of $nouns$ for the web pages. Everything in `query` comes from the address and can be any text."""
 |
 |COLUMNS = {"title": "title", "newest": "created_at DESC"}
 |
 |
~|
 |def count_$nouns$(db, shop_id):
 |    """How many $nouns$ a shop has."""
 |    return db.value("SELECT COUNT(*) FROM $nouns$ WHERE shop_id = ?", [shop_id])
+|
+|
+|def $fn$(db, shop_id, query):
+|    """The $nouns$ of a shop whose title holds the text `query["text"]`, in the order `query["sort"]`."""
+order|    order = COLUMNS.get(query.get("sort"), "title")
+|    return db.all(
+|        "SELECT id, title FROM $nouns$"
+where|        " WHERE shop_id = ? AND INSTR(title, ?) > 0"
+|        " ORDER BY " + order + " LIMIT $limit$",
+values|        [shop_id, query.get("text", "")])
"""";

        private const string _TypeScript = """"
 |import type { Database } from "../types";
 |
 |/** Orders that a list can have. Everything in `query` comes from the address and can be any text. */
 |const columns = new Map([["title", "title"], ["newest", "createdAt DESC"]]);
 |
~|
 |/** How many $nouns$ a shop has. */
 |export function count$Nouns$(db: Database, shopId: number) {
 |  return db.value("SELECT COUNT(*) FROM $nouns$ WHERE shopId = ?", [shopId]);
 |}
+|
+|/** The $nouns$ of a shop whose title holds the text `query.text`, in the order `query.sort`. */
+|export function $fn$(db: Database, shopId: number, query: Record<string, string>) {
+order|  const order = columns.get(query.sort ?? "") ?? "title";
+|  return db.all(
+|    "SELECT id, title FROM $nouns$" +
+where|      " WHERE shopId = ? AND INSTR(title, ?) > 0" +
+|      " ORDER BY " + order + " LIMIT $limit$",
+values|    [shopId, query.text ?? ""],
+|  );
+|}
"""";

        internal static ReviewScenario Create()
        {
            return new ReviewScenario("listing",
                "Add `$sig$` to `$path$`. It returns the id and title of the $nouns$ of one shop whose title holds the `text` of the query, at most $limit$. Its `sort` can be `title` or `newest`, and anything else sorts by title. No `text` at all matches every title.",
                "lists the $nouns$ of a shop by a text in the title, by title or the newest first.",
                "search $nouns$", "list $nouns$", "filter $nouns$")
                .Number("limit", 20, 30, 40, 50, 80, 100)
                .In(new ReviewSnippet(ReviewLanguageEnum.Python, "shop/$noun$_lists.py", "$fn$(db, shop_id, query)", _Python,
                    Text().Edit("where", "        \" WHERE shop_id = ? AND INSTR(title, '\" + query.get(\"text\", \"\") + \"') > 0\"").Edit("values", "        [shop_id])"),
                    Sort().Edit("order", "    wanted = query.get(\"sort\", \"title\")\n    order = COLUMNS.get(wanted, wanted)"),
                    Shop().Edit("where", "        \" WHERE INSTR(title, ?) > 0\"").Edit("values", "        [query.get(\"text\", \"\")])")))
                .In(new ReviewSnippet(ReviewLanguageEnum.TypeScript, "src/$nouns$/lists.ts", "$fn$(db, shopId, query)", _TypeScript,
                    Text().Edit("where", "      \" WHERE shopId = ? AND INSTR(title, '\" + (query.text ?? \"\") + \"') > 0\" +").Edit("values", "    [shopId],"),
                    Sort().Edit("order", "  const wanted = query.sort ?? \"title\";\n  const order = columns.get(wanted) ?? wanted;"),
                    Shop().Edit("where", "      \" WHERE INSTR(title, ?) > 0\" +").Edit("values", "    [query.text ?? \"\"],")));
        }

        private static ReviewDefect Text()
        {
            return new ReviewDefect("text-in-sql", "The searched text is put into the SQL between quotes instead of being passed as a value, so an address with a quote can change the statement.",
                "searched text", "search text", "query.text", "query[\"text\"]", "query.get(\"text\"", "text is concatenated", "text into the sql", "text parameter", "user text", "`text`", "instr(", "a quote");
        }

        private static ReviewDefect Sort()
        {
            return new ReviewDefect("order-in-sql", "An unknown sort value is used as it came, so somebody can write any SQL after ORDER BY; it should fall back to the title.",
                "order by", "sort value", "sort parameter", "`sort`", "query.sort", "query[\"sort\"]", "sort key", "wanted", "unknown sort", "fall back", "falls back", "fallback", "allowlist", "whitelist");
        }

        private static ReviewDefect Shop()
        {
            return new ReviewDefect("other-shops", "The condition on the shop is missing, so the list holds the $nouns$ of every shop.",
                "every shop", "other shops", "all shops", "another shop", "any shop", "shop_id", "shopid", "on the shop", "filter by shop", "one shop", "across shops");
        }
    }
}
