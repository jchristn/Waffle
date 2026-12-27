"""Tests of free times."""

import datetime
import unittest

from benchbook.free import free_spans
from tests.helpers import book


class FreeTests(unittest.TestCase):
    """Times between bookings."""

    def test_between_bookings(self) -> None:
        """Short gaps, other benches and cancelled bookings do not matter."""
        bookings = book("book | K-1 | 2031-03-03 | 09:00-12:00 | B1 | M-1", "book | K-2 | 2031-03-03 | 12:15-20:00 | B1 | M-1",
                        "book | K-3 | 2031-03-03 | 20:00-22:00 | B2 | M-1", "book | K-4 | 2031-03-03 | 21:00-22:00 | B1 | M-1",
                        "cancel | K-4 | 2031-03-03")
        self.assertEqual([(480, 540), (1200, 1320)], free_spans("B1", datetime.date(2031, 3, 3), 30, bookings))

    def test_closed(self) -> None:
        """Nothing is free on a Sunday."""
        self.assertEqual([], free_spans("B1", datetime.date(2031, 3, 2), 30, []))
