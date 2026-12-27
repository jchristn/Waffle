"""How much the benches are used in a month."""

from typing import Dict, List

from benchbook.booking import Booking
from benchbook.clock import format_duration
from benchbook.days import days_of
from benchbook.opening import open_minutes
from benchbook.tables import render


def usage_lines(month: str, benches: Dict[str, str], bookings: List[Booking]) -> List[str]:
    """A table with the booked time of each bench."""
    booked = {bench: 0 for bench in benches}
    for booking in bookings:
        if booking.month != month or booking.cancelled is not None:
            continue
        booked[booking.bench] += booking.minutes
    available = sum(open_minutes(day) for day in days_of(month))
    rows = [["Bench", "Booked", "Share"]]
    for bench in sorted(booked):
        rows.append([bench, format_duration(booked[bench]), str(booked[bench] * 100 // available) + "%"])
    return render(rows)
