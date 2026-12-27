"""The invoice of a member for a month."""

from typing import List

from benchbook.booking import Booking
from benchbook.clock import format_duration
from benchbook.directory import Member
from benchbook.pricing import billed_minutes, format_cents, is_charged, percent_of, price
from benchbook.spans import format_span
from benchbook.tables import render


def invoice_lines(member: Member, month: str, bookings: List[Booking]) -> List[str]:
    """The invoice as lines of text."""
    charged = [b for b in bookings if b.member == member.number and b.month == month and is_charged(b)]
    lines = ["Invoice " + month + " for " + member.number + " " + member.name + " (" + member.plan + ")"]
    lines += render([_row(b) for b in charged])
    subtotal = sum(price(b) for b in charged)
    discount = percent_of(subtotal, member.discount)
    lines.append("Subtotal " + format_cents(subtotal))
    lines.append("Discount " + format_cents(-discount))
    lines.append("Total " + format_cents(subtotal - discount))
    return lines


def _row(b: Booking) -> List[str]:
    note = "" if b.cancelled is None else "cancelled late"
    span = format_span(b.start, b.end)
    return [b.day.isoformat(), b.number, b.bench, span, format_duration(billed_minutes(b)), format_cents(price(b)), note]
