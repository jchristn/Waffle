"""Plain text tables."""

from typing import List, Sequence


def render(rows: Sequence[Sequence[str]]) -> List[str]:
    """Lines with aligned columns, two spaces apart."""
    widths = [max(len(row[i]) for row in rows) for i in range(len(rows[0]))] if rows else []
    return ["  ".join(cell.ljust(width) for cell, width in zip(row, widths)).rstrip() for row in rows]
