namespace Waffle.Generators.Review
{
    /// <summary>
    /// A loop over all pages of a service, whose client in another file says how pages are numbered and when the last one is reached.
    /// </summary>
    internal static class FetchScenario
    {
        private const string _Python = """"
 |"""Reads the $nouns$ of the partner."""
 |
 |
~|
 |def first_page(client):
 |    """The $nouns$ on the first page."""
 |    return client.page(0).items
+|
+|
+|def $fn$(client):
+|    """All $nouns$ of the partner, page by page."""
+|    found = []
+start|    number = 0
+|    while True:
+|        page = client.page(number)
+|        found.extend(page.items)
+stop|        if not page.has_more:
+|            return found
+|        number += 1
"""";

        private const string _PythonShown = """"
 |"""Client of the partner's list service."""
 |
 |from dataclasses import dataclass
 |
 |PAGE_SIZE = $size$
 |
 |
 |@dataclass
 |class Page:
 |    """Up to PAGE_SIZE items. Hidden items are left out, so any page can be short or empty. has_more tells whether pages follow."""
 |
 |    items: list
 |    has_more: bool
 |
 |
 |class PartnerClient:
 |    """Pages are numbered from 0."""
 |
 |    def __init__(self, http):
 |        self._http = http
 |
 |    def page(self, number):
 |        """One page of the list."""
 |        data = self._http.get_json("/list", {"page": number, "size": PAGE_SIZE})
 |        return Page(data["items"], data["more"])
"""";

        private const string _TypeScript = """"
 |import { PAGE_SIZE, PartnerClient } from "./partnerClient";
 |
 |/** How many pages a full list of this length takes. */
 |export function pagesFor(count: number): number {
 |  return Math.ceil(count / PAGE_SIZE);
 |}
 |
~|
 |/** The $nouns$ on the first page. */
 |export async function firstPage(client: PartnerClient): Promise<string[]> {
 |  return (await client.page(0)).items;
 |}
+|
+|/** All $nouns$ of the partner, page by page. */
+|export async function $fn$(client: PartnerClient): Promise<string[]> {
+|  const found: string[] = [];
+start|  for (let number = 0; ; number++) {
+|    const page = await client.page(number);
+|    found.push(...page.items);
+stop|    if (!page.hasMore) {
+|      return found;
+|    }
+|  }
+|}
"""";

        private const string _TypeScriptShown = """"
 |export const PAGE_SIZE = $size$;
 |
 |/** Up to PAGE_SIZE items. Hidden items are left out, so any page can be short or empty. hasMore tells whether pages follow. */
 |export interface Page {
 |  items: string[];
 |  hasMore: boolean;
 |}
 |
 |/** Client of the partner's list service. Pages are numbered from 0. */
 |export class PartnerClient {
 |  constructor(private readonly getJson: (path: string) => Promise<Page>) {}
 |
 |  /** One page of the list. */
 |  page(number: number): Promise<Page> {
 |    return this.getJson(`/list?page=${number}&size=${PAGE_SIZE}`);
 |  }
 |}
"""";

        /// <summary>
        /// The scenario.
        /// </summary>
        /// <returns>Scenario.</returns>
        internal static ReviewScenario Create()
        {
            return new ReviewScenario("fetch",
                "Add `$sig$` to `$path$`. It returns all $nouns$ that the partner lists, over all pages. The client is in the other file.",
                "reads all $nouns$ of the partner, over all pages.",
                "fetch all", "load everything", "read all $nouns$")
                .Number("size", 20, 25, 50, 100, 200)
                .In(new ReviewSnippet(ReviewLanguageEnum.Python, "shop/partner_$nouns$.py", "$fn$(client)", _Python,
                    new ReviewDefect("skips-page-zero", _Zero, _ZeroWords).Edit("start", "    number = 1"),
                    new ReviewDefect("ends-at-gap", _Gap, _GapWords).Edit("stop", "        if not page.items:"))
                    .With("shop/partner_client.py", _PythonShown))
                .In(new ReviewSnippet(ReviewLanguageEnum.TypeScript, "src/partner$Nouns$.ts", "$fn$(client)", _TypeScript,
                    new ReviewDefect("skips-page-zero", _Zero, _ZeroWords).Edit("start", "  for (let number = 1; ; number++) {"),
                    new ReviewDefect("ends-at-gap", _Gap, _GapWords).Edit("stop", "    if (page.items.length < PAGE_SIZE) {"))
                    .With("src/partnerClient.ts", _TypeScriptShown));
        }

        private const string _Zero = "The first page is left out: the client numbers pages from 0, and the loop begins with 1.";
        private static readonly string[] _ZeroWords = new string[] { "first page", "page 0", "page zero", "from 0", "zero-based", "0-based", "zero-indexed", "0-indexed", "start at 0", "starts at 1", "start with 0", "begins with 1" };
        private const string _Gap = "The loop ends too early at a page with few or no items, although has_more or hasMore says that more pages follow.";
        private static readonly string[] _GapWords = new string[] { "has_more", "hasMore", "too early", "ends early", "stops early", "prematurely", "short page", "empty page", "hidden", "more pages follow", "later pages", "remaining pages", "can be short", "can be empty", "partial page" };
    }
}
