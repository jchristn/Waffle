namespace Inventory.Tests
{
    using System.Collections.Generic;

    /// <summary>
    /// Every test that runs. A test method that is not listed here never runs.
    /// </summary>
    public static class TestRegistry
    {
        /// <summary>
        /// The registered tests, in run order.
        /// </summary>
        /// <returns>Tests.</returns>
        public static List<TestCase> All()
        {
            return new List<TestCase>
            {
                new TestCase(nameof(ItemTests.Item_Constructor_SetsValues), ItemTests.Item_Constructor_SetsValues),
                new TestCase(nameof(ItemTests.Item_Constructor_NegativePrice_Throws), ItemTests.Item_Constructor_NegativePrice_Throws),
                new TestCase(nameof(StockTests.Stock_Add_SameSku_MergesQuantity), StockTests.Stock_Add_SameSku_MergesQuantity),
                new TestCase(nameof(StockTests.Stock_Remove_ReducesQuantity), StockTests.Stock_Remove_ReducesQuantity),
                new TestCase(nameof(StockTests.Stock_Remove_UnknownSku_Throws), StockTests.Stock_Remove_UnknownSku_Throws),
                new TestCase(nameof(TextUtilTests.Truncate_Null_Throws), TextUtilTests.Truncate_Null_Throws),
                new TestCase(nameof(TextUtilTests.Truncate_TooSmall_Throws), TextUtilTests.Truncate_TooSmall_Throws),
                new TestCase(nameof(TextUtilTests.Truncate_ExactLength_Unchanged), TextUtilTests.Truncate_ExactLength_Unchanged),
                new TestCase(nameof(TextUtilTests.Truncate_Long_Cut), TextUtilTests.Truncate_Long_Cut),
                new TestCase(nameof(PriceCalculatorTests.PriceCalculator_LineTotal_Multiplies), PriceCalculatorTests.PriceCalculator_LineTotal_Multiplies)
            };
        }
    }
}
