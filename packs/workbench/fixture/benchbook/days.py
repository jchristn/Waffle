"""Days and months."""

import calendar
import datetime
import re
from typing import List

from benchbook.errors import BenchbookError


def parse_day(text: str) -> datetime.date:
    """Read YYYY-MM-DD."""
    try:
        if re.fullmatch(r"[0-9]{4}-[0-9]{2}-[0-9]{2}", text):
            return datetime.date(int(text[:4]), int(text[5:7]), int(text[8:]))
    except ValueError:
        pass
    raise BenchbookError("not a day: " + text)


def parse_month(text: str) -> str:
    """Check YYYY-MM and return it."""
    parse_day(text + "-01")
    return text


def month_of(day: datetime.date) -> str:
    """The month of a day as YYYY-MM."""
    return day.isoformat()[:7]


def days_of(month: str) -> List[datetime.date]:
    """Every day of a month."""
    first = parse_day(month + "-01")
    count = calendar.monthrange(first.year, first.month)[1]
    return [first.replace(day=number) for number in range(1, count + 1)]
