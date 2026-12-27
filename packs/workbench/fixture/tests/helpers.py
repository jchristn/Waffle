"""Makes bookings for tests."""

from typing import List

from benchbook.booking import Booking
from benchbook.journal import Journal


def book(*lines: str) -> List[Booking]:
    """The bookings after these lines of bookings.txt."""
    journal = Journal()
    for line in lines:
        journal.apply([field.strip() for field in line.split("|")])
    return journal.bookings()
