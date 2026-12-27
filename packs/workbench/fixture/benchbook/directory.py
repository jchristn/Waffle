"""Members and benches."""

from dataclasses import dataclass
from typing import Dict

from benchbook.errors import BenchbookError
from benchbook.records import read_records

DISCOUNTS = {"basic": 0, "regular": 10, "supporter": 25}


@dataclass(frozen=True)
class Member:
    """Somebody who books benches."""

    number: str
    name: str
    plan: str

    @property
    def discount(self) -> int:
        """Discount of the plan in percent."""
        return DISCOUNTS[self.plan]


def load_members(folder: str) -> Dict[str, Member]:
    """Read members.txt; the key is the number."""
    members: Dict[str, Member] = {}
    for place, fields in read_records(folder, "members.txt"):
        if len(fields) != 3 or fields[2] not in DISCOUNTS:
            raise BenchbookError(place + ": not a member")
        members[fields[0]] = Member(*fields)
    return members


def load_benches(folder: str) -> Dict[str, str]:
    """Read benches.txt; numbers and names."""
    benches: Dict[str, str] = {}
    for place, fields in read_records(folder, "benches.txt"):
        if len(fields) != 2:
            raise BenchbookError(place + ": not a bench")
        benches[fields[0]] = fields[1]
    return benches
