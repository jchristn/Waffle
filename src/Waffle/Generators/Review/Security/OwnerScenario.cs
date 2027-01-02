namespace Waffle.Generators.Review.Security
{
    /// <summary>
    /// Change and delete a record by its id, for its owner only.
    /// </summary>
    internal static class OwnerScenario
    {
        private const string _Python = """"
 |"""The $nouns$ that users see and change. Ids can be guessed, so every function checks the owner."""
 |
 |
 |class NotFound(Exception):
 |    """There is no such $noun$ for this user."""
 |
 |
 |def read_$noun$(db, user, $noun$_id):
 |    """One $noun$ of the user."""
 |    row = db.one("SELECT id, owner_id, title FROM $nouns$ WHERE id = ?", [$noun$_id])
 |    if row is None or row["owner_id"] != user.id:
 |        raise NotFound()
 |    return row
 |
~|
+|
+|def $fn$(db, user, $noun$_id, title):
+|    """Give a $noun$ of the user another title."""
+change|    changed = db.run("UPDATE $nouns$ SET title = ? WHERE id = ? AND owner_id = ?", [title, $noun$_id, user.id])
+change|    if changed == 0:
+change|        raise NotFound()
+|
+|
+|def delete_$noun$(db, user, $noun$_id):
+|    """Delete a $noun$ of the user."""
+delete|    deleted = db.run("DELETE FROM $nouns$ WHERE id = ? AND owner_id = ?", [$noun$_id, user.id])
+|    if deleted == 0:
+|        raise NotFound()
"""";

        private const string _TypeScript = """"
 |import type { Database, User } from "../types";
 |
 |/** There is no such $noun$ for this user. Ids can be guessed, so every function here checks the owner. */
 |export class NotFound extends Error {}
 |
 |/** One $noun$ of the user. */
 |export async function read$Noun$(db: Database, user: User, id: number) {
 |  const row = await db.one("SELECT id, ownerId, title FROM $nouns$ WHERE id = ?", [id]);
 |  if (!row || row.ownerId !== user.id) throw new NotFound();
 |  return row;
 |}
 |
~|
+|/** Give a $noun$ of the user another title. */
+|export async function $fn$(db: Database, user: User, id: number, title: string) {
+change|  const changed = await db.run("UPDATE $nouns$ SET title = ? WHERE id = ? AND ownerId = ?", [title, id, user.id]);
+change|  if (changed === 0) throw new NotFound();
+|}
+|
+|/** Delete a $noun$ of the user. */
+|export async function delete$Noun$(db: Database, user: User, id: number) {
+delete|  const deleted = await db.run("DELETE FROM $nouns$ WHERE id = ? AND ownerId = ?", [id, user.id]);
+|  if (deleted === 0) throw new NotFound();
+|}
"""";

        internal static ReviewScenario Create()
        {
            return new ReviewScenario("owner",
                "Add `$sig$` to `$path$`, which gives a $noun$ another title, and a function that deletes one. Both may only touch a $noun$ of the user who asks. For any other id they fail with `NotFound`, as reading does. `db.run` returns the number of rows that it changed.",
                "gives a $noun$ of the user another title; a second new function deletes one.",
                "rename $noun$", "retitle $noun$", "change title")
                .In(new ReviewSnippet(ReviewLanguageEnum.Python, "shop/$nouns$.py", "$fn$(db, user, $noun$_id, title)", _Python,
                    Change().Edit("change", "    changed = db.run(\"UPDATE $nouns$ SET title = ? WHERE id = ?\", [title, $noun$_id])\n    if changed == 0:\n        raise NotFound()"),
                    Delete().Edit("delete", "    deleted = db.run(\"DELETE FROM $nouns$ WHERE id = ?\", [$noun$_id])"),
                    Silent().Edit("change", "    db.run(\"UPDATE $nouns$ SET title = ? WHERE id = ? AND owner_id = ?\", [title, $noun$_id, user.id])")))
                .In(new ReviewSnippet(ReviewLanguageEnum.TypeScript, "src/$nouns$/service.ts", "$fn$(db, user, id, title)", _TypeScript,
                    Change().Edit("change", "  const changed = await db.run(\"UPDATE $nouns$ SET title = ? WHERE id = ?\", [title, id]);\n  if (changed === 0) throw new NotFound();"),
                    Delete().Edit("delete", "  const deleted = await db.run(\"DELETE FROM $nouns$ WHERE id = ?\", [id]);"),
                    Silent().Edit("change", "  await db.run(\"UPDATE $nouns$ SET title = ? WHERE id = ? AND ownerId = ?\", [title, id, user.id]);")));
        }

        private static ReviewDefect Change()
        {
            return new ReviewDefect("changes-any-record", "The UPDATE does not check who owns the row, so a user can give somebody else's $noun$ another title by its id.",
                "update does not check", "update has no owner", "rename any", "retitle any", "title of any", "title of another", "title of someone", "title of somebody", "another title by its id", "update is missing", "update statement", "update query", "the update");
        }

        private static ReviewDefect Delete()
        {
            return new ReviewDefect("deletes-any-record", "The deletion does not look at the owner of the row, so anybody can remove a $noun$ of somebody else.",
                "delete", "deletion", "deleting", "remove a $noun$", "removes a $noun$");
        }

        private static ReviewDefect Silent()
        {
            return new ReviewDefect("no-not-found", "The number of changed rows is thrown away, so an unknown or foreign id looks like success instead of NotFound.",
                "notfound", "not found", "number of changed rows", "changed rows", "rows affected", "affected rows", "silently", "looks like success", "return value", "no error", "zero rows", "0 rows");
        }
    }
}
