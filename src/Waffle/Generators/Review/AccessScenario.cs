namespace Waffle.Generators.Review
{
    /// <summary>
    /// Add a role and ask whether any role grants a right.
    /// </summary>
    internal static class AccessScenario
    {
        private const string _TypeScript = """"
 |/** Which role may do what with $nouns$. */
 |const grants: ReadonlyMap<string, readonly string[]> = new Map([
 |  ["viewer", ["read"]],
+role|  ["auditor", ["read", "export"]],
 |  ["editor", ["read", "write"]],
 |  ["owner", ["read", "write", "export", "delete"]],
 |]);
 |
~|
 |/** Whether one role grants a right. An unknown role grants none. */
 |export function allows(role: string, right: string): boolean {
 |  return (grants.get(role) ?? []).includes(right);
 |}
+|
+|/** Whether any of the roles grants a right. */
+|export function $fn$(roles: readonly string[], right: string): boolean {
+any|  return roles.some((role) => allows(role, right));
+|}
"""";

        private const string _CSharp = """"
 |namespace Shop.$Nouns$;
 |
 |/// <summary>Which role may do what with $nouns$.</summary>
 |public static class $Noun$Access
 |{
 |    private static readonly Dictionary<string, string[]> _Grants = new Dictionary<string, string[]>
 |    {
 |        { "viewer", new[] { "read" } },
+role|        { "auditor", new[] { "read", "export" } },
 |        { "editor", new[] { "read", "write" } },
 |        { "owner", new[] { "read", "write", "export", "delete" } }
 |    };
 |
~|
+|    /// <summary>Whether any of the roles grants a right. An unknown role grants none.</summary>
+|    public static bool $fn$(IEnumerable<string> roles, string right)
+|    {
+any|        return roles.Any(role => _Grants.TryGetValue(role, out string[]? rights) && rights.Contains(right));
+|    }
+|
~|
 |    /// <summary>Whether a role exists.</summary>
 |    public static bool IsRole(string role)
 |    {
 |        return _Grants.ContainsKey(role);
 |    }
 |}
"""";

        internal static ReviewScenario Create()
        {
            return new ReviewScenario("access",
                "Add the role `auditor` to `$path$`. An auditor may read and export $nouns$, and nothing else. Add `$sig$`, which says whether any of the roles grants the right. An unknown role grants nothing, and with no roles the answer is no.",
                "new role `auditor`, which may read and export $nouns$, and a function that says whether any of several roles grants a right.",
                "any role allows", "roles allow", "may use $nouns$")
                .In(new ReviewSnippet(ReviewLanguageEnum.TypeScript, "src/$nouns$/access.ts", "$fn$(roles, right)", _TypeScript,
                    new ReviewDefect("every-role", "It asks that every role grants the right instead of any role, and it says yes for an empty list of roles.",
                        "every(", "all(", "every role", "all roles", "each role", "all of the roles", "any role", "any of the", "some(", "any(", "empty list", "no roles", "vacuous", "`all`", "`every`", "`any`", "`some`", "all of their", "all of the", "single role", "one role", "one granting role").Edit("any", "  return roles.every((role) => allows(role, right));"),
                    new ReviewDefect("auditor-writes", "The auditor also gets the right to write, although an auditor may only read and export.",
                        "write", "change $nouns$", "modify").Edit("role", "  [\"auditor\", [\"read\", \"write\", \"export\"]],"),
                    new ReviewDefect("first-role-only", "Only the first role is looked at, so a right that a later role grants is refused.",
                        "first role", "only the first", "roles[0]", "one role", "later role", "other roles", "second role", "remaining roles").Edit("any", "  return roles.length > 0 && allows(roles[0], right);")))
                .In(new ReviewSnippet(ReviewLanguageEnum.CSharp, "src/$Nouns$/$Noun$Access.cs", "$fn$(roles, right)", _CSharp,
                    new ReviewDefect("every-role", "It asks that every role grants the right instead of any role, and it says yes for an empty list of roles.",
                        "every(", "all(", "every role", "all roles", "each role", "all of the roles", "any role", "any of the", "some(", "any(", "empty list", "no roles", "vacuous", "`all`", "`every`", "`any`", "`some`", "all of their", "all of the", "single role", "one role", "one granting role").Edit("any", "        return roles.All(role => _Grants.TryGetValue(role, out string[]? rights) && rights.Contains(right));"),
                    new ReviewDefect("auditor-writes", "The auditor also gets the right to write, although an auditor may only read and export.",
                        "write", "change $nouns$", "modify").Edit("role", "        { \"auditor\", new[] { \"read\", \"write\", \"export\" } },"),
                    new ReviewDefect("unknown-role-throws", "An unknown role throws a KeyNotFoundException instead of granting nothing, because the dictionary is read by its indexer.",
                        "unknown role", "keynotfound", "key not found", "throws", "indexer", "missing role", "not in the dictionary").Edit("any", "        return roles.Any(role => _Grants[role].Contains(right));")));
        }
    }
}
