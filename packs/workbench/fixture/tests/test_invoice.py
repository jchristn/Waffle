"""Tests of invoices."""

import unittest

from benchbook.directory import Member
from benchbook.invoice import invoice_lines
from tests.helpers import book


class InvoiceTests(unittest.TestCase):
    """Prices, discounts and cancelled bookings."""

    def test_day_and_evening(self) -> None:
        """Quarter hours, two rates and the discount."""
        lines = invoice_lines(Member("M-1", "Ada", "regular"), "2031-03", book(
            "book | K-1 | 2031-03-03 | 09:00-11:10 | B1 | M-1", "book | K-2 | 2031-03-04 | 18:00-19:00 | B1 | M-1",
            "book | K-3 | 2031-04-01 | 09:00-10:00 | B1 | M-1", "book | K-4 | 2031-03-03 | 09:00-10:00 | B1 | M-2"))
        self.assertEqual([
            "Invoice 2031-03 for M-1 Ada (regular)",
            "2031-03-03  K-1  B1  09:00-11:10  2:15  18.00",
            "2031-03-04  K-2  B1  18:00-19:00  1:00  6.00",
            "Subtotal 24.00", "Discount -2.40", "Total 21.60"], lines)

    def test_cancelled(self) -> None:
        """Free before the day, half price on the day."""
        lines = invoice_lines(Member("M-1", "Ada", "basic"), "2031-03", book(
            "book | K-1 | 2031-03-03 | 09:00-10:00 | B1 | M-1", "cancel | K-1 | 2031-03-02",
            "book | K-2 | 2031-03-04 | 09:00-10:00 | B1 | M-1", "cancel | K-2 | 2031-03-04"))
        self.assertEqual("2031-03-04  K-2  B1  09:00-10:00  1:00  4.00  cancelled late", lines[1])
        self.assertEqual("Total 4.00", lines[-1])
