namespace Waffle.Generators.Review.Security
{
    /// <summary>
    /// A migration of a database that holds data: a new required column, and one column moved to another.
    /// </summary>
    internal static class MigrationScenario
    {
        private const string _Python = """"
 |"""Migrations of the $noun$ database. They run once, in order, on databases that are full of $nouns$."""
 |
 |
~|
 |def migrate_1(db):
 |    """The first tables."""
 |    db.run("CREATE TABLE $nouns$ (id INTEGER PRIMARY KEY, title TEXT NOT NULL, note TEXT, price REAL NOT NULL)")
+|
+|
+|def $fn$(db):
+|    """A required state, and the price in whole cents instead of a REAL."""
+|    with db.transaction():
+state|        db.run("ALTER TABLE $nouns$ ADD COLUMN state TEXT NOT NULL DEFAULT '$state$'")
+|        db.run("ALTER TABLE $nouns$ ADD COLUMN price_cents INTEGER NOT NULL DEFAULT 0")
+copy|        db.run("UPDATE $nouns$ SET price_cents = CAST(ROUND(price * 100) AS INTEGER)")
+|        db.run("ALTER TABLE $nouns$ DROP COLUMN price")
"""";

        private const string _TypeScript = """"
 |import type { Database } from "./types";
 |
~|
 |/** The first tables. Migrations run once, in order, on databases that are full of $nouns$. */
 |export async function migrate1(db: Database) {
 |  await db.run("CREATE TABLE $nouns$ (id INTEGER PRIMARY KEY, title TEXT NOT NULL, note TEXT, price REAL NOT NULL)");
 |}
+|
+|/** A required state, and the price in whole cents instead of a REAL. */
+|export async function $fn$(db: Database) {
+|  await db.transaction(async () => {
+state|    await db.run("ALTER TABLE $nouns$ ADD COLUMN state TEXT NOT NULL DEFAULT '$state$'");
+|    await db.run("ALTER TABLE $nouns$ ADD COLUMN priceCents INTEGER NOT NULL DEFAULT 0");
+copy|    await db.run("UPDATE $nouns$ SET priceCents = CAST(ROUND(price * 100) AS INTEGER)");
+|    await db.run("ALTER TABLE $nouns$ DROP COLUMN price");
+|  });
+|}
"""";

        internal static ReviewScenario Create()
        {
            return new ReviewScenario("migration",
                "Add the migration `$sig$` to `$path$`. Every $noun$ gets a required state, which is `$state$` for all that exist. The price becomes a whole number of cents in a column of its own, rounded to the nearest cent, and the old column goes away. No $noun$ may lose its price. The database is SQLite.",
                "gives every $noun$ a state and stores the price in whole cents.",
                "migrate state and cents", "add state and cents", "migrate price")
                .Word("state", "open", "active", "listed", "stored")
                .In(new ReviewSnippet(ReviewLanguageEnum.Python, "shop/$noun$_migrations.py", "$fn$(db)", _Python,
                    Lost().Edit("copy", ""),
                    Default().Edit("state", "        db.run(\"ALTER TABLE $nouns$ ADD COLUMN state TEXT NOT NULL\")"),
                    Cut().Edit("copy", "        db.run(\"UPDATE $nouns$ SET price_cents = CAST(price AS INTEGER) * 100\")")))
                .In(new ReviewSnippet(ReviewLanguageEnum.TypeScript, "src/$nouns$/migrations.ts", "$fn$(db)", _TypeScript,
                    Lost().Edit("copy", ""),
                    Default().Edit("state", "    await db.run(\"ALTER TABLE $nouns$ ADD COLUMN state TEXT NOT NULL\");"),
                    Cut().Edit("copy", "    await db.run(\"UPDATE $nouns$ SET priceCents = CAST(price AS INTEGER) * 100\");")));
        }

        private static ReviewDefect Lost()
        {
            return new ReviewDefect("prices-lost", "The old prices are never copied before their column is dropped, so every $noun$ ends with a price of 0.",
                "never copied", "not copied", "copied", "copy the", "copying", "backfill", "data loss", "prices are lost", "loses", "lose its price", "price of 0", "no update", "missing update", "migrate the existing prices", "carried over", "dropped without", "dropped before");
        }

        private static ReviewDefect Default()
        {
            return new ReviewDefect("required-without-default", "The required state has no default, so adding the column fails on a table that already holds $nouns$.",
                "no default", "without a default", "without default", "missing default", "default value", "lacks a default", "default '$state$'", "needs a default", "not null", "default clause");
        }

        private static ReviewDefect Cut()
        {
            return new ReviewDefect("cents-cut-off", "The price is made a whole number before it is multiplied, so 12.99 becomes 1200 and the part after the point is gone.",
                "truncat", "before it is multiplied", "before multiplying", "before the multiplication", "fraction", "after the point", "decimal", "cuts off", "cut off", "1200", "round", "cast(price");
        }
    }
}
