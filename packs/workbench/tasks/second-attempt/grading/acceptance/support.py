"""Runs the program with its own data, only through the command line."""

import os
import subprocess
import sys
import tempfile
import unittest
from typing import List, Sequence, Tuple

_MEMBERS = "M-1 | Ada Quist | basic\nM-2 | Ben Sorel | regular\nM-3 | Cleo Marsh | supporter\n"
_BENCHES = "B1 | Wood bench\nB2 | Metal bench\n"


class ProgramTest(unittest.TestCase):
    """Commands on bookings that a test gives as lines of bookings.txt."""

    maxDiff = None

    def run_program(self, bookings: Sequence[str], *args: str) -> Tuple[int, List[str]]:
        """Exit code and the lines of the output, with single spaces between the columns."""
        with tempfile.TemporaryDirectory() as folder:
            for name, text in (("members.txt", _MEMBERS), ("benches.txt", _BENCHES), ("bookings.txt", "\n".join(bookings) + "\n")):
                with open(os.path.join(folder, name), "w", encoding="utf-8") as file:
                    file.write(text)
            command = [sys.executable, "-B", "-m", "benchbook"] + list(args) + ["--data", folder]
            done = subprocess.run(command, stdout=subprocess.PIPE, stderr=subprocess.PIPE, universal_newlines=True, timeout=60)
        return done.returncode, [" ".join(line.split()) for line in done.stdout.splitlines()]

    def invoice(self, member: str, month: str, bookings: Sequence[str]) -> List[str]:
        """The invoice without its first line."""
        code, lines = self.run_program(bookings, "invoice", "--member", member, "--month", month)
        self.assertEqual(0, code)
        return lines[1:]

    def free(self, bench: str, day: str, bookings: Sequence[str]) -> str:
        """The free times of a bench."""
        code, lines = self.run_program(bookings, "free", "--bench", bench, "--day", day)
        self.assertEqual(0, code)
        return "\n".join(lines)

    def booked(self, month: str, bookings: Sequence[str]) -> List[str]:
        """The rows of the usage table."""
        code, lines = self.run_program(bookings, "usage", "--month", month)
        self.assertEqual(0, code)
        return lines[1:]
