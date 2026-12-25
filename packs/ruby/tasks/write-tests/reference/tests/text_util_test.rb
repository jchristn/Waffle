# frozen_string_literal: true

require 'minitest'
require_relative '../lib/inventory'

# Tests of Inventory::TextUtil.
class TextUtilTest < Minitest::Test
  # A nil value raises.
  def test_truncate_missing_value_raises
    assert_raises(TypeError) { Inventory::TextUtil.truncate(nil, 5) }
  end

  # A maximum below 3 raises.
  def test_truncate_too_small_raises
    assert_raises(ArgumentError) { Inventory::TextUtil.truncate('abcdef', 2) }
  end

  # A value of exactly the maximum length is kept.
  def test_truncate_exact_length_is_kept
    assert_equal 'abcde', Inventory::TextUtil.truncate('abcde', 5)
  end

  # A longer value is cut to the maximum length.
  def test_truncate_long_is_cut
    assert_equal 'abc...', Inventory::TextUtil.truncate('abcdefghij', 6)
  end
end
