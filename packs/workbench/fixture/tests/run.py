"""Runs every test_* method in tests/test_*.py. Exit code 0 when all pass, else 1.

Run from the folder above: python3 -B -m tests.run
"""

import os
import sys
import unittest
from typing import Iterator, List


def _tests(suite: unittest.TestSuite) -> Iterator[unittest.TestCase]:
    for part in suite:
        if isinstance(part, unittest.TestSuite):
            yield from _tests(part)
        else:
            yield part


def _message(trace: str) -> List[str]:
    """The lines after the last place in the code."""
    lines = trace.strip().splitlines()
    places = [i for i, line in enumerate(lines) if line.startswith("  File ")]
    start = places[-1] + 1 if places else 0
    while start < len(lines) - 1 and lines[start].startswith(" "):
        start += 1
    return [line for line in lines[start:] if line.strip()]


def main() -> int:
    """Run the tests, print a line for each, and return the exit code."""
    here = os.path.dirname(os.path.abspath(__file__))
    passed = failed = 0
    for test in _tests(unittest.TestLoader().discover(here, "test_*.py", os.path.dirname(here))):
        result = unittest.TestResult()
        test.run(result)
        problems = result.errors + result.failures
        if problems:
            failed += 1
            print("FAIL " + test.id())
            print("\n".join("     " + line for line in _message(problems[0][1])))
        else:
            passed += 1
            print("PASS " + test.id())
    print(str(passed) + " passed, " + str(failed) + " failed")
    return 0 if passed > 0 and failed == 0 else 1


if __name__ == "__main__":
    sys.exit(main())
