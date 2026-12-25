"""Every test that runs. A test method that is not listed here never runs."""

import unittest
from typing import List

from tests.test_item import ItemTests
from tests.test_price_calculator import PriceCalculatorTests
from tests.test_stock import StockTests
from tests.test_text_util import TextUtilTests


def all_tests() -> List[unittest.TestCase]:
    """The registered tests, in run order."""
    return [
        ItemTests("test_item_constructor_sets_values"),
        ItemTests("test_item_constructor_negative_price_raises"),
        StockTests("test_stock_add_same_sku_merges_quantity"),
        StockTests("test_stock_remove_reduces_quantity"),
        StockTests("test_stock_remove_unknown_sku_raises"),
        TextUtilTests("test_truncate_missing_value_raises"),
        TextUtilTests("test_truncate_too_small_raises"),
        TextUtilTests("test_truncate_exact_length_is_kept"),
        TextUtilTests("test_truncate_long_is_cut"),
        PriceCalculatorTests("test_price_calculator_line_total_multiplies"),
    ]
