"""What a booking costs. Amounts are whole cents."""

from benchbook.booking import Booking
from benchbook.clock import round_up

QUARTER = 15
EVENING = 18 * 60
_DAY_RATE = 200
_EVENING_RATE = 150


def billed_minutes(booking: Booking) -> int:
    """The time of a booking in full quarter hours."""
    return round_up(booking.minutes, QUARTER)


def is_charged(booking: Booking) -> bool:
    """False for a booking that was cancelled before its day."""
    return booking.cancelled is None or booking.cancelled >= booking.day


def price(booking: Booking) -> int:
    """The price in cents before the discount."""
    rate = _EVENING_RATE if booking.start >= EVENING else _DAY_RATE
    full = billed_minutes(booking) // QUARTER * rate
    return full if booking.cancelled is None else percent_of(full, 50)


def format_cents(cents: int) -> str:
    """An amount such as 12.50 or -0.75."""
    sign = "-" if cents < 0 else ""
    return sign + "%d.%02d" % divmod(abs(cents), 100)


def percent_of(cents: int, percent: int) -> int:
    """A part of an amount that is not negative; half a cent is rounded up."""
    return (cents * percent + 50) // 100
