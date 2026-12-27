"""Opening hours of the workshop."""

import datetime
from typing import Optional, Tuple

from benchbook.clock import DAY

_WEEKDAY = (8 * 60, 22 * 60)
_FRIDAY = (8 * 60, DAY + 2 * 60)
_SATURDAY = (9 * 60, 18 * 60)
_HOURS = [_WEEKDAY, _WEEKDAY, _WEEKDAY, _WEEKDAY, _FRIDAY, _SATURDAY, None]


def hours_of(day: datetime.date) -> Optional[Tuple[int, int]]:
    """Opening and closing time in minutes after midnight of that day, or None when closed."""
    return _HOURS[day.weekday()]


def open_minutes(day: datetime.date) -> int:
    """How long the workshop is open on a day."""
    hours = hours_of(day)
    return 0 if hours is None else hours[1] - hours[0]
