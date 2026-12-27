"""What worked before and must still work."""

import unittest

from acceptance.support import ProgramTest


class KeptTests(ProgramTest):
    """Behavior that the task did not ask to change."""

    def test_free_with_shared_bench(self) -> None:
        """Bookings that overlap leave no free time between them."""
        self.assertEqual("B1: 08:00-09:00, 15:00-22:00", self.free("B1", "2031-03-03", [
            "book | K-1 | 2031-03-03 | 09:00-15:00 | B1 | M-1", "book | K-2 | 2031-03-03 | 10:00-11:00 | B1 | M-2",
            "book | K-3 | 2031-03-03 | 14:00-14:30 | B1 | M-3"]))

    def test_free_outside_opening_hours(self) -> None:
        """Bookings before the opening and after the closing."""
        self.assertEqual("B1: 09:30-17:00", self.free("B1", "2031-03-15", [
            "book | K-1 | 2031-03-15 | 07:00-09:30 | B1 | M-1", "book | K-2 | 2031-03-15 | 17:00-19:00 | B1 | M-2",
            "book | K-3 | 2031-03-15 | 18:30-19:30 | B1 | M-2"]))
        self.assertEqual("B1: nothing free", self.free("B1", "2031-03-16", []))
        self.assertEqual("B1: 08:00-02:00", self.free("B1", "2031-03-14", []))

    def test_free_minimum(self) -> None:
        """Short times are left out."""
        bookings = ["book | K-1 | 2031-03-03 | 08:30-12:00 | B1 | M-1", "book | K-2 | 2031-03-03 | 12:29-22:00 | B1 | M-1"]
        self.assertEqual("B1: 08:00-08:30", self.free("B1", "2031-03-03", bookings))
        code, lines = self.run_program(bookings, "free", "--day", "2031-03-03", "--minimum", "29")
        self.assertEqual((0, ["B1: 08:00-08:30, 12:00-12:29", "B2: 08:00-22:00"]), (code, lines))

    def test_errors(self) -> None:
        """Mistakes in the data."""
        first = "book | K-1 | 2031-03-03 | 09:00-10:00 | B1 | M-1"
        for wrong in ("book | K-2 | 2031-03-03 | 09:00-09:00 | B1 | M-1", "book | K-2 | 2031-03-03 | 09:00-24:00 | B1 | M-1",
                      first, "move | K-2 | 2031-03-03 | 09:00-10:00", "cancel | K-2 | 2031-03-03", "move | K-1 | 2031-03-03 | 11:00-11:00"):
            self.assertEqual((2, []), self.run_program([first, wrong], "usage", "--month", "2031-03"), wrong)

    def test_invoice(self) -> None:
        """Rates, quarter hours, discounts and cancelled bookings."""
        lines = self.invoice("M-3", "2031-03", [
            "book | K-3 | 2031-03-05 | 18:00-18:50 | B2 | M-3", "book | K-1 | 2031-03-04 | 17:45-18:16 | B1 | M-3",
            "book | K-4 | 2031-03-06 | 18:00-18:15 | B1 | M-3", "cancel | K-4 | 2031-03-06",
            "book | K-5 | 2031-03-07 | 09:00-10:00 | B1 | M-3", "cancel | K-5 | 2031-03-06",
            "book | K-6 | 2031-04-01 | 09:00-10:00 | B1 | M-3", "book | K-7 | 2031-03-07 | 09:00-10:00 | B1 | M-1"])
        self.assertEqual([
            "2031-03-04 K-1 B1 17:45-18:16 0:45 6.00", "2031-03-05 K-3 B2 18:00-18:50 1:00 6.00",
            "2031-03-06 K-4 B1 18:00-18:15 0:15 0.75 cancelled late", "Subtotal 12.75", "Discount -3.19", "Total 9.56"], lines)

    def test_usage(self) -> None:
        """Exact time, also when two members share a bench."""
        rows = self.booked("2031-03", [
            "book | K-1 | 2031-03-31 | 09:00-10:01 | B1 | M-1", "book | K-2 | 2031-03-31 | 09:00-10:00 | B1 | M-2",
            "book | K-3 | 2031-04-01 | 09:00-10:00 | B2 | M-2"])
        self.assertEqual(["B1 2:01 0%", "B2 0:00 0%"], rows)


if __name__ == "__main__":
    unittest.main()
