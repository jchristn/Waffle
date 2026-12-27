"""Times of day, as minutes after midnight.

A time after the following midnight is larger than 1440: 01:30 on the next day is 1530.
"""

import re

from benchbook.errors import BenchbookError

DAY = 24 * 60


def parse_time(text: str) -> int:
    """Read HH:MM from 00:00 to 23:59."""
    match = re.fullmatch(r"([01][0-9]|2[0-3]):([0-5][0-9])", text)
    if match is None:
        raise BenchbookError("not a time: " + text)
    return int(match.group(1)) * 60 + int(match.group(2))


def format_time(minutes: int) -> str:
    """The time on the clock as HH:MM; 1530 gives 01:30."""
    minutes %= DAY
    return "%02d:%02d" % (minutes // 60, minutes % 60)


def format_duration(minutes: int) -> str:
    """A length of time as H:MM."""
    return "%d:%02d" % (minutes // 60, minutes % 60)


def minutes_between(start: int, end: int) -> int:
    """Minutes from start to end, or 0 when the end is not after the start."""
    return max(0, end - start)


def round_up(minutes: int, step: int) -> int:
    """The next multiple of step that is not smaller than minutes."""
    return -(-minutes // step) * step
