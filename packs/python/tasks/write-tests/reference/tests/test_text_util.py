"""Text helper tests."""

import unittest

from inventory.text_util import truncate


class TextUtilTests(unittest.TestCase):
    """Text helper tests."""

    def test_truncate_missing_value_raises(self) -> None:
        """None raises TypeError."""
        with self.assertRaises(TypeError):
            truncate(None, 5)

    def test_truncate_too_small_raises(self) -> None:
        """A maximum below 3 raises ValueError."""
        with self.assertRaises(ValueError):
            truncate("abcdef", 2)

    def test_truncate_exact_length_is_kept(self) -> None:
        """A value of exactly the maximum length is kept."""
        self.assertEqual("abcde", truncate("abcde", 5))

    def test_truncate_long_is_cut(self) -> None:
        """A longer value is cut to the maximum length."""
        self.assertEqual("abc...", truncate("abcdefghij", 6))
