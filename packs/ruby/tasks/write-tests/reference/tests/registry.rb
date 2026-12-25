# frozen_string_literal: true

require_relative 'item_test'
require_relative 'stock_test'
require_relative 'price_calculator_test'
require_relative 'text_util_test'

# Every test that runs, in run order. A test method that is not listed here never runs.
module Registry
  # The registered tests as [test class, method name] pairs, in run order.
  def self.all
    [
      [ItemTest, :test_item_constructor_sets_values],
      [ItemTest, :test_item_constructor_negative_price_raises],
      [StockTest, :test_stock_add_same_sku_merges_quantity],
      [StockTest, :test_stock_remove_reduces_quantity],
      [StockTest, :test_stock_remove_unknown_sku_raises],
      [TextUtilTest, :test_truncate_missing_value_raises],
      [TextUtilTest, :test_truncate_too_small_raises],
      [TextUtilTest, :test_truncate_exact_length_is_kept],
      [TextUtilTest, :test_truncate_long_is_cut],
      [PriceCalculatorTest, :test_price_calculator_line_total_multiplies]
    ]
  end
end
