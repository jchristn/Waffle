"""One booking."""

import datetime
from dataclasses import dataclass
from typing import Optional

from benchbook.clock import minutes_between
from benchbook.days import month_of


@dataclass(frozen=True)
class Booking:
    """A bench for a member on a day. Start and end are minutes after midnight of that day."""

    number: str
    day: datetime.date
    start: int
    end: int
    bench: str
    member: str
    cancelled: Optional[datetime.date] = None

    @property
    def minutes(self) -> int:
        """Exact length."""
        return minutes_between(self.start, self.end)

    @property
    def month(self) -> str:
        """The month it belongs to."""
        return month_of(self.day)
