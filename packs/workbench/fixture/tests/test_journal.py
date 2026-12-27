"""Tests of the journal of bookings."""

import unittest

from benchbook.errors import BenchbookError
from tests.helpers import book


class JournalTests(unittest.TestCase):
    """Lines of bookings.txt."""

    def test_order(self) -> None:
        """By day, start and number."""
        bookings = book("book | K-3 | 2031-03-04 | 09:00-10:00 | B1 | M-1", "book | K-2 | 2031-03-03 | 12:00-13:00 | B1 | M-1",
                        "book | K-1 | 2031-03-03 | 12:00-14:00 | B2 | M-1")
        self.assertEqual(["K-1", "K-2", "K-3"], [b.number for b in bookings])

    def test_move_to_another_time(self) -> None:
        """The new time replaces the old one."""
        bookings = book("book | K-1 | 2031-03-03 | 09:00-10:00 | B1 | M-1", "move | K-1 | 2031-03-03 | 11:00-13:00")
        self.assertEqual([(660, 780)], [(b.start, b.end) for b in bookings])

    def test_unknown_and_double_numbers(self) -> None:
        """Both are errors."""
        first = "book | K-1 | 2031-03-03 | 09:00-10:00 | B1 | M-1"
        self.assertRaises(BenchbookError, book, first, first)
        self.assertRaises(BenchbookError, book, first, "move | K-2 | 2031-03-03 | 11:00-13:00")
        self.assertRaises(BenchbookError, book, first, "cancel | K-2 | 2031-03-03")
