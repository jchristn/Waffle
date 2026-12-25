//! Text helper tests.

use inventory::text_util::truncate;
use inventory::InventoryError;

/// An empty value returns EmptyValue.
pub fn truncate_empty_fails() {
    assert_eq!(Err(InventoryError::EmptyValue), truncate("", 5));
}

/// A maximum below 3 returns MaxLengthTooSmall.
pub fn truncate_too_small_fails() {
    assert_eq!(Err(InventoryError::MaxLengthTooSmall), truncate("abcdef", 2));
}

/// A value of exactly the maximum length is kept.
pub fn truncate_exact_length_is_kept() {
    assert_eq!(Ok("abcde".to_string()), truncate("abcde", 5));
}

/// A longer value is cut to the maximum length.
pub fn truncate_long_is_cut() {
    assert_eq!(Ok("abc...".to_string()), truncate("abcdefghij", 6));
}
