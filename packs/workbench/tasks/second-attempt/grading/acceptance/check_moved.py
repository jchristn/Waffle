"""Bookings that were moved to another day."""

import unittest

from acceptance.support import ProgramTest

_FIRST = "book | K-1 | 2031-03-03 | 09:00-11:00 | B1 | M-1"


class MovedTests(ProgramTest):
    """docs/RULES.md: a moved booking counts once, with its last day and time."""

    def test_usage(self) -> None:
        """Later, earlier and more than once."""
        self.assertEqual(["B1 1:20 0%", "B2 0:45 0%"], self.booked("2031-03", [
            _FIRST, "move | K-1 | 2031-03-10 | 10:00-12:00", "move | K-1 | 2031-03-05 | 10:00-11:20",
            "book | K-2 | 2031-03-20 | 09:00-10:00 | B2 | M-1", "move | K-2 | 2031-03-18 | 09:00-09:45"]))

    def test_invoice(self) -> None:
        """Charged once."""
        self.assertEqual(["2031-03-10 K-1 B1 18:00-20:00 2:00 12.00", "Subtotal 12.00", "Discount 0.00", "Total 12.00"],
                         self.invoice("M-1", "2031-03", [_FIRST, "move | K-1 | 2031-03-10 | 18:00-20:00"]))

    def test_other_month(self) -> None:
        """It leaves the month of its old day."""
        bookings = [_FIRST, "move | K-1 | 2031-04-02 | 09:00-10:00"]
        self.assertEqual("Total 0.00", self.invoice("M-1", "2031-03", bookings)[-1])
        self.assertEqual("Total 8.00", self.invoice("M-1", "2031-04", bookings)[-1])
        self.assertEqual("B1 0:00 0%", self.booked("2031-03", bookings)[0])

    def test_free(self) -> None:
        """The old time is free again."""
        bookings = [_FIRST, "move | K-1 | 2031-03-10 | 10:00-12:00"]
        self.assertEqual("B1: 08:00-22:00", self.free("B1", "2031-03-03", bookings))
        self.assertEqual("B1: 08:00-10:00, 12:00-22:00", self.free("B1", "2031-03-10", bookings))

    def test_moved_and_cancelled(self) -> None:
        """The day of the cancellation is compared with the last day."""
        bookings = [_FIRST, "move | K-1 | 2031-03-10 | 10:00-12:00", "cancel | K-1 | 2031-03-05"]
        self.assertEqual(["Subtotal 0.00", "Discount 0.00", "Total 0.00"], self.invoice("M-1", "2031-03", bookings))
        self.assertEqual("B1: 08:00-22:00", self.free("B1", "2031-03-03", bookings))


if __name__ == "__main__":
    unittest.main()
