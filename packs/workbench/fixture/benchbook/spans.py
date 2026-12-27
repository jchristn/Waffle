"""The time of a booking, such as 09:00-11:10."""

from typing import Tuple

from benchbook.clock import DAY, format_time, parse_time
from benchbook.errors import BenchbookError


def parse_span(text: str) -> Tuple[int, int]:
    """Read HH:MM-HH:MM. Returns start and end in minutes after midnight of the day of the start."""
    first, dash, last = text.partition("-")
    if not dash:
        raise BenchbookError("not a time span: " + text)
    start, end = parse_time(first.strip()), parse_time(last.strip())
    if start == end:
        raise BenchbookError("a booking needs some time: " + text)
    if end < start:
        end += DAY
    return start, end


def format_span(start: int, end: int) -> str:
    """The span as HH:MM-HH:MM."""
    return format_time(start) + "-" + format_time(end)
