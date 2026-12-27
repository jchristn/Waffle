"""Cancelled bookings, none of which was moved."""

import unittest

from acceptance.support import ProgramTest

_BOOKINGS = [
    "book | K-1 | 2031-03-14 | 09:00-11:30 | B1 | M-1", "book | K-2 | 2031-03-14 | 13:00-14:00 | B1 | M-1",
    "cancel | K-2 | 2031-03-10", "book | K-3 | 2031-03-14 | 16:00-18:00 | B1 | M-1", "cancel | K-3 | 2031-03-14"]


class CancelledTests(ProgramTest):
    """docs/RULES.md on cancelled bookings."""

    def test_usage(self) -> None:
        """They do not count, however late they were cancelled."""
        self.assertEqual(["B1 2:30 0%", "B2 0:00 0%"], self.booked("2031-03", _BOOKINGS))

    def test_free(self) -> None:
        """They take no time away."""
        self.assertEqual("B1: 08:00-09:00, 11:30-02:00", self.free("B1", "2031-03-14", _BOOKINGS))

    def test_invoice(self) -> None:
        """Only the late one is charged, at half price."""
        self.assertEqual([
            "2031-03-14 K-1 B1 09:00-11:30 2:30 20.00", "2031-03-14 K-3 B1 16:00-18:00 2:00 8.00 cancelled late",
            "Subtotal 28.00", "Discount 0.00", "Total 28.00"], self.invoice("M-1", "2031-03", _BOOKINGS))


if __name__ == "__main__":
    unittest.main()
