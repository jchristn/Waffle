"""Tests of the use of the benches."""

import unittest

from benchbook.usage import usage_lines
from tests.helpers import book

_BENCHES = {"B1": "Wood bench", "B2": "Metal bench"}


class UsageTests(unittest.TestCase):
    """Booked time of a month."""

    def test_exact_time(self) -> None:
        """Only this month, without rounding."""
        lines = usage_lines("2031-03", _BENCHES, book(
            "book | K-1 | 2031-03-03 | 09:00-11:10 | B1 | M-1", "book | K-2 | 2031-03-04 | 09:00-12:00 | B1 | M-2",
            "book | K-3 | 2031-04-01 | 09:00-10:00 | B2 | M-1"))
        self.assertEqual(["Bench  Booked  Share", "B1     5:10    1%", "B2     0:00    0%"], lines)

    def test_cancelled_bookings_do_not_count(self) -> None:
        """Reported in March."""
        lines = usage_lines("2031-03", _BENCHES, book(
            "book | K-1 | 2031-03-03 | 09:00-11:00 | B1 | M-1", "book | K-2 | 2031-03-04 | 09:00-10:30 | B1 | M-2",
            "cancel | K-2 | 2031-03-02"))
        self.assertEqual("B1     2:00    0%", lines[1])

    def test_a_week_with_changes(self) -> None:
        """The case from the report: two hours on B1."""
        lines = usage_lines("2031-03", _BENCHES, book(
            "book | K-1 | 2031-03-03 | 09:00-11:00 | B1 | M-1", "book | K-2 | 2031-03-04 | 09:00-10:30 | B1 | M-2",
            "cancel | K-2 | 2031-03-02", "move | K-1 | 2031-03-06 | 14:00-16:00"))
        self.assertEqual("B1     2:00    0%", lines[1])
