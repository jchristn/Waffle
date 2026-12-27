"""Reads bookings.txt: bookings, moves and cancellations in the order in which they were made."""

import dataclasses
import datetime
from typing import Dict, List, Tuple

from benchbook.booking import Booking
from benchbook.days import parse_day
from benchbook.errors import BenchbookError
from benchbook.records import read_records
from benchbook.spans import parse_span


class Journal:
    """The bookings after every line that was applied."""

    def __init__(self) -> None:
        """Start without bookings."""
        self._bookings: Dict[Tuple[str, datetime.date], Booking] = {}
        self._days: Dict[str, datetime.date] = {}

    def bookings(self) -> List[Booking]:
        """All bookings, also cancelled ones, by day, start and number."""
        return sorted(self._bookings.values(), key=lambda b: (b.day, b.start, b.number))

    def apply(self, fields: List[str]) -> None:
        """Apply one line."""
        kind, count = fields[0], len(fields)
        if kind == "book" and count == 6:
            self._book(fields)
        elif kind == "move" and count == 4:
            start, end = parse_span(fields[3])
            self._store(dataclasses.replace(self._find(fields[1]), day=parse_day(fields[2]), start=start, end=end))
        elif kind == "cancel" and count == 3:
            self._store(dataclasses.replace(self._find(fields[1]), cancelled=parse_day(fields[2])))
        else:
            raise BenchbookError("not a booking, move or cancellation")

    def _book(self, fields: List[str]) -> None:
        number = fields[1]
        if number in self._days:
            raise BenchbookError("booked twice: " + number)
        start, end = parse_span(fields[3])
        self._store(Booking(number, parse_day(fields[2]), start, end, fields[4], fields[5]))

    def _find(self, number: str) -> Booking:
        if number not in self._days:
            raise BenchbookError("never booked: " + number)
        return self._bookings[(number, self._days[number])]

    def _store(self, booking: Booking) -> None:
        self._bookings[(booking.number, booking.day)] = booking
        self._days[booking.number] = booking.day


def load_bookings(folder: str) -> List[Booking]:
    """Read bookings.txt."""
    journal = Journal()
    for place, fields in read_records(folder, "bookings.txt"):
        try:
            journal.apply(fields)
        except BenchbookError as error:
            raise BenchbookError(place + ": " + str(error)) from error
    return journal.bookings()
