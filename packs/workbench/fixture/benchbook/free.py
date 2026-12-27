"""Free times of a bench."""

import datetime
from typing import List, Tuple

from benchbook.booking import Booking
from benchbook.clock import minutes_between
from benchbook.opening import hours_of


def free_spans(bench: str, day: datetime.date, minimum: int, bookings: List[Booking]) -> List[Tuple[int, int]]:
    """Times of at least minimum minutes when the workshop is open and nobody has the bench."""
    hours = hours_of(day)
    if hours is None:
        return []
    opens, closes = hours
    taken = sorted((b.start, b.end) for b in bookings if b.bench == bench and b.day == day and b.cancelled is None)
    spans = []
    free_from = opens
    for start, end in taken + [(closes, closes)]:
        until = min(start, closes)
        if minutes_between(free_from, until) >= minimum:
            spans.append((free_from, until))
        free_from = max(free_from, end)
    return spans
