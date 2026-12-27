"""Tests of times and time spans."""

import unittest

from benchbook.clock import format_duration, format_time, minutes_between, parse_time, round_up
from benchbook.errors import BenchbookError
from benchbook.spans import format_span, parse_span


class ClockTests(unittest.TestCase):
    """Times and spans."""

    def test_parse_time(self) -> None:
        """Hours and minutes."""
        self.assertEqual(570, parse_time("09:30"))
        for text in ("9:30", "24:00", "12:60", ""):
            self.assertRaises(BenchbookError, parse_time, text)

    def test_format(self) -> None:
        """Times and lengths."""
        self.assertEqual("09:05", format_time(545))
        self.assertEqual("26:00", format_duration(1560))

    def test_minutes_between(self) -> None:
        """Simple lengths."""
        self.assertEqual(90, minutes_between(600, 690))
        self.assertEqual(0, minutes_between(600, 600))

    def test_round_up(self) -> None:
        """Full quarter hours."""
        self.assertEqual([0, 15, 15, 30], [round_up(m, 15) for m in (0, 1, 15, 16)])

    def test_span(self) -> None:
        """Read and written."""
        self.assertEqual((540, 670), parse_span("09:00-11:10"))
        self.assertEqual("09:00-11:10", format_span(540, 670))
        self.assertRaises(BenchbookError, parse_span, "09:00-09:00")
        self.assertRaises(BenchbookError, parse_span, "09:00")
