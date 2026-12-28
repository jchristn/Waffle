namespace Waffle.Generators.Review
{
    /// <summary>
    /// A sum in cents, with a price list in another file whose prices are in cents and hold the tax already.
    /// </summary>
    internal static class InvoiceScenario
    {
        private const string _Python = """"
 |"""Sums for each $noun$."""
 |
 |from shop.prices import TAX_PERCENT, price_of
 |
 |
~|
 |def tax_part(cents):
 |    """The tax that a price in cents with tax holds, rounded down."""
 |    return cents * TAX_PERCENT // (100 + TAX_PERCENT)
+|
+|
+|def $fn$(items, delivery_euros):
+|    """Cents to pay for (sku, count) pairs and the delivery, with tax. The delivery is in whole euros with tax."""
+|    total = 0
+|    for sku, count in items:
+item|        total += price_of(sku) * count
+delivery|    return total + delivery_euros * 100
"""";

        private const string _PythonShown = """"
 |"""The price list."""
 |
 |TAX_PERCENT = $tax$
 |
 |_PRICES = {"mug": 1250, "tray": 3400, "lamp": 7990}
 |
 |
 |def price_of(sku):
 |    """What a customer pays for one piece, in cents. The tax is in it."""
 |    return _PRICES[sku]
"""";

        private const string _TypeScript = """"
 |import { TAX_PERCENT, priceOf } from "./prices";
 |
 |/** An article and how many of it. */
 |export interface Item {
 |  sku: string;
 |  count: number;
 |}
 |
~|
 |/** The tax that a price in cents with tax holds, rounded down. */
 |export function taxPart(cents: number): number {
 |  return Math.floor((cents * TAX_PERCENT) / (100 + TAX_PERCENT));
 |}
+|
+|/** Cents to pay for the items and the delivery, with tax. The delivery is in whole euros with tax. */
+|export function $fn$(items: Item[], deliveryEuros: number): number {
+|  let total = 0;
+|  for (const item of items) {
+item|    total += priceOf(item.sku) * item.count;
+|  }
+delivery|  return total + deliveryEuros * 100;
+|}
"""";

        private const string _TypeScriptShown = """"
 |/** Tax on every article, in percent. */
 |export const TAX_PERCENT = $tax$;
 |
 |const prices = new Map([
 |  ["mug", 1250],
 |  ["tray", 3400],
 |  ["lamp", 7990],
 |]);
 |
 |/** What a customer pays for one piece, in cents. The tax is in it. */
 |export function priceOf(sku: string): number {
 |  return prices.get(sku)!;
 |}
"""";

        /// <summary>
        /// The scenario.
        /// </summary>
        /// <returns>Scenario.</returns>
        internal static ReviewScenario Create()
        {
            return new ReviewScenario("invoice",
                "Add `$sig$` to `$path$`. It returns what a customer pays for all items and the delivery together, in cents and with tax. The delivery cost comes in whole euros and has the tax in it. Every article is in the price list.",
                "adds up the items and the delivery of a $noun$ in cents, with tax.",
                "amount due", "total to pay", "$noun$ total")
                .Number("tax", 7, 10, 19, 20, 21, 25)
                .In(new ReviewSnippet(ReviewLanguageEnum.Python, "shop/$noun$_sums.py", "$fn$(items, delivery_euros)", _Python,
                    new ReviewDefect("euros-as-cents", _Euros, _EuroWords).Edit("delivery", "    return total + delivery_euros"),
                    new ReviewDefect("taxed-twice", _Tax, _TaxWords).Edit("item", "        total += price_of(sku) * count * (100 + TAX_PERCENT) // 100"))
                    .With("shop/prices.py", _PythonShown))
                .In(new ReviewSnippet(ReviewLanguageEnum.TypeScript, "src/$noun$Sums.ts", "$fn$(items, deliveryEuros)", _TypeScript,
                    new ReviewDefect("euros-as-cents", _Euros, _EuroWords).Edit("delivery", "  return total + deliveryEuros;"),
                    new ReviewDefect("taxed-twice", _Tax, _TaxWords).Edit("item", "    total += Math.floor((priceOf(item.sku) * item.count * (100 + TAX_PERCENT)) / 100);"))
                    .With("src/prices.ts", _TypeScriptShown));
        }

        private const string _Euros = "The delivery cost is in euros and is added to a sum in cents without being multiplied by 100.";
        private static readonly string[] _EuroWords = new string[] { "in euros", "euros to cents", "euros into cents", "cents and euros", "euros and cents", "euros as cents", "* 100", "times 100", "by 100", "euro amount" };
        private const string _Tax = "The tax is added twice: the price list gives prices that hold the tax already.";
        private static readonly string[] _TaxWords = new string[] { "tax is added", "added twice", "tax twice", "taxed twice", "twice", "already include", "already contain", "already has", "hold the tax", "includes tax", "include tax", "double tax", "double-tax", "tax again", "second time", "tax-inclusive", "doubl" };
    }
}
