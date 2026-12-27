"""Bookings that end after midnight, in every command."""

import unittest

from acceptance.support import ProgramTest


class IssueTests(ProgramTest):
    """docs/FORMAT.md: an end that is earlier than the start is on the next day."""

    def test_invoice(self) -> None:
        """The reported booking has its time and price."""
        lines = self.invoice("M-2", "2031-03", ["book | K-1 | 2031-03-14 | 22:00-00:30 | B2 | M-2"])
        self.assertEqual(["2031-03-14 K-1 B2 22:00-00:30 2:30 15.00", "Subtotal 15.00", "Discount -1.50", "Total 13.50"], lines)

    def test_invoice_at_the_end_of_a_month(self) -> None:
        """A booking belongs to the day on which it starts."""
        bookings = ["book | K-1 | 2031-02-28 | 17:30-01:50 | B1 | M-1"]
        self.assertEqual("2031-02-28 K-1 B1 17:30-01:50 8:30 68.00", self.invoice("M-1", "2031-02", bookings)[0])
        self.assertEqual("Total 0.00", self.invoice("M-1", "2031-03", bookings)[-1])

    def test_usage(self) -> None:
        """The exact time counts."""
        rows = self.booked("2031-03", ["book | K-1 | 2031-03-14 | 21:10-00:30 | B1 | M-1", "book | K-2 | 2031-03-21 | 23:00-00:00 | B2 | M-1"])
        self.assertEqual(["B1 3:20 0%", "B2 1:00 0%"], rows)

    def test_free(self) -> None:
        """The bench is taken until the end of the booking."""
        first = "book | K-1 | 2031-03-14 | 22:00-00:30 | B2 | M-2"
        self.assertEqual("B2: 08:00-22:00, 00:30-02:00", self.free("B2", "2031-03-14", [first]))
        self.assertEqual("B2: 08:00-22:00", self.free("B2", "2031-03-14", [first, "book | K-2 | 2031-03-14 | 23:00-02:00 | B2 | M-1"]))

    def test_moved(self) -> None:
        """A booking that is moved to such a time."""
        bookings = ["book | K-1 | 2031-03-14 | 10:00-11:00 | B1 | M-1", "move | K-1 | 2031-03-14 | 23:15-01:00"]
        self.assertEqual("2031-03-14 K-1 B1 23:15-01:00 1:45 10.50", self.invoice("M-1", "2031-03", bookings)[0])
        self.assertEqual("B1: 08:00-23:15, 01:00-02:00", self.free("B1", "2031-03-14", bookings))


if __name__ == "__main__":
    unittest.main()
