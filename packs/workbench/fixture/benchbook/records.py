"""Reads text files with one record per line."""

import os
from typing import Iterator, List, Tuple

from benchbook.errors import BenchbookError


def read_records(folder: str, name: str) -> Iterator[Tuple[str, List[str]]]:
    """Yield each record as its place, such as "members.txt line 3", and its fields."""
    try:
        with open(os.path.join(folder, name), encoding="utf-8") as file:
            lines = file.read().splitlines()
    except OSError as error:
        raise BenchbookError("cannot read " + name + ": " + str(error.strerror)) from error
    for number, line in enumerate(lines, 1):
        if line.strip() and not line.startswith("#"):
            yield name + " line " + str(number), [field.strip() for field in line.split("|")]
