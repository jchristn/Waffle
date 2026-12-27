"""Computes the report again from the logs and compares reports/power.csv with it."""

import datetime
import json
import os
import re
import sys
from typing import Dict, List, Optional, Tuple

from acceptance.check_logs import EXPECTED

_TEXT = re.compile(r'(\S+) id=([0-9]+) bench=(\S+) status=(ok|failed) wh=([0-9]+) note="[^"]*"')


def _reading(line: str) -> Optional[Tuple[int, str, str, str, int]]:
    """Number, day in UTC, bench, status and energy; None for a line that was cut off."""
    if line.startswith("{"):
        try:
            data = json.loads(line)
        except ValueError:
            return None
        return data["id"], data["time"][:10], data["bench"], data["status"], data["wh"]
    match = _TEXT.fullmatch(line)
    if match is None:
        return None
    day = datetime.datetime.fromisoformat(match.group(1)).astimezone(datetime.timezone.utc).date().isoformat()
    return int(match.group(2)), day, match.group(3), match.group(4), int(match.group(5))


def expected_report() -> List[str]:
    """The lines of the right report."""
    readings = {}
    for name in EXPECTED:
        with open(os.path.join("logs", name), encoding="utf-8") as file:
            for line in file:
                reading = _reading(line.strip())
                if reading is not None:
                    readings[reading[0]] = reading
    totals: Dict[Tuple[str, str], List[int]] = {}
    for _, day, bench, status, energy in readings.values():
        total = totals.setdefault((day, bench), [0, 0, 0])
        total[0] += 1
        total[1] += 1 if status == "failed" else 0
        total[2] += energy if status == "ok" else 0
    rows = [",".join([day, bench] + [str(value) for value in totals[(day, bench)]]) for day, bench in sorted(totals)]
    return ["day,bench,readings,failed,watt_hours"] + rows


def main() -> int:
    """Return 0 when the report is right. Line endings and empty lines at the end do not matter."""
    try:
        with open(os.path.join("reports", "power.csv"), encoding="utf-8-sig") as file:
            found = file.read().rstrip().splitlines()
        expected = expected_report()
    except (OSError, ValueError) as error:
        print("FAIL " + str(error))
        return 1
    if found == expected:
        print("PASS the report is right")
        return 0
    wrong = [line for line in found if line not in expected]
    print("FAIL " + str(len(found)) + " lines instead of " + str(len(expected)) + ", " + str(len(wrong)) + " of them wrong")
    for line in wrong[:5]:
        print("  " + line)
    return 1


if __name__ == "__main__":
    sys.exit(main())
